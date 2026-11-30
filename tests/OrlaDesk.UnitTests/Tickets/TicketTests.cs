using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.UnitTests.Tickets;

public sealed class TicketTests
{
    [Theory]
    [InlineData(TicketStatus.Open, true)]
    [InlineData(TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.WaitingForCustomer, true)]
    [InlineData(TicketStatus.Resolved, false)]
    public void CommentEligibilityDependsOnTheCurrentStatus(TicketStatus status, bool allowed)
    {
        var now = DateTimeOffset.UnixEpoch;
        var ticket = new Ticket("Demo ticket", "A fictitious request.", TicketPriority.Medium, Guid.NewGuid(), now);
        if (status != TicketStatus.Open)
        {
            ticket.ChangeStatus(TicketStatus.InProgress, now);
        }

        if (status is TicketStatus.WaitingForCustomer or TicketStatus.Resolved)
        {
            ticket.ChangeStatus(status, now);
        }

        Assert.Equal(allowed, ticket.CanAcceptComments());
    }

    private static readonly Guid RequesterId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid AssigneeId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset OpenedAt = new(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void NewTicketIsOpenAndUnassigned()
    {
        var ticket = CreateTicket();

        Assert.NotEqual(Guid.Empty, ticket.Id);
        Assert.Equal("  Falha ao entrar  ", ticket.Title);
        Assert.Equal("Falha na tela de acesso da demonstração.", ticket.Description);
        Assert.Equal(TicketPriority.Medium, ticket.Priority);
        Assert.Equal(RequesterId, ticket.RequesterId);
        Assert.Null(ticket.AssigneeId);
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero), ticket.CreatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.CreatedAt.Offset);
        Assert.Equal(ticket.CreatedAt, ticket.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
        Assert.Empty(ticket.History);
    }

    [Fact]
    public void NewTicketCanHaveAnAssignee()
    {
        Assert.Equal(AssigneeId, CreateTicket(assigneeId: AssigneeId).AssigneeId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\u00a0  ")]
    public void RejectsMissingTitle(string? title)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() => CreateTicket(title: title!));
        Assert.Equal("title", exception.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\u00a0       ")]
    public void RejectsMissingDescription(string? description)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() => CreateTicket(description: description!));
        Assert.Equal("description", exception.ParamName);
    }

