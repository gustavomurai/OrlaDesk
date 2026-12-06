namespace OrlaDesk.Domain.Tickets;

public sealed class BusinessCalendar
{
    public const string TimeZoneId = "America/Sao_Paulo";
    public TimeZoneInfo Zone { get; }

    public BusinessCalendar()
    {
        // .NET supports IANA on Windows with ICU; the Windows ID is its explicit platform equivalent.
        try { Zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId); }
        catch (TimeZoneNotFoundException) { Zone = TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time"); }
    }

    private static bool IsWorkingDay(DateTime day) => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
    private DateTimeOffset At(DateTime day, int hour)
    {
        var local = DateTime.SpecifyKind(day.Date.AddHours(hour), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }

    public TimeSpan Between(DateTimeOffset start, DateTimeOffset end)
    {
        if (end < start) throw new ArgumentOutOfRangeException(nameof(end));
        var first = TimeZoneInfo.ConvertTime(start, Zone).Date;
        var last = TimeZoneInfo.ConvertTime(end, Zone).Date;
        TimeSpan Part(DateTime day)
        {
            if (!IsWorkingDay(day)) return TimeSpan.Zero;
            var from = start > At(day, 9) ? start : At(day, 9);
            var to = end < At(day, 18) ? end : At(day, 18);
            return to > from ? to - from : TimeSpan.Zero;
        }
        if (first == last) return Part(first);
        var middleDays = (last - first).Days - 1;
        var workingDays = middleDays / 7 * 5;
        for (var index = 0; index < middleDays % 7; index++)
            if (IsWorkingDay(first.AddDays(1 + index))) workingDays++;
        return Part(first) + Part(last) + TimeSpan.FromHours(workingDays * 9L);
    }

    public DateTimeOffset Add(DateTimeOffset start, TimeSpan duration)
    {
        if (duration < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
        var cursor = start;
        while (true)
        {
            var day = TimeZoneInfo.ConvertTime(cursor, Zone).Date;
            if (!IsWorkingDay(day) || cursor >= At(day, 18)) { cursor = At(day.AddDays(1), 9); continue; }
            if (cursor < At(day, 9)) cursor = At(day, 9);
            var available = At(day, 18) - cursor;
            if (duration <= available) return (cursor + duration).ToUniversalTime();
            duration -= available;
            cursor = At(day.AddDays(1), 9);
        }
    }
}
