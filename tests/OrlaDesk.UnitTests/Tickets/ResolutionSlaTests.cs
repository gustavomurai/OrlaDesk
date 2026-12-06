using OrlaDesk.Domain.Tickets;
using Xunit.Abstractions;

namespace OrlaDesk.UnitTests.Tickets;

public sealed class ResolutionSlaTests(ITestOutputHelper output)
{
    private static readonly Guid Actor = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly BusinessCalendar Calendar = new();
    private static DateTimeOffset Local(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(-3));
    private static Ticket New(TicketPriority priority = TicketPriority.Critical) =>
        new("Demo ticket", "Fictitious SLA request.", priority, Actor, Local(4, 17)); // Friday.
    private static SlaResult Evaluate(Ticket ticket, DateTimeOffset now)
    {
        var sla = new ResolutionSla(new(ticket.CreatedAt, ticket.UpdatedAt, ticket.Priority, ticket.Status, ticket.History.Count), now, Calendar);
        foreach (var entry in ticket.History)
            sla.Apply(new(entry.Sequence, entry.Kind, entry.ChangedAt, entry.PreviousStatus, entry.NewStatus,
                entry.PreviousPriority, entry.NewPriority));
        return sla.Finish();
    }

    [Fact]
    public void ActualRuntimeResolvesSaoPauloAndFridayCriticalExpiresMondayAtNoon()
    {
        output.WriteLine($"Resolved time zone: {Calendar.Zone.Id}; December 2026 offset: {TimeZoneInfo.ConvertTime(Local(4, 17), Calendar.Zone).Offset}");
        Assert.Equal(TimeSpan.FromHours(-3), TimeZoneInfo.ConvertTime(Local(4, 17), Calendar.Zone).Offset);
        var result = Evaluate(New(), Local(4, 17));
        Assert.Equal(Local(7, 12), result.EstimatedDueAt);
        Assert.Equal(TimeSpan.FromHours(4), result.Remaining);
    }

    [Theory]
    [InlineData(4, 18, 60, false, false)]
    [InlineData(5, 12, 60, false, false)]
    [InlineData(7, 11, 180, false, true)]
    [InlineData(7, 12, 240, false, true)]
    [InlineData(7, 13, 300, true, false)]
    public void BoundariesWeekendRiskAndBreachAreSeparate(int day, int hour, int minutes, bool breached, bool risk)
    {
        var result = Evaluate(New(), Local(day, hour));
        Assert.Equal(TimeSpan.FromMinutes(minutes), result.Consumed);
        Assert.Equal(breached, result.IsBreached);
        Assert.Equal(risk, result.IsAtRisk);
        Assert.Equal(Local(7, 12), result.EstimatedDueAt);
    }

    [Theory]
    [InlineData(12, "resolvedOnTime", false)]
    [InlineData(13, "resolvedLate", true)]
    public void ResolutionFreezesConsumptionAndPriorityCorrectionsDoNotRewriteResult(int hour, string state, bool breached)
    {
        var ticket = New();
        ticket.ChangeStatus(TicketStatus.InProgress, Local(4, 17), Actor);
        ticket.ChangeStatus(TicketStatus.Resolved, Local(7, hour), Actor);
        ticket.ChangePriority(TicketPriority.Low, Local(8, 10), Actor);
        var result = Evaluate(ticket, Local(9, 17));
        Assert.Equal(state, result.State);
        Assert.Equal(breached, result.IsBreached);
        Assert.Equal(TimeSpan.FromHours(4), result.Target);
        Assert.Equal(TimeSpan.FromHours(hour - 8), result.Consumed);
    }

