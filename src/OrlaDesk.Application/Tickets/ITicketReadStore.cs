namespace OrlaDesk.Application.Tickets;

public interface ITicketReadStore
{
    Task<TicketPage> ListAsync(
        TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken);

    Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, CancellationToken cancellationToken);
}
