namespace OrlaDesk.Domain.Tickets;

public sealed record SlaTicket(DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, TicketPriority Priority,
    TicketStatus Status, long HistoryCount);
public sealed record SlaEvent(long Sequence, TicketHistoryKind Kind, DateTimeOffset ChangedAt,
    TicketStatus PreviousStatus, TicketStatus NewStatus, TicketPriority? PreviousPriority, TicketPriority? NewPriority);
public sealed record SlaResult(string State, bool IsPaused, bool? IsBreached, bool IsAtRisk,
    TimeSpan? Target, TimeSpan? Consumed, TimeSpan? Remaining, TimeSpan? Overdue,
    DateTimeOffset? EstimatedDueAt, DateTimeOffset AsOf, string? UnknownReason);

// Constant-size replay: no collection of events is retained, even for long histories.
public sealed class ResolutionSla(SlaTicket ticket, DateTimeOffset asOf, BusinessCalendar calendar)
{
    private static readonly TimeSpan[] Goals = [TimeSpan.FromHours(24), TimeSpan.FromHours(16), TimeSpan.FromHours(8), TimeSpan.FromHours(4)];
    private readonly DateTimeOffset?[] _crossings = new DateTimeOffset?[4];
    private DateTimeOffset _lastAt = ticket.CreatedAt;
    private TimeSpan _consumed;
    private TicketStatus _status = TicketStatus.Open;
    private TicketPriority? _priority;
    private TicketPriority? _resolvedPriority;
    private long _sequence;
    private bool _invalid = ticket.CreatedAt > asOf || ticket.UpdatedAt < ticket.CreatedAt
        || ticket.UpdatedAt > asOf || ticket.HistoryCount < 0 || !Enum.IsDefined(ticket.Priority) || !Enum.IsDefined(ticket.Status);

    public void Apply(SlaEvent entry)
    {
        if (_invalid) return;
        if (entry.Sequence != _sequence + 1 || entry.ChangedAt < _lastAt || entry.ChangedAt > asOf
            || entry.PreviousStatus != _status || !Enum.IsDefined(entry.Kind)) { _invalid = true; return; }
        Advance(entry.ChangedAt);
        _sequence = entry.Sequence;
        switch (entry.Kind)
        {
            case TicketHistoryKind.StatusChanged:
                if (!Ticket.CanTransition(_status, entry.NewStatus)) { _invalid = true; return; }
                if (entry.NewStatus == TicketStatus.Resolved) _resolvedPriority = _priority;
                _status = entry.NewStatus;
                break;
            case TicketHistoryKind.PriorityChanged:
                if (entry.PreviousPriority is not { } previous || entry.NewPriority is not { } next
                    || !Enum.IsDefined(previous) || !Enum.IsDefined(next) || previous == next
                    || entry.NewStatus != _status) { _invalid = true; return; }
                if (_priority is null)
                {
                    _priority = previous;
                    // A first correction after resolution reveals the priority used at resolution.
                    if (_status == TicketStatus.Resolved) _resolvedPriority = previous;
                }
                if (_priority != previous) { _invalid = true; return; }
                _priority = next;
                break;
            case TicketHistoryKind.AssigneeChanged:
                if (entry.NewStatus != _status) _invalid = true;
                break;
        }
    }

    private void Advance(DateTimeOffset to)
    {
        if (_status is TicketStatus.Open or TicketStatus.InProgress)
        {
            var interval = calendar.Between(_lastAt, to);
            for (var index = 0; index < Goals.Length; index++)
                if (_crossings[index] is null && _consumed < Goals[index] && _consumed + interval >= Goals[index])
                    _crossings[index] = calendar.Add(_lastAt, Goals[index] - _consumed);
            _consumed += interval;
        }
        _lastAt = to;
    }

    public SlaResult Finish()
    {
        if (_invalid || _sequence != ticket.HistoryCount || _status != ticket.Status || _lastAt != ticket.UpdatedAt
            || (_priority is { } priority && priority != ticket.Priority))
            return new("unknown", ticket.Status == TicketStatus.WaitingForCustomer, null, false,
                null, null, null, null, null, asOf.ToUniversalTime(), "incomplete_or_inconsistent_history");
        var effectivePriority = _status == TicketStatus.Resolved ? _resolvedPriority ?? ticket.Priority : ticket.Priority;
        var goal = Goals[(int)effectivePriority];
        Advance(asOf);
        var paused = _status == TicketStatus.WaitingForCustomer;
        var resolved = _status == TicketStatus.Resolved;
        var breached = _consumed > goal;
        var remaining = _consumed < goal ? goal - _consumed : TimeSpan.Zero;
        var due = _crossings[(int)effectivePriority];
        if (due is null && !paused && !resolved) due = calendar.Add(asOf, remaining);
        var state = resolved ? (breached ? "resolvedLate" : "resolvedOnTime") : paused ? "paused" : "active";
        return new(state, paused, breached, !resolved && !paused && !breached && remaining <= TimeSpan.FromMinutes(60),
            goal, _consumed, remaining, breached ? _consumed - goal : TimeSpan.Zero, due,
            asOf.ToUniversalTime(), null);
    }
}
