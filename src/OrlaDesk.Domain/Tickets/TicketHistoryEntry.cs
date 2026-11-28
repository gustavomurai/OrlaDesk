namespace OrlaDesk.Domain.Tickets;

public sealed class TicketHistoryEntry
{
    internal TicketHistoryEntry(Guid ticketId, TicketStatus previousStatus, TicketStatus newStatus, DateTimeOffset changedAt)
    {
        Id = Guid.NewGuid();
        TicketId = ticketId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedAt = changedAt;
    }

    public Guid Id { get; }
    public Guid TicketId { get; }
    public TicketStatus PreviousStatus { get; }
    public TicketStatus NewStatus { get; }
    public DateTimeOffset ChangedAt { get; }
}
