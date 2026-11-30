namespace OrlaDesk.Application.Tickets;

public enum TicketReadScope
{
    OwnTickets,
    AllTickets
}

public sealed record TicketAccessContext(Guid UserId, TicketReadScope ReadScope);
