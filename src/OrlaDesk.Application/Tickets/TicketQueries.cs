namespace OrlaDesk.Application.Tickets;

public sealed record TicketReadResult<T>(bool IsAuthorized, T? Value) where T : class;

public sealed class TicketQueries(ITicketAccessContextProvider accessProvider, ITicketReadStore store)
{
    public async Task<TicketReadResult<TicketPage>> ListAsync(
        TicketPageRequest page, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        if (access is null)
        {
            return new(false, null);
        }

        return new(true, await store.ListAsync(access, page, cancellationToken));
    }

    public async Task<TicketReadResult<TicketDetails>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        if (access is null)
        {
            return new(false, null);
        }

        return new(true, await store.FindAsync(access, id, cancellationToken));
    }

    private TicketAccessContext? GetAuthorizedContext()
    {
        var access = accessProvider.GetCurrent();
        return access is { ReadScope: TicketReadScope.OwnTickets or TicketReadScope.AllTickets }
            && access.UserId != Guid.Empty ? access : null;
    }
}
