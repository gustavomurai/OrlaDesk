using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.UnitTests.Tickets;

public sealed class TicketOperationsTests
{
    private static readonly DateTimeOffset Opened = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static Ticket NewTicket() => new("Demo ticket", "Fictitious support request.", TicketPriority.Medium, Guid.NewGuid(), Opened);

    [Fact]
    public void ChangesShareSequenceUtcAndActorAndNoOpsDoNotCreateEvents()
    {
        var ticket = NewTicket();
        var other = Guid.NewGuid();
        var time = Opened.AddMinutes(1).ToOffset(TimeSpan.FromHours(-3));
        ticket.ChangeAssignee(Actor, time, Actor);
        ticket.ChangeAssignee(Actor, time.AddMinutes(1), Actor);
        ticket.ChangeAssignee(other, time, Actor);
        ticket.ChangeAssignee(null, time, Actor);
        ticket.ChangePriority(TicketPriority.Critical, time, Actor);
        ticket.ChangePriority(TicketPriority.Critical, time.AddMinutes(1), Actor);
        ticket.ChangeStatus(TicketStatus.InProgress, time, Actor);
        Assert.Equal(new long[] { 1, 2, 3, 4, 5 }, ticket.History.Select(entry => entry.Sequence));
        Assert.All(ticket.History, entry =>
        {
            Assert.Equal(Actor, entry.ActorId);
            Assert.Equal(TimeSpan.Zero, entry.ChangedAt.Offset);
            Assert.Equal(time, entry.ChangedAt);
        });
        Assert.Null(ticket.History[0].PreviousAssigneeId);
        Assert.Equal(Actor, ticket.History[0].NewAssigneeId);
        Assert.Equal(other, ticket.History[2].PreviousAssigneeId);
        Assert.Null(ticket.History[2].NewAssigneeId);
        Assert.Equal(TicketPriority.Medium, ticket.History[3].PreviousPriority);
        Assert.Equal(TicketPriority.Critical, ticket.History[3].NewPriority);
        Assert.Equal(TicketHistoryKind.StatusChanged, ticket.History[4].Kind);
        Assert.Equal(time, ticket.UpdatedAt);
    }

    [Fact]
    public void InvalidChangesPreserveAllDataAndLegacyTransitionsHaveNoInventedActor()
    {
        var ticket = NewTicket();
        Assert.Throws<ArgumentOutOfRangeException>(() => ticket.ChangeAssignee(Guid.Empty, Opened, Actor));
        Assert.Throws<ArgumentOutOfRangeException>(() => ticket.ChangePriority((TicketPriority)99, Opened, Actor));
        Assert.Throws<ArgumentOutOfRangeException>(() => ticket.ChangePriority(TicketPriority.High, Opened, Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => ticket.ChangeAssignee(Actor, Opened.AddTicks(-1), Actor));
        Assert.Throws<InvalidOperationException>(() => ticket.ChangeStatus(TicketStatus.Resolved, Opened, Actor));
        Assert.Empty(ticket.History);
        Assert.Null(ticket.AssigneeId);
        Assert.Equal(TicketPriority.Medium, ticket.Priority);
        Assert.Equal(Opened, ticket.UpdatedAt);
        ticket.ChangeStatus(TicketStatus.InProgress, Opened);
        Assert.Null(Assert.Single(ticket.History).ActorId);
    }

    [Fact]
    public void ResolvedRemainsTerminalWhileMetadataCanBeCorrected()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.InProgress, Opened, Actor);
        ticket.ChangeStatus(TicketStatus.Resolved, Opened, Actor);
        Assert.Throws<InvalidOperationException>(() => ticket.ChangeStatus(TicketStatus.InProgress, Opened, Actor));
        ticket.ChangePriority(TicketPriority.High, Opened, Actor);
        ticket.ChangeAssignee(Actor, Opened, Actor);
        Assert.False(ticket.CanAcceptComments());
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(TicketReadScope.OwnTickets)]
    [InlineData((TicketReadScope)99)]
    public async Task NonSupportContextsNeverReachWriteOrAssigneeStore(TicketReadScope? scope)
    {
        var store = new RecordingStore();
        var service = new TicketOperations(new Access(scope is { } value ? new(Actor, value) : null), store, new Clock());
        Assert.Equal(TicketOperationStatus.Forbidden, await service.UpdateAsync(Guid.NewGuid(), new(TicketOperationKind.Assignee), default));
        Assert.False((await service.ListAssigneesAsync(TicketPageRequest.TryCreate()!, default)).IsAuthorized);
        Assert.Equal(0, store.Calls);
    }

    [Fact]
    public async Task ApplicationUsesTrustedActorClockAndCancellationAndRejectsMalformedOperations()
    {
        var store = new RecordingStore();
        var service = new TicketOperations(new Access(new(Actor, TicketReadScope.AllTickets)), store, new Clock());
        var id = Guid.NewGuid();
        using var source = new CancellationTokenSource();
        await service.UpdateAsync(id, new(TicketOperationKind.Priority, Priority: TicketPriority.High), source.Token);
        Assert.Equal(Actor, store.Access!.UserId);
        Assert.Equal(Opened, store.ChangedAt);
        Assert.Equal(source.Token, store.Token);
        Assert.Equal(TicketOperationStatus.Invalid, await service.UpdateAsync(id, new(TicketOperationKind.Priority), default));
        Assert.Equal(TicketOperationStatus.Invalid, await service.UpdateAsync(id, new(TicketOperationKind.Status, Status: (TicketStatus)99), default));
        Assert.Equal(TicketOperationStatus.Invalid, await service.UpdateAsync(Guid.Empty, new(TicketOperationKind.Assignee), default));
        source.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => service.UpdateAsync(id, new(TicketOperationKind.Assignee), source.Token));
        Assert.Equal(1, store.Calls);
    }

    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Opened; }
    private sealed class Access(TicketAccessContext? access) : ITicketAccessContextProvider { public TicketAccessContext? GetCurrent() => access; }
    private sealed class RecordingStore : ITicketOperationsStore
    {
        public int Calls { get; private set; }
        public TicketAccessContext? Access { get; private set; }
        public DateTimeOffset ChangedAt { get; private set; }
        public CancellationToken Token { get; private set; }
        public Task<TicketOperationStatus> UpdateAsync(TicketAccessContext access, Guid id, TicketOperation operation, DateTimeOffset time, CancellationToken token)
        { Calls++; Access = access; ChangedAt = time; Token = token; return Task.FromResult(TicketOperationStatus.Updated); }
        public Task<IReadOnlyList<TicketAssignee>> ListAssigneesAsync(TicketPageRequest page, CancellationToken token)
        { Calls++; return Task.FromResult<IReadOnlyList<TicketAssignee>>([]); }
        public Task<TicketHistoryPage?> HistoryAsync(TicketAccessContext access, Guid id, TicketPageRequest page, CancellationToken token)
        { Calls++; return Task.FromResult<TicketHistoryPage?>(null); }
    }
}
