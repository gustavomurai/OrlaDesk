using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.UnitTests.Tickets;

public sealed class TicketCommentTests
{
    private static readonly Guid TicketId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid AuthorId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset CommentedAt = new(2026, 11, 28, 9, 15, 0, TimeSpan.FromHours(-3));

    [Theory]
    [InlineData(1)]
    [InlineData(2000)]
    public void CommentPreservesItsDataAtInclusiveLimits(int bodyLength)
    {
        var body = new string('c', bodyLength);
        var comment = new TicketComment(TicketId, AuthorId, body, CommentedAt);

        Assert.NotEqual(Guid.Empty, comment.Id);
        Assert.Equal(TicketId, comment.TicketId);
        Assert.Equal(AuthorId, comment.AuthorId);
        Assert.Equal(body, comment.Body);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 12, 15, 0, TimeSpan.Zero), comment.CreatedAt);
        Assert.Equal(TimeSpan.Zero, comment.CreatedAt.Offset);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\u00a0 ")]
    public void RejectsMissingBody(string? body)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(
            () => new TicketComment(TicketId, AuthorId, body!, CommentedAt));
        Assert.Equal("body", exception.ParamName);
    }

    [Fact]
    public void RejectsBodyAboveTheLimit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            "body", () => new TicketComment(TicketId, AuthorId, new string('c', 2001), CommentedAt));
    }

    [Fact]
    public void BodyLimitCountsUtf16CodeUnits()
    {
        var body = string.Concat(Enumerable.Repeat("\U0001F680", 1000));
        Assert.Equal(body, new TicketComment(TicketId, AuthorId, body, CommentedAt).Body);
        Assert.Throws<ArgumentOutOfRangeException>("body",
            () => new TicketComment(TicketId, AuthorId, body + "x", CommentedAt));
    }

    [Fact]
    public void RejectsEmptyTicketOrAuthorIds()
    {
        const string body = "A falha persiste na demonstração.";
        Assert.Throws<ArgumentOutOfRangeException>(
            "ticketId", () => new TicketComment(Guid.Empty, AuthorId, body, CommentedAt));
        Assert.Throws<ArgumentOutOfRangeException>(
            "authorId", () => new TicketComment(TicketId, Guid.Empty, body, CommentedAt));
    }
}
