namespace OrlaDesk.Application.Tickets;

public sealed record TicketCommentAuthor(bool IsCurrentUser, string Type)
{
    public const string Requester = "requester";
    public const string Support = "support";
}

public sealed record TicketCommentDetails(Guid Id, string Body, DateTimeOffset CreatedAt, TicketCommentAuthor Author);

public sealed record TicketCommentPage(
    IReadOnlyList<TicketCommentDetails> Items, int Page, int PageSize, int TotalCount);

public enum TicketCommentCreationStatus
{
    Forbidden,
    InvalidBody,
    NotFound,
    Resolved,
    Created
}

public sealed record TicketCommentCreationResult(TicketCommentCreationStatus Status, TicketCommentDetails? Comment = null);
