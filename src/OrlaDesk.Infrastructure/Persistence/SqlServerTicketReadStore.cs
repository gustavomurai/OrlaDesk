using Microsoft.EntityFrameworkCore;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class SqlServerTicketReadStore(OrlaDeskDbContext database, int maxReplayRows = 50_000) : ITicketReadStore
{
    private static readonly BusinessCalendar Calendar = new();
    private readonly int _replayLimit = maxReplayRows is > 0 and < int.MaxValue
        ? maxReplayRows : throw new ArgumentOutOfRangeException(nameof(maxReplayRows));

    private IQueryable<Ticket> Filter(TicketAccessContext access, TicketSearch search)
    {
        var tickets = database.Tickets.AsNoTracking().VisibleTo(access);
        if (search.Search is { } text) tickets = tickets.Where(ticket => ticket.Title.Contains(text));
        if (search.Status is { } status) tickets = tickets.Where(ticket => ticket.Status == status);
        if (search.Priority is { } priority) tickets = tickets.Where(ticket => ticket.Priority == priority);
        return search.Assignment switch
        {
            TicketAssignmentFilter.Unassigned => tickets.Where(ticket => ticket.AssigneeId == null),
            TicketAssignmentFilter.Assigned => tickets.Where(ticket => ticket.AssigneeId != null),
            TicketAssignmentFilter.Mine => tickets.Where(ticket => ticket.AssigneeId == access.UserId),
            _ => tickets
        };
    }

    public Task<TicketPage> ListAsync(TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken) =>
        ListAsync(access, page, TicketSearch.Empty, TimeProvider.System.GetUtcNow(), cancellationToken);

    public async Task<TicketPage> ListAsync(TicketAccessContext access, TicketPageRequest page, TicketSearch search,
        DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var tickets = Filter(access, search);
        var count = await tickets.CountAsync(cancellationToken);
        if (page.Offset >= count) return new([], page.Page, page.PageSize, count);
        var rows = await tickets.OrderByDescending(ticket => ticket.CreatedAt).ThenByDescending(ticket => ticket.Id)
            .Skip(page.Offset).Take(page.PageSize)
            .Select(ticket => new ReadRow(ticket.Id, ticket.Title, "", ticket.Priority, ticket.Status,
                ticket.CreatedAt, ticket.UpdatedAt, ticket.AssigneeId, EF.Property<long>(ticket, "_lastHistorySequence")))
            .ToListAsync(cancellationToken);
        var sla = await CalculatePageAsync(access, rows, asOf, cancellationToken);
        return new(rows.Select(row => new TicketListItem(row.Id, row.Title, row.Priority, row.Status,
            row.CreatedAt, row.UpdatedAt, Assignee(row.AssigneeId, access.UserId), sla[row.Id])).ToList(),
            page.Page, page.PageSize, count);
    }

    public Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, CancellationToken cancellationToken) =>
        FindAsync(access, id, TimeProvider.System.GetUtcNow(), cancellationToken);

    public Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var query = database.Tickets.AsNoTracking().VisibleTo(access).Where(ticket => ticket.Id == id);
        return FindCoreAsync(query, access, asOf, cancellationToken);
    }

    private async Task<TicketDetails?> FindCoreAsync(IQueryable<Ticket> query, TicketAccessContext access,
        DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var row = await query.Select(ticket => new ReadRow(ticket.Id, ticket.Title, ticket.Description, ticket.Priority,
            ticket.Status, ticket.CreatedAt, ticket.UpdatedAt, ticket.AssigneeId,
            EF.Property<long>(ticket, "_lastHistorySequence"))).SingleOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        var sla = await CalculatePageAsync(access, [row], asOf, cancellationToken);
        return new(row.Id, row.Title, row.Description, row.Priority, row.Status, row.CreatedAt, row.UpdatedAt,
            Assignee(row.AssigneeId, access.UserId), sla[row.Id]);
    }

    private async Task<Dictionary<Guid, TicketSlaView>> CalculatePageAsync(TicketAccessContext access,
        List<ReadRow> rows, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToArray();
        var calculators = rows.ToDictionary(row => row.Id, row => new ResolutionSla(
            new(row.CreatedAt, row.UpdatedAt, row.Priority, row.Status, row.HistoryCount), asOf, Calendar));
        var events = from entry in database.TicketHistoryEntries.AsNoTracking()
                     join ticket in database.Tickets.AsNoTracking().VisibleTo(access) on entry.TicketId equals ticket.Id
                     where ids.Contains(ticket.Id)
                     orderby entry.TicketId, entry.Sequence
                     select new { entry.TicketId, Event = new SlaEvent(entry.Sequence, entry.Kind, entry.ChangedAt,
                         entry.PreviousStatus, entry.NewStatus, entry.PreviousPriority, entry.NewPriority) };
        var read = 0;
        await foreach (var entry in events.Take(_replayLimit + 1).AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            if (++read > _replayLimit) throw new TicketQueryCapacityException();
            calculators[entry.TicketId].Apply(entry.Event);
        }
        return calculators.ToDictionary(pair => pair.Key, pair => TicketSlaView.From(pair.Value.Finish()));
    }

    public async Task<TicketIndicators> IndicatorsAsync(TicketAccessContext access, TicketSearch search,
        DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        // One ordered stream for the authorized open queue; retain only one ticket's replay state.
        var rows = from ticket in Filter(access, search).Where(ticket => ticket.Status != TicketStatus.Resolved)
                   join history in database.TicketHistoryEntries.AsNoTracking() on ticket.Id equals history.TicketId into entries
                   from entry in entries.DefaultIfEmpty()
                   orderby ticket.Id, entry.Sequence
                   select new IndicatorRow(ticket.Id, ticket.CreatedAt, ticket.UpdatedAt, ticket.Priority, ticket.Status,
                       EF.Property<long>(ticket, "_lastHistorySequence"), ticket.AssigneeId == null,
                       entry == null ? null : new SlaEvent(entry.Sequence, entry.Kind, entry.ChangedAt,
                           entry.PreviousStatus, entry.NewStatus, entry.PreviousPriority, entry.NewPriority));
        var open = 0; var unassigned = 0; var atRisk = 0; var overdue = 0; var unknown = 0;
        Guid? current = null;
        ResolutionSla? calculator = null;
        void CountSla()
        {
            if (calculator is null) return;
            var result = calculator.Finish();
            if (result.IsAtRisk) atRisk++;
            if (result.IsBreached == true) overdue++;
            if (result.State == "unknown") unknown++;
        }
        var read = 0;
        await foreach (var row in rows.Take(_replayLimit + 1).AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            if (++read > _replayLimit) throw new TicketQueryCapacityException();
            if (current != row.Id)
            {
                CountSla();
                current = row.Id;
                open++;
                if (row.Unassigned) unassigned++;
                calculator = new(new(row.CreatedAt, row.UpdatedAt, row.Priority, row.Status, row.HistoryCount), asOf, Calendar);
            }
            if (row.Event is { } entry) calculator!.Apply(entry);
        }
        CountSla();
        return new(open, unassigned, atRisk, overdue, unknown, asOf.ToUniversalTime(), BusinessCalendar.TimeZoneId);
    }

    private static TicketHistoryPerson? Assignee(Guid? id, Guid currentUser) => id is Guid value
        ? new(TicketSupportIdentity.Label(value), value == currentUser) : null;
    private sealed record ReadRow(Guid Id, string Title, string Description, TicketPriority Priority, TicketStatus Status,
        DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid? AssigneeId, long HistoryCount);
    private sealed record IndicatorRow(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
        TicketPriority Priority, TicketStatus Status, long HistoryCount, bool Unassigned, SlaEvent? Event);
}
