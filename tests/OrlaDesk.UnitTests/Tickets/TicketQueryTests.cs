using OrlaDesk.Application.Tickets;

namespace OrlaDesk.UnitTests.Tickets;

public sealed class TicketQueryTests
{
    private static readonly Guid UserId = Guid.Parse("79d40f7f-290b-4b1f-9705-51b4a66b0a3d");
    private static readonly Guid TicketId = Guid.Parse("1c65a9d6-925e-46ba-bdf3-4eebc7198444");

    [Theory]
    [InlineData(null)]
    [InlineData((TicketReadScope)42)]
    public async Task MissingOrUnknownScopeDeniesBothQueriesBeforeCallingTheStore(TicketReadScope? scope)
    {
        var access = scope is { } value ? new TicketAccessContext(UserId, value) : null;
        var queries = new TicketQueries(new AccessProvider(access), new RecordingStore());

        await AssertDenied(queries);
    }

    [Fact]
    public async Task EmptyUserIdDeniesBothQueriesBeforeCallingTheStore()
    {
        var queries = new TicketQueries(
            new AccessProvider(new TicketAccessContext(Guid.Empty, TicketReadScope.AllTickets)), new RecordingStore());

        await AssertDenied(queries);
    }

    [Theory]
    [InlineData(TicketReadScope.OwnTickets)]
    [InlineData(TicketReadScope.AllTickets)]
    public async Task QueriesPassTheTrustedContextAndRequestCancellationToTheStore(TicketReadScope scope)
    {
        using var cancellation = new CancellationTokenSource();
        var access = new TicketAccessContext(UserId, scope);
        var page = TicketPageRequest.TryCreate(3, 15)!;
        var store = new RecordingStore
        {
            List = (actualAccess, actualPage, token) =>
            {
                Assert.Same(access, actualAccess);
                Assert.Same(page, actualPage);
                Assert.Equal(cancellation.Token, token);
                return new TicketPage([], 3, 15, 0);
            },
            Find = (actualAccess, id, token) =>
            {
                Assert.Same(access, actualAccess);
                Assert.Equal(TicketId, id);
                Assert.Equal(cancellation.Token, token);
                return null;
            }
        };
        var queries = new TicketQueries(new AccessProvider(access), store);

        var list = await queries.ListAsync(page, cancellation.Token);
        var detail = await queries.FindAsync(TicketId, cancellation.Token);

        Assert.True(list.IsAuthorized);
        Assert.Equal(3, list.Value!.Page);
        Assert.True(detail.IsAuthorized);
        Assert.Null(detail.Value);
    }

    [Fact]
    public void PaginationDefaultsToFirstPageOfTwenty()
    {
        var page = TicketPageRequest.TryCreate();

        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(0, page.Offset);
    }

    [Theory]
    [InlineData(2, 100, 100)]
    [InlineData(int.MaxValue, 1, int.MaxValue - 1)]
    [InlineData(1_073_741_824, 2, int.MaxValue - 1)]
    public void PaginationAcceptsSupportedBoundaries(int page, int pageSize, int offset)
    {
        var request = TicketPageRequest.TryCreate(page, pageSize);

        Assert.NotNull(request);
        Assert.Equal(page, request.Page);
        Assert.Equal(pageSize, request.PageSize);
        Assert.Equal(offset, request.Offset);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(1_073_741_825, 2)]
    [InlineData(int.MaxValue, 100)]
    public void PaginationRejectsInvalidRangesAndOverflow(int page, int pageSize) =>
        Assert.Null(TicketPageRequest.TryCreate(page, pageSize));

    private static async Task AssertDenied(TicketQueries queries)
    {
        var list = await queries.ListAsync(TicketPageRequest.TryCreate()!, CancellationToken.None);
        var detail = await queries.FindAsync(TicketId, CancellationToken.None);
        Assert.False(list.IsAuthorized);
        Assert.Null(list.Value);
        Assert.False(detail.IsAuthorized);
        Assert.Null(detail.Value);
    }

    private sealed class AccessProvider(TicketAccessContext? access) : ITicketAccessContextProvider
    {
        public TicketAccessContext? GetCurrent() => access;
    }

    private sealed class RecordingStore : ITicketReadStore
    {
        public Func<TicketAccessContext, TicketPageRequest, CancellationToken, TicketPage> List { get; init; } =
            (_, _, _) => throw new InvalidOperationException("List must not reach the database.");

        public Func<TicketAccessContext, Guid, CancellationToken, TicketDetails?> Find { get; init; } =
            (_, _, _) => throw new InvalidOperationException("Detail must not reach the database.");

        public Task<TicketPage> ListAsync(
            TicketAccessContext access, TicketPageRequest page, CancellationToken cancellationToken) =>
            Task.FromResult(List(access, page, cancellationToken));

        public Task<TicketDetails?> FindAsync(
            TicketAccessContext access, Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Find(access, id, cancellationToken));
    }
}
