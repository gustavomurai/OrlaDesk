using System.Data;
using Microsoft.EntityFrameworkCore;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Infrastructure.Persistence;

public sealed class SqlServerTicketCommentStore(OrlaDeskDbContext database) : ITicketCommentStore
{
    public async Task<TicketCommentPage?> ListAsync(
        TicketAccessContext access, Guid ticketId, TicketPageRequest page, CancellationToken cancellationToken)
    {
        var tickets = database.Tickets.AsNoTracking().VisibleTo(access).Where(ticket => ticket.Id == ticketId);
        if (!await tickets.AnyAsync(cancellationToken))
        {
            return null;
        }

        var comments = QueryComments(tickets);
        var totalCount = await comments.CountAsync(cancellationToken);
        var items = page.Offset >= totalCount ? [] : await Project(comments
            .OrderBy(row => row.Comment.CreatedAt)
            .ThenBy(row => row.Comment.Id)
            .Skip(page.Offset)
            .Take(page.PageSize), access.UserId)
            .ToListAsync(cancellationToken);
        return new TicketCommentPage(items, page.Page, page.PageSize, totalCount);
    }

    public Task<TicketCommentDetails?> FindAsync(
        TicketAccessContext access, Guid ticketId, Guid commentId, CancellationToken cancellationToken) =>
        Project(QueryComments(database.Tickets.AsNoTracking().VisibleTo(access).Where(ticket => ticket.Id == ticketId))
            .Where(row => row.Comment.Id == commentId), access.UserId).SingleOrDefaultAsync(cancellationToken);

    public async Task<TicketCommentCreationResult> AddAsync(
        TicketAccessContext access, TicketComment comment, CancellationToken cancellationToken)
    {
        if (comment.AuthorId != access.UserId)
        {
            throw new ArgumentException("The comment author must be the authenticated user.", nameof(comment));
        }

        // Keep the read lock until commit so resolution cannot change the ticket before the insert.
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var ticket = await database.Tickets.AsNoTracking().VisibleTo(access)
            .SingleOrDefaultAsync(ticket => ticket.Id == comment.TicketId, cancellationToken);
        if (ticket is null)
        {
            return new(TicketCommentCreationStatus.NotFound);
        }

        if (!ticket.CanAcceptComments())
        {
            return new(TicketCommentCreationStatus.Resolved);
        }

        database.TicketComments.Add(comment);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(TicketCommentCreationStatus.Created, new TicketCommentDetails(
            comment.Id, comment.Body, comment.CreatedAt, new TicketCommentAuthor(
                true, comment.AuthorId == ticket.RequesterId ? TicketCommentAuthor.Requester : TicketCommentAuthor.Support)));
    }

    private IQueryable<CommentRow> QueryComments(IQueryable<Ticket> tickets) =>
        from ticket in tickets
        join comment in database.TicketComments.AsNoTracking() on ticket.Id equals comment.TicketId
        select new CommentRow { Comment = comment, RequesterId = ticket.RequesterId };

    private static IQueryable<TicketCommentDetails> Project(IQueryable<CommentRow> comments, Guid viewerId) =>
        comments.Select(row => new TicketCommentDetails(
            row.Comment.Id, row.Comment.Body, row.Comment.CreatedAt, new TicketCommentAuthor(
                row.Comment.AuthorId == viewerId,
                row.Comment.AuthorId == row.RequesterId ? TicketCommentAuthor.Requester : TicketCommentAuthor.Support)));

    private sealed class CommentRow
    {
        public required TicketComment Comment { get; init; }
        public Guid RequesterId { get; init; }
    }
}
