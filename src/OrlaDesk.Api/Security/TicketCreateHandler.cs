using Microsoft.AspNetCore.Authorization;
using OrlaDesk.Application.Tickets;

namespace OrlaDesk.Api.Security;

internal sealed class TicketCreateRequirement : IAuthorizationRequirement;

internal sealed class TicketCreateHandler(
    IHttpContextAccessor httpContextAccessor,
    ITicketCreationContextProvider contextProvider) : AuthorizationHandler<TicketCreateRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, TicketCreateRequirement requirement)
    {
        if (ReferenceEquals(context.User, httpContextAccessor.HttpContext?.User)
            && contextProvider.GetRequesterId() is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
