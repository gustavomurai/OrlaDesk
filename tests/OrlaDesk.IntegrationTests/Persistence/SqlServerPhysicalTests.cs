using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace OrlaDesk.IntegrationTests.Persistence;

[Trait("Category", "SqlServerPhysical")]
[Collection(SqlServerPhysicalCollection.Name)]
public sealed class SqlServerPhysicalTests(ITestOutputHelper output)
{
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Timestamp =
        new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero).AddTicks(1);

    [SqlServerFact]
    public async Task AppliesInitialMigrationToNewDatabase()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await using var db = database.CreateContext();

        Assert.Equal(database.Name, db.Database.GetDbConnection().Database);
        var autoClose = await db.Database.SqlQuery<bool>(
            $"SELECT is_auto_close_on AS [Value] FROM sys.databases WHERE name = DB_NAME()").SingleAsync();
        Assert.False(autoClose);
        Assert.Collection(await db.Database.GetAppliedMigrationsAsync(),
            migration => Assert.EndsWith("_InitialCreate", migration),
            migration => Assert.EndsWith("_AddIdentity", migration),
            migration => Assert.EndsWith("_AddTicketOperationsHistory", migration));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Tickets.ToListAsync());
        Assert.Empty(await db.TicketComments.ToListAsync());
        Assert.Empty(await db.TicketHistoryEntries.ToListAsync());
    }

    [SqlServerFact]
    public async Task RoundTripPreservesIdentitiesUtcHistorySequenceAndRowVersion()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.InProgress, Timestamp);
        ticket.ChangeStatus(TicketStatus.WaitingForCustomer, Timestamp);
        var expectedHistory = ticket.History.ToArray();
        var comment = new TicketComment(ticket.Id, UserId, "A falha ainda ocorre na demonstração.", Timestamp);
        byte[] originalVersion;
        Guid thirdHistoryId;

        await using (var write = database.CreateContext())
        {
            write.AddRange(NewTestUser(), ticket, comment);
            await write.SaveChangesAsync();
            originalVersion = VersionOf(write, ticket);
            Assert.Equal(8, originalVersion.Length);
        }

        await using (var update = database.CreateContext())
        {
            var loaded = await update.Tickets.SingleAsync(item => item.Id == ticket.Id);
            Assert.Empty(loaded.History);
            Assert.Equal(originalVersion, VersionOf(update, loaded));
            loaded.ChangeStatus(TicketStatus.InProgress, Timestamp);
            var newEntry = Assert.Single(loaded.History);
            Assert.Equal(3L, newEntry.Sequence);
            thirdHistoryId = newEntry.Id;
            await update.SaveChangesAsync();
            Assert.False(originalVersion.SequenceEqual(VersionOf(update, loaded)));
        }

        await using var read = database.CreateContext();
        var recovered = await read.Tickets.Include(item => item.History).SingleAsync();
        Assert.Equal(ticket.Id, recovered.Id);
        Assert.Equal(ticket.Title, recovered.Title);
        Assert.Equal(ticket.Description, recovered.Description);
        Assert.Equal(ticket.RequesterId, recovered.RequesterId);
        Assert.Null(recovered.AssigneeId);
        Assert.Equal(ticket.Priority, recovered.Priority);
        Assert.Equal(TicketStatus.InProgress, recovered.Status);
        Assert.True(Timestamp.EqualsExact(recovered.CreatedAt));
        Assert.True(Timestamp.EqualsExact(recovered.UpdatedAt));
        Assert.False(originalVersion.SequenceEqual(VersionOf(read, recovered)));
        Assert.Equal(new long[] { 1, 2, 3 }, recovered.History.Select(entry => entry.Sequence));
        Assert.Equal(new[] { expectedHistory[0].Id, expectedHistory[1].Id, thirdHistoryId },
            recovered.History.Select(entry => entry.Id));
        Assert.Equal(new[] { TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.InProgress },
            recovered.History.Select(entry => entry.NewStatus));
        Assert.All(recovered.History, entry =>
        {
            Assert.Equal(ticket.Id, entry.TicketId);
            Assert.True(Timestamp.EqualsExact(entry.ChangedAt));
        });

        var recoveredComment = await read.TicketComments.SingleAsync();
        Assert.Equal(comment.Id, recoveredComment.Id);
        Assert.Equal(ticket.Id, recoveredComment.TicketId);
        Assert.Equal(comment.AuthorId, recoveredComment.AuthorId);
        Assert.Equal(comment.Body, recoveredComment.Body);
        Assert.True(Timestamp.EqualsExact(recoveredComment.CreatedAt));
    }

    [SqlServerFact]
    public async Task RejectsOrphanCommentsAndHistoryAndProtectsParentsFromCascadeDelete()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var commentTicketId = await SeedOpenTicketAsync(database);
        var historyTicketId = await SeedOpenTicketAsync(database);
        var missingId = Guid.NewGuid();
        await using (var write = database.CreateContext())
        {
            var ticket = await write.Tickets.SingleAsync(item => item.Id == historyTicketId);
            ticket.ChangeStatus(TicketStatus.InProgress, Timestamp);
            write.Add(new TicketComment(commentTicketId, UserId, "Comentário fictício.", Timestamp));
            await write.SaveChangesAsync();

            await AssertSqlErrorAsync(write, 547, "FK_TicketComments_Tickets_TicketId", $"""
                UPDATE dbo.TicketComments SET TicketId = {missingId} WHERE TicketId = {commentTicketId}
                """);
            await AssertSqlErrorAsync(write, 547, "FK_TicketHistoryEntries_Tickets_TicketId", $"""
                UPDATE dbo.TicketHistoryEntries SET TicketId = {missingId} WHERE TicketId = {historyTicketId}
                """);
            await AssertSqlErrorAsync(write, 547, "FK_TicketComments_Tickets_TicketId", $"""
                DELETE FROM dbo.Tickets WHERE Id = {commentTicketId}
                """);
            await AssertSqlErrorAsync(write, 547, "FK_TicketHistoryEntries_Tickets_TicketId", $"""
                DELETE FROM dbo.Tickets WHERE Id = {historyTicketId}
                """);
        }

        await using var read = database.CreateContext();
        Assert.Equal(2, await read.Tickets.CountAsync());
        Assert.Equal(historyTicketId, (await read.TicketHistoryEntries.SingleAsync()).TicketId);
        Assert.Equal(commentTicketId, (await read.TicketComments.SingleAsync()).TicketId);
    }

    [SqlServerFact]
    public async Task RejectsInvalidSqlValuesAndKeepsCommittedRows()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var ticketId = await SeedOpenTicketAsync(database);
        var alternateOffset = Timestamp.ToOffset(TimeSpan.FromHours(1));
        await using (var write = database.CreateContext())
        {
            var ticket = await write.Tickets.SingleAsync();
            ticket.ChangeStatus(TicketStatus.InProgress, Timestamp);
            write.Add(new TicketComment(ticketId, UserId, "Comentário fictício.", Timestamp));
            await write.SaveChangesAsync();

            (string Constraint, FormattableString Sql)[] checks =
            [
                ("CK_Tickets_Status", $"UPDATE dbo.Tickets SET Status = 4 WHERE Id = {ticketId}"),
                ("CK_Tickets_Priority", $"UPDATE dbo.Tickets SET Priority = -1 WHERE Id = {ticketId}"),
                ("CK_Tickets_LastHistorySequence", $"UPDATE dbo.Tickets SET LastHistorySequence = -1 WHERE Id = {ticketId}"),
                ("CK_Tickets_Chronology", $"UPDATE dbo.Tickets SET UpdatedAt = {Timestamp.AddTicks(-1)} WHERE Id = {ticketId}"),
                ("CK_Tickets_Utc", $"UPDATE dbo.Tickets SET CreatedAt = {alternateOffset} WHERE Id = {ticketId}"),
                ("CK_Tickets_Utc", $"UPDATE dbo.Tickets SET UpdatedAt = {alternateOffset} WHERE Id = {ticketId}"),
                ("CK_TicketComments_Utc", $"UPDATE dbo.TicketComments SET CreatedAt = {alternateOffset} WHERE TicketId = {ticketId}"),
                ("CK_TicketHistoryEntries_Utc", $"UPDATE dbo.TicketHistoryEntries SET ChangedAt = {alternateOffset} WHERE TicketId = {ticketId}"),
                ("CK_TicketHistoryEntries_Sequence", $"UPDATE dbo.TicketHistoryEntries SET Sequence = 0 WHERE TicketId = {ticketId}"),
                ("CK_TicketHistoryEntries_NewStatus", $"UPDATE dbo.TicketHistoryEntries SET NewStatus = 4 WHERE TicketId = {ticketId}"),
                ("CK_TicketHistoryEntries_PreviousStatus", $"UPDATE dbo.TicketHistoryEntries SET PreviousStatus = -1 WHERE TicketId = {ticketId}")
            ];
            foreach (var (constraint, sql) in checks)
            {
                await AssertSqlErrorAsync(write, 547, constraint, sql);
            }
        }

        await using var read = database.CreateContext();
        var saved = await read.Tickets.Include(ticket => ticket.History).SingleAsync();
        var history = Assert.Single(saved.History);
        Assert.Equal(TicketStatus.InProgress, saved.Status);
        Assert.Equal(TicketPriority.High, saved.Priority);
        Assert.Equal(1L, read.Entry(saved).Property<long>("_lastHistorySequence").CurrentValue);
        Assert.Equal(1L, history.Sequence);
        Assert.Equal(TicketStatus.Open, history.PreviousStatus);
        Assert.Equal(TicketStatus.InProgress, history.NewStatus);
        Assert.True(Timestamp.EqualsExact(saved.CreatedAt));
        Assert.True(Timestamp.EqualsExact(saved.UpdatedAt));
        Assert.True(Timestamp.EqualsExact(history.ChangedAt));
        Assert.True(Timestamp.EqualsExact((await read.TicketComments.SingleAsync()).CreatedAt));
    }

    [SqlServerFact]
    public async Task ConcurrentTransitionsKeepOnlyTheWinningStateAndHistory()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var id = await SeedOpenTicketAsync(database);
        Guid winningEntry;
        byte[] winningVersion;
        await using (var first = database.CreateContext())
        await using (var second = database.CreateContext())
        {
            var winner = await first.Tickets.FindAsync(id);
            var stale = await second.Tickets.FindAsync(id);
            Assert.NotNull(winner);
            Assert.NotNull(stale);
            winner.ChangeStatus(TicketStatus.InProgress, Timestamp.AddMinutes(1));
            winningEntry = Assert.Single(winner.History).Id;
            await first.SaveChangesAsync();
            winningVersion = VersionOf(first, winner);

            stale.ChangeStatus(TicketStatus.InProgress, Timestamp.AddMinutes(2));
            stale.ChangeStatus(TicketStatus.Resolved, Timestamp.AddMinutes(2));
            var failure = await Assert.ThrowsAnyAsync<DbUpdateException>(() => second.SaveChangesAsync());
            if (failure is not DbUpdateConcurrencyException)
            {
                AssertUniqueViolation(failure);
            }

            output.WriteLine($"Concurrent transition failure: {failure.GetType().Name}");
        }

        await using var read = database.CreateContext();
        var saved = await read.Tickets.Include(ticket => ticket.History).SingleAsync();
        Assert.Equal(TicketStatus.InProgress, saved.Status);
        Assert.True(Timestamp.AddMinutes(1).EqualsExact(saved.UpdatedAt));
        Assert.Equal(1L, read.Entry(saved).Property<long>("_lastHistorySequence").CurrentValue);
        Assert.Equal(winningEntry, Assert.Single(saved.History).Id);
        Assert.Equal(winningVersion, VersionOf(read, saved));
    }

    [SqlServerFact]
    public async Task StaleDeleteThrowsConcurrencyExceptionWithoutRemovingTheWinner()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var id = await SeedOpenTicketAsync(database);
        await using (var first = database.CreateContext())
        await using (var second = database.CreateContext())
        {
            var ticket = await first.Tickets.SingleAsync();
            var stale = await second.Tickets.SingleAsync();
            ticket.ChangeStatus(TicketStatus.InProgress, Timestamp);
            await first.SaveChangesAsync();

            second.Remove(stale);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        }

        await using var read = database.CreateContext();
        var saved = await read.Tickets.Include(ticket => ticket.History).SingleAsync();
        Assert.Equal(id, saved.Id);
        Assert.Equal(TicketStatus.InProgress, saved.Status);
        Assert.Equal(1L, Assert.Single(saved.History).Sequence);
    }

    [SqlServerFact]
    public async Task UniqueIndexConflictRejectsPendingStateAndHistoryTogether()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var id = await SeedOpenTicketAsync(database);
        var occupiedId = Guid.NewGuid();
        await using (var write = database.CreateContext())
        {
            // Simulate another writer reserving the sequence without changing the ticket's rowversion.
            await write.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT dbo.TicketHistoryEntries (Id, TicketId, Sequence, PreviousStatus, NewStatus, ChangedAt)
                VALUES ({occupiedId}, {id}, 2, 1, 2, {Timestamp})
                """);
            var ticket = await write.Tickets.SingleAsync();
            var version = VersionOf(write, ticket);
            ticket.ChangeStatus(TicketStatus.InProgress, Timestamp.AddMinutes(1));
            ticket.ChangeStatus(TicketStatus.Resolved, Timestamp.AddMinutes(2));
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() => write.SaveChangesAsync());
            AssertUniqueViolation(failure);

            await using var read = database.CreateContext();
            var saved = await read.Tickets.Include(item => item.History).SingleAsync();
            Assert.Equal(TicketStatus.Open, saved.Status);
            Assert.True(Timestamp.EqualsExact(saved.UpdatedAt));
            Assert.Equal(0L, read.Entry(saved).Property<long>("_lastHistorySequence").CurrentValue);
            Assert.Equal(version, VersionOf(read, saved));
            Assert.Equal(occupiedId, Assert.Single(saved.History).Id);
        }
    }

    [SqlServerFact]
    public async Task FailureAtCommitRollsBackStateAndHistoryAfterTheirSqlCommands()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        await SeedOpenTicketAsync(database);
        byte[] originalVersion;
        await using (var write = database.CreateContext(new FailBeforeCommit()))
        {
            var ticket = await write.Tickets.SingleAsync();
            originalVersion = VersionOf(write, ticket);
            ticket.ChangeStatus(TicketStatus.InProgress, Timestamp.AddMinutes(1));
            await Assert.ThrowsAsync<CommitFailureException>(() => write.SaveChangesAsync());
        }

        await using var read = database.CreateContext();
        var saved = await read.Tickets.Include(ticket => ticket.History).SingleAsync();
        Assert.Equal(TicketStatus.Open, saved.Status);
        Assert.True(Timestamp.EqualsExact(saved.UpdatedAt));
        Assert.Equal(0L, read.Entry(saved).Property<long>("_lastHistorySequence").CurrentValue);
        Assert.Equal(originalVersion, VersionOf(read, saved));
        Assert.Empty(saved.History);
    }

    private static Ticket NewTicket() =>
        new("Falha de acesso", "Falha de acesso no ambiente fictício.", TicketPriority.High, UserId, Timestamp);

    private static async Task<Guid> SeedOpenTicketAsync(SqlServerTestDatabase database)
    {
        await using var db = database.CreateContext();
        var ticket = NewTicket();
        if (!await db.Users.AnyAsync(user => user.Id == UserId))
        {
            db.Users.Add(NewTestUser());
        }

        db.Add(ticket);
        await db.SaveChangesAsync();
        return ticket.Id;
    }

    private static ApplicationUser NewTestUser() => new()
    {
        Id = UserId,
        UserName = "persistence@example.invalid",
        NormalizedUserName = "PERSISTENCE@EXAMPLE.INVALID",
        Email = "persistence@example.invalid",
        NormalizedEmail = "PERSISTENCE@EXAMPLE.INVALID"
    };

    private static byte[] VersionOf(OrlaDeskDbContext db, Ticket ticket) =>
        Assert.IsType<byte[]>(db.Entry(ticket).Property<byte[]>("RowVersion").CurrentValue);

    private static async Task AssertSqlErrorAsync(OrlaDeskDbContext db, int number, string constraint, FormattableString sql)
    {
        var failure = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(sql));
        Assert.Equal(number, failure.Number);
        Assert.Contains(constraint, failure.Message);
    }

    private static void AssertUniqueViolation(DbUpdateException failure)
    {
        var sql = Assert.IsType<SqlException>(failure.InnerException);
        Assert.Contains(sql.Number, new[] { 2601, 2627 });
        Assert.Contains("IX_TicketHistoryEntries_TicketId_Sequence", sql.Message);
    }

    private sealed class CommitFailureException : Exception;

    private sealed class FailBeforeCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new CommitFailureException();
    }
}
