using System.Data.Common;
using System.Data.SqlTypes;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace OrlaDesk.IntegrationTests.Persistence;

[Trait("Category", "SqlServerPhysical")]
[Collection(SqlServerPhysicalCollection.Name)]
public sealed class TicketCommentSqlServerTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset PostedAt = OpenedAt.AddMinutes(2);
    private static readonly DateTimeOffset ResolvedAt = OpenedAt.AddMinutes(3);
    private const string Text = " Registro fictício de atendimento. ";

    [SqlServerFact]
    public async Task CommentReadPaginatesTiesAndInsertionPreservesTheTicketAndHistory()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var (ticketId, requesterId, historyEntryId, originalVersion) = await SeedInProgressTicketAsync(database);
        var access = new TicketAccessContext(requesterId, TicketReadScope.OwnTickets);
        var comments = new[]
        {
            new TicketComment(ticketId, requesterId, Text, PostedAt),
            new TicketComment(ticketId, requesterId, Text, PostedAt.AddSeconds(-1)),
            new TicketComment(ticketId, requesterId, Text, PostedAt),
            new TicketComment(ticketId, requesterId, Text, PostedAt.AddSeconds(1)),
            new TicketComment(ticketId, requesterId, Text, PostedAt)
        };
        await using (var write = database.CreateContext())
        {
            var store = new SqlServerTicketCommentStore(write);
            foreach (var comment in comments)
            {
                Assert.Equal(TicketCommentCreationStatus.Created, (await store.AddAsync(
                    access, comment, CancellationToken.None)).Status);
            }
        }

        await using var check = database.CreateContext();
        var read = new SqlServerTicketCommentStore(check);
        var expectedOrder = comments.OrderBy(comment => comment.CreatedAt).ThenBy(comment => new SqlGuid(comment.Id))
            .Select(comment => comment.Id);
        var actualOrder = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            var result = await read.ListAsync(access, ticketId, TicketPageRequest.TryCreate(page, 2)!, CancellationToken.None);
            Assert.NotNull(result);
            Assert.Equal(comments.Length, result.TotalCount);
            Assert.Equal(Math.Clamp(comments.Length - (page - 1) * 2, 0, 2), result.Items.Count);
            actualOrder.AddRange(result.Items.Select(comment => comment.Id));
        }

        Assert.Equal(expectedOrder, actualOrder);
        var stored = await check.TicketComments.AsNoTracking().ToListAsync();
        Assert.Equal(comments.Length, stored.Count);
        Assert.All(stored, comment =>
        {
            var original = Assert.Single(comments, candidate => candidate.Id == comment.Id);
            Assert.Equal(ticketId, comment.TicketId);
            Assert.Equal(requesterId, comment.AuthorId);
            Assert.Equal(Text, comment.Body);
            Assert.True(original.CreatedAt.EqualsExact(comment.CreatedAt));
        });
        var ticket = await check.Tickets.SingleAsync();
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.True(OpenedAt.AddMinutes(1).EqualsExact(ticket.UpdatedAt));
        Assert.Equal(originalVersion, RowVersion(check, ticket));
        Assert.Equal(historyEntryId, (await check.TicketHistoryEntries.SingleAsync()).Id);
    }

    [SqlServerFact]
    public async Task CommittedResolutionWinsWhenItBlocksTheCommentRead()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token = deadline.Token;
        var (ticketId, requesterId, _, _) = await SeedInProgressTicketAsync(database);
        var access = new TicketAccessContext(requesterId, TicketReadScope.OwnTickets);
        await using var resolver = database.CreateContext();
        await using var writer = database.CreateContext();
        await using var observer = database.CreateContext();
        var resolverSession = await OpenSessionAsync(resolver, token);
        var writerSession = await OpenSessionAsync(writer, token);
        await using var resolution = await resolver.Database.BeginTransactionAsync(token);
        var ticket = await resolver.Tickets.SingleAsync(token);
        ticket.ChangeStatus(TicketStatus.Resolved, ResolvedAt);
        await resolver.SaveChangesAsync(token);

        var posting = new SqlServerTicketCommentStore(writer).AddAsync(
            access, new TicketComment(ticketId, requesterId, Text, PostedAt), token);
        try
        {
            await WaitForBlockAsync(observer, writerSession, resolverSession, posting, token);
            await resolution.CommitAsync(token);
        }
        catch
        {
            await resolution.RollbackAsync(CancellationToken.None);
            await ((Task)posting).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw;
        }

        Assert.Equal(TicketCommentCreationStatus.Resolved, (await posting).Status);
        await using var check = database.CreateContext();
        Assert.False(await check.TicketComments.AnyAsync(token));
        Assert.Equal(TicketStatus.Resolved, (await check.Tickets.SingleAsync(token)).Status);
        Assert.Equal(2, await check.TicketHistoryEntries.CountAsync(token));
    }

    [SqlServerFact]
    public async Task ConfirmedCommentPersistsWhileResolutionWaitsOnTheParentRead()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token = deadline.Token;
        var (ticketId, requesterId, _, _) = await SeedInProgressTicketAsync(database);
        var access = new TicketAccessContext(requesterId, TicketReadScope.OwnTickets);
        var beforeInsert = new PauseCommentSave();
        await using var writer = database.CreateContext(beforeInsert);
        await using var resolver = database.CreateContext();
        await using var observer = database.CreateContext();
        var writerSession = await OpenSessionAsync(writer, token);
        var resolverSession = await OpenSessionAsync(resolver, token);
        var ticket = await resolver.Tickets.SingleAsync(token);
        var comment = new TicketComment(ticketId, requesterId, Text, PostedAt);
        var posting = new SqlServerTicketCommentStore(writer).AddAsync(access, comment, token);
        Task? resolving = null;
        try
        {
            await beforeInsert.Reached.Task.WaitAsync(token);
            ticket.ChangeStatus(TicketStatus.Resolved, ResolvedAt);
            resolving = resolver.SaveChangesAsync(token);
            await WaitForBlockAsync(observer, resolverSession, writerSession, resolving, token);
        }
        finally
        {
            beforeInsert.Release.TrySetResult();
            await ((Task)posting).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (resolving is not null)
            {
                await resolving.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        Assert.Equal(TicketCommentCreationStatus.Created, (await posting).Status);
        await resolving!;
        await using var check = database.CreateContext();
        Assert.Equal(comment.Id, (await check.TicketComments.SingleAsync(token)).Id);
        Assert.Equal(TicketStatus.Resolved, (await check.Tickets.SingleAsync(token)).Status);
        Assert.Equal(2, await check.TicketHistoryEntries.CountAsync(token));
    }

    [SqlServerFact]
    public async Task FailedCommitRollsBackTheCommentAfterItsInsert()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var (ticketId, requesterId, historyEntryId, originalVersion) = await SeedInProgressTicketAsync(database);
        var access = new TicketAccessContext(requesterId, TicketReadScope.OwnTickets);
        var failure = new FailCommentCommit();
        await using (var writer = database.CreateContext(failure))
        {
            var store = new SqlServerTicketCommentStore(writer);
            await Assert.ThrowsAsync<CommentCommitException>(() =>
                store.AddAsync(access, new TicketComment(ticketId, requesterId, Text, PostedAt), CancellationToken.None));
        }

        Assert.True(failure.InsertCompleted);
        await using var check = database.CreateContext();
        Assert.False(await check.TicketComments.AnyAsync());
        var ticket = await check.Tickets.SingleAsync();
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.True(OpenedAt.AddMinutes(1).EqualsExact(ticket.UpdatedAt));
        Assert.Equal(originalVersion, RowVersion(check, ticket));
        Assert.Equal(historyEntryId, (await check.TicketHistoryEntries.SingleAsync()).Id);
    }

    private static async Task<(Guid TicketId, Guid RequesterId, Guid HistoryId, byte[] Version)> SeedInProgressTicketAsync(
        SqlServerTestDatabase database)
    {
        await using var context = database.CreateContext();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), Email = "comment-owner@example.invalid", NormalizedEmail = "COMMENT-OWNER@EXAMPLE.INVALID"
        };
        var ticket = new Ticket("Demo ticket", "A fictitious request for support.", TicketPriority.Medium, user.Id, OpenedAt);
        ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt.AddMinutes(1));
        context.Users.Add(user);
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();
        return (ticket.Id, user.Id, Assert.Single(ticket.History).Id, RowVersion(context, ticket));
    }

    private static byte[] RowVersion(OrlaDeskDbContext context, Ticket ticket) =>
        context.Entry(ticket).Property<byte[]>("RowVersion").CurrentValue!;

    private static async Task<int> OpenSessionAsync(OrlaDeskDbContext context, CancellationToken token)
    {
        await context.Database.OpenConnectionAsync(token);
        return ((SqlConnection)context.Database.GetDbConnection()).ServerProcessId;
    }

    private static async Task WaitForBlockAsync(
        OrlaDeskDbContext observer, int waitingSession, int blockingSession, Task operation, CancellationToken token)
    {
        while (!operation.IsCompleted)
        {
            var blocked = await observer.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value] FROM sys.dm_exec_requests
                WHERE session_id = {waitingSession} AND blocking_session_id = {blockingSession}
                """).SingleAsync(token);
            if (blocked == 1)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), token);
        }

        await operation;
        Assert.Fail("The database operation completed without waiting for the competing transaction.");
    }

    private sealed class PauseCommentSave : SaveChangesInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Reached.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class CommentCommitException : Exception;

    private sealed class FailCommentCommit : DbTransactionInterceptor
    {
        public bool InsertCompleted { get; private set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            InsertCompleted = eventData.Context!.ChangeTracker.Entries<TicketComment>()
                .Any(entry => entry.State == EntityState.Unchanged);
            throw new CommentCommitException();
        }
    }
}
