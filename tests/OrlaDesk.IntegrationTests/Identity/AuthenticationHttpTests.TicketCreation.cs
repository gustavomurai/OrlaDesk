using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    private const string TicketCreationRoute = "/api/tickets";
    private const string ValidTicketTitle = "Demo ticket";
    private const string ValidTicketDescription = "A fictitious help desk request.";

    [SqlServerFact]
    public async Task OpeningTicketsUsesTheAuthenticatedRequesterAndPersistsOnlyServerDefaults()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var createdAt = new DateTimeOffset(2026, 11, 30, 13, 15, 0, TimeSpan.Zero).AddTicks(1234567);
        await using var factory = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            ConfigureTicketClock(services, createdAt)));
        var password = NewPassword();
        (string Name, string[] Roles, bool Allowed)[] members =
        [
            ("requester", [IdentityRoles.Requester], true),
            ("requester-agent", [IdentityRoles.Requester, IdentityRoles.Agent], true),
            ("requester-admin", [IdentityRoles.Requester, IdentityRoles.Admin], true),
            ("agent", [IdentityRoles.Agent], false),
            ("admin", [IdentityRoles.Admin], false),
            ("agent-admin", [IdentityRoles.Agent, IdentityRoles.Admin], false),
            ("no-role", [], false)
        ];
        var accounts = new List<ApplicationUser>();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            foreach (var member in members)
            {
                accounts.Add(await CreateTicketTestAccountAsync(scope.ServiceProvider, member.Name, password, member.Roles));
            }
        }

        using var anonymous = host.NewClient(factory);
        using var unauthorized = await SendTicketAsync(anonymous, ValidTicketBody());
        await ReadTicketProblem(unauthorized, HttpStatusCode.Unauthorized);

        var expectedOwners = new Dictionary<Guid, Guid>();
        for (var index = 0; index < members.Length; index++)
        {
            using var client = host.NewClient(factory);
            var account = accounts[index];
            var csrf = await SignInForTicketCreationAsync(client, account.Email!, password);
            var otherAccount = accounts[(index + 1) % accounts.Count];
            client.DefaultRequestHeaders.Add("X-User-Id", otherAccount.Id.ToString());
            client.DefaultRequestHeaders.Add("X-Role", IdentityRoles.Requester);
            using var response = await SendTicketAsync(
                client, ValidTicketBody(), csrf, $"?requesterId={otherAccount.Id}");
            if (!members[index].Allowed)
            {
                await ReadTicketProblem(response, HttpStatusCode.Forbidden);
                continue;
            }

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var ticket = await response.Content.ReadFromJsonAsync<JsonElement>();
            AssertFields(ticket, "id", "title", "description", "priority", "status", "createdAt", "updatedAt", "assignee", "sla");
            var id = ticket.GetProperty("id").GetGuid();
            Assert.NotEqual(Guid.Empty, id);
            Assert.Equal(ValidTicketTitle, ticket.GetProperty("title").GetString());
            Assert.Equal(ValidTicketDescription, ticket.GetProperty("description").GetString());
            Assert.Equal((int)TicketPriority.Medium, ticket.GetProperty("priority").GetInt32());
            Assert.Equal((int)TicketStatus.Open, ticket.GetProperty("status").GetInt32());
            Assert.Equal(createdAt, ticket.GetProperty("createdAt").GetDateTimeOffset());
            Assert.Equal(createdAt, ticket.GetProperty("updatedAt").GetDateTimeOffset());
            var location = new Uri(client.BaseAddress!, Assert.IsType<Uri>(response.Headers.Location));
            Assert.Equal(new Uri(client.BaseAddress!, $"/api/tickets/{id}"), location);
            using var detailResponse = await client.GetAsync(location);
            Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
            Assert.True(JsonElement.DeepEquals(ticket, await detailResponse.Content.ReadFromJsonAsync<JsonElement>()));
            expectedOwners.Add(id, account.Id);
        }

        using var requester = host.NewClient(factory);
        await SignInForTicketCreationAsync(requester, accounts[0].Email!, password);
        var otherTicketId = Assert.Single(expectedOwners, ticket => ticket.Value == accounts[1].Id).Key;
        using var hidden = await requester.GetAsync($"/api/tickets/{otherTicketId}");
        await ReadTicketProblem(hidden, HttpStatusCode.NotFound);

        await using var context = database.CreateContext();
        var stored = await context.Tickets.AsNoTracking().ToListAsync();
        Assert.Equal(expectedOwners.Count, stored.Count);
        Assert.All(stored, ticket =>
        {
            Assert.Equal(expectedOwners[ticket.Id], ticket.RequesterId);
            Assert.Equal(ValidTicketTitle, ticket.Title);
            Assert.Equal(ValidTicketDescription, ticket.Description);
            Assert.Equal(TicketPriority.Medium, ticket.Priority);
            Assert.Equal(TicketStatus.Open, ticket.Status);
            Assert.Null(ticket.AssigneeId);
            Assert.Equal(createdAt, ticket.CreatedAt);
            Assert.Equal(createdAt, ticket.UpdatedAt);
            Assert.Equal(TimeSpan.Zero, ticket.CreatedAt.Offset);
            Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
        });
        Assert.False(await context.TicketHistoryEntries.AnyAsync());
    }

    [SqlServerFact]
    public async Task InvalidBodiesAndAntiforgeryFailuresDoNotInsertTickets()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var password = NewPassword();
        ApplicationUser requester;
        ApplicationUser other;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            requester = await CreateTicketTestAccountAsync(scope.ServiceProvider, "requester", password, [IdentityRoles.Requester]);
            other = await CreateTicketTestAccountAsync(scope.ServiceProvider, "other", password, [IdentityRoles.Requester]);
        }

        using var client = host.NewClient();
        var csrf = await SignInForTicketCreationAsync(client, requester.Email!, password);
        using var otherClient = host.NewClient();
        var otherToken = await SignInForTicketCreationAsync(otherClient, other.Email!, password);
        using var missingToken = await SendTicketAsync(client, ValidTicketBody());
        await AssertTicketCreationBadRequestAsync(missingToken);
        using var crossSession = await SendTicketAsync(client, ValidTicketBody(), otherToken);
        await AssertTicketCreationBadRequestAsync(crossSession);

        string[] invalidBodies =
        [
            "{",
            "{}",
            SerializeTicketBody(new { title = (string?)null, description = ValidTicketDescription }),
            SerializeTicketBody(new { title = "    \t", description = ValidTicketDescription }),
            SerializeTicketBody(new { title = new string('t', 4), description = ValidTicketDescription }),
            SerializeTicketBody(new { title = new string('t', 151), description = ValidTicketDescription }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = (string?)null }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = "          " }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = new string('d', 9) }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = new string('d', 4001) }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = ValidTicketDescription, requesterId = other.Id }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = ValidTicketDescription, priority = (int)TicketPriority.High }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = ValidTicketDescription, status = (int)TicketStatus.Resolved }),
            SerializeTicketBody(new { title = ValidTicketTitle, description = ValidTicketDescription, assigneeId = other.Id })
        ];
        foreach (var body in invalidBodies)
        {
            using var response = await SendTicketAsync(client, body, csrf);
            await AssertTicketCreationBadRequestAsync(response);
        }

        await using var context = database.CreateContext();
        Assert.False(await context.Tickets.AnyAsync());
    }

    private static void AssertTicketTestDatabase(IServiceProvider services, SqlServerTestDatabase database)
    {
        var context = services.GetRequiredService<OrlaDeskDbContext>();
        Assert.Equal(database.Name, context.Database.GetDbConnection().Database);
        var expected = new SqlConnectionStringBuilder(database.ConnectionString);
        var actual = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
        // EF Core can supply its own application name without changing the connection target.
        expected.Remove("Application Name");
        actual.Remove("Application Name");
        Assert.True(expected.EquivalentTo(actual), "The HTTP test host must use the fixture connection settings.");
    }

    private static async Task<ApplicationUser> CreateTicketTestAccountAsync(
        IServiceProvider services, string name, string password, string[] roles)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var email = name + "@example.invalid";
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = email, UserName = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRolesAsync(user, roles)).Succeeded);
        return user;
    }

    private static async Task<string> SignInForTicketCreationAsync(HttpClient client, string email, string password)
    {
        using var login = await Post(client, "login", new { email, password }, await GetToken(client));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        AssertCookie(login, SessionCookie, "samesite=lax");
        return await GetToken(client);
    }

    private static string ValidTicketBody() =>
        SerializeTicketBody(new { title = ValidTicketTitle, description = ValidTicketDescription });

    private static string SerializeTicketBody(object body) => JsonSerializer.Serialize(body);

    private static async Task<HttpResponseMessage> SendTicketAsync(
        HttpClient client, string body, string? csrf = null, string query = "")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, TicketCreationRoute + query)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return await client.SendAsync(request);
    }

    private static async Task AssertTicketCreationBadRequestAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(400, problem?.Status);
    }

    private static void ConfigureTicketClock(IServiceCollection services, DateTimeOffset utcNow)
    {
        services.AddSingleton<TimeProvider>(new FixedTicketClock(utcNow));
        // Business timestamps stay deterministic; cookies must use the real-time session cache clock.
        services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme,
            options => options.TimeProvider = TimeProvider.System);
        services.PostConfigure<SecurityStampValidatorOptions>(options => options.TimeProvider = TimeProvider.System);
    }

    private sealed class FixedTicketClock(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
