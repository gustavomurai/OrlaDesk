using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public interface ITicketCommentStore
{
    Task<TicketCommentPage?> ListAsync(
        TicketAccessContext access, Guid ticketId, TicketPageRequest page, CancellationToken cancellationToken);

    Task<TicketCommentDetails?> FindAsync(
        TicketAccessContext access, Guid ticketId, Guid commentId, CancellationToken cancellationToken);

    Task<TicketCommentCreationResult> AddAsync(
        TicketAccessContext access, TicketComment comment, CancellationToken cancellationToken);
}
