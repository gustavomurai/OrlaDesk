namespace OrlaDesk.Domain.Tickets;

public sealed class TicketHistoryEntry
{
    private TicketHistoryEntry()
    {
    }

    internal TicketHistoryEntry(
        Guid ticketId, long sequence, TicketStatus previousStatus, TicketStatus newStatus, DateTimeOffset changedAt,
        Guid? actorId = null, TicketHistoryKind kind = TicketHistoryKind.StatusChanged,
        Guid? previousAssigneeId = null, Guid? newAssigneeId = null,
        TicketPriority? previousPriority = null, TicketPriority? newPriority = null)
    {
        Id = Guid.NewGuid();
        TicketId = ticketId;
        Sequence = sequence;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedAt = changedAt;
        ActorId = actorId;
        Kind = kind;
        PreviousAssigneeId = previousAssigneeId;
        NewAssigneeId = newAssigneeId;
        PreviousPriority = previousPriority;
        NewPriority = newPriority;
    }

    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public long Sequence { get; private set; }
    public TicketStatus PreviousStatus { get; private set; }
    public TicketStatus NewStatus { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }
    public Guid? ActorId { get; private set; }
    public TicketHistoryKind Kind { get; private set; }
    public Guid? PreviousAssigneeId { get; private set; }
    public Guid? NewAssigneeId { get; private set; }
    public TicketPriority? PreviousPriority { get; private set; }
    public TicketPriority? NewPriority { get; private set; }
}
