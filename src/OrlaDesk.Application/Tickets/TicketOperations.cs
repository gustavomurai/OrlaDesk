using System.Security.Cryptography;
using System.Text;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public enum TicketOperationStatus { Updated, Forbidden, NotFound, Invalid, InvalidTransition, Conflict }
public enum TicketOperationKind { Assignee, Priority, Status }
public sealed record TicketOperation(TicketOperationKind Kind, Guid? AssigneeId = null,
    TicketPriority? Priority = null, TicketStatus? Status = null);
public sealed record TicketAssignee(Guid Id, string Label);
public sealed record TicketHistoryPerson(string Label, bool IsCurrentUser);
public sealed record TicketHistoryDetails(Guid Id, long Sequence, TicketHistoryKind Kind,
    DateTimeOffset ChangedAt, TicketHistoryPerson? Actor,
    TicketStatus? PreviousStatus, TicketStatus? NewStatus,
    TicketPriority? PreviousPriority, TicketPriority? NewPriority,
    TicketHistoryPerson? PreviousAssignee, TicketHistoryPerson? NewAssignee);
public sealed record TicketHistoryPage(IReadOnlyList<TicketHistoryDetails> Items, int Page, int PageSize, int TotalCount);

public static class TicketSupportIdentity
{
    public static string Label(Guid id) => "Atendimento " +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id.ToString("N"))))[..12];
}

public interface ITicketOperationsStore
{
    Task<TicketOperationStatus> UpdateAsync(TicketAccessContext access, Guid ticketId, TicketOperation operation,
        DateTimeOffset changedAt, CancellationToken cancellationToken);
    Task<IReadOnlyList<TicketAssignee>> ListAssigneesAsync(TicketPageRequest page, CancellationToken cancellationToken);
    Task<TicketHistoryPage?> HistoryAsync(TicketAccessContext access, Guid ticketId, TicketPageRequest page,
        CancellationToken cancellationToken);
}

public sealed class TicketOperations(ITicketAccessContextProvider accessProvider, ITicketOperationsStore store, TimeProvider clock)
{
    public async Task<TicketOperationStatus> UpdateAsync(Guid ticketId, TicketOperation operation, CancellationToken cancellationToken)
    {
        var access = accessProvider.GetCurrent();
        if (access is not { ReadScope: TicketReadScope.AllTickets } || access.UserId == Guid.Empty)
            return TicketOperationStatus.Forbidden;
        if (ticketId == Guid.Empty || !IsValid(operation)) return TicketOperationStatus.Invalid;
        cancellationToken.ThrowIfCancellationRequested();
        return await store.UpdateAsync(access, ticketId, operation, clock.GetUtcNow(), cancellationToken);
    }

    public async Task<TicketReadResult<IReadOnlyList<TicketAssignee>>> ListAssigneesAsync(
        TicketPageRequest page, CancellationToken cancellationToken)
    {
        var access = accessProvider.GetCurrent();
        return access is { ReadScope: TicketReadScope.AllTickets } && access.UserId != Guid.Empty
            ? new(true, await store.ListAssigneesAsync(page, cancellationToken)) : new(false, null);
    }

    public async Task<TicketReadResult<TicketHistoryPage>> HistoryAsync(Guid ticketId, TicketPageRequest page,
        CancellationToken cancellationToken)
    {
        var access = accessProvider.GetCurrent();
        return access is { ReadScope: TicketReadScope.OwnTickets or TicketReadScope.AllTickets } && access.UserId != Guid.Empty
            ? new(true, await store.HistoryAsync(access, ticketId, page, cancellationToken)) : new(false, null);
    }

    private static bool IsValid(TicketOperation operation) => operation.Kind switch
    {
        TicketOperationKind.Assignee => operation.AssigneeId != Guid.Empty && operation.Priority is null && operation.Status is null,
        TicketOperationKind.Priority => operation.Priority is { } priority && Enum.IsDefined(priority)
            && operation.AssigneeId is null && operation.Status is null,
        TicketOperationKind.Status => operation.Status is { } status && Enum.IsDefined(status)
            && operation.AssigneeId is null && operation.Priority is null,
        _ => false
    };
}
