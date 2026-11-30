using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    [SqlServerFact]
    public async Task RealCookieSessionsReadOnlyTicketsAllowedByTheirRoles()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        var members = new (string Name, string[] Roles, int Count)[]
        {
            ("requester", [IdentityRoles.Requester], 1),
            ("other-requester", [IdentityRoles.Requester], 1),
            ("agent", [IdentityRoles.Agent], 7),
            ("admin", [IdentityRoles.Admin], 7),
            ("requester-agent", [IdentityRoles.Requester, IdentityRoles.Agent], 7),
            ("requester-admin", [IdentityRoles.Requester, IdentityRoles.Admin], 7),
            ("agent-admin", [IdentityRoles.Agent, IdentityRoles.Admin], 7)
        };
        var password = NewPassword();
        var accounts = new List<ApplicationUser>();
        var tickets = new List<Ticket>();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            foreach (var member in members)
            {
                var email = member.Name + "@example.invalid";
                var user = new ApplicationUser { Id = Guid.NewGuid(), Email = email, UserName = email, EmailConfirmed = true };
                Assert.True((await users.CreateAsync(user, password)).Succeeded);
                Assert.True((await users.AddToRolesAsync(user, member.Roles)).Succeeded);
                accounts.Add(user);
            }

            var createdAt = new DateTimeOffset(2026, 11, 30, 13, 0, 0, TimeSpan.Zero);
            for (var index = 0; index < members.Length; index++)
            {
                tickets.Add(new Ticket("Demo " + members[index].Name, "A fictitious help desk request.",
                    TicketPriority.High, accounts[index].Id, createdAt, index == 1 ? accounts[2].Id : null));
            }

            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            context.Tickets.AddRange(tickets);
            await context.SaveChangesAsync();
        }

        const string route = "/api/tickets";
        for (var index = 0; index < members.Length; index++)
        {
            using var client = factory.NewClient();
            using var login = await Post(client, "login", new { accounts[index].Email, password }, await GetToken(client));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            AssertCookie(login, SessionCookie, "samesite=lax");

            var differentAccount = accounts[(index + 1) % accounts.Count];
            client.DefaultRequestHeaders.Add("X-User-Id", differentAccount.Id.ToString());
            client.DefaultRequestHeaders.Add("X-Role", IdentityRoles.Admin);
            using var response = await client.GetAsync(
                $"{route}?userId={differentAccount.Id}&requesterId={differentAccount.Id}&readScope=AllTickets");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var page = await response.Content.ReadFromJsonAsync<JsonElement>();
            AssertFields(page, "items", "page", "pageSize", "totalCount");
            Assert.Equal(1, page.GetProperty("page").GetInt32());
            Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
            Assert.Equal(members[index].Count, page.GetProperty("totalCount").GetInt32());
            var items = page.GetProperty("items").EnumerateArray().ToArray();
            var expectedIds = members[index].Count == 1 ? [tickets[index].Id] : tickets.Select(ticket => ticket.Id);
            Assert.Equal(expectedIds.Order(), items.Select(item => item.GetProperty("id").GetGuid()).Order());
            Assert.All(items, item => AssertFields(item, "id", "title", "priority", "status", "createdAt", "updatedAt"));

            var detail = await client.GetFromJsonAsync<JsonElement>($"{route}/{tickets[index].Id}");
            AssertFields(detail, "id", "title", "description", "priority", "status", "createdAt", "updatedAt");
            Assert.Equal(tickets[index].Id, detail.GetProperty("id").GetGuid());
            Assert.Equal(tickets[index].Description, detail.GetProperty("description").GetString());

            if (members[index].Count > 1)
            {
                var assigned = await client.GetFromJsonAsync<JsonElement>($"{route}/{tickets[1].Id}");
                var unassigned = await client.GetFromJsonAsync<JsonElement>($"{route}/{tickets[0].Id}");
                Assert.Equal(tickets[1].Id, assigned.GetProperty("id").GetGuid());
                Assert.Equal(tickets[0].Id, unassigned.GetProperty("id").GetGuid());
            }
        }

        using var requester = factory.NewClient();
        using var requesterLogin = await Post(requester, "login", new { accounts[0].Email, password }, await GetToken(requester));
        Assert.Equal(HttpStatusCode.NoContent, requesterLogin.StatusCode);
        using var hidden = await requester.GetAsync($"{route}/{tickets[1].Id}?requesterId={accounts[1].Id}");
        using var missing = await requester.GetAsync($"{route}/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(missing.StatusCode, hidden.StatusCode);

        foreach (var suffix in new[]
        {
            "?page=0", "?page=invalid", "?pageSize=0", "?pageSize=101", "?page=2147483647&pageSize=100",
            "/invalid-guid", $"/{Guid.Empty}"
        })
        {
            using var invalid = await requester.GetAsync(route + suffix);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        }
    }

    private static void AssertFields(JsonElement document, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal),
            document.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
}
