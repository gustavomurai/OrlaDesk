using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Api.Controllers;
using OrlaDesk.Api.Security;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using OrlaDesk.IntegrationTests.Persistence;
using Xunit.Abstractions;

namespace OrlaDesk.IntegrationTests.Identity;

[Trait("Category", "SqlServerPhysical")]
[Collection(SqlServerPhysicalCollection.Name)]
public sealed partial class AuthenticationHttpTests(ITestOutputHelper output)
{
    private const string Prefix = "/api/auth/";
    private const string SessionCookie = "__Host-OrlaDesk.Session";
    private const string AntiforgeryCookie = "__Host-OrlaDesk.Antiforgery";
    private static string NewPassword() => Guid.NewGuid().ToString("N");

    [SqlServerFact]
    public async Task RegistrationValidatesPayloadHidesDuplicatesAndRequiresRealConfirmation()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        var csrf = await GetToken(client);
        var password = NewPassword();
        const string email = "requester@example.invalid";

        using var invalid = await Post(client, "register", new { email = "invalid", password = "short" }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        using var injectedRole = await Post(client, "register", new { email, password, role = "Admin" }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, injectedRole.StatusCode);
        await using (var empty = database.CreateContext())
        {
            Assert.Empty(await empty.Users.ToListAsync());
        }

        using var accepted = await Post(client, "register", new { email, password }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Empty(await accepted.Content.ReadAsStringAsync());
        var message = await factory.Mail.ReadAsync();
        Assert.Equal(email, message.Email);
        await AssertLoginDenied(client, email, password, csrf);

        using var wrongPassword = await Post(client, "confirm-email", new
        {
            message.UserId, message.Token, password = NewPassword()
        }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, wrongPassword.StatusCode);
        using var badToken = await Post(client, "confirm-email", new
        {
            message.UserId, token = "invalid", password
        }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, badToken.StatusCode);
        await AssertLoginDenied(client, email, password, csrf);

        using var confirmed = await Post(client, "confirm-email", new { message.UserId, message.Token, password }, csrf);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        using var duplicate = await Post(client, "register", new { email = email.ToUpperInvariant(), password }, csrf);
        Assert.Equal(accepted.StatusCode, duplicate.StatusCode);
        Assert.Equal(await accepted.Content.ReadAsStringAsync(), await duplicate.Content.ReadAsStringAsync());
        using var replay = await Post(client, "confirm-email", new { message.UserId, message.Token, password }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(1, await users.Users.CountAsync());
        var requester = await users.FindByEmailAsync(email);
        Assert.NotNull(requester);
        Assert.True(requester.EmailConfirmed);
        Assert.Equal(message.UserId, requester.Id);
        Assert.Equal(IdentityRoles.Requester, Assert.Single(await users.GetRolesAsync(requester)));
    }

    [SqlServerFact]
    public async Task RegistrationAndConfirmationShareLockoutForPendingAccounts()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        var csrf = await GetToken(client);
        const string email = "pending@example.invalid";
        var password = NewPassword();
        using var initial = await Post(client, "register", new { email, password }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, initial.StatusCode);
        var message = await factory.Mail.ReadAsync();

        using var invalidToken = await Post(client, "confirm-email",
            new { message.UserId, token = "invalid", password = NewPassword() }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, invalidToken.StatusCode);
        await using (var read = database.CreateContext())
        {
            Assert.Equal(0, (await read.Users.SingleAsync()).AccessFailedCount);
        }

        // The two HTTP paths compete for the same five attempts, even when requests overlap.
        var wrong = NewPassword();
        var retries = Enumerable.Range(0, 3).Select(_ => Post(client, "register", new { email, password = wrong }, csrf));
        var confirmations = Enumerable.Range(0, 2).Select(_ => Post(client, "confirm-email",
            new { message.UserId, message.Token, password = wrong }, csrf));
        var failures = await Task.WhenAll(retries.Concat(confirmations));
        for (var i = 0; i < failures.Length; i++)
        {
            using var response = failures[i];
            Assert.Equal(i < 3 ? HttpStatusCode.Accepted : HttpStatusCode.BadRequest, response.StatusCode);
        }

        await using (var read = database.CreateContext())
        {
            var account = await read.Users.SingleAsync();
            Assert.True(account.LockoutEnd > DateTimeOffset.UtcNow.AddMinutes(14));
            Assert.False(account.EmailConfirmed);
        }

        using var retryWhileLocked = await Post(client, "register", new { email, password }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, retryWhileLocked.StatusCode);
        Assert.Empty(await retryWhileLocked.Content.ReadAsStringAsync());
        using var correctWhileLocked = await Post(client, "confirm-email",
            new { message.UserId, message.Token, password }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, correctWhileLocked.StatusCode);
        using var unknown = await Post(client, "confirm-email", new { userId = Guid.NewGuid(), message.Token, password }, csrf);
        Assert.Equal((await unknown.Content.ReadFromJsonAsync<ProblemDetails>())!.Title,
            (await correctWhileLocked.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var pending = (await users.FindByEmailAsync(email))!;
        Assert.True((await users.SetLockoutEndDateAsync(pending, DateTimeOffset.UtcNow.AddMinutes(-1))).Succeeded);
        using var resend = await Post(client, "register", new { email, password }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        var delivered = await factory.Mail.ReadAsync();
        using var confirmed = await Post(client, "confirm-email",
            new { delivered.UserId, delivered.Token, password }, csrf);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
    }

    [SqlServerFact]
    public async Task ConcurrentRegistrationCreatesOneAccountAndOnlyRequesterMembership()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var first = factory.NewClient();
        using var second = factory.NewClient();
        var firstToken = await GetToken(first);
        var secondToken = await GetToken(second);
        const string email = "race@example.invalid";
        var password = NewPassword();
        var replies = await Task.WhenAll(
            Post(first, "register", new { email, password }, firstToken),
            Post(second, "register", new { email = email.ToUpperInvariant(), password }, secondToken));
        foreach (var reply in replies)
        {
            using (reply)
            {
                Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
                Assert.Empty(await reply.Content.ReadAsStringAsync());
            }
        }

        var firstMessage = await factory.Mail.ReadAsync();
        var secondMessage = await factory.Mail.ReadAsync();
        Assert.Equal(firstMessage.UserId, secondMessage.UserId);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var account = await users.Users.SingleAsync();
        Assert.Equal(firstMessage.UserId, account.Id);
        Assert.Equal(IdentityRoles.Requester, Assert.Single(await users.GetRolesAsync(account)));
    }

    [SqlServerFact]
    public async Task TransportFailureRetriesAndRegistrationCanResendAfterRecovery()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        var csrf = await GetToken(client);
        var body = new { email = "delivery@example.invalid", password = NewPassword() };
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        factory.Mail.BeforeSend = (_, _) =>
        {
            if (Interlocked.Increment(ref attempts) == 3)
            {
                failed.TrySetResult();
            }

            throw new System.Net.Mail.SmtpException("Fictional transport failure.");
        };
        using var accepted = await Post(client, "register", body, csrf);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Empty(await accepted.Content.ReadAsStringAsync());
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(10));

        factory.Mail.IsConfigured = false;
        using var unavailable = await Post(client, "register", body, csrf);
        using var unavailableForNew = await Post(client, "register",
            new { email = "unknown@example.invalid", body.password }, csrf);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal(unavailable.StatusCode, unavailableForNew.StatusCode);
        Assert.Equal((await unavailable.Content.ReadFromJsonAsync<ProblemDetails>())!.Title,
            (await unavailableForNew.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);

        factory.Mail.BeforeSend = null;
        factory.Mail.IsConfigured = true;
        using var retry = await Post(client, "register", body, csrf);
        Assert.Equal(accepted.StatusCode, retry.StatusCode);
        Assert.Empty(await retry.Content.ReadAsStringAsync());
        var message = await factory.Mail.ReadAsync();
        using var confirmed = await Post(client, "confirm-email",
            new { message.UserId, message.Token, body.password }, csrf);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
    }

    [SqlServerFact]
    public async Task FullConfirmationQueueKeepsRegistrationGenericAndAllowsResend()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        var csrf = await GetToken(client);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        const string filler = "filler@example.invalid";
        var fillers = 0;
        factory.Mail.BeforeSend = async (message, cancellationToken) =>
        {
            if (message.Email != filler)
            {
                return true;
            }

            started.TrySetResult();
            await release.Task.WaitAsync(cancellationToken);
            if (Interlocked.Increment(ref fillers) == 65)
            {
                drained.TrySetResult();
            }

            return false;
        };

        var queue = factory.Services.GetRequiredService<ConfirmationEmailQueue>();
        queue.Enqueue(new ConfirmationMessage(filler, Guid.NewGuid(), "test"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            for (var i = 0; i < 64; i++)
            {
                queue.Enqueue(new ConfirmationMessage(filler, Guid.NewGuid(), "test"));
            }

            var body = new { email = "queue@example.invalid", password = NewPassword() };
            using var accepted = await Post(client, "register", body, csrf);
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
            Assert.Empty(await accepted.Content.ReadAsStringAsync());
            release.SetResult();
            await drained.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(factory.Mail.HasDeliveredMessage);

            using var retry = await Post(client, "register", body, csrf);
            Assert.Equal(accepted.StatusCode, retry.StatusCode);
            Assert.Equal(body.email, (await factory.Mail.ReadAsync()).Email);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [SqlServerFact]
    public async Task LoginReportsUnavailableWhenTheTicketCannotBeStored()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        const string email = "large-ticket@example.invalid";
        var password = NewPassword();
        await RegisterAndConfirm(client, factory, email, password);

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var account = (await users.FindByEmailAsync(email))!;
            Assert.True((await users.AddClaimAsync(account, new Claim("test-data", new string('x', 20_000)))).Succeeded);
        }

        using var response = await Post(client, "login", new { email, password }, await GetToken(client));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Session is unavailable.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out _));
        using var session = await client.GetAsync(Prefix + "session");
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    [SqlServerFact]
    public async Task LoginSetsSecureCookiesAndLogoutRevokesOnlyTheMatchingSession()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        using var other = factory.NewClient();
        using var replay = factory.NewClient(handleCookies: false);
        var password = NewPassword();
        const string email = "session@example.invalid";
        await RegisterAndConfirm(client, factory, email, password);

        using var anonymous = await client.GetAsync(Prefix + "session");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Null(anonymous.Headers.Location);
        using var tokenResponse = await client.GetAsync(Prefix + "antiforgery");
        var anonymousToken = (await tokenResponse.Content.ReadFromJsonAsync<AntiforgeryResponse>())!.RequestToken;
        Assert.True(tokenResponse.Headers.CacheControl?.NoStore);
        // An existing cookie is reused, so inspect the flags on the other client's first response.
        using var otherTokenResponse = await other.GetAsync(Prefix + "antiforgery");
        AssertCookie(otherTokenResponse, AntiforgeryCookie, "samesite=strict");
        var otherToken = (await otherTokenResponse.Content.ReadFromJsonAsync<AntiforgeryResponse>())!.RequestToken;

        using var login = await Post(client, "login", new { email, password }, anonymousToken);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var cookie = AssertCookie(login, SessionCookie, "samesite=lax");
        using var otherLogin = await Post(other, "login", new { email, password }, otherToken);
        Assert.Equal(HttpStatusCode.NoContent, otherLogin.StatusCode);
        using var session = await client.GetAsync(Prefix + "session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.True(session.Headers.CacheControl?.NoStore);
        var current = await session.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(email, current!.Email);
        Assert.Equal(IdentityRoles.Requester, Assert.Single(current.Roles));
        using var permittedTickets = await client.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.OK, permittedTickets.StatusCode);
        await AssertRejectedTicketCookie(replay, SessionCookie + "=invalid-test-cookie");
        await AssertRejectedTicketCookie(replay, cookie.Split(';')[0].Insert(SessionCookie.Length + 1, "A"));

        using var staleCsrf = await Post(client, "logout", null, anonymousToken);
        Assert.Equal(HttpStatusCode.BadRequest, staleCsrf.StatusCode);
        var authenticatedToken = await GetToken(client);
        using var logout = await Post(client, "logout", null, authenticatedToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(SessionCookie + "=", AssertCookie(logout, SessionCookie, "samesite=lax").Split(';')[0]);
        Assert.Equal(AntiforgeryCookie + "=", AssertCookie(logout, AntiforgeryCookie, "samesite=strict").Split(';')[0]);

        using var ended = await client.GetAsync(Prefix + "session");
        Assert.Equal(HttpStatusCode.Unauthorized, ended.StatusCode);
        using var surviving = await other.GetAsync(Prefix + "session");
        Assert.Equal(HttpStatusCode.OK, surviving.StatusCode);
        using var replayRequest = new HttpRequestMessage(HttpMethod.Get, Prefix + "session");
        replayRequest.Headers.Add("Cookie", cookie.Split(';')[0]);
        using var replayResponse = await replay.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);
        await AssertRejectedTicketCookie(replay, cookie.Split(';')[0]);
        using var survivingTickets = await other.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.OK, survivingTickets.StatusCode);

