using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.UnitTests.Tickets;

public sealed class TicketCommentUseCaseTests
{
    private static readonly Guid TicketId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateTimeOffset Timestamp = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UsesTheAuthenticatedContextAndClockAndPropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var access = new TicketAccessContext(UserId, TicketReadScope.AllTickets);
        var store = new RecordingStore();
        var useCase = new TicketComments(new AccessProvider(access), store, new FixedClock());
        var result = await useCase.CreateAsync(TicketId, " A fictitious comment. ", cancellation.Token);

        Assert.Equal(TicketCommentCreationStatus.Created, result.Status);
        Assert.Equal(access, store.Access);
        Assert.Equal(cancellation.Token, store.Cancellation);
        Assert.NotNull(store.Comment);
        Assert.Equal(TicketId, store.Comment.TicketId);
        Assert.Equal(UserId, store.Comment.AuthorId);
        Assert.Equal(" A fictitious comment. ", store.Comment.Body);
        Assert.True(Timestamp.EqualsExact(store.Comment.CreatedAt));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public async Task InvalidBodyNeverReachesPersistence(string? body)
    {
        var store = new RecordingStore();
        var useCase = new TicketComments(new AccessProvider(new(UserId, TicketReadScope.OwnTickets)), store, new FixedClock());

        var result = await useCase.CreateAsync(TicketId, body!, CancellationToken.None);

        Assert.Equal(TicketCommentCreationStatus.InvalidBody, result.Status);
        Assert.Null(store.Comment);
    }

    [Fact]
    public async Task InvalidContextDeniesReadsAndWritesBeforePersistence()
    {
        var store = new RecordingStore();
        var useCase = new TicketComments(new AccessProvider(new(Guid.Empty, TicketReadScope.AllTickets)), store, new FixedClock());

        Assert.False((await useCase.ListAsync(TicketId, TicketPageRequest.TryCreate()!, CancellationToken.None)).IsAuthorized);
        Assert.False((await useCase.FindAsync(TicketId, Guid.NewGuid(), CancellationToken.None)).IsAuthorized);
        Assert.Equal(TicketCommentCreationStatus.Forbidden, (await useCase.CreateAsync(
            TicketId, "Fictitious", CancellationToken.None)).Status);
        Assert.Null(store.Comment);
    }

    [Fact]
    public async Task CancelledCreationNeverReachesPersistence()
    {
        var store = new RecordingStore();
        var useCase = new TicketComments(new AccessProvider(new(UserId, TicketReadScope.OwnTickets)), store, new FixedClock());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            useCase.CreateAsync(TicketId, "Fictitious", new CancellationToken(canceled: true)));
        Assert.Null(store.Comment);
    }

    private sealed class AccessProvider(TicketAccessContext? access) : ITicketAccessContextProvider
    {
        public TicketAccessContext? GetCurrent() => access;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Timestamp;
    }

    private sealed class RecordingStore : ITicketCommentStore
    {
        public TicketAccessContext? Access { get; private set; }
        public TicketComment? Comment { get; private set; }
        public CancellationToken Cancellation { get; private set; }

        public Task<TicketCommentPage?> ListAsync(
            TicketAccessContext access, Guid ticketId, TicketPageRequest page, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Unexpected read.");

        public Task<TicketCommentDetails?> FindAsync(
            TicketAccessContext access, Guid ticketId, Guid commentId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Unexpected read.");

        public Task<TicketCommentCreationResult> AddAsync(
            TicketAccessContext access, TicketComment comment, CancellationToken cancellationToken)
        {
            Access = access;
            Comment = comment;
            Cancellation = cancellationToken;
            return Task.FromResult(new TicketCommentCreationResult(TicketCommentCreationStatus.Created));
        }
    }
}
