namespace OrlaDesk.Domain.Tickets;

public sealed class TicketHistoryEntry
{
    private TicketHistoryEntry()
    {
    }

    internal TicketHistoryEntry(
        Guid ticketId, long sequence, TicketStatus previousStatus, TicketStatus newStatus, DateTimeOffset changedAt)
    {
        Id = Guid.NewGuid();
        TicketId = ticketId;
        Sequence = sequence;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedAt = changedAt;
    }

    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public long Sequence { get; private set; }
    public TicketStatus PreviousStatus { get; private set; }
    public TicketStatus NewStatus { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }
}
