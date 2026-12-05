using System.Data.Common;
using Microsoft.AspNetCore.Identity;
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
public sealed class TicketOperationsSqlServerTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset At = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [SqlServerFact]
    public async Task IncrementalMigrationPreservesLegacyHistoryAndContinuesMixedSequence()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output, "20261128230232_AddIdentity");
        Guid userId = Guid.NewGuid(), ticketId, eventId;
        // Seed through the old schema: the current mapped history has columns absent before the migration.
        await using (var old = database.CreateContext())
        {
            old.Users.Add(new ApplicationUser
            {
                Id = userId, EmailConfirmed = true,
                Email = "legacy-support@example.invalid", NormalizedEmail = "LEGACY-SUPPORT@EXAMPLE.INVALID"
            });
            var ticket = new Ticket("Legacy demo", "Fictitious legacy request.", TicketPriority.Medium, userId, At);
            old.Tickets.Add(ticket);
            await old.SaveChangesAsync();
            ticketId = ticket.Id;
            eventId = Guid.NewGuid();
            await old.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Tickets SET Status = 1, LastHistorySequence = 1 WHERE Id = {ticketId};
                INSERT dbo.TicketHistoryEntries (Id, TicketId, Sequence, PreviousStatus, NewStatus, ChangedAt)
                VALUES ({eventId}, {ticketId}, 1, 0, 1, {At});
                """);
            await old.Database.MigrateAsync();
            var role = await old.Roles.SingleAsync(role => role.Name == IdentityRoles.Agent);
            old.UserRoles.Add(new IdentityUserRole<Guid> { UserId = userId, RoleId = role.Id });
            await old.SaveChangesAsync();
        }
        await using var context = database.CreateContext();
        var store = new SqlServerTicketOperationsStore(context);
        var access = new TicketAccessContext(userId, TicketReadScope.AllTickets);
        Assert.Equal(TicketOperationStatus.Updated, await store.UpdateAsync(access, ticketId,
            new(TicketOperationKind.Assignee, userId), At.AddMinutes(1), default));
        Assert.Equal(TicketOperationStatus.Updated, await store.UpdateAsync(access, ticketId,
            new(TicketOperationKind.Priority, Priority: TicketPriority.High), At.AddMinutes(2), default));
        var page = (await store.HistoryAsync(access, ticketId, TicketPageRequest.TryCreate()!, default))!;
        Assert.Equal(new long[] { 1, 2, 3 }, page.Items.Select(entry => entry.Sequence));
        Assert.Equal(eventId, page.Items[0].Id);
        Assert.Equal(TicketHistoryKind.StatusChanged, page.Items[0].Kind);
        Assert.Equal(0, (int)page.Items[0].Kind);
        Assert.Equal(At, page.Items[0].ChangedAt);
        Assert.Equal(TicketStatus.Open, page.Items[0].PreviousStatus);
        Assert.Equal(TicketStatus.InProgress, page.Items[0].NewStatus);
        Assert.Null(page.Items[0].Actor);
        Assert.True(page.Items[1].Actor!.IsCurrentUser);
        Assert.Null(await store.HistoryAsync(new(Guid.NewGuid(), TicketReadScope.OwnTickets), ticketId,
            TicketPageRequest.TryCreate()!, default));
    }

    [SqlServerFact]
    public async Task EligibilityAndNoOpsDoNotLeaveHistoryAndStaleWritesRollBack()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var (id, actor, requester) = await Seed(database);
        await using var stale = database.CreateContext();
        await stale.Tickets.SingleAsync();
        await using (var current = database.CreateContext())
        {
            var store = new SqlServerTicketOperationsStore(current);
            Assert.Equal(TicketOperationStatus.Invalid, await store.UpdateAsync(actor, id,
                new(TicketOperationKind.Assignee, requester), At, default));
            Assert.Equal(TicketOperationStatus.Updated, await store.UpdateAsync(actor, id,
                new(TicketOperationKind.Priority, Priority: TicketPriority.Medium), At.AddMinutes(1), default));
            Assert.Empty(await current.TicketHistoryEntries.ToListAsync());
            var assignees = await store.ListAssigneesAsync(TicketPageRequest.TryCreate()!, default);
            Assert.Equal(actor.UserId, Assert.Single(assignees).Id);
            Assert.Equal(TicketOperationStatus.Updated, await store.UpdateAsync(actor, id,
                new(TicketOperationKind.Priority, Priority: TicketPriority.Critical), At.AddMinutes(1), default));
        }
        Assert.Equal(TicketOperationStatus.Conflict, await new SqlServerTicketOperationsStore(stale).UpdateAsync(actor, id,
            new(TicketOperationKind.Assignee, actor.UserId), At.AddMinutes(2), default));
        await using var check = database.CreateContext();
        var ticket = await check.Tickets.SingleAsync();
        Assert.Null(ticket.AssigneeId);
        Assert.Equal(TicketPriority.Critical, ticket.Priority);
        Assert.Equal(TicketHistoryKind.PriorityChanged, (await check.TicketHistoryEntries.SingleAsync()).Kind);
    }

    [SqlServerFact]
    public async Task FailedCommitRollsBackTicketHistoryAndVersion()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var (id, actor, _) = await Seed(database);
        byte[] original;
        await using (var read = database.CreateContext())
        {
            var ticket = await read.Tickets.SingleAsync();
            original = read.Entry(ticket).Property<byte[]>("RowVersion").CurrentValue!;
        }
        await using (var write = database.CreateContext(new FailCommit()))
            await Assert.ThrowsAsync<CommitFailure>(() => new SqlServerTicketOperationsStore(write).UpdateAsync(actor, id,
                new(TicketOperationKind.Priority, Priority: TicketPriority.High), At.AddMinutes(1), default));
        await using var check = database.CreateContext();
        var stored = await check.Tickets.SingleAsync();
        Assert.Equal(TicketPriority.Medium, stored.Priority);
        Assert.Equal(At, stored.UpdatedAt);
        Assert.Equal(original, check.Entry(stored).Property<byte[]>("RowVersion").CurrentValue);
        Assert.Empty(await check.TicketHistoryEntries.ToListAsync());
    }

    private static async Task<(Guid, TicketAccessContext, Guid)> Seed(SqlServerTestDatabase database)
    {
        await using var context = database.CreateContext();
        var requester = new ApplicationUser
        {
            Id = Guid.NewGuid(), EmailConfirmed = true,
            Email = "operations-owner@example.invalid", NormalizedEmail = "OPERATIONS-OWNER@EXAMPLE.INVALID"
        };
        var agent = new ApplicationUser
        {
            Id = Guid.NewGuid(), EmailConfirmed = true,
            Email = "operations-agent@example.invalid", NormalizedEmail = "OPERATIONS-AGENT@EXAMPLE.INVALID"
        };
        var role = await context.Roles.SingleAsync(role => role.Name == IdentityRoles.Agent);
        context.AddRange(requester, agent);
        context.UserRoles.Add(new IdentityUserRole<Guid> { UserId = agent.Id, RoleId = role.Id });
        var ticket = new Ticket("Demo ticket", "Fictitious support request.", TicketPriority.Medium, requester.Id, At);
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();
        return (ticket.Id, new(agent.Id, TicketReadScope.AllTickets), requester.Id);
    }
    private sealed class CommitFailure : Exception;
    private sealed class FailCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) => throw new CommitFailure();
    }
}
