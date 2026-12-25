// ----------------------------------------------------------------------------
//  StepCounter - the one place a step is counted (analytics/02).
//
//  Counting only adds to a number in memory, so it can never slow down or break a game.
//  StepFlushService saves the numbers every few seconds. If a save fails, the numbers go
//  back in the queue for the next try. A crash can lose the last few seconds of counts,
//  which is fine for a usage total.
// ----------------------------------------------------------------------------

using System.Collections.Concurrent;

namespace QuibbleStone.Api.StepCounts;

public sealed class StepCounter
{
    private readonly ConcurrentDictionary<(DateOnly Day, string Step), int> _pending = new();
    private readonly SemaphoreSlim _flushGate = new(1, 1);
    private readonly IStepTotalsStore _store;
    private readonly ILogger<StepCounter> _logger;

    public StepCounter(IStepTotalsStore store, ILogger<StepCounter> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>Counts one step that is not tied to a game (an invite, a join), today.</summary>
    public void Count(string step) => Add(StepDay.Today(), step, 1);

    /// <summary>Counts a step the first time this game reaches it. See <see cref="GameSteps.TryReach"/>.</summary>
    public void CountOnce(GameSteps game, string step, string? after = null)
    {
        if (game.TryReach(step, after))
        {
            Add(game.Day, step, 1);
        }
    }

    /// <summary>Saves everything counted so far. Never throws for a storage failure.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        await _flushGate.WaitAsync(cancellationToken);
        try
        {
            foreach (var key in _pending.Keys)
            {
                if (_pending.TryRemove(key, out var amount) && !await TrySaveAsync(key.Day, key.Step, amount, cancellationToken))
                {
                    // Storage is down: keep the count, and leave the rest for the next flush.
                    Add(key.Day, key.Step, amount);
                    return;
                }
            }
        }
        finally
        {
            _flushGate.Release();
        }
    }

    private async Task<bool> TrySaveAsync(DateOnly day, string step, int amount, CancellationToken cancellationToken)
    {
        try
        {
            await _store.AddAsync(day, step, amount, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not save a step total for {Step}. It will be tried again.", step);
            return false;
        }
    }

    private void Add(DateOnly day, string step, int amount) =>
        _pending.AddOrUpdate((day, step), amount, (_, current) => current + amount);
}
