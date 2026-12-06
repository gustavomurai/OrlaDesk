using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    [SqlServerFact]
    public async Task SlaJourneySearchAndIndicatorsAgreeWithRealCookiesAndSqlAcrossScopes()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var clock = new SlaClock(SlaLocal(4, 17));
        await using var factory = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            ConfigureTicketClock(services, clock.Now);
            services.AddSingleton<TimeProvider>(clock);
        }));
        var password = NewPassword();
        ApplicationUser owner, agent, admin, outsider, hybrid;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            owner = await CreateTicketTestAccountAsync(scope.ServiceProvider, "sla-owner", password, [IdentityRoles.Requester]);
            agent = await CreateTicketTestAccountAsync(scope.ServiceProvider, "sla-agent", password, [IdentityRoles.Agent]);
            admin = await CreateTicketTestAccountAsync(scope.ServiceProvider, "sla-admin", password, [IdentityRoles.Admin]);
            outsider = await CreateTicketTestAccountAsync(scope.ServiceProvider, "sla-outsider", password, [IdentityRoles.Requester]);
            hybrid = await CreateTicketTestAccountAsync(scope.ServiceProvider, "sla-hybrid", password, [IdentityRoles.Requester, IdentityRoles.Agent]);
        }
        using var requester = host.NewClient(factory);
        var requesterToken = await SignInForTicketCreationAsync(requester, owner.Email!, password);
        using var opening = await SendTicketAsync(requester,
            SerializeTicketBody(new { title = "Filtro SLA principal", description = "Solicitação fictícia para verificar SLA." }), requesterToken);
        Assert.Equal(HttpStatusCode.Created, opening.StatusCode);
        var id = (await opening.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var support = host.NewClient(factory);
        var supportToken = await SignInForTicketCreationAsync(support, agent.Email!, password);
        async Task Write(HttpMethod method, string suffix, object body)
        {
            using var request = new HttpRequestMessage(method, $"/api/tickets/{id}/{suffix}") { Content = JsonContent.Create(body) };
            request.Headers.Add("X-CSRF-TOKEN", supportToken);
            using var response = await support.SendAsync(request);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
        await Write(HttpMethod.Put, "priority", new { priority = 3 });
        await Write(HttpMethod.Put, "assignee", new { assigneeId = agent.Id });
        await Write(HttpMethod.Post, "transitions", new { status = 1 });
        var initial = await ReadSla(requester, id);
        Assert.Equal(SlaLocal(7, 12), initial.GetProperty("estimatedDueAt").GetDateTimeOffset());
        clock.Now = SlaLocal(4, 18);
        await Write(HttpMethod.Post, "transitions", new { status = 2 });
        clock.Now = SlaLocal(7, 10);
        var paused = await ReadSla(requester, id);
        Assert.True(paused.GetProperty("isPaused").GetBoolean());
        Assert.Equal(60, paused.GetProperty("consumedBusinessMinutes").GetDouble());
        Assert.Equal(JsonValueKind.Null, paused.GetProperty("estimatedDueAt").ValueKind);
        await Write(HttpMethod.Post, "transitions", new { status = 1 });
        clock.Now = SlaLocal(7, 12);
        var resumed = await ReadSla(requester, id);
        Assert.Equal(180, resumed.GetProperty("consumedBusinessMinutes").GetDouble());
        Assert.True(resumed.GetProperty("isAtRisk").GetBoolean());
        Assert.Equal(SlaLocal(7, 13), resumed.GetProperty("estimatedDueAt").GetDateTimeOffset());
        clock.Now = SlaLocal(7, 13);
        await Write(HttpMethod.Post, "transitions", new { status = 3 });
        var resolved = await ReadSla(requester, id);
        Assert.Equal("resolvedOnTime", resolved.GetProperty("state").GetString());
        Assert.Equal(240, resolved.GetProperty("consumedBusinessMinutes").GetDouble());
        clock.Now = SlaLocal(7, 14);
        await Write(HttpMethod.Put, "priority", new { priority = 0 });
        var corrected = await ReadSla(requester, id);
        Assert.Equal(240, corrected.GetProperty("targetBusinessMinutes").GetDouble());
        Assert.Equal("resolvedOnTime", corrected.GetProperty("state").GetString());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            var late = new Ticket("Filtro SLA vencido", "Histórico fictício de atraso e pausa.", TicketPriority.Critical, owner.Id, SlaLocal(4, 17));
            late.ChangeStatus(TicketStatus.InProgress, SlaLocal(4, 17), agent.Id);
            late.ChangeStatus(TicketStatus.WaitingForCustomer, SlaLocal(7, 13), agent.Id);
            var risk = new Ticket("Filtro SLA risco", "Chamado fictício exatamente no limite.", TicketPriority.Critical, owner.Id, SlaLocal(7, 10), agent.Id);
            var low = new Ticket("Filtro SLA novo", "Chamado fictício sem responsável.", TicketPriority.Low, owner.Id, clock.Now);
            var legacy = new Ticket("Filtro SLA legado", "Histórico fictício incompleto.", TicketPriority.Medium, owner.Id, SlaLocal(4, 17));
            legacy.ChangeStatus(TicketStatus.InProgress, SlaLocal(4, 17));
            var external = new Ticket("Filtro SLA externo", "Chamado fictício de outro solicitante.", TicketPriority.Critical, outsider.Id, SlaLocal(4, 17));
            context.Tickets.AddRange(late, risk, low, legacy, external);
            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.TicketHistoryEntries WHERE TicketId = {legacy.Id}");
        }
        var list = await requester.GetFromJsonAsync<JsonElement>("/api/tickets?search=Filtro%20SLA&pageSize=100");
        Assert.Equal(5, list.GetProperty("totalCount").GetInt32());
        foreach (var item in list.GetProperty("items").EnumerateArray())
        {
            var detail = await requester.GetFromJsonAsync<JsonElement>($"/api/tickets/{item.GetProperty("id").GetGuid()}");
            Assert.True(JsonElement.DeepEquals(item.GetProperty("sla"), detail.GetProperty("sla")));
            Assert.True(JsonElement.DeepEquals(item.GetProperty("assignee"), detail.GetProperty("assignee")));
            if (item.GetProperty("assignee").ValueKind != JsonValueKind.Null)
                AssertFields(item.GetProperty("assignee"), "label", "isCurrentUser");
        }
        await AssertIndicators(requester, 4, 3, 1, 1, 1);
        var unknownItem = list.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("title").GetString() == "Filtro SLA legado");
        Assert.Equal("unknown", unknownItem.GetProperty("sla").GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, unknownItem.GetProperty("sla").GetProperty("isBreached").ValueKind);
        var hiddenSearch = await requester.GetFromJsonAsync<JsonElement>("/api/tickets?search=externo");
        Assert.Equal(0, hiddenSearch.GetProperty("totalCount").GetInt32());
        await AssertIndicators(requester, 0, 0, 0, 0, 0, "?search=externo");
        using var other = host.NewClient(factory);
        await SignInForTicketCreationAsync(other, outsider.Email!, password);
        await AssertIndicators(other, 1, 1, 0, 1, 0);
        foreach (var account in new[] { agent, admin, hybrid })
        {
            using var client = host.NewClient(factory);
            await SignInForTicketCreationAsync(client, account.Email!, password);
            await AssertIndicators(client, 5, 4, 1, 2, 1);
        }
        var filters = "?search=Filtro%20SLA&status=WaitingForCustomer&priority=Critical&assignment=Unassigned";
        var filtered = await requester.GetFromJsonAsync<JsonElement>("/api/tickets" + filters);
        Assert.Equal(1, filtered.GetProperty("totalCount").GetInt32());
        await AssertIndicators(requester, 1, 1, 0, 1, 0, filters);
        var literal = await requester.GetFromJsonAsync<JsonElement>("/api/tickets?search=%25");
        Assert.Equal(0, literal.GetProperty("totalCount").GetInt32());
        var mine = await support.GetFromJsonAsync<JsonElement>("/api/tickets?assignment=Mine");
        Assert.Equal(2, mine.GetProperty("totalCount").GetInt32());
        foreach (var query in new[] { "?status=99", "?priority=99", "?assignment=99", "?search=" + new string('x', 151) })
        {
            using var invalid = await requester.GetAsync("/api/tickets" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var invalidIndicators = await requester.GetAsync("/api/tickets/indicators" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalidIndicators.StatusCode);
        }
        await using (var limitedFactory = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddScoped<ITicketReadStore>(provider => new SqlServerTicketReadStore(
                provider.GetRequiredService<OrlaDeskDbContext>(), maxReplayRows: 2)))))
        {
            using var limitedClient = host.NewClient(limitedFactory);
            await SignInForTicketCreationAsync(limitedClient, owner.Email!, password);
            foreach (var route in new[] { "/api/tickets", "/api/tickets/indicators", $"/api/tickets/{id}" })
            {
                using var limited = await limitedClient.GetAsync(route);
                Assert.Equal(HttpStatusCode.ServiceUnavailable, limited.StatusCode);
                Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
                Assert.True(limited.Headers.CacheControl?.NoStore);
            }
        }
        await using (var limitedContext = database.CreateContext())
        {
            var limited = new SqlServerTicketReadStore(limitedContext, maxReplayRows: 2);
            var access = new TicketAccessContext(owner.Id, TicketReadScope.OwnTickets);
            await Assert.ThrowsAsync<TicketQueryCapacityException>(() => limited.ListAsync(access,
                TicketPageRequest.TryCreate()!, TicketSearch.Empty, clock.Now, default));
            await Assert.ThrowsAsync<TicketQueryCapacityException>(() => limited.IndicatorsAsync(access,
                TicketSearch.Empty, clock.Now, default));
        }
        using var anonymous = host.NewClient(factory);
        using var denied = await anonymous.GetAsync("/api/tickets/indicators");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    private static DateTimeOffset SlaLocal(int day, int hour) => new(2026, 12, day, hour, 0, 0, TimeSpan.FromHours(-3));
    private static async Task<JsonElement> ReadSla(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/tickets/{id}")).GetProperty("sla");
    private static async Task AssertIndicators(HttpClient client, int open, int unassigned, int risk, int overdue, int unknown, string query = "")
    {
        using var response = await client.GetAsync("/api/tickets/indicators" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(open, json.GetProperty("open").GetInt32());
        Assert.Equal(unassigned, json.GetProperty("unassigned").GetInt32());
        Assert.Equal(risk, json.GetProperty("atRisk").GetInt32());
        Assert.Equal(overdue, json.GetProperty("overdue").GetInt32());
        Assert.Equal(unknown, json.GetProperty("unknownSla").GetInt32());
        Assert.Equal(SlaLocal(7, 14).ToUniversalTime(), json.GetProperty("asOf").GetDateTimeOffset());
    }
    private sealed class SlaClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