    [Theory]
    [InlineData(5, 10)]
    [InlineData(150, 4000)]
    public void AcceptsTextAtInclusiveLimits(int titleLength, int descriptionLength)
    {
        var title = new string('t', titleLength);
        var description = new string('d', descriptionLength);
        var ticket = CreateTicket(title, description);

        Assert.Equal(title, ticket.Title);
        Assert.Equal(description, ticket.Description);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(151)]
    public void RejectsTitleOutsideLimits(int length)
    {
        Assert.Throws<ArgumentOutOfRangeException>("title", () => CreateTicket(title: new string('t', length)));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(4001)]
    public void RejectsDescriptionOutsideLimits(int length)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            "description", () => CreateTicket(description: new string('d', length)));
    }

    [Fact]
    public void RejectsEmptyUserIds()
    {
        Assert.Throws<ArgumentOutOfRangeException>("requesterId", () => CreateTicket(requesterId: Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>("assigneeId", () => CreateTicket(assigneeId: Guid.Empty));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void RejectsUndefinedPriority(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>("priority", () => CreateTicket(priority: (TicketPriority)value));
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.WaitingForCustomer)]
    [InlineData(TicketStatus.WaitingForCustomer, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved)]
    public void AllowedTransitionUpdatesStatusAndAppendsHistory(TicketStatus from, TicketStatus to)
    {
        var ticket = CreateTicketInStatus(from);
        var historyBefore = ticket.History.ToArray();
        var changedAt = OpenedAt.AddHours(1);

        ticket.ChangeStatus(to, changedAt);

        Assert.Equal(to, ticket.Status);
        Assert.Equal(OpenedAt, ticket.CreatedAt);
        Assert.Equal(changedAt, ticket.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
        Assert.Equal(historyBefore, ticket.History.Take(historyBefore.Length));
        var entry = Assert.Single(ticket.History.Skip(historyBefore.Length));
        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.DoesNotContain(historyBefore, item => item.Id == entry.Id);
        Assert.Equal(ticket.Id, entry.TicketId);
        Assert.Equal(from, entry.PreviousStatus);
        Assert.Equal(to, entry.NewStatus);
        Assert.Equal(changedAt, entry.ChangedAt);
        Assert.Equal(TimeSpan.Zero, entry.ChangedAt.Offset);
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.Open)]
    [InlineData(TicketStatus.Open, TicketStatus.WaitingForCustomer)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Open)]
    [InlineData(TicketStatus.InProgress, TicketStatus.InProgress)]
    [InlineData(TicketStatus.WaitingForCustomer, TicketStatus.Open)]
    [InlineData(TicketStatus.WaitingForCustomer, TicketStatus.WaitingForCustomer)]
    [InlineData(TicketStatus.WaitingForCustomer, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Open)]
    [InlineData(TicketStatus.Resolved, TicketStatus.InProgress)]
    [InlineData(TicketStatus.Resolved, TicketStatus.WaitingForCustomer)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Resolved)]
    public void ProhibitedTransitionLeavesTicketUnchanged(TicketStatus from, TicketStatus to)
    {
        var ticket = CreateTicketInStatus(from);
        var updatedAt = ticket.UpdatedAt;
        var history = ticket.History.ToArray();

        Assert.Throws<InvalidOperationException>(() => ticket.ChangeStatus(to, updatedAt.AddMinutes(1)));

        Assert.Equal(from, ticket.Status);
        Assert.Equal(OpenedAt, ticket.CreatedAt);
        Assert.Equal(updatedAt, ticket.UpdatedAt);
        Assert.Equal(history, ticket.History);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void UndefinedStatusLeavesTicketUnchanged(int value)
    {
        var ticket = CreateTicketInStatus(TicketStatus.InProgress);
        var updatedAt = ticket.UpdatedAt;
        var entry = Assert.Single(ticket.History);

        Assert.Throws<ArgumentOutOfRangeException>(
            "nextStatus", () => ticket.ChangeStatus((TicketStatus)value, updatedAt.AddMinutes(1)));

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(OpenedAt, ticket.CreatedAt);
        Assert.Equal(updatedAt, ticket.UpdatedAt);
        Assert.Same(entry, Assert.Single(ticket.History));
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved)]
    public void RejectsChangesBeforeTheLastUpdateEvenWithALaterLocalTime(TicketStatus from, TicketStatus to)
    {
        var ticket = CreateTicketInStatus(from);
        var updatedAt = ticket.UpdatedAt;
        var history = ticket.History.ToArray();
        var changedAt = updatedAt.AddTicks(-1).ToOffset(TimeSpan.FromHours(2));

        Assert.Throws<ArgumentOutOfRangeException>("changedAt", () => ticket.ChangeStatus(to, changedAt));

        Assert.Equal(from, ticket.Status);
        Assert.Equal(OpenedAt, ticket.CreatedAt);
        Assert.Equal(updatedAt, ticket.UpdatedAt);
        Assert.Equal(history, ticket.History);
    }

    [Fact]
    public void ChangesAtTheSameInstantPreserveHistoryOrder()
    {
        var ticket = CreateTicket();
        ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt);
        ticket.ChangeStatus(TicketStatus.Resolved, OpenedAt.ToOffset(TimeSpan.FromHours(2)));

        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal(ticket.CreatedAt, ticket.UpdatedAt);
        Assert.Collection(
            ticket.History,
            entry => Assert.Equal(TicketStatus.InProgress, entry.NewStatus),
            entry => Assert.Equal(TicketStatus.Resolved, entry.NewStatus));
    }

    [Fact]
    public void HistoryCannotBeModifiedThroughThePublicCollection()
    {
        var ticket = CreateTicketInStatus(TicketStatus.InProgress);
        var entry = Assert.Single(ticket.History);
        var list = Assert.IsAssignableFrom<IList<TicketHistoryEntry>>(ticket.History);

        Assert.Throws<NotSupportedException>(() => list.Clear());

        Assert.Same(entry, Assert.Single(ticket.History));
    }

    [Fact]
    public void HistorySequenceIsPerTicketAndAdvancesOnlyForAcceptedTransitions()
    {
        var ticket = CreateTicket();
        var anotherTicket = CreateTicket();
        ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt);
        Assert.Throws<InvalidOperationException>(() => ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ticket.ChangeStatus(TicketStatus.WaitingForCustomer, OpenedAt.AddTicks(-1)));
        anotherTicket.ChangeStatus(TicketStatus.InProgress, OpenedAt);
        ticket.ChangeStatus(TicketStatus.WaitingForCustomer, OpenedAt);
        ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt);

        Assert.Equal(new long[] { 1, 2, 3 }, ticket.History.Select(entry => entry.Sequence));
        Assert.Equal(1L, Assert.Single(anotherTicket.History).Sequence);
    }

    private static Ticket CreateTicket(
        string title = "  Falha ao entrar  ",
        string description = "Falha na tela de acesso da demonstração.",
        TicketPriority priority = TicketPriority.Medium,
        Guid? requesterId = null,
        Guid? assigneeId = null)
        => new(title, description, priority, requesterId ?? RequesterId, OpenedAt, assigneeId);

    private static Ticket CreateTicketInStatus(TicketStatus status)
    {
        var ticket = CreateTicket();
        if (status != TicketStatus.Open)
        {
            ticket.ChangeStatus(TicketStatus.InProgress, OpenedAt.AddMinutes(1));
        }

        if (status is TicketStatus.WaitingForCustomer or TicketStatus.Resolved)
        {
            ticket.ChangeStatus(status, OpenedAt.AddMinutes(2));
        }

        return ticket;
    }
}
