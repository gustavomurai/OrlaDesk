using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrlaDesk.Api.Controllers;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.IntegrationTests.Persistence;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed partial class AuthenticationHttpTests
{
    [SqlServerFact]
    public async Task CookieSessionsRevalidateTheSecurityStampAndExpireWithoutWaiting()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        var clock = new TestClock();
        await using var factory = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme,
                options => options.TimeProvider = clock);
            services.PostConfigure<SecurityStampValidatorOptions>(options => options.TimeProvider = clock);
        }));
        using var original = host.NewClient(factory);
        const string email = "promotion-clock@example.invalid";
        var password = NewPassword();
        await RegisterAndConfirm(original, host, email, password);
        using var originalLogin = await Post(original, "login", new { email, password }, await GetToken(original));
        Assert.Equal(HttpStatusCode.NoContent, originalLogin.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<IdentityAccounts>();
            Assert.True(await accounts.ProvisionFirstAdminAsync(email, CancellationToken.None));
        }

        using var oldAdminAccess = await original.GetAsync("/test/manage-roles");
        Assert.Equal(HttpStatusCode.Forbidden, oldAdminAccess.StatusCode);
        var stampOptions = factory.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value;
        clock.Advance(stampOptions.ValidationInterval + TimeSpan.FromSeconds(1));
        using var revoked = await original.GetAsync("/api/tickets");
        await ReadTicketProblem(revoked, HttpStatusCode.Unauthorized);

        using var admin = host.NewClient(factory);
        using var login = await Post(admin, "login", new { email, password }, await GetToken(admin));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var session = await admin.GetFromJsonAsync<SessionResponse>(Prefix + "session");
        Assert.Contains(IdentityRoles.Admin, session!.Roles);
        using var adminAccess = await admin.GetAsync("/test/manage-roles");
        Assert.Equal(HttpStatusCode.NoContent, adminAccess.StatusCode);
        using var valid = await admin.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);

        var cookieOptions = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        clock.Advance(cookieOptions.ExpireTimeSpan + TimeSpan.FromSeconds(1));
        using var expired = await admin.GetAsync("/api/tickets");
        await ReadTicketProblem(expired, HttpStatusCode.Unauthorized);
    }

    [SqlServerFact]
    public async Task IdentityWritesRequirePairedAntiforgeryTokensAndKeepCredentialsOutOfLogs()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        using var logs = new CapturedLogs();
        await using var factory = host.WithWebHostBuilder(builder =>
            builder.UseEnvironment("Production").ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = host.NewClient(factory);
        using var foreign = host.NewClient(factory, handleCookies: false);
        foreign.DefaultRequestHeaders.Add("Origin", "https://external.example.invalid");
        const string email = "csrf-logs@example.invalid";
        var password = NewPassword();
        var credentials = new { email, password };
        using var antiforgery = await client.GetAsync(Prefix + "antiforgery");
        var csrfCookie = AssertCookie(antiforgery, AntiforgeryCookie, "samesite=strict").Split(';')[0];
        var csrf = (await antiforgery.Content.ReadFromJsonAsync<AntiforgeryResponse>())!.RequestToken;

        using var unpaired = await Post(foreign, "register", credentials, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, unpaired.StatusCode);
        Assert.False(unpaired.Headers.Contains("Access-Control-Allow-Origin"));
        await AssertInvalidAntiforgery(client, "register", credentials);
        using var registration = await Post(client, "register", credentials, csrf);
        Assert.Equal(HttpStatusCode.Accepted, registration.StatusCode);
        var mail = await host.Mail.ReadAsync();
        var confirmation = new { mail.UserId, mail.Token, password };
        await AssertInvalidAntiforgery(client, "confirm-email", confirmation);
        using var confirmed = await Post(client, "confirm-email", confirmation, csrf);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);

        await AssertInvalidAntiforgery(client, "login", credentials);
        using var invalidFields = await Post(client, "login",
            new { email, password, userId = Guid.NewGuid(), role = IdentityRoles.Admin }, csrf);
        Assert.Equal(HttpStatusCode.BadRequest, invalidFields.StatusCode);
        using var login = await Post(client, "login", credentials, csrf);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var sessionCookie = AssertCookie(login, SessionCookie, "samesite=lax").Split(';')[0];
        var logoutCsrf = await GetToken(client);
        await AssertInvalidAntiforgery(client, "logout", null);
        using var stillAuthenticated = await client.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.OK, stillAuthenticated.StatusCode);
        using var logout = await Post(client, "logout", null, logoutCsrf);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        Assert.NotEmpty(logs.Messages);
        var secrets = new (string Label, string Value)[]
        {
            ("password", password), ("confirmation token", mail.Token), ("antiforgery token", csrf),
            ("authenticated antiforgery token", logoutCsrf), ("antiforgery cookie", csrfCookie[(AntiforgeryCookie.Length + 1)..]),
            ("session cookie", sessionCookie[(SessionCookie.Length + 1)..])
        };
        foreach (var secret in secrets)
        {
            Assert.False(logs.Messages.Any(entry => entry.Contains(secret.Value, StringComparison.Ordinal)),
                $"Logs contained the {secret.Label}.");
        }
    }

    [SqlServerFact]
    public async Task ProductionTicketFailuresReturnGenericProblemDetails()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var host = new AuthHost(database);
        await using var factory = host.WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureServices(services => services.AddScoped<ITicketReadStore, FailingTicketStore>()));
        using var client = host.NewClient(factory);
        const string email = "error-check@example.invalid";
        var password = NewPassword();
        await RegisterAndConfirm(client, host, email, password);
        using var login = await Post(client, "login", new { email, password }, await GetToken(client));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        foreach (var route in new[] { "/api/tickets", $"/api/tickets/{Guid.NewGuid()}" })
        {
            using var response = await client.GetAsync(route);
            var body = await response.Content.ReadAsStringAsync();
            await ReadTicketProblem(response, HttpStatusCode.InternalServerError);
            Assert.DoesNotContain(FailureMessage, body);
            Assert.DoesNotContain(nameof(FailingTicketStore), body);
        }
    }

    private static async Task AssertInvalidAntiforgery(HttpClient client, string action, object? body)
    {
        using var missing = await Post(client, action, body);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using var invalid = await Post(client, action, body, "invalid-test-token");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    private const string FailureMessage = "Integration-only ticket persistence failure";

    private sealed class FailingTicketStore : ITicketReadStore
    {
        public Task<TicketPage> ListAsync(
            TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(FailureMessage);

        public Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(FailureMessage);
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _utcNow = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan interval) => _utcNow += interval;
    }

    private sealed class CapturedLogs : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(Messages);
        public void Dispose() { }

        private sealed class CaptureLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                messages.Enqueue(formatter(state, exception));
                if (exception is not null)
                {
                    messages.Enqueue(exception.ToString());
                }
            }
        }
    }
}