    [Fact]
    public void RepeatedPausesResumeWithoutCountingWaitingTime()
    {
        var ticket = New();
        ticket.ChangeStatus(TicketStatus.InProgress, Local(4, 17), Actor);
        ticket.ChangeStatus(TicketStatus.WaitingForCustomer, Local(4, 18), Actor);
        var paused = Evaluate(ticket, Local(7, 10));
        Assert.True(paused.IsPaused);
        Assert.False(paused.IsBreached);
        Assert.Null(paused.EstimatedDueAt);
        ticket.ChangeStatus(TicketStatus.InProgress, Local(7, 10), Actor);
        ticket.ChangeStatus(TicketStatus.WaitingForCustomer, Local(7, 11), Actor);
        ticket.ChangeStatus(TicketStatus.InProgress, Local(8, 9), Actor);
        var resumed = Evaluate(ticket, Local(8, 10));
        Assert.Equal(TimeSpan.FromHours(3), resumed.Consumed);
        Assert.Equal(Local(8, 11), resumed.EstimatedDueAt);
    }

    [Fact]
    public void WaitingAfterDeadlinePreservesBreachAndKnownPastDeadline()
    {
        var ticket = New();
        ticket.ChangeStatus(TicketStatus.InProgress, Local(4, 17), Actor);
        ticket.ChangeStatus(TicketStatus.WaitingForCustomer, Local(7, 13), Actor);
        var result = Evaluate(ticket, Local(9, 17));
        Assert.True(result.IsPaused);
        Assert.True(result.IsBreached);
        Assert.False(result.IsAtRisk);
        Assert.Equal(TimeSpan.FromHours(5), result.Consumed);
        Assert.Equal(TimeSpan.FromHours(1), result.Overdue);
        Assert.Equal(Local(7, 12), result.EstimatedDueAt);
    }

    [Fact]
    public void PriorityChangeKeepsConsumedTimeAndSequenceOrdersSimultaneousResolutionAndCorrection()
    {
        var ticket = New(TicketPriority.Low);
        ticket.ChangeStatus(TicketStatus.InProgress, Local(4, 17), Actor);
        ticket.ChangePriority(TicketPriority.High, Local(7, 10), Actor);
        Assert.Equal(TimeSpan.FromHours(2), Evaluate(ticket, Local(7, 10)).Consumed);
        ticket.ChangePriority(TicketPriority.Critical, Local(7, 12), Actor);
        ticket.ChangeStatus(TicketStatus.Resolved, Local(7, 12), Actor);
        ticket.ChangePriority(TicketPriority.Low, Local(7, 12), Actor);
        Assert.Equal(TimeSpan.FromHours(4), Evaluate(ticket, Local(8, 12)).Target);
        Assert.Equal("resolvedOnTime", Evaluate(ticket, Local(8, 12)).State);
    }

    [Fact]
    public void LegacyUnknownAuthorIsAcceptedButMissingHistoryIsExplicitlyUnknown()
    {
        var ticket = New();
        ticket.ChangeStatus(TicketStatus.InProgress, Local(4, 17));
        Assert.Equal("active", Evaluate(ticket, Local(7, 10)).State);
        var missing = new ResolutionSla(new(ticket.CreatedAt, ticket.UpdatedAt, ticket.Priority, ticket.Status, 1), Local(7, 10), Calendar).Finish();
        Assert.Equal("unknown", missing.State);
        Assert.Null(missing.IsBreached);
        Assert.Null(missing.Consumed);
        Assert.Null(missing.EstimatedDueAt);
    }

    [Fact]
    public void CalendarCountsWholeWeeksAndOpeningOutsideBusinessHours()
    {
        Assert.Equal(TimeSpan.FromHours(45), Calendar.Between(Local(7, 9), Local(14, 9)));
        Assert.Equal(TimeSpan.FromHours(90), Calendar.Between(Local(7, 9), Local(21, 9)));
        Assert.Equal(Local(7, 13), Calendar.Add(Local(5, 12), TimeSpan.FromHours(4)));
        Assert.Equal(TimeSpan.Zero, Calendar.Between(Local(4, 18), Local(7, 9)));
    }
}
