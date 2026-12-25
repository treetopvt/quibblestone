// ----------------------------------------------------------------------------
//  IStepTotalsStore - where the daily step totals are kept (analytics/02).
//
//  In memory with no setup (local dev, CI), or in Azure Table Storage when a storage
//  connection is configured. Both hold only (day, step, number).
// ----------------------------------------------------------------------------

using System.Collections.Concurrent;

namespace QuibbleStone.Api.StepCounts;

public interface IStepTotalsStore
{
    /// <summary>Adds to one day's total for one step. Throws if the total could not be saved.</summary>
    Task AddAsync(DateOnly day, string step, int amount, CancellationToken cancellationToken);

    /// <summary>Totals per step over an inclusive range of days. A step nobody reached is absent.</summary>
    Task<IReadOnlyDictionary<string, long>> SumAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

/// <summary>The zero-setup store. Totals last as long as the process.</summary>
public sealed class InMemoryStepTotalsStore : IStepTotalsStore
{
    private readonly ConcurrentDictionary<(DateOnly Day, string Step), long> _totals = new();

    public Task AddAsync(DateOnly day, string step, int amount, CancellationToken cancellationToken)
    {
        _totals.AddOrUpdate((day, step), amount, (_, current) => current + amount);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<string, long>> SumAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, long>>(_totals
            .Where(entry => entry.Key.Day >= from && entry.Key.Day <= to)
            .GroupBy(entry => entry.Key.Step)
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Value)));
}
