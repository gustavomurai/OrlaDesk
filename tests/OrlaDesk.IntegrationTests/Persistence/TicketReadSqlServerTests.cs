using System.Data.Common;
using System.Data.SqlTypes;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace OrlaDesk.IntegrationTests.Persistence;

[Trait("Category", "SqlServerPhysical")]
[Collection(SqlServerPhysicalCollection.Name)]
public sealed class TicketReadSqlServerTests(ITestOutputHelper output)
{
    [SqlServerFact]
    public async Task SqlServerFiltersBeforeCountingPagingAndReadingDetails()
    {
        await using var database = await SqlServerTestDatabase.CreateAsync(output);
        var requester = NewUser("requester");
        var other = NewUser("other");
        var agent = NewUser("agent");
        var now = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var own = new[]
        {
            NewTicket("Own assigned", requester.Id, now, agent.Id),
            NewTicket("Own unassigned", requester.Id, now),
            NewTicket("Own older", requester.Id, now.AddDays(-1))
        };
        var assignedToRequester = NewTicket("Other assigned", other.Id, now.AddDays(1), requester.Id);
        var unassigned = NewTicket("Other unassigned", other.Id, now.AddDays(1));
        await using (var seed = database.CreateContext())
        {
            seed.Users.AddRange(requester, other, agent);
            seed.Tickets.AddRange([.. own, assignedToRequester, unassigned]);
            await seed.SaveChangesAsync();
        }

        var sql = new SqlCapture(output);
        await using var context = database.CreateContext(sql);
        var store = new SqlServerTicketReadStore(context);
        var access = new TicketAccessContext(requester.Id, TicketReadScope.OwnTickets);
        var cancellation = CancellationToken.None;
        var first = await store.ListAsync(access, TicketPageRequest.TryCreate(1, 2)!, cancellation);
        var second = await store.ListAsync(access, TicketPageRequest.TryCreate(2, 2)!, cancellation);
        var beyond = await store.ListAsync(access, TicketPageRequest.TryCreate(3, 2)!, cancellation);

        Assert.Equal(3, first.TotalCount);
        Assert.Equal(3, second.TotalCount);
        Assert.Equal(3, beyond.TotalCount);
        Assert.Equal(2, first.Items.Count);
        Assert.Single(second.Items);
        Assert.Empty(beyond.Items);
        var expectedOrder = own.OrderByDescending(ticket => ticket.CreatedAt)
            .ThenByDescending(ticket => new SqlGuid(ticket.Id)).Select(ticket => ticket.Id);
        Assert.Equal(expectedOrder, first.Items.Concat(second.Items).Select(item => item.Id));

        var ownDetail = await store.FindAsync(access, own[0].Id, cancellation);
        Assert.Equal(own[0].Description, ownDetail!.Description);
        Assert.Null(await store.FindAsync(access, assignedToRequester.Id, cancellation));
        Assert.Null(await store.FindAsync(access, unassigned.Id, cancellation));
        Assert.Null(await store.FindAsync(access, Guid.NewGuid(), cancellation));

        Assert.Collection(sql.Commands,
            Count, Page, History, Count, Page, History, Count, Detail, History, Detail, Detail, Detail);
        Assert.All(sql.Commands, command =>
        {
            Assert.Matches(@"WHERE \[[^\]]+\]\.\[RequesterId\] = @", command.Text);
            Assert.Contains(requester.Id, command.Parameters);
            Assert.DoesNotContain("[AspNetUsers]", command.Text);
        });
        Assert.Contains(assignedToRequester.Id, sql.Commands[9].Parameters);
        Assert.Empty(context.ChangeTracker.Entries());

        sql.Commands.Clear();
        foreach (var invalid in new[]
        {
            new TicketAccessContext(requester.Id, (TicketReadScope)42),
            new TicketAccessContext(Guid.Empty, TicketReadScope.AllTickets)
        })
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                store.ListAsync(invalid, TicketPageRequest.TryCreate()!, cancellation));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                _ = store.FindAsync(invalid, own[0].Id, cancellation);
            });
        }
        Assert.Empty(sql.Commands);

        var noOwnedTickets = await store.ListAsync(
            new TicketAccessContext(agent.Id, TicketReadScope.OwnTickets), TicketPageRequest.TryCreate()!, cancellation);
        Assert.Equal(0, noOwnedTickets.TotalCount);
        Assert.Empty(noOwnedTickets.Items);

        sql.Commands.Clear();
        var elevated = new TicketAccessContext(agent.Id, TicketReadScope.AllTickets);
        var fullPage = await store.ListAsync(elevated, TicketPageRequest.TryCreate(pageSize: 100)!, cancellation);
        Assert.Equal(5, fullPage.TotalCount);
        Assert.Equal(5, fullPage.Items.Count);
        Assert.Equal(assignedToRequester.Id,
            (await store.FindAsync(elevated, assignedToRequester.Id, cancellation))!.Id);
        Assert.Equal(unassigned.Id, (await store.FindAsync(elevated, unassigned.Id, cancellation))!.Id);
        Assert.All(sql.Commands, command => Assert.DoesNotContain("[RequesterId]", command.Text));
    }

    private static void History(SqlCommand command)
    {
        Assert.Contains("[TicketHistoryEntries]", command.Text);
        Assert.Contains("ORDER BY", command.Text);
        Assert.Contains("[Sequence]", command.Text);
    }

    private static void Count(SqlCommand command)
    {
        Assert.Contains("COUNT(*)", command.Text);
        Assert.DoesNotContain("OFFSET", command.Text);
    }

    private static void Page(SqlCommand command)
    {
        Assert.Matches(@"ORDER BY \[[^\]]+\]\.\[CreatedAt\] DESC, \[[^\]]+\]\.\[Id\] DESC", command.Text);
        Assert.Contains("OFFSET", command.Text);
        Assert.Contains("FETCH NEXT", command.Text);
        Assert.DoesNotContain("[Description]", command.Text);
    }

    private static void Detail(SqlCommand command)
    {
        Assert.Matches(@"AND \[[^\]]+\]\.\[Id\] = @", command.Text);
        Assert.Contains("[Description]", command.Text);
    }

    private static ApplicationUser NewUser(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name + "@example.invalid",
        Email = name + "@example.invalid",
        NormalizedEmail = name.ToUpperInvariant() + "@EXAMPLE.INVALID"
    };

    private static Ticket NewTicket(string title, Guid requester, DateTimeOffset createdAt, Guid? assignee = null) =>
        new(title, "Fictitious description for " + title, TicketPriority.Medium, requester, createdAt, assignee);

    private sealed record SqlCommand(string Text, object?[] Parameters);

    private sealed class SqlCapture(ITestOutputHelper output) : DbCommandInterceptor
    {
        public List<SqlCommand> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            output.WriteLine(command.CommandText);
            Commands.Add(new SqlCommand(command.CommandText,
                command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray()));
            return ValueTask.FromResult(result);
        }
    }
}
