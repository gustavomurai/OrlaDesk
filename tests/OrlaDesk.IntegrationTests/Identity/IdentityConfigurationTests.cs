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
}
