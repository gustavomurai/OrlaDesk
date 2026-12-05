using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.IntegrationTests.Identity;

// Exercises the real HTTP pipeline, policies and antiforgery without SQL. Session issuance is covered separately.
public sealed class TicketOperationsHttpTests
{
    private static readonly Guid User = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid Ticket = Guid.Parse("20000000-0000-0000-0000-000000000002");

    [Theory]
    [InlineData(null, 401)]
    [InlineData("Requester", 403)]
    [InlineData("Unknown", 403)]
    [InlineData("Agent", 204)]
    [InlineData("Admin", 204)]
    [InlineData("Requester,Agent", 204)]
    [InlineData("Requester,Admin", 204)]
    [InlineData("Agent,Admin", 204)]
    [InlineData("Requester,Agent,Admin", 204)]
    public async Task WritesAndSelectionEnforceSupportRoles(string? roles, int status)
    {
        await using var host = new Host();
        using var client = Client(host, roles);
        var csrf = await Token(client);
        foreach (var (method, suffix, body) in Writes())
        {
            using var response = await Send(client, method, suffix, body, csrf);
            Assert.Equal(status, (int)response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
        using var selection = await client.GetAsync("/api/tickets/assignees");
        Assert.Equal(status == 204 ? 200 : status, (int)selection.StatusCode);
        if (status == 204)
        {
            var json = await selection.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(new[] { "id", "label" }, json[0].EnumerateObject().Select(property => property.Name).Order());
        }
        else Assert.Equal(0, host.Store.Writes);
    }

    [Fact]
    public async Task ValidationAntiforgeryErrorsAndConcurrentConflictsKeepNoStoreProblemDetails()
    {
        await using var host = new Host();
        using var client = Client(host, "Agent");
        var csrf = await Token(client);
        using (var missing = await Send(client, HttpMethod.Put, "priority", new { priority = 2 }))
            await Problem(missing, 400);
        using var otherClient = Client(host, "Agent");
        var otherToken = await Token(otherClient);
        using (var mismatched = await Send(client, HttpMethod.Put, "priority", new { priority = 2 }, otherToken))
            await Problem(mismatched, 400);
        foreach (var body in new object[] { new { priority = 99 }, new { }, new { priority = 2, actorId = Guid.NewGuid() } })
        {
            using var invalid = await Send(client, HttpMethod.Put, "priority", body, csrf);
            await Problem(invalid, 400);
        }
        Assert.Equal(0, host.Store.Writes);
        foreach (var (result, status) in new[]
        {
            (TicketOperationStatus.Invalid, 400), (TicketOperationStatus.NotFound, 404),
            (TicketOperationStatus.InvalidTransition, 409), (TicketOperationStatus.Conflict, 409)
        })
        {
            host.Store.Result = result;
            using var response = await Send(client, HttpMethod.Post, "transitions", new { status = 1 }, csrf);
            await Problem(response, status);
        }
        Assert.Equal(User, host.Store.LastAccess!.UserId);
    }

    [Fact]
    public async Task HistoryUsesReadScopePaginationAndNullLegacyAuthor()
    {
        await using var host = new Host();
        using var client = Client(host, "Requester");
        using var visible = await client.GetAsync($"/api/tickets/{Ticket}/history?pageSize=1");
        Assert.Equal(HttpStatusCode.OK, visible.StatusCode);
        Assert.True(visible.Headers.CacheControl?.NoStore);
        var json = await visible.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, json.GetProperty("items")[0].GetProperty("actor").ValueKind);
        Assert.Equal(TicketReadScope.OwnTickets, host.Store.LastAccess!.ReadScope);
        host.Store.Hidden = true;
        using var hidden = await client.GetAsync($"/api/tickets/{Ticket}/history");
        await Problem(hidden, 404);
        using var invalid = await client.GetAsync($"/api/tickets/{Ticket}/history?page=0");
        await Problem(invalid, 400);
    }

    private static IEnumerable<(HttpMethod, string, object)> Writes()
    {
        yield return (HttpMethod.Put, "assignee", new { assigneeId = (Guid?)null });
        yield return (HttpMethod.Put, "priority", new { priority = 2 });
        yield return (HttpMethod.Post, "transitions", new { status = 1 });
    }
    private static HttpClient Client(Host host, string? roles)
    {
        var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        if (roles is not null) client.DefaultRequestHeaders.Add("X-Test-Roles", roles);
        return client;
    }
    private static async Task<string> Token(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/auth/antiforgery")).GetProperty("requestToken").GetString()!;
    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string suffix, object body, string? csrf = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/tickets/{Ticket}/{suffix}") { Content = JsonContent.Create(body) };
        if (csrf is not null) request.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(request);
    }
    private static async Task Problem(HttpResponseMessage response, int status)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(status, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32());
    }
    private sealed class Host : WebApplicationFactory<Program>
    {
        internal Store Store { get; } = new();
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:OrlaDesk"] = "Server=localhost;Database=OrlaDesk_ModelOnly;Integrated Security=True;Encrypt=True",
                ["Logging:EventLog:LogLevel:Default"] = "None"
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<ITicketOperationsStore>(Store);
                services.AddTransient<IStartupFilter, TestPrincipal>();
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
            });
        }
    }
    private sealed class TestPrincipal : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, continuation) =>
            {
                if (context.Request.Headers.TryGetValue("X-Test-Roles", out var roles))
                    context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, User.ToString()) }
                        .Concat(roles.ToString().Split(',').Select(role => new Claim(ClaimTypes.Role, role))), "Test"));
                await continuation();
            });
            next(app);
        };
    }
    private sealed class Store : ITicketOperationsStore
    {
        internal int Writes { get; private set; }
        internal TicketAccessContext? LastAccess { get; private set; }
        internal TicketOperationStatus Result { get; set; } = TicketOperationStatus.Updated;
        internal bool Hidden { get; set; }
        public Task<TicketOperationStatus> UpdateAsync(TicketAccessContext access, Guid id, TicketOperation operation, DateTimeOffset at, CancellationToken token)
        { Writes++; LastAccess = access; return Task.FromResult(Result); }
        public Task<IReadOnlyList<TicketAssignee>> ListAssigneesAsync(TicketPageRequest page, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<TicketAssignee>>([new(User, TicketSupportIdentity.Label(User))]);
        public Task<TicketHistoryPage?> HistoryAsync(TicketAccessContext access, Guid id, TicketPageRequest page, CancellationToken token)
        {
            LastAccess = access;
            return Task.FromResult<TicketHistoryPage?>(Hidden ? null : new([
                new(Guid.NewGuid(), 1, TicketHistoryKind.StatusChanged, DateTimeOffset.UnixEpoch, null,
                    TicketStatus.Open, TicketStatus.InProgress, null, null, null, null)], page.Page, page.PageSize, 1));
        }
    }
}
