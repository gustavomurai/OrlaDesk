using Microsoft.EntityFrameworkCore;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class SqlServerTicketReadStore(OrlaDeskDbContext database) : ITicketReadStore
{
    public async Task<TicketPage> ListAsync(
        TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken)
    {
        var visibleTickets = VisibleTickets(access);
        var totalCount = await visibleTickets.CountAsync(cancellationToken);
        if (page.Offset >= totalCount)
        {
            return new TicketPage([], page.Page, page.PageSize, totalCount);
        }

        var items = await visibleTickets
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ThenByDescending(ticket => ticket.Id)
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(ticket => new TicketListItem(
                ticket.Id, ticket.Title, ticket.Priority, ticket.Status, ticket.CreatedAt, ticket.UpdatedAt))
            .ToListAsync(cancellationToken);

        return new TicketPage(items, page.Page, page.PageSize, totalCount);
    }

    public Task<TicketDetails?> FindAsync(TicketAccessContext access, Guid id, CancellationToken cancellationToken) =>
        VisibleTickets(access)
            .Where(ticket => ticket.Id == id)
            .Select(ticket => new TicketDetails(
                ticket.Id, ticket.Title, ticket.Description, ticket.Priority, ticket.Status,
                ticket.CreatedAt, ticket.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    private IQueryable<Ticket> VisibleTickets(TicketAccessContext access)
    {
        var tickets = database.Tickets.AsNoTracking();
        return access.ReadScope switch
        {
            TicketReadScope.OwnTickets when access.UserId != Guid.Empty =>
                tickets.Where(ticket => ticket.RequesterId == access.UserId),
            TicketReadScope.AllTickets when access.UserId != Guid.Empty => tickets,
            _ => throw new ArgumentOutOfRangeException(nameof(access), "A valid ticket access context is required.")
        };
    }
}
