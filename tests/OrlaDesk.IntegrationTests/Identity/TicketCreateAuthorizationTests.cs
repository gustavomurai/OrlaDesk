using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.IntegrationTests.Identity;

public sealed class TicketCreateAuthorizationTests
{
    private const string UserId = "a17ac7ff-d955-4ad7-ac51-035070d6ee4a";

    [Theory]
    [InlineData(UserId, null, true)]
    [InlineData(null, null, false)]
    [InlineData("invalid", null, false)]
    [InlineData("00000000-0000-0000-0000-000000000000", null, false)]
    [InlineData(UserId, UserId, false)]
    public async Task PolicyRequiresAnUnambiguousConfiguredIdFromTheCurrentRequester(
        string? id, string? duplicateId, bool allowed)
    {
        using var services = new ServiceCollection().AddLogging().AddOrlaDeskIdentity()
            .Configure<IdentityOptions>(options =>
            {
                options.ClaimsIdentity.UserIdClaimType = "test-user-id";
                options.ClaimsIdentity.RoleClaimType = "test-role";
            })
            .BuildServiceProvider(validateScopes: true);
        using var scope = services.CreateScope();
        var identity = new ClaimsIdentity([new Claim("test-role", IdentityRoles.Requester)],
            IdentityConstants.ApplicationScheme);
        if (id is not null)
        {
            identity.AddClaim(new Claim("test-user-id", id));
        }

        if (duplicateId is not null)
        {
            identity.AddClaim(new Claim("test-user-id", duplicateId));
        }

        var principal = new ClaimsPrincipal(identity);
        var request = new DefaultHttpContext { User = principal, RequestServices = scope.ServiceProvider };
        request.Request.Headers["X-User-Id"] = UserId;
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = request;

        var provider = scope.ServiceProvider.GetRequiredService<ITicketCreationContextProvider>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        Assert.Equal(allowed ? Guid.Parse(UserId) : (Guid?)null, provider.GetRequesterId());
        Assert.Equal(allowed, (await authorization.AuthorizeAsync(principal, OrlaDeskIdentityExtensions.TicketCreatePolicy)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(new ClaimsPrincipal(identity),
            OrlaDeskIdentityExtensions.TicketCreatePolicy)).Succeeded);
    }

    [Fact]
    public async Task RequesterRoleFromAnotherIdentityDoesNotAuthorizeCreation()
    {
        using var services = new ServiceCollection().AddLogging().AddOrlaDeskIdentity().BuildServiceProvider();
        using var scope = services.CreateScope();
        var principal = new ClaimsPrincipal([
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId), new Claim(ClaimTypes.Role, IdentityRoles.Agent)],
                IdentityConstants.ApplicationScheme),
            new ClaimsIdentity([new Claim(ClaimTypes.Role, IdentityRoles.Requester)])]);
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { User = principal, RequestServices = scope.ServiceProvider };

        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        Assert.True((await authorization.AuthorizeAsync(principal, OrlaDeskIdentityExtensions.TicketReadPolicy)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(principal, OrlaDeskIdentityExtensions.TicketCreatePolicy)).Succeeded);
    }
}
