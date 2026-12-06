using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Application.Tickets;

public sealed record TicketCreationResult(bool IsAuthorized, TicketDetails? Ticket, string? InvalidField);

public sealed class TicketCreation(
    ITicketCreationContextProvider contextProvider, ITicketWriteStore store, TimeProvider clock)
{
    public async Task<TicketCreationResult> CreateAsync(
        string title, string description, CancellationToken cancellationToken)
    {
        if (contextProvider.GetRequesterId() is not Guid requesterId || requesterId == Guid.Empty)
        {
            return new(false, null, null);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var createdAt = clock.GetUtcNow();
        Ticket ticket;
        try
        {
            ticket = new Ticket(title, description, TicketPriority.Medium, requesterId, createdAt);
        }
        catch (ArgumentException exception) when (exception.ParamName is nameof(title) or nameof(description))
        {
            return new(true, null, exception.ParamName);
        }

        await store.AddAsync(ticket, cancellationToken);
        return new(true, new TicketDetails(ticket.Id, ticket.Title, ticket.Description, ticket.Priority,
            ticket.Status, ticket.CreatedAt, ticket.UpdatedAt, null,
            TicketSlaView.From(new ResolutionSla(new(ticket.CreatedAt, ticket.UpdatedAt, ticket.Priority, ticket.Status, 0),
                createdAt, new BusinessCalendar()).Finish())), null);
    }
}
