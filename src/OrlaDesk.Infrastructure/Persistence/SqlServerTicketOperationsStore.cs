using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class SqlServerTicketOperationsStore(OrlaDeskDbContext database) : ITicketOperationsStore
{
    private IQueryable<Guid> EligibleUsers() =>
        (from user in database.Users
         join membership in database.UserRoles on user.Id equals membership.UserId
         join role in database.Roles on membership.RoleId equals role.Id
         where user.EmailConfirmed && (role.Name == IdentityRoles.Agent || role.Name == IdentityRoles.Admin)
         select user.Id).Distinct();

    public async Task<IReadOnlyList<TicketAssignee>> ListAssigneesAsync(TicketPageRequest page, CancellationToken cancellationToken)
    {
        var ids = await EligibleUsers().OrderBy(id => id).Skip(page.Offset).Take(page.PageSize).ToListAsync(cancellationToken);
        return ids.Select(id => new TicketAssignee(id, TicketSupportIdentity.Label(id))).ToList();
    }

    public async Task<TicketOperationStatus> UpdateAsync(TicketAccessContext access, Guid ticketId,
        TicketOperation operation, DateTimeOffset changedAt, CancellationToken cancellationToken)
    {
        if (access.ReadScope != TicketReadScope.AllTickets || access.UserId == Guid.Empty)
            return TicketOperationStatus.Forbidden;
        try
        {
            // Hold eligibility reads through commit; comments use the same parent read-lock discipline.
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            var ticket = await database.Tickets.SingleOrDefaultAsync(ticket => ticket.Id == ticketId, cancellationToken);
            if (ticket is null) return TicketOperationStatus.NotFound;
            if (operation.Kind == TicketOperationKind.Assignee && operation.AssigneeId is Guid assignee
                && !await EligibleUsers().ContainsAsync(assignee, cancellationToken)) return TicketOperationStatus.Invalid;
            try
            {
                switch (operation.Kind)
                {
                    case TicketOperationKind.Assignee:
                        ticket.ChangeAssignee(operation.AssigneeId, changedAt, access.UserId);
                        break;
                    case TicketOperationKind.Priority when operation.Priority is { } priority:
                        ticket.ChangePriority(priority, changedAt, access.UserId);
                        break;
                    case TicketOperationKind.Status when operation.Status is { } status:
                        ticket.ChangeStatus(status, changedAt, access.UserId);
                        break;
                    default: return TicketOperationStatus.Invalid;
                }
            }
            catch (ArgumentException) { return TicketOperationStatus.Invalid; }
            catch (InvalidOperationException) { return TicketOperationStatus.InvalidTransition; }

            // RowVersion and the unique history sequence reject competing writes. Both changes are atomic.
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TicketOperationStatus.Updated;
        }
        catch (DbUpdateConcurrencyException) { return TicketOperationStatus.Conflict; }
        catch (DbUpdateException error) when (IsWriteConflict(error.InnerException)) { return TicketOperationStatus.Conflict; }
        catch (SqlException error) when (IsWriteConflict(error)) { return TicketOperationStatus.Conflict; }
    }

    private static bool IsWriteConflict(Exception? error) => error is SqlException sql &&
        (sql.Number == 1205 || (sql.Number is 2601 or 2627 &&
            sql.Message.Contains("IX_TicketHistoryEntries_TicketId_Sequence", StringComparison.Ordinal)));

    public async Task<TicketHistoryPage?> HistoryAsync(TicketAccessContext access, Guid ticketId, TicketPageRequest page,
        CancellationToken cancellationToken)
    {
        var tickets = database.Tickets.AsNoTracking().VisibleTo(access).Where(ticket => ticket.Id == ticketId);
        if (!await tickets.AnyAsync(cancellationToken)) return null;
        var history = from entry in database.TicketHistoryEntries.AsNoTracking()
                      join ticket in tickets on entry.TicketId equals ticket.Id
                      select entry;
        var count = await history.CountAsync(cancellationToken);
        var entries = await history.OrderBy(entry => entry.Sequence).Skip(page.Offset).Take(page.PageSize).ToListAsync(cancellationToken);
        TicketHistoryPerson? Person(Guid? id) => id is Guid value
            ? new(TicketSupportIdentity.Label(value), value == access.UserId) : null;
        return new(entries.Select(entry => new TicketHistoryDetails(entry.Id, entry.Sequence, entry.Kind, entry.ChangedAt,
            Person(entry.ActorId), entry.Kind == TicketHistoryKind.StatusChanged ? entry.PreviousStatus : null,
            entry.Kind == TicketHistoryKind.StatusChanged ? entry.NewStatus : null, entry.PreviousPriority, entry.NewPriority,
            Person(entry.PreviousAssigneeId), Person(entry.NewAssigneeId))).ToList(), page.Page, page.PageSize, count);
    }
}
