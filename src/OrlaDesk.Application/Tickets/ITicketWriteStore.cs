using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public interface ITicketWriteStore
{
    Task AddAsync(Ticket ticket, CancellationToken cancellationToken);
}
