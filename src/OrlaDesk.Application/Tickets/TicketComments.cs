using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public sealed class TicketComments(
    ITicketAccessContextProvider accessProvider, ITicketCommentStore store, TimeProvider clock)
{
    public async Task<TicketReadResult<TicketCommentPage>> ListAsync(
        Guid ticketId, TicketPageRequest page, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        return access is null
            ? new(false, null)
            : new(true, await store.ListAsync(access, ticketId, page, cancellationToken));
    }

    public async Task<TicketReadResult<TicketCommentDetails>> FindAsync(
        Guid ticketId, Guid commentId, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        return access is null
            ? new(false, null)
            : new(true, await store.FindAsync(access, ticketId, commentId, cancellationToken));
    }

    public async Task<TicketCommentCreationResult> CreateAsync(Guid ticketId, string body, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        if (access is null)
        {
            return new(TicketCommentCreationStatus.Forbidden);
        }

        cancellationToken.ThrowIfCancellationRequested();
        TicketComment comment;
        try
        {
            comment = new TicketComment(ticketId, access.UserId, body, clock.GetUtcNow());
        }
        catch (ArgumentException exception) when (exception.ParamName == nameof(body))
        {
            return new(TicketCommentCreationStatus.InvalidBody);
        }

        return await store.AddAsync(access, comment, cancellationToken);
    }

    private TicketAccessContext? GetAuthorizedContext()
    {
        var access = accessProvider.GetCurrent();
        return access is { ReadScope: TicketReadScope.OwnTickets or TicketReadScope.AllTickets }
            && access.UserId != Guid.Empty ? access : null;
    }
}
