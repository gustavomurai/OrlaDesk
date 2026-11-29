using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrlaDesk.Api.Security;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed class IdentityConfigurationTests
{
    [Fact]
    public void IdentityRequiresUniqueConfirmedEmailAndLimitsPasswordAttempts()
    {
        using var services = CreateServices();
        var options = services.GetRequiredService<IOptions<IdentityOptions>>().Value;

        Assert.True(options.User.RequireUniqueEmail);
        Assert.True(options.SignIn.RequireConfirmedEmail);
        Assert.Equal(15, options.Password.RequiredLength);
        Assert.False(options.Password.RequireDigit);
        Assert.False(options.Password.RequireUppercase);
        Assert.False(options.Password.RequireLowercase);
        Assert.False(options.Password.RequireNonAlphanumeric);
        Assert.True(options.Lockout.AllowedForNewUsers);
        Assert.Equal(5, options.Lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Lockout.DefaultLockoutTimeSpan);
    }

    [Fact]
    public async Task ApplicationCookieIsSecureHttpOnlyAndUsesApiStatusCodes()
    {
        using var services = CreateServices();
        var scheme = await services.GetRequiredService<IAuthenticationSchemeProvider>().GetDefaultAuthenticateSchemeAsync();
        Assert.Equal(IdentityConstants.ApplicationScheme, scheme!.Name);
        var options = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme.Name);

        Assert.Equal("__Host-OrlaDesk.Session", options.Cookie.Name);
        Assert.Equal("/", options.Cookie.Path);
        Assert.Null(options.Cookie.Domain);
        Assert.True(options.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, options.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Lax, options.Cookie.SameSite);
        Assert.Equal(TimeSpan.FromHours(8), options.ExpireTimeSpan);
        Assert.False(options.SlidingExpiration);

        var context = new DefaultHttpContext();
        var redirect = new RedirectContext<CookieAuthenticationOptions>(
            context, scheme, options, new AuthenticationProperties(), "/login");
        await options.Events.RedirectToLogin(redirect);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        await options.Events.RedirectToAccessDenied(redirect);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Location"));
    }

    [Fact]
    public void MvcProtectsUnsafeRequestsWithAntiforgery()
    {
        using var services = CreateServices();
        var options = services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;
        var mvc = services.GetRequiredService<IOptions<MvcOptions>>().Value;

        Assert.Equal("X-CSRF-TOKEN", options.HeaderName);
        Assert.Equal("__Host-OrlaDesk.Antiforgery", options.Cookie.Name);
        Assert.Equal("/", options.Cookie.Path);
        Assert.Null(options.Cookie.Domain);
        Assert.True(options.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, options.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Strict, options.Cookie.SameSite);
        Assert.Contains(mvc.Filters, filter => filter is AutoValidateAntiforgeryTokenAttribute);
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(null, true, false)]
    [InlineData(IdentityRoles.Requester, true, false)]
    [InlineData(IdentityRoles.Agent, true, false)]
    [InlineData(IdentityRoles.Admin, false, false)]
    [InlineData(IdentityRoles.Admin, true, true)]
    public async Task OnlyAuthenticatedAdminsCanManageRoles(string? role, bool authenticated, bool allowed)
    {
        using var services = CreateServices();
        var identity = new ClaimsIdentity(authenticated ? IdentityConstants.ApplicationScheme : null);
        if (role is not null)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
        }

        var authorization = services.GetRequiredService<IAuthorizationService>();
        var result = await authorization.AuthorizeAsync(
            new ClaimsPrincipal(identity), OrlaDeskIdentityExtensions.ManageRolesPolicy);
        Assert.Equal(allowed, result.Succeeded);
    }

    private static ServiceProvider CreateServices() => new ServiceCollection()
        .AddLogging().AddOrlaDeskIdentity().BuildServiceProvider();

    [Fact]
    public async Task SessionStoreHonorsAbsoluteExpirationAcrossRenewal()
    {
        using var services = CreateServices();
        var store = GetSessionStore(services);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);
        var ticket = Ticket(expiresAt);
        var key = await store.StoreAsync(ticket);

        await store.RenewAsync(key, Ticket(expiresAt.AddHours(1)));
        Assert.Equal(ticket.Properties.ExpiresUtc, (await store.RetrieveAsync(key))!.Properties.ExpiresUtc);

        await store.RenewAsync(key, Ticket(DateTimeOffset.UtcNow.AddSeconds(-1)));
        Assert.Null(await store.RetrieveAsync(key));
        await store.RenewAsync(key, Ticket(expiresAt));
        Assert.Null(await store.RetrieveAsync(key));
    }

    [Fact]
    public async Task SessionStoreDoesNotRestoreRevokedTicketsOrRemoveOtherSessions()
    {
        using var services = CreateServices();
        var store = GetSessionStore(services);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);
        var surviving = await store.StoreAsync(Ticket(expiresAt));

        for (var iteration = 0; iteration < 32; iteration++)
        {
            var revoked = await store.StoreAsync(Ticket(expiresAt));
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var renew = Task.Run(async () =>
            {
                await start.Task;
                await store.RenewAsync(revoked, Ticket(expiresAt));
            });
            var remove = Task.Run(async () =>
            {
                await start.Task;
                await store.RemoveAsync(revoked);
            });
            start.SetResult();
            await Task.WhenAll(renew, remove);
            Assert.Null(await store.RetrieveAsync(revoked));
        }

        Assert.NotNull(await store.RetrieveAsync(surviving));
    }

    [Fact]
    public async Task SessionStoreRejectsOversizedTicketsAndCapacityWithoutEviction()
    {
        using var services = CreateServices();
        var store = GetSessionStore(services);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => store.StoreAsync(Ticket(expiresAt, 20_000)));
        var existing = await store.StoreAsync(Ticket(expiresAt));
        for (var i = 1; i < 2048; i++)
        {
            await store.StoreAsync(Ticket(expiresAt));
        }

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => store.StoreAsync(Ticket(expiresAt)));
        Assert.NotNull(await store.RetrieveAsync(existing));
        await store.RemoveAsync(existing);
        var admitted = await store.StoreAsync(Ticket(expiresAt));
        Assert.NotNull(await store.RetrieveAsync(admitted));
        Assert.Null(await store.RetrieveAsync(existing));
    }

    private static ITicketStore GetSessionStore(IServiceProvider services) => services
        .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
        .Get(IdentityConstants.ApplicationScheme).SessionStore!;

    private static AuthenticationTicket Ticket(DateTimeOffset expiresAt, int claimLength = 1) => new(
        new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, new string('x', claimLength))], IdentityConstants.ApplicationScheme)),
        new AuthenticationProperties { ExpiresUtc = expiresAt },
        IdentityConstants.ApplicationScheme);
}
