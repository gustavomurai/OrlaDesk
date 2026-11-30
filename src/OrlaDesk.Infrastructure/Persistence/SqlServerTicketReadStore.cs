using Microsoft.EntityFrameworkCore;
using OrlaDesk.Application.Tickets;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class SqlServerTicketReadStore(OrlaDeskDbContext database) : ITicketReadStore
{
    public async Task<TicketPage> ListAsync(
        TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken)
    {
        var visibleTickets = database.Tickets.AsNoTracking().VisibleTo(access);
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
        database.Tickets.AsNoTracking().VisibleTo(access)
            .Where(ticket => ticket.Id == id)
            .Select(ticket => new TicketDetails(
                ticket.Id, ticket.Title, ticket.Description, ticket.Priority, ticket.Status,
                ticket.CreatedAt, ticket.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
}
