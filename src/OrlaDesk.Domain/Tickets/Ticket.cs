namespace OrlaDesk.Domain.Tickets;

public sealed class Ticket
{
    public const int TitleMaxLength = 150;
    public const int DescriptionMaxLength = 4000;

    private readonly List<TicketHistoryEntry> _history = [];
    private long _lastHistorySequence;

    private Ticket()
    {
    }

    public Ticket(
        string title,
        string description,
        TicketPriority priority,
        Guid requesterId,
        DateTimeOffset createdAt,
        Guid? assigneeId = null)
    {
        TicketText.Validate(title, 5, TitleMaxLength, nameof(title));
        TicketText.Validate(description, 10, DescriptionMaxLength, nameof(description));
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
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public TicketPriority Priority { get; private set; }
    public Guid RequesterId { get; private set; }
    public Guid? AssigneeId { get; private set; }
    public TicketStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyList<TicketHistoryEntry> History => _history.OrderBy(entry => entry.Sequence).ToList().AsReadOnly();

    public bool CanAcceptComments() => Status != TicketStatus.Resolved;

    public void ChangeStatus(TicketStatus nextStatus, DateTimeOffset changedAt, Guid? actorId = null)
    {
        if (!Enum.IsDefined(nextStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(nextStatus), "Ticket status is undefined.");
        }

        if (!CanTransition(Status, nextStatus))
        {
            throw new InvalidOperationException($"A ticket cannot transition from {Status} to {nextStatus}.");
        }

        ValidateActor(actorId);
        var changedAtUtc = ValidateChangeTime(changedAt);
        var sequence = checked(_lastHistorySequence + 1);
        _history.Add(new TicketHistoryEntry(Id, sequence, Status, nextStatus, changedAtUtc, actorId));
        _lastHistorySequence = sequence;
        Status = nextStatus;
        UpdatedAt = changedAtUtc;
    }

    public void ChangeAssignee(Guid? assigneeId, DateTimeOffset changedAt, Guid actorId)
    {
        ValidateActor(actorId);
        if (assigneeId == Guid.Empty)
        {
            throw new ArgumentOutOfRangeException(nameof(assigneeId));
        }

        var utc = ValidateChangeTime(changedAt);
        if (AssigneeId == assigneeId) return;
        var sequence = checked(_lastHistorySequence + 1);
        _history.Add(new TicketHistoryEntry(Id, sequence, Status, Status, utc, actorId,
            TicketHistoryKind.AssigneeChanged, AssigneeId, assigneeId));
        _lastHistorySequence = sequence;
        AssigneeId = assigneeId;
        UpdatedAt = utc;
    }

    public void ChangePriority(TicketPriority priority, DateTimeOffset changedAt, Guid actorId)
    {
        ValidateActor(actorId);
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        var utc = ValidateChangeTime(changedAt);
        if (Priority == priority) return;
        var sequence = checked(_lastHistorySequence + 1);
        _history.Add(new TicketHistoryEntry(Id, sequence, Status, Status, utc, actorId,
            TicketHistoryKind.PriorityChanged, previousPriority: Priority, newPriority: priority));
        _lastHistorySequence = sequence;
        Priority = priority;
        UpdatedAt = utc;
    }

    private static void ValidateActor(Guid? actorId)
    {
        if (actorId == Guid.Empty) throw new ArgumentOutOfRangeException(nameof(actorId));
    }

    public static bool CanTransition(TicketStatus from, TicketStatus to) => (from, to) switch
    {
        (TicketStatus.Open, TicketStatus.InProgress) => true,
        (TicketStatus.InProgress, TicketStatus.WaitingForCustomer or TicketStatus.Resolved) => true,
        (TicketStatus.WaitingForCustomer, TicketStatus.InProgress) => true,
        _ => false
    };

    private DateTimeOffset ValidateChangeTime(DateTimeOffset changedAt)
    {
        var changedAtUtc = changedAt.ToUniversalTime();
        if (changedAtUtc < UpdatedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(changedAt), "A change cannot predate the last update.");
        }

        return changedAtUtc;
    }
}
