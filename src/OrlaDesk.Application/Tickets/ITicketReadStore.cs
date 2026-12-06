namespace OrlaDesk.Application.Tickets;

public interface ITicketReadStore
{
    Task<TicketPage> ListAsync(
        TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken);

    Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, CancellationToken cancellationToken);

    Task<TicketPage> ListAsync(TicketAccessContext access, TicketPageRequest page, TicketSearch search,
        DateTimeOffset asOf, CancellationToken cancellationToken) => ListAsync(access, page, cancellationToken);
    Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, DateTimeOffset asOf,
        CancellationToken cancellationToken) => FindAsync(access, id, cancellationToken);
    Task<TicketIndicators> IndicatorsAsync(TicketAccessContext access, TicketSearch search, DateTimeOffset asOf,
        CancellationToken cancellationToken) => throw new NotSupportedException();
}
