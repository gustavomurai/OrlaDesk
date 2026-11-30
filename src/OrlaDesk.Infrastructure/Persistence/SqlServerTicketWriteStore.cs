using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class SqlServerTicketWriteStore(OrlaDeskDbContext database) : ITicketWriteStore
{
    public async Task AddAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        database.Tickets.Add(ticket);
        await database.SaveChangesAsync(cancellationToken);
    }
}
