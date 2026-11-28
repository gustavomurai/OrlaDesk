namespace OrlaDesk.Domain.Tickets;

public sealed class TicketComment
{
    public TicketComment(Guid ticketId, Guid authorId, string body, DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(ticketId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(authorId, Guid.Empty);
        TicketText.Validate(body, 1, 2000, nameof(body));

        Id = Guid.NewGuid();
        TicketId = ticketId;
        AuthorId = authorId;
        Body = body;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public Guid Id { get; }
    public Guid TicketId { get; }
    public Guid AuthorId { get; }
    public string Body { get; }
    public DateTimeOffset CreatedAt { get; }
}
