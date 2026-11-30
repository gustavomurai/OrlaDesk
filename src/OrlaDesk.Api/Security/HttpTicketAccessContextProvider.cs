using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.Api.Security;

internal sealed class HttpTicketAccessContextProvider(
    IHttpContextAccessor httpContextAccessor,
    IOptions<IdentityOptions> identityOptions) : ITicketAccessContextProvider
{
    public TicketAccessContext? GetCurrent()
    {
        if (httpContextAccessor.HttpContext?.User.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
        {
            return null;
        }

        var claimTypes = identityOptions.Value.ClaimsIdentity;
        var identifiers = identity.FindAll(claimTypes.UserIdClaimType).ToArray();
        if (identifiers.Length != 1 || !Guid.TryParse(identifiers[0].Value, out var userId) || userId == Guid.Empty)
        {
            return null;
        }

        var roleClaimType = claimTypes.RoleClaimType;
        if (identity.HasClaim(roleClaimType, IdentityRoles.Admin) || identity.HasClaim(roleClaimType, IdentityRoles.Agent))
        {
            return new TicketAccessContext(userId, TicketReadScope.AllTickets);
        }

        return identity.HasClaim(roleClaimType, IdentityRoles.Requester)
            ? new TicketAccessContext(userId, TicketReadScope.OwnTickets)
            : null;
    }
}
