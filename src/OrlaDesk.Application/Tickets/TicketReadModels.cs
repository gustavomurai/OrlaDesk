using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public sealed record TicketListItem(
    Guid Id, string Title, TicketPriority Priority, TicketStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, TicketHistoryPerson? Assignee = null, TicketSlaView? Sla = null);

public sealed record TicketDetails(
    Guid Id, string Title, string Description, TicketPriority Priority, TicketStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, TicketHistoryPerson? Assignee = null, TicketSlaView? Sla = null);

public sealed record TicketPage(
    IReadOnlyList<TicketListItem> Items, int Page, int PageSize, int TotalCount);
