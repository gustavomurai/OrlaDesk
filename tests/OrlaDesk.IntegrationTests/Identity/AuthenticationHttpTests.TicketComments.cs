using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    private static readonly DateTimeOffset CommentTime = new(2026, 11, 30, 15, 0, 0, TimeSpan.Zero);
    private const string CommentBody = " Observação fictícia. ";

    [SqlServerFact]
    public async Task CommentEndpointsEnforceResourceAccessAndReturnOnlyPublicAuthorship()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        await using var factory = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<TimeProvider>(new FixedTicketClock(CommentTime))));
        (string Name, string[] Roles, HttpStatusCode Expected)[] members =
        [
            ("owner", [IdentityRoles.Requester, IdentityRoles.Agent], HttpStatusCode.Created),
            ("requester", [IdentityRoles.Requester], HttpStatusCode.NotFound),
            ("agent", [IdentityRoles.Agent], HttpStatusCode.Created),
            ("admin", [IdentityRoles.Admin], HttpStatusCode.Created),
            ("requester-agent", [IdentityRoles.Requester, IdentityRoles.Agent], HttpStatusCode.Created),
            ("requester-admin", [IdentityRoles.Requester, IdentityRoles.Admin], HttpStatusCode.Created),
            ("agent-admin", [IdentityRoles.Agent, IdentityRoles.Admin], HttpStatusCode.Created),
            ("all", [IdentityRoles.Requester, IdentityRoles.Agent, IdentityRoles.Admin], HttpStatusCode.Created),
            ("no-role", [], HttpStatusCode.Forbidden)
        ];
        var accounts = new List<ApplicationUser>();
        var password = NewPassword();
        Ticket ticket;
        Ticket otherTicket;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            foreach (var member in members)
            {
                accounts.Add(await CreateTicketTestAccountAsync(scope.ServiceProvider, member.Name, password, member.Roles));
            }

            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            ticket = NewCommentTestTicket(accounts[0].Id);
            otherTicket = NewCommentTestTicket(accounts[1].Id);
            otherTicket.ChangeStatus(TicketStatus.InProgress, CommentTime);
            otherTicket.ChangeStatus(TicketStatus.Resolved, CommentTime);
            context.Tickets.AddRange(ticket, otherTicket);
            await context.SaveChangesAsync();
        }

        var route = CommentRoute(ticket.Id);
        using var anonymous = host.NewClient(factory);
        await AssertCommentProblemAsync(await anonymous.GetAsync(route), HttpStatusCode.Unauthorized);
        await AssertCommentProblemAsync(await SendCommentAsync(anonymous, route, CommentJson(CommentBody)),
            HttpStatusCode.Unauthorized);
        using var invalidCookie = host.NewClient(factory, handleCookies: false);
        invalidCookie.DefaultRequestHeaders.Add("Cookie", SessionCookie + "=invalid-session");
        await AssertCommentProblemAsync(await invalidCookie.GetAsync(route), HttpStatusCode.Unauthorized);
        await AssertCommentProblemAsync(await SendCommentAsync(invalidCookie, route, CommentJson(CommentBody)),
            HttpStatusCode.Unauthorized);

        var authors = new Dictionary<Guid, Guid>();
        for (var index = 0; index < members.Length; index++)
        {
            using var client = host.NewClient(factory);
            var account = accounts[index];
            var csrf = await SignInForTicketCreationAsync(client, account.Email!, password);
            client.DefaultRequestHeaders.Add("X-User-Id", accounts[0].Id.ToString());
            client.DefaultRequestHeaders.Add("X-Role", IdentityRoles.Admin);
            if (members[index].Expected != HttpStatusCode.Created)
            {
                await AssertCommentProblemAsync(await client.GetAsync(route), members[index].Expected);
                await AssertCommentProblemAsync(await SendCommentAsync(
                    client, route, CommentJson(CommentBody), csrf), members[index].Expected);
                if (members[index].Expected == HttpStatusCode.NotFound)
                {
                    await AssertCommentProblemAsync(await client.GetAsync(route + "/" + authors.Keys.Single()),
                        HttpStatusCode.NotFound);
                    using var ownList = await client.GetAsync(CommentRoute(otherTicket.Id));
                    Assert.Equal(HttpStatusCode.OK, ownList.StatusCode);
                }

                continue;
            }

            var type = index == 0 ? "requester" : "support";
            using var response = await SendCommentAsync(client, route + $"?authorId={accounts[0].Id}",
                CommentJson(CommentBody), csrf);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var comment = await response.Content.ReadFromJsonAsync<JsonElement>();
            AssertPublicComment(comment, true, type);
            var id = comment.GetProperty("id").GetGuid();
            var location = new Uri(client.BaseAddress!, Assert.IsType<Uri>(response.Headers.Location));
            Assert.Equal(new Uri(client.BaseAddress!, route + "/" + id), location);
            using var detail = await client.GetAsync(location);
            Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
            Assert.True(detail.Headers.CacheControl?.NoStore);
            Assert.True(JsonElement.DeepEquals(comment, await detail.Content.ReadFromJsonAsync<JsonElement>()));
            authors.Add(id, account.Id);
        }

        using var plainRequester = host.NewClient(factory);
        await SignInForTicketCreationAsync(plainRequester, accounts[1].Email!, password);
        await AssertCommentProblemAsync(await plainRequester.GetAsync(route + "/" + authors.Keys.First()), HttpStatusCode.NotFound);

        using var agent = host.NewClient(factory);
        await SignInForTicketCreationAsync(agent, accounts[2].Email!, password);
        using var page = await agent.GetAsync(route + "?pageSize=3");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.True(page.Headers.CacheControl?.NoStore);
        var document = await page.Content.ReadFromJsonAsync<JsonElement>();
        AssertFields(document, "items", "page", "pageSize", "totalCount");
        Assert.Equal(1, document.GetProperty("page").GetInt32());
        Assert.Equal(3, document.GetProperty("pageSize").GetInt32());
        Assert.Equal(authors.Count, document.GetProperty("totalCount").GetInt32());
        var items = document.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(3, items.Length);
        foreach (var comment in items)
        {
            var author = authors[comment.GetProperty("id").GetGuid()];
            AssertPublicComment(comment, author == accounts[2].Id, author == accounts[0].Id ? "requester" : "support");
        }

        await AssertCommentProblemAsync(await agent.GetAsync(CommentRoute(otherTicket.Id) + "/" + authors.Keys.First()),
            HttpStatusCode.NotFound);
        await using var databaseContext = database.CreateContext();
        var saved = await databaseContext.TicketComments.AsNoTracking().ToListAsync();
        Assert.Equal(authors.Count, saved.Count);
        Assert.All(saved, comment =>
        {
            Assert.Equal(ticket.Id, comment.TicketId);
            Assert.Equal(authors[comment.Id], comment.AuthorId);
            Assert.Equal(CommentBody, comment.Body);
            Assert.True(CommentTime.EqualsExact(comment.CreatedAt));
        });
    }

    [SqlServerFact]
    public async Task CommentsValidateIdsBodiesAndAntiforgeryAndKeepResolvedCommentsReadable()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var password = NewPassword();
        ApplicationUser requester;
        ApplicationUser other;
        Ticket open;
        Ticket resolved;
        Ticket hidden;
        TicketComment existing;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            requester = await CreateTicketTestAccountAsync(scope.ServiceProvider, "requester", password, [IdentityRoles.Requester]);
            other = await CreateTicketTestAccountAsync(scope.ServiceProvider, "other", password, [IdentityRoles.Requester]);
            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            open = NewCommentTestTicket(requester.Id);
            resolved = NewCommentTestTicket(requester.Id);
            hidden = NewCommentTestTicket(other.Id);
            foreach (var ticket in new[] { resolved, hidden })
            {
                ticket.ChangeStatus(TicketStatus.InProgress, CommentTime);
                ticket.ChangeStatus(TicketStatus.Resolved, CommentTime);
            }

            existing = new TicketComment(resolved.Id, requester.Id, CommentBody, CommentTime.AddMinutes(-1));
            context.Tickets.AddRange(open, resolved, hidden);
            context.TicketComments.Add(existing);
            await context.SaveChangesAsync();
        }

        using var client = host.NewClient();
        var csrf = await SignInForTicketCreationAsync(client, requester.Email!, password);
        using var otherClient = host.NewClient();
        var otherToken = await SignInForTicketCreationAsync(otherClient, other.Email!, password);
        var route = CommentRoute(open.Id);
        foreach (var invalidToken in new[] { null, "invalid-token", otherToken })
        {
            await AssertCommentProblemAsync(await SendCommentAsync(client, route, CommentJson(CommentBody), invalidToken),
                HttpStatusCode.BadRequest);
        }

        var maximumBody = string.Concat(Enumerable.Repeat("\U0001F680", 1000));
        string[] invalidBodies =
        [
            "{", "{}", """{"body":42}""",
            CommentJson(null), CommentJson(""), CommentJson(" \t"), CommentJson(maximumBody + "x"),
            JsonSerializer.Serialize(new { body = CommentBody, authorId = other.Id }),
            JsonSerializer.Serialize(new { body = CommentBody, createdAt = CommentTime }),
            JsonSerializer.Serialize(new { body = CommentBody, ticketId = hidden.Id }),
            JsonSerializer.Serialize(new { body = CommentBody, id = existing.Id }),
            JsonSerializer.Serialize(new { body = CommentBody, author = new { type = "support" } })
        ];
        foreach (var body in invalidBodies)
        {
            await AssertCommentProblemAsync(await SendCommentAsync(client, route, body, csrf), HttpStatusCode.BadRequest);
        }

        foreach (var invalid in new[]
        {
            CommentRoute(Guid.Empty), "/api/tickets/invalid/comments", route + "/" + Guid.Empty, route + "/invalid",
            route + "?page=0", route + "?pageSize=101", route + "?page=2147483647&pageSize=100"
        })
        {
            await AssertCommentProblemAsync(await client.GetAsync(invalid), HttpStatusCode.BadRequest);
        }

        foreach (var invalid in new[] { CommentRoute(Guid.Empty), "/api/tickets/invalid/comments" })
        {
            await AssertCommentProblemAsync(await SendCommentAsync(client, invalid, CommentJson(CommentBody), csrf),
                HttpStatusCode.BadRequest);
        }

        var missing = CommentRoute(Guid.NewGuid());
        var invisible = CommentRoute(hidden.Id);
        var missingProblem = await AssertCommentProblemAsync(
            await SendCommentAsync(client, missing, CommentJson(CommentBody), csrf), HttpStatusCode.NotFound);
        var hiddenProblem = await AssertCommentProblemAsync(
            await SendCommentAsync(client, invisible, CommentJson(CommentBody), csrf), HttpStatusCode.NotFound);
        Assert.True(JsonNode.DeepEquals(missingProblem, hiddenProblem));

        var resolvedRoute = CommentRoute(resolved.Id);
        await AssertCommentProblemAsync(await SendCommentAsync(client, resolvedRoute, CommentJson(CommentBody), csrf),
            HttpStatusCode.Conflict);
        using var existingResponse = await client.GetAsync(resolvedRoute + "/" + existing.Id);
        Assert.Equal(HttpStatusCode.OK, existingResponse.StatusCode);
        AssertPublicComment(await existingResponse.Content.ReadFromJsonAsync<JsonElement>(), true, "requester");
        using var resolvedList = await client.GetAsync(resolvedRoute);
        Assert.Equal(HttpStatusCode.OK, resolvedList.StatusCode);
        Assert.Equal(1, (await resolvedList.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt32());

        using var empty = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        var emptyPage = await empty.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(emptyPage.GetProperty("items").EnumerateArray());
        Assert.Equal(0, emptyPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(20, emptyPage.GetProperty("pageSize").GetInt32());
        foreach (var body in new[] { "x", maximumBody })
        {
            using var valid = await SendCommentAsync(client, route, CommentJson(body), csrf);
            Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
            Assert.Equal(body, (await valid.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("body").GetString());
        }

        await using var databaseContext = database.CreateContext();
        Assert.Equal(3, await databaseContext.TicketComments.CountAsync());
        var storedBodies = await databaseContext.TicketComments.Where(c => c.TicketId == open.Id)
            .Select(c => c.Body).ToListAsync();
        Assert.Equal(new[] { "x", maximumBody }, storedBodies.OrderBy(body => body.Length));
    }

    [SqlServerFact]
    public async Task ProductionCommentErrorsAndLogsDoNotExposeBodiesOrCredentials()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        using var logs = new CapturedLogs();
        var failure = new FailCommentInsert();
        await using var factory = host.WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureLogging(logging => logging.AddProvider(logs))
            .ConfigureServices(services => services.ConfigureDbContext<OrlaDeskDbContext>(options =>
                options.AddInterceptors(failure))));
        var password = NewPassword();
        const string email = "comment-privacy@example.invalid";
        const string privateText = "comment-body-privacy-a72f8b";
        const string savedText = "saved-comment-privacy-d41c2e";
        Ticket ticket;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            AssertTicketTestDatabase(scope.ServiceProvider, database);
            var account = await CreateTicketTestAccountAsync(scope.ServiceProvider, "comment-privacy", password, [IdentityRoles.Requester]);
            var context = scope.ServiceProvider.GetRequiredService<OrlaDeskDbContext>();
            ticket = NewCommentTestTicket(account.Id);
            context.Tickets.Add(ticket);
            await context.SaveChangesAsync();
        }

        using var client = host.NewClient(factory);
        using var login = await Post(client, "login", new { email, password }, await GetToken(client));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var session = AssertCookie(login, SessionCookie, "samesite=lax").Split(';')[0][(SessionCookie.Length + 1)..];
        var csrf = await GetToken(client);
        var route = CommentRoute(ticket.Id);
        using var valid = await SendCommentAsync(client, route, CommentJson(savedText), csrf);
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
        await AssertCommentProblemAsync(await SendCommentAsync(
            client, route, JsonSerializer.Serialize(new { body = privateText, email }), csrf), HttpStatusCode.BadRequest);
        failure.Enabled = true;
        using var response = await SendCommentAsync(client, route, CommentJson(privateText), csrf);
        var problem = await response.Content.ReadAsStringAsync();
        await AssertCommentProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(FailCommentInsert.Message, problem);
        foreach (var value in new[] { privateText, savedText, email, password, csrf, session })
        {
            Assert.DoesNotContain(value, problem);
            Assert.False(logs.Messages.Any(entry => entry.Contains(value, StringComparison.Ordinal)),
                "A fictitious sensitive value appeared in logs.");
        }

        await using var databaseContext = database.CreateContext();
        Assert.Equal(savedText, (await databaseContext.TicketComments.SingleAsync()).Body);
    }

    private static Ticket NewCommentTestTicket(Guid requesterId) => new(
        "Demo ticket", "A fictitious request for support.", TicketPriority.Medium, requesterId, CommentTime.AddMinutes(-10));

    private static string CommentRoute(Guid ticketId) => $"/api/tickets/{ticketId}/comments";

    private static string CommentJson(string? body) => JsonSerializer.Serialize(new { body });

    private static async Task<HttpResponseMessage> SendCommentAsync(HttpClient client, string route, string body, string? csrf = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return await client.SendAsync(request);
    }

    private static async Task<JsonObject> AssertCommentProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            Assert.Equal(expected, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Null(response.Headers.Location);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
            Assert.Equal((int)expected, problem["status"]!.GetValue<int>());
            problem.Remove("traceId");
            return problem;
        }
    }

    private static void AssertPublicComment(JsonElement comment, bool isCurrentUser, string type)
    {
        AssertFields(comment, "id", "body", "createdAt", "author");
        var author = comment.GetProperty("author");
        AssertFields(author, "isCurrentUser", "type");
        Assert.Equal(isCurrentUser, author.GetProperty("isCurrentUser").GetBoolean());
        Assert.Equal(type, author.GetProperty("type").GetString());
        Assert.Equal(TimeSpan.Zero, comment.GetProperty("createdAt").GetDateTimeOffset().Offset);
    }

    private sealed class FailCommentInsert : DbCommandInterceptor
    {
        internal const string Message = "Integration-only comment insert failure";
        internal bool Enabled { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default) =>
            Enabled && command.CommandText.Contains("INSERT INTO [dbo].[TicketComments]", StringComparison.Ordinal)
                ? throw new InvalidOperationException(Message)
                : ValueTask.FromResult(result);
    }
}
