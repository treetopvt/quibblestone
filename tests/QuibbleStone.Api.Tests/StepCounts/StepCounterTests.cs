// ----------------------------------------------------------------------------
//  StepCounterTests - counts survive a storage failure, are saved on shutdown, and land
//  on the right day (analytics/02, AC-03, AC-06).
// ----------------------------------------------------------------------------

using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.StepCounts;

namespace QuibbleStone.Api.Tests.StepCounts;

public sealed class StepCounterTests
{
    private readonly FlakyStore _store = new();
    private readonly StepCounter _counter;

    public StepCounterTests() => _counter = new StepCounter(_store, NullLogger<StepCounter>.Instance);

    [Fact]
    public async Task Counts_wait_for_storage_to_come_back()
    {
        _store.IsDown = true;
        _counter.Count(StepNames.InviteOpened);
        _counter.Count(StepNames.InviteOpened);
        await _counter.FlushAsync(CancellationToken.None);

        _store.IsDown = false;
        _counter.Count(StepNames.InviteOpened);
        await _counter.FlushAsync(CancellationToken.None);
        await _counter.FlushAsync(CancellationToken.None);

        Assert.Equal(3, await _store.TotalAsync(StepNames.InviteOpened));
    }

    [Fact]
    public async Task Nothing_is_lost_when_many_games_count_during_a_save()
    {
        var counting = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                _counter.Count(StepNames.InviteOpened);
            }
        }));
        var saving = Enumerable.Range(0, 20).Select(_ => _counter.FlushAsync(CancellationToken.None));
        await Task.WhenAll(counting.Concat(saving));
        await _counter.FlushAsync(CancellationToken.None);

        Assert.Equal(8000, await _store.TotalAsync(StepNames.InviteOpened));
    }

    [Fact]
    public async Task A_clean_shutdown_saves_what_was_counted()
    {
        using var service = new StepFlushService(_counter);
        await service.StartAsync(CancellationToken.None);
        _counter.Count(StepNames.InviteOpened);
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(1, await _store.TotalAsync(StepNames.InviteOpened));
    }

    [Theory]
    [InlineData("2026-12-26T04:59:00Z", "2026-12-25")] // 11:59 pm Eastern
    [InlineData("2026-12-26T05:01:00Z", "2026-12-26")]
    [InlineData("2026-07-01T03:59:00Z", "2026-06-30")] // summer time
    public void A_game_night_belongs_to_its_US_Eastern_day(string moment, string day) =>
        Assert.Equal(DateOnly.Parse(day), StepDay.Of(DateTimeOffset.Parse(moment)));

    private sealed class FlakyStore : IStepTotalsStore
    {
        private readonly InMemoryStepTotalsStore _inner = new();
        public bool IsDown { get; set; }

        public Task AddAsync(DateOnly day, string step, int amount, CancellationToken cancellationToken) =>
            IsDown ? throw new InvalidOperationException("down") : _inner.AddAsync(day, step, amount, cancellationToken);

        public Task<IReadOnlyDictionary<string, long>> SumAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
            _inner.SumAsync(from, to, cancellationToken);

        public async Task<long> TotalAsync(string step) =>
            (await SumAsync(DateOnly.MinValue, DateOnly.MaxValue, CancellationToken.None)).GetValueOrDefault(step);
    }
}
