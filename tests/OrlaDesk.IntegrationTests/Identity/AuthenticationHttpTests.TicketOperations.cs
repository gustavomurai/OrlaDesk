using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    [SqlServerFact]
    public async Task RealSessionsEnforceOperationsEligibilityHistoryAndResolvedCommentCompatibility()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var password = NewPassword();
        var accounts = new List<ApplicationUser>();
        string[][] roles = [[IdentityRoles.Requester], [IdentityRoles.Agent], [IdentityRoles.Admin],
            [IdentityRoles.Requester, IdentityRoles.Agent], [IdentityRoles.Requester, IdentityRoles.Admin]];
        Guid ticketId;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            for (var i = 0; i < roles.Length; i++)
                accounts.Add(await CreateTicketTestAccountAsync(scope.ServiceProvider, "operations-" + i, password, roles[i]));
            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            var ticket = new Ticket("Demo ticket", "Fictitious operations request.", TicketPriority.Medium, accounts[0].Id,
                new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
            context.Tickets.Add(ticket);
            await context.SaveChangesAsync();
            ticketId = ticket.Id;
        }
        for (var i = 0; i < accounts.Count; i++)
        {
            using var client = host.NewClient();
            var csrf = await SignInForTicketCreationAsync(client, accounts[i].Email!, password);
            using var select = await client.GetAsync("/api/tickets/assignees");
            Assert.Equal(i == 0 ? HttpStatusCode.Forbidden : HttpStatusCode.OK, select.StatusCode);
            using var write = new HttpRequestMessage(HttpMethod.Put, $"/api/tickets/{ticketId}/assignee")
            { Content = JsonContent.Create(new { assigneeId = accounts[i].Id }) };
            write.Headers.Add("X-CSRF-TOKEN", csrf);
            using var response = await client.SendAsync(write);
            Assert.Equal(i == 0 ? HttpStatusCode.Forbidden : HttpStatusCode.NoContent, response.StatusCode);
        }
        using var support = host.NewClient();
        var token = await SignInForTicketCreationAsync(support, accounts[1].Email!, password);
        async Task<HttpResponseMessage> Operation(HttpMethod method, string suffix, object body)
        {
            using var request = new HttpRequestMessage(method, $"/api/tickets/{ticketId}/{suffix}") { Content = JsonContent.Create(body) };
            request.Headers.Add("X-CSRF-TOKEN", token);
            return await support.SendAsync(request);
        }
        using (var invalid = await Operation(HttpMethod.Put, "assignee", new { assigneeId = accounts[0].Id }))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var invalid = await Operation(HttpMethod.Post, "transitions", new { status = 3 }))
            Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        using (var priority = await Operation(HttpMethod.Put, "priority", new { priority = 3 }))
            Assert.Equal(HttpStatusCode.NoContent, priority.StatusCode);
        using (var remove = await Operation(HttpMethod.Put, "assignee", new { assigneeId = (Guid?)null }))
            Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        using (var start = await Operation(HttpMethod.Post, "transitions", new { status = 1 }))
            Assert.Equal(HttpStatusCode.NoContent, start.StatusCode);
        using (var resolve = await Operation(HttpMethod.Post, "transitions", new { status = 3 }))
            Assert.Equal(HttpStatusCode.NoContent, resolve.StatusCode);
        using (var reopen = await Operation(HttpMethod.Post, "transitions", new { status = 1 }))
            Assert.Equal(HttpStatusCode.Conflict, reopen.StatusCode);
        using (var comment = await Operation(HttpMethod.Post, "comments", new { body = "Comentário fictício após resolução." }))
            Assert.Equal(HttpStatusCode.Conflict, comment.StatusCode);
        using var owner = host.NewClient();
        await SignInForTicketCreationAsync(owner, accounts[0].Email!, password);
        var history = await owner.GetFromJsonAsync<JsonElement>($"/api/tickets/{ticketId}/history");
        Assert.Equal(8, history.GetProperty("totalCount").GetInt32());
        Assert.Equal(Enumerable.Range(1, 8).Select(value => (long)value), history.GetProperty("items").EnumerateArray()
            .Select(entry => entry.GetProperty("sequence").GetInt64()));
        using var stranger = host.NewClient();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var account = await CreateTicketTestAccountAsync(scope.ServiceProvider, "outsider", password, [IdentityRoles.Requester]);
            await SignInForTicketCreationAsync(stranger, account.Email!, password);
        }
        using var hidden = await stranger.GetAsync($"/api/tickets/{ticketId}/history");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }
}
