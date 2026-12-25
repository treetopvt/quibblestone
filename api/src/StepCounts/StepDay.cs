// ----------------------------------------------------------------------------
//  StepDay - which calendar day a step belongs to (analytics/02).
//
//  Days are US Eastern, not UTC: midnight UTC falls at 7 or 8 pm Eastern, which would
//  split a normal game night across two days. Falls back to UTC on a host without
//  time zone data, because a count on a slightly wrong day beats a failed game.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.StepCounts;

public static class StepDay
{
    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.TryFindSystemTimeZoneById("America/New_York", out var eastern) ? eastern : TimeZoneInfo.Utc;

    public static DateOnly Today() => Of(DateTimeOffset.UtcNow);

    public static DateOnly Of(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zone).DateTime);
}
