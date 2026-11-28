namespace OrlaDesk.Domain.Tickets;

public sealed class TicketComment
{
    public const int BodyMaxLength = 2000;

    private TicketComment()
    {
    }

    public TicketComment(Guid ticketId, Guid authorId, string body, DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(ticketId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(authorId, Guid.Empty);
        TicketText.Validate(body, 1, BodyMaxLength, nameof(body));

        Id = Guid.NewGuid();
        TicketId = ticketId;
        AuthorId = authorId;
        Body = body;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public Guid AuthorId { get; private set; }
    public string Body { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
}
