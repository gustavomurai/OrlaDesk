using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Api.Controllers;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    [SqlServerFact]
    public async Task TicketEndpointsEnforceTheHttpAuthorizationMatrix()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var reads = new TicketReadCounter();
        await using var factory = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<OrlaDeskDbContext>(options => options.AddInterceptors(reads))));
        var members = new (string Name, string[] Roles, int Count)[]
        {
            ("requester", [IdentityRoles.Requester], 1),
            ("other-requester", [IdentityRoles.Requester], 1),
            ("agent", [IdentityRoles.Agent], 9),
            ("admin", [IdentityRoles.Admin], 9),
            ("requester-agent", [IdentityRoles.Requester, IdentityRoles.Agent], 9),
            ("requester-admin", [IdentityRoles.Requester, IdentityRoles.Admin], 9),
            ("agent-admin", [IdentityRoles.Agent, IdentityRoles.Admin], 9),
            ("unrecognized", ["Observer"], 0),
            ("no-role", [], 0)
        };
        var password = NewPassword();
        var accounts = new List<ApplicationUser>();
        var tickets = new List<Ticket>();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>("Observer") { Id = Guid.NewGuid() })).Succeeded);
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
                    TicketPriority.High, accounts[index].Id, createdAt, index == 1 ? accounts[4].Id : null));
            }

            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            context.Tickets.AddRange(tickets);
            await context.SaveChangesAsync();
        }

        const string route = "/api/tickets";
        using var anonymous = host.NewClient(factory);
        await AssertTicketAccessDenied(anonymous, tickets[0].Id, HttpStatusCode.Unauthorized);
        Assert.Equal(0, reads.Count);

        for (var index = 0; index < members.Length; index++)
        {
            using var client = host.NewClient(factory);
            using var login = await Post(client, "login", new { accounts[index].Email, password }, await GetToken(client));
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
            AssertCookie(login, SessionCookie, "samesite=lax");

            var differentAccount = accounts[(index + 1) % accounts.Count];
            client.DefaultRequestHeaders.Add("X-User-Id", differentAccount.Id.ToString());
            client.DefaultRequestHeaders.Add("X-Role", IdentityRoles.Admin);
            if (members[index].Count == 0)
            {
                var session = await client.GetFromJsonAsync<SessionResponse>(Prefix + "session");
                Assert.Equal(members[index].Roles, session!.Roles);
                var before = reads.Count;
                await AssertTicketAccessDenied(client, tickets[index].Id, HttpStatusCode.Forbidden);
                Assert.Equal(before, reads.Count);
                continue;
            }

            var readsBeforeList = reads.Count;
            using var response = await client.GetAsync(
                $"{route}?userId={differentAccount.Id}&requesterId={differentAccount.Id}&readScope=AllTickets");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(reads.Count > readsBeforeList);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var page = await response.Content.ReadFromJsonAsync<JsonElement>();
            AssertFields(page, "items", "page", "pageSize", "totalCount");
            Assert.Equal(1, page.GetProperty("page").GetInt32());
            Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
            Assert.Equal(members[index].Count, page.GetProperty("totalCount").GetInt32());
            var items = page.GetProperty("items").EnumerateArray().ToArray();
            var expectedIds = members[index].Count == 1 ? [tickets[index].Id] : tickets.Select(ticket => ticket.Id);
            Assert.Equal(expectedIds.Order(), items.Select(item => item.GetProperty("id").GetGuid()).Order());
            Assert.All(items, item => AssertFields(item, "id", "title", "priority", "status", "createdAt", "updatedAt", "assignee", "sla"));

            using var detailResponse = await client.GetAsync($"{route}/{tickets[index].Id}");
            Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
            Assert.True(detailResponse.Headers.CacheControl?.NoStore);
            var detail = await detailResponse.Content.ReadFromJsonAsync<JsonElement>();
            AssertFields(detail, "id", "title", "description", "priority", "status", "createdAt", "updatedAt", "assignee", "sla");
            Assert.Equal(tickets[index].Id, detail.GetProperty("id").GetGuid());
            Assert.Equal(tickets[index].Description, detail.GetProperty("description").GetString());

            if (members[index].Count > 1)
            {
                var assigned = await client.GetFromJsonAsync<JsonElement>($"{route}/{tickets[1].Id}");
                var unassigned = await client.GetFromJsonAsync<JsonElement>($"{route}/{tickets[0].Id}");
                Assert.Equal(tickets[1].Id, assigned.GetProperty("id").GetGuid());
                Assert.Equal(tickets[0].Id, unassigned.GetProperty("id").GetGuid());
            }

            using var manageRoles = await client.GetAsync("/test/manage-roles");
            Assert.Equal(members[index].Roles.Contains(IdentityRoles.Admin)
                ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden, manageRoles.StatusCode);
        }

        using var requester = host.NewClient(factory);
        using var requesterLogin = await Post(requester, "login", new { accounts[0].Email, password }, await GetToken(requester));
        Assert.Equal(HttpStatusCode.NoContent, requesterLogin.StatusCode);
        using var hiddenRequest = new HttpRequestMessage(HttpMethod.Get,
            $"{route}/{tickets[1].Id}?requesterId={accounts[1].Id}")
        {
            Content = JsonContent.Create(new { userId = accounts[1].Id, role = IdentityRoles.Admin })
        };
        using var hidden = await requester.SendAsync(hiddenRequest);
        var missingId = Guid.NewGuid();
        using var missing = await requester.GetAsync($"{route}/{missingId}");
        var hiddenProblem = await ReadTicketProblem(hidden, HttpStatusCode.NotFound);
        var missingProblem = await ReadTicketProblem(missing, HttpStatusCode.NotFound);
        Assert.True(JsonNode.DeepEquals(hiddenProblem, missingProblem));

        foreach (var suffix in new[]
        {
            "?page=0", "?page=invalid", "?pageSize=0", "?pageSize=101", "?page=2147483647&pageSize=100",
            "/invalid-guid", $"/{Guid.Empty}"
        })
        {
            using var invalid = await requester.GetAsync(route + suffix);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.True(invalid.Headers.CacheControl?.NoStore, $"Missing no-store for {suffix}.");
            Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        }
    }

    private static void AssertFields(JsonElement document, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal),
            document.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));

    private static async Task AssertTicketAccessDenied(HttpClient client, Guid ticketId, HttpStatusCode expected)
    {
        foreach (var path in new[] { "/api/tickets", $"/api/tickets/{ticketId}" })
        {
            using var response = await client.GetAsync(path);
            await ReadTicketProblem(response, expected);
        }
    }

    private static async Task<JsonObject> ReadTicketProblem(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        problem.Remove("traceId");
        Assert.Equal(new[] { "status", "title", "type" }, problem.Select(field => field.Key).Order(StringComparer.Ordinal));
        Assert.Equal((int)expected, problem["status"]!.GetValue<int>());
        return problem;
    }

    private sealed class TicketReadCounter : DbCommandInterceptor
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM [dbo].[Tickets]", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _count);
            }

            return ValueTask.FromResult(result);
        }
    }
}
