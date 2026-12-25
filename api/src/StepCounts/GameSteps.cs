// ----------------------------------------------------------------------------
//  GameSteps - which steps ONE room has already reached (analytics/02).
//
//  Lives on the Room, in memory, and disappears with it. It makes each step count at
//  most once per game, however many players join or rounds are played. It also remembers
//  the day the room opened: every step of a game is counted on that day, so a game that
//  runs past midnight cannot show up as "finished" on a day it was never "created".
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.StepCounts;

public sealed class GameSteps
{
    private readonly object _gate = new();
    private readonly HashSet<string> _reached = new(StringComparer.Ordinal);

    /// <summary>The day this game's steps are counted on.</summary>
    public DateOnly Day { get; } = StepDay.Today();

    /// <summary>
    /// Marks a step as reached. Returns true only the first time, and only when the step it
    /// depends on (<paramref name="after"/>, if any) has been reached already.
    /// </summary>
    public bool TryReach(string step, string? after = null)
    {
        lock (_gate)
        {
            return (after is null || _reached.Contains(after)) && _reached.Add(step);
        }
    }
}
