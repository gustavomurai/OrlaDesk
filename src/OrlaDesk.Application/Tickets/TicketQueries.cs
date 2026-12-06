namespace OrlaDesk.Application.Tickets;

public sealed record TicketReadResult<T>(bool IsAuthorized, T? Value) where T : class;

public sealed class TicketQueries(ITicketAccessContextProvider accessProvider, ITicketReadStore store, TimeProvider? clock = null)
{
    public async Task<TicketReadResult<TicketPage>> ListAsync(
        TicketPageRequest page, CancellationToken cancellationToken, TicketSearch? search = null)
    {
        var access = GetAuthorizedContext();
        if (access is null)
        {
            return new(false, null);
        }

        return new(true, await store.ListAsync(access, page, search ?? TicketSearch.Empty,
            (clock ?? TimeProvider.System).GetUtcNow(), cancellationToken));
    }

    public async Task<TicketReadResult<TicketDetails>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        if (access is null)
        {
            return new(false, null);
        }

        return new(true, await store.FindAsync(access, id, (clock ?? TimeProvider.System).GetUtcNow(), cancellationToken));
    }

    public async Task<TicketReadResult<TicketIndicators>> IndicatorsAsync(TicketSearch search, CancellationToken cancellationToken)
    {
        var access = GetAuthorizedContext();
        return access is null ? new(false, null) : new(true, await store.IndicatorsAsync(access, search,
            (clock ?? TimeProvider.System).GetUtcNow(), cancellationToken));
    }

    private TicketAccessContext? GetAuthorizedContext()
    {
        var access = accessProvider.GetCurrent();
        return access is { ReadScope: TicketReadScope.OwnTickets or TicketReadScope.AllTickets }
            && access.UserId != Guid.Empty ? access : null;
    }
}
