using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public enum TicketAssignmentFilter { Any, Unassigned, Assigned, Mine }
public sealed record TicketSearch(string? Search, TicketStatus? Status, TicketPriority? Priority, TicketAssignmentFilter Assignment)
{
    public static TicketSearch Empty { get; } = new(null, null, null, TicketAssignmentFilter.Any);
    public static TicketSearch? TryCreate(string? search, TicketStatus? status, TicketPriority? priority, TicketAssignmentFilter assignment)
    {
        search = search?.Trim();
        return search?.Length > Ticket.TitleMaxLength || (status is { } s && !Enum.IsDefined(s))
            || (priority is { } p && !Enum.IsDefined(p)) || !Enum.IsDefined(assignment)
            ? null : new(string.IsNullOrEmpty(search) ? null : search, status, priority, assignment);
    }
}

public sealed record TicketSlaView(string State, bool IsPaused, bool? IsBreached, bool IsAtRisk,
    double? TargetBusinessMinutes, double? ConsumedBusinessMinutes, double? RemainingBusinessMinutes,
    double? OverdueBusinessMinutes, DateTimeOffset? EstimatedDueAt, DateTimeOffset AsOf, string TimeZone, string? UnknownReason)
{
    public static TicketSlaView From(SlaResult result) => new(result.State, result.IsPaused, result.IsBreached,
        result.IsAtRisk, result.Target?.TotalMinutes, result.Consumed?.TotalMinutes, result.Remaining?.TotalMinutes,
        result.Overdue?.TotalMinutes, result.EstimatedDueAt, result.AsOf, BusinessCalendar.TimeZoneId, result.UnknownReason);
}

public sealed record TicketIndicators(int Open, int Unassigned, int AtRisk, int Overdue, int UnknownSla,
    DateTimeOffset AsOf, string TimeZone);

public sealed class TicketQueryCapacityException : Exception;