        using var expiredCsrf = await Post(client, "login", new { email, password }, authenticatedToken);
        Assert.Equal(HttpStatusCode.BadRequest, expiredCsrf.StatusCode);
        using var relogin = await Post(client, "login", new { email, password }, await GetToken(client));
        Assert.Equal(HttpStatusCode.NoContent, relogin.StatusCode);
    }

    private static async Task AssertRejectedTicketCookie(HttpClient client, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tickets");
        request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request);
        await ReadTicketProblem(response, HttpStatusCode.Unauthorized);
    }

    [SqlServerFact]
    public async Task InvalidLoginsAreIndistinguishableAndLockoutPersists()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var client = factory.NewClient();
        const string email = "lockout@example.invalid";
        var password = NewPassword();
        await RegisterAndConfirm(client, factory, email, password);
        var csrf = await GetToken(client);
        await AssertLoginDenied(client, "missing@example.invalid", password, csrf);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await AssertLoginDenied(client, email, NewPassword(), csrf);
        }

        await AssertLoginDenied(client, email, password, csrf);
        await using var read = database.CreateContext();
        var persisted = await read.Users.SingleAsync();
        Assert.True(persisted.LockoutEnd > DateTimeOffset.UtcNow.AddMinutes(14));
    }

    [SqlServerFact]
    public async Task CsrfRejectsMissingAndCrossClientTokensAndLoginIsRateLimited()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var first = factory.NewClient();
        using var second = factory.NewClient();
        var firstToken = await GetToken(first);
        var secondToken = await GetToken(second);
        var body = new { email = "csrf@example.invalid", password = NewPassword() };
        using var missing = await Post(second, "register", body);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using var foreign = await Post(second, "register", body, firstToken);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        await using var read = database.CreateContext();
        Assert.Empty(await read.Users.ToListAsync());

        for (var attempt = 0; attempt < 20; attempt++)
        {
            using var invalid = await Post(second, "login", new { email = "invalid" }, secondToken);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var limited = await Post(second, "login", body, secondToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [SqlServerFact]
    public async Task BootstrapRequiresConfirmedRequesterSerializesPromotionAndControlsHttpAccess()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var factory = new AuthHost(database);
        using var first = factory.NewClient();
        using var second = factory.NewClient();
        const string firstEmail = "first@example.invalid";
        const string secondEmail = "second@example.invalid";
        var firstPassword = NewPassword();
        var secondPassword = NewPassword();

        var csrf = await GetToken(first);
        using var registered = await Post(first, "register", new { email = firstEmail, password = firstPassword }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, registered.StatusCode);
        var message = await factory.Mail.ReadAsync();
        Assert.False(await Provision(factory, firstEmail));
        Assert.False(await Provision(factory, "missing@example.invalid"));
        using var confirmation = await Post(first, "confirm-email",
            new { message.UserId, message.Token, password = firstPassword }, csrf);
        Assert.Equal(HttpStatusCode.NoContent, confirmation.StatusCode);
        await RegisterAndConfirm(second, factory, secondEmail, secondPassword);

        using var anonymous = await first.GetAsync("/test/manage-roles");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var ordinaryLogin = await Post(first, "login", new { email = firstEmail, password = firstPassword }, csrf);
        Assert.Equal(HttpStatusCode.NoContent, ordinaryLogin.StatusCode);
        using var ordinary = await first.GetAsync("/test/manage-roles");
        Assert.Equal(HttpStatusCode.Forbidden, ordinary.StatusCode);
        Assert.Null(ordinary.Headers.Location);

        var outcomes = await Task.WhenAll(Provision(factory, firstEmail), Provision(factory, secondEmail));
        Assert.Single(outcomes, result => result);
        Assert.False(await Provision(factory, outcomes[0] ? secondEmail : firstEmail));
        var existingSession = await first.GetFromJsonAsync<SessionResponse>(Prefix + "session");
        Assert.Equal(IdentityRoles.Requester, Assert.Single(existingSession!.Roles));
        using var existingAccess = await first.GetAsync("/test/manage-roles");
        Assert.Equal(HttpStatusCode.Forbidden, existingAccess.StatusCode);
        using var administrator = factory.NewClient();
        using var login = await Post(administrator, "login",
            new { email = outcomes[0] ? firstEmail : secondEmail, password = outcomes[0] ? firstPassword : secondPassword },
            await GetToken(administrator));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        using var allowed = await administrator.GetAsync("/test/manage-roles");
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    private static async Task<bool> Provision(AuthHost factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IdentityAccounts>();
        return await accounts.ProvisionFirstAdminAsync(email, CancellationToken.None);
    }

    private static async Task RegisterAndConfirm(HttpClient client, AuthHost factory, string email, string password)
    {
        var csrf = await GetToken(client);
        using var register = await Post(client, "register", new { email, password }, csrf);
        Assert.Equal(HttpStatusCode.Accepted, register.StatusCode);
        var message = await factory.Mail.ReadAsync();
        using var confirm = await Post(client, "confirm-email", new { message.UserId, message.Token, password }, csrf);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
    }

    private static async Task AssertLoginDenied(HttpClient client, string email, string password, string csrf)
    {
        using var response = await Post(client, "login", new { email, password }, csrf);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Sign-in failed.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out _));
    }

    private static async Task<string> GetToken(HttpClient client) =>
        (await client.GetFromJsonAsync<AntiforgeryResponse>(Prefix + "antiforgery"))!.RequestToken;

    private static async Task<HttpResponseMessage> Post(HttpClient client, string action, object? body, string? csrf = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Prefix + action);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return await client.SendAsync(request);
    }

    private static string AssertCookie(HttpResponseMessage response, string name, string sameSite)
    {
        var headers = response.Headers.GetValues("Set-Cookie");
        var cookie = Assert.Single(headers, header => header.StartsWith(name + "=", StringComparison.Ordinal));
        var attributes = cookie.Split(';').Skip(1).Select(value => value.Trim().ToLowerInvariant()).ToArray();
        Assert.Contains("secure", attributes);
        Assert.Contains("httponly", attributes);
        Assert.Contains("path=/", attributes);
        Assert.Contains(sameSite, attributes);
        Assert.DoesNotContain(attributes, attribute => attribute.StartsWith("domain=", StringComparison.Ordinal));
        return cookie;
    }

    private sealed class AuthHost(SqlServerTestDatabase database) : WebApplicationFactory<Program>
    {
        internal TestMailSender Mail { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:OrlaDesk"] = database.ConnectionString }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IConfirmationEmailSender>(Mail);
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddControllers().AddApplicationPart(typeof(AdminPolicyProbeController).Assembly);
            });
        }

        internal HttpClient NewClient(bool handleCookies = true) => NewClient(this, handleCookies);

        internal HttpClient NewClient(WebApplicationFactory<Program> factory, bool handleCookies = true) =>
            factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = handleCookies
            });
    }

    private sealed class TestMailSender : IConfirmationEmailSender
    {
        private readonly Channel<ConfirmationMessage> _messages = Channel.CreateUnbounded<ConfirmationMessage>();
        public bool IsConfigured { get; set; } = true;
        internal Func<ConfirmationMessage, CancellationToken, Task<bool>>? BeforeSend { get; set; }
        internal bool HasDeliveredMessage => _messages.Reader.TryPeek(out _);

        public async Task SendAsync(ConfirmationMessage message, CancellationToken cancellationToken)
        {
            if (BeforeSend is not { } beforeSend || await beforeSend(message, cancellationToken))
            {
                await _messages.Writer.WriteAsync(message, cancellationToken);
            }
        }

        public async Task<ConfirmationMessage> ReadAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            return await _messages.Reader.ReadAsync(timeout.Token);
        }
    }
}

[ApiController]
[Authorize(Policy = OrlaDeskIdentityExtensions.ManageRolesPolicy)]
[Route("test/manage-roles")]
public sealed class AdminPolicyProbeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => NoContent();
}
