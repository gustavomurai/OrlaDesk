namespace OrlaDesk.Domain.Tickets;

public sealed class Ticket
{
    private readonly List<TicketHistoryEntry> _history = [];

    public Ticket(
        string title,
        string description,
        TicketPriority priority,
        Guid requesterId,
        DateTimeOffset createdAt,
        Guid? assigneeId = null)
    {
        TicketText.Validate(title, 5, 150, nameof(title));
        TicketText.Validate(description, 10, 4000, nameof(description));
        ArgumentOutOfRangeException.ThrowIfEqual(requesterId, Guid.Empty);
        if (assigneeId == Guid.Empty)
        {
            throw new ArgumentOutOfRangeException(nameof(assigneeId), "An assignee ID, when present, must be non-empty.");
        }

        if (!Enum.IsDefined(priority))
        {
            throw new ArgumentOutOfRangeException(nameof(priority), "Ticket priority is undefined.");
        }

        Id = Guid.NewGuid();
        Title = title;
        Description = description;
        Priority = priority;
        RequesterId = requesterId;
        AssigneeId = assigneeId;
        Status = TicketStatus.Open;
        CreatedAt = createdAt.ToUniversalTime();
        UpdatedAt = CreatedAt;
        History = _history.AsReadOnly();
    }

    public Guid Id { get; }
    public string Title { get; }
    public string Description { get; }
    public TicketPriority Priority { get; }
    public Guid RequesterId { get; }
    public Guid? AssigneeId { get; }
    public TicketStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyList<TicketHistoryEntry> History { get; }

    public void ChangeStatus(TicketStatus nextStatus, DateTimeOffset changedAt)
    {
        if (!Enum.IsDefined(nextStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(nextStatus), "Ticket status is undefined.");
        }

        var isAllowed = (Status, nextStatus) switch
        {
            (TicketStatus.Open, TicketStatus.InProgress) => true,
            (TicketStatus.InProgress, TicketStatus.WaitingForCustomer or TicketStatus.Resolved) => true,
            (TicketStatus.WaitingForCustomer, TicketStatus.InProgress) => true,
            _ => false
        };

        if (!isAllowed)
        {
            throw new InvalidOperationException($"A ticket cannot transition from {Status} to {nextStatus}.");
        }

        var changedAtUtc = changedAt.ToUniversalTime();
        if (changedAtUtc < UpdatedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(changedAt), "A status change cannot predate the last update.");
        }

        _history.Add(new TicketHistoryEntry(Id, Status, nextStatus, changedAtUtc));
        Status = nextStatus;
        UpdatedAt = changedAtUtc;
    }
}
