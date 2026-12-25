// ----------------------------------------------------------------------------
//  RetentionSweepService - deletes expired data once a day (platform-devops/09,
//  issue #150).
//
//  WHAT IT DELETES (each store owns its own rule, see its DeleteExpiredAsync):
//    - Public story links past their expiry (30 days) or takedown restore window,
//      plus report counters whose story is gone.
//    - Saved stories in an UNCLAIMED vault past 90 days, and deleted stories past
//      their 30-day restore window. A claimed vault's stories never time out.
//    - Play and thumbs records past TableStorageTelemetrySink.RetentionDays.
//  It is handed only the three stores below, so it cannot reach purchases, accounts,
//  or the signed-in cloud gallery.
//
//  WHEN: shortly after startup, then every 24 hours. The early first run matters on
//  hosting that sleeps when idle, where the app may never stay up for a full day.
//
//  Reads already hide expired rows, so this is storage hygiene: a missed run never
//  shows anyone an expired story. One store failing does not stop the others, and the
//  next run retries. Logs carry counts and error types only, never a row's id or text.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Azure;
using QuibbleStone.Api.PublishedTales;
using QuibbleStone.Api.Telemetry;
using QuibbleStone.Api.Vault;

namespace QuibbleStone.Api.Retention;

/// <summary>The daily background job that deletes expired rows.</summary>
public sealed class RetentionSweepService : BackgroundService
{
    /// <summary>How long after startup the first run waits, so it does not compete with a cold start.</summary>
    public static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(1);

    /// <summary>The gap between runs.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly IReadOnlyList<IExpiringStore> _stores;
    private readonly ILogger<RetentionSweepService> _logger;
    private readonly TimeProvider _clock;

    /// <summary>Takes the stores that may hold expiring rows; ones that hold nothing are skipped.</summary>
    public RetentionSweepService(
        IVaultStore vault,
        IPublishedTaleStore publishedTales,
        ITelemetrySink telemetry,
        ILogger<RetentionSweepService> logger,
        TimeProvider? clock = null)
    {
        _stores = new object[] { vault, publishedTales, telemetry }.OfType<IExpiringStore>().ToList();
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(StartupDelay, _clock, stoppingToken);
        while (true)
        {
            await SweepOnceAsync(stoppingToken);
            await Task.Delay(Interval, _clock, stoppingToken);
        }
    }

    /// <summary>Runs one sweep over every store, isolating failures so one store cannot block another.</summary>
    public async Task SweepOnceAsync(CancellationToken ct = default)
    {
        var now = _clock.GetUtcNow();
        foreach (var store in _stores)
        {
            try
            {
                foreach (var deleted in await store.DeleteExpiredAsync(now, ct))
                {
                    _logger.LogInformation("Retention sweep deleted {Count} expired {Kind}.", deleted.Count, deleted.Kind);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // The type and code only: a storage error's message can quote the row it failed on.
                _logger.LogError(
                    "Retention sweep failed for {Store} ({Error} {Code}); the next run retries.",
                    store.GetType().Name,
                    ex.GetType().Name,
                    (ex as RequestFailedException)?.ErrorCode);
            }
        }
    }
}
