using Microsoft.AspNetCore.Authorization;
using OrlaDesk.Application.Tickets;

namespace OrlaDesk.Api.Security;

internal sealed class TicketReadRequirement : IAuthorizationRequirement;

internal sealed class TicketReadHandler(
    IHttpContextAccessor httpContextAccessor,
    ITicketAccessContextProvider accessContextProvider) : AuthorizationHandler<TicketReadRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, TicketReadRequirement requirement)
    {
        if (ReferenceEquals(context.User, httpContextAccessor.HttpContext?.User)
            && accessContextProvider.GetCurrent() is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
