using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Infrastructure.Persistence;

internal static class TicketVisibilityQuery
{
    internal static IQueryable<Ticket> VisibleTo(this IQueryable<Ticket> tickets, TicketAccessContext access) =>
        access.ReadScope switch
        {
            TicketReadScope.OwnTickets when access.UserId != Guid.Empty =>
                tickets.Where(ticket => ticket.RequesterId == access.UserId),
            TicketReadScope.AllTickets when access.UserId != Guid.Empty => tickets,
            _ => throw new ArgumentOutOfRangeException(nameof(access), "A valid ticket access context is required.")
        };
}
