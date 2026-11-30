using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed class TicketReadAuthorizationTests
{
    private const string UserId = "a17ac7ff-d955-4ad7-ac51-035070d6ee4a";
    private const string UnknownRole = "Auditor";

    [Theory]
    [InlineData(TicketReadScope.OwnTickets, IdentityRoles.Requester)]
    [InlineData(TicketReadScope.AllTickets, IdentityRoles.Agent)]
    [InlineData(TicketReadScope.AllTickets, IdentityRoles.Admin)]
    [InlineData(TicketReadScope.AllTickets, IdentityRoles.Requester, IdentityRoles.Agent)]
    [InlineData(TicketReadScope.AllTickets, IdentityRoles.Requester, IdentityRoles.Admin)]
    [InlineData(TicketReadScope.AllTickets, IdentityRoles.Agent, IdentityRoles.Admin)]
    [InlineData(TicketReadScope.OwnTickets, IdentityRoles.Requester, UnknownRole)]
    public void ContextUsesTheAuthenticatedIdAndTheUnionOfRecognizedRoles(
        TicketReadScope expectedScope, params string[] roles)
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        SetRequestUser(scope, new ClaimsPrincipal(CreateIdentity(true, UserId, roles)));

        var context = scope.ServiceProvider.GetRequiredService<ITicketAccessContextProvider>().GetCurrent();

        Assert.Equal(new TicketAccessContext(Guid.Parse(UserId), expectedScope), context);
    }

    [Theory]
    [InlineData(false, UserId, IdentityRoles.Admin)]
    [InlineData(true, UserId)]
    [InlineData(true, UserId, UnknownRole)]
    [InlineData(true, UserId, "admin")]
    [InlineData(true, null, IdentityRoles.Admin)]
    [InlineData(true, "invalid-id", IdentityRoles.Admin)]
    [InlineData(true, "00000000-0000-0000-0000-000000000000", IdentityRoles.Admin)]
    public async Task InvalidIdentitiesHaveNoContextAndFailThePolicy(
        bool authenticated, string? userId, params string[] roles)
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        var user = new ClaimsPrincipal(CreateIdentity(authenticated, userId, roles));
        var request = SetRequestUser(scope, user).Request;
        request.Headers["X-User-Id"] = UserId;
        request.Headers["X-Role"] = IdentityRoles.Admin;
        request.QueryString = new QueryString($"?userId={UserId}&role={IdentityRoles.Admin}");

        Assert.Null(scope.ServiceProvider.GetRequiredService<ITicketAccessContextProvider>().GetCurrent());
        Assert.False((await AuthorizeAsync(scope, user)).Succeeded);
    }

    [Theory]
    [InlineData(IdentityRoles.Requester)]
    [InlineData(IdentityRoles.Agent)]
    [InlineData(IdentityRoles.Admin)]
    public async Task TicketReadAcceptsEachRecognizedRole(string role)
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        var user = new ClaimsPrincipal(CreateIdentity(true, UserId, role));
        SetRequestUser(scope, user);

        Assert.True((await AuthorizeAsync(scope, user)).Succeeded);
    }

    [Fact]
    public async Task TicketReadRequiresTheCurrentRequestPrincipal()
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        var user = new ClaimsPrincipal(CreateIdentity(true, UserId, IdentityRoles.Admin));
        var provider = scope.ServiceProvider.GetRequiredService<ITicketAccessContextProvider>();

        Assert.Null(provider.GetCurrent());
        Assert.False((await AuthorizeAsync(scope, user)).Succeeded);

        SetRequestUser(scope, user);
        var otherUser = new ClaimsPrincipal(CreateIdentity(true, UserId, UnknownRole));

        Assert.False((await AuthorizeAsync(scope, otherUser)).Succeeded);
    }

    [Fact]
    public void ContextDoesNotMergeRolesFromAnUnauthenticatedIdentity()
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        SetRequestUser(scope, new ClaimsPrincipal([
            CreateIdentity(true, UserId, IdentityRoles.Requester),
            CreateIdentity(false, null, IdentityRoles.Admin)]));

        var context = scope.ServiceProvider.GetRequiredService<ITicketAccessContextProvider>().GetCurrent();

        Assert.Equal(new TicketAccessContext(Guid.Parse(UserId), TicketReadScope.OwnTickets), context);
    }

    [Fact]
    public async Task TicketReadRejectsAnAmbiguousUserId()
    {
        using var services = CreateServices();
        using var scope = services.CreateScope();
        var identity = CreateIdentity(true, UserId, IdentityRoles.Admin);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, "43b8c0d7-cddb-4119-96eb-04da2738b859"));
        var user = new ClaimsPrincipal(identity);
        SetRequestUser(scope, user);

        Assert.Null(scope.ServiceProvider.GetRequiredService<ITicketAccessContextProvider>().GetCurrent());
        Assert.False((await AuthorizeAsync(scope, user)).Succeeded);
    }

    [Fact]
    public async Task TicketReadUsesTheConfiguredIdentityClaimTypes()
    {
        var registrations = new ServiceCollection().AddLogging().AddOrlaDeskIdentity();
        registrations.Configure<IdentityOptions>(options =>
        {
            options.ClaimsIdentity.UserIdClaimType = "test-user-id";
            options.ClaimsIdentity.RoleClaimType = "test-role";
        });
        using var services = registrations.BuildServiceProvider(validateScopes: true);
        using var scope = services.CreateScope();
        var identity = new ClaimsIdentity([
            new Claim("test-user-id", UserId),
            new Claim("test-role", IdentityRoles.Requester),
            new Claim(ClaimTypes.Role, IdentityRoles.Admin)], IdentityConstants.ApplicationScheme);
        var user = new ClaimsPrincipal(identity);
        SetRequestUser(scope, user);

        var context = scope.ServiceProvider.GetRequiredService<ITicketAccessContextProvider>().GetCurrent();

        Assert.Equal(new TicketAccessContext(Guid.Parse(UserId), TicketReadScope.OwnTickets), context);
        Assert.True((await AuthorizeAsync(scope, user)).Succeeded);
    }

    private static ServiceProvider CreateServices() => new ServiceCollection()
        .AddLogging().AddOrlaDeskIdentity().BuildServiceProvider(validateScopes: true);

    private static DefaultHttpContext SetRequestUser(IServiceScope scope, ClaimsPrincipal user)
    {
        var context = new DefaultHttpContext { User = user, RequestServices = scope.ServiceProvider };
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        return context;
    }

    private static ClaimsIdentity CreateIdentity(bool authenticated, string? userId, params string[] roles)
    {
        var identity = new ClaimsIdentity(authenticated ? IdentityConstants.ApplicationScheme : null);
        if (userId is not null)
        {
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId));
        }

        identity.AddClaims(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return identity;
    }

    private static Task<AuthorizationResult> AuthorizeAsync(IServiceScope scope, ClaimsPrincipal user) =>
        scope.ServiceProvider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(user, OrlaDeskIdentityExtensions.TicketReadPolicy);
}
