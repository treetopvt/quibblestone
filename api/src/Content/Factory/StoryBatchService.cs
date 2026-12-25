// ----------------------------------------------------------------------------
//  StoryBatchService - runs story batches in the background (ai-content-factory/01).
//
//  A batch of ten stories takes a minute or two, far too long for one web request, so
//  the console queues a batch here and polls for progress. This is an in-app hosted
//  service rather than an Azure Function, as the feature's design notes call for.
//
//  ONE BATCH AT A TIME: a second request while one is queued or running is refused, so
//  a double click cannot double the spend.
//
//  STOPS WHEN IT SHOULD: before every story it re-reads the feature switch and the
//  system-wide AI kill switch, and it stops as soon as the cost gate says no. Stories
//  already written stay in the review queue. Attempts are capped, so a model that
//  keeps misbehaving cannot loop.
//
//  Batch progress lives in memory: a restart forgets an unfinished batch but never the
//  stories it had already saved.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Threading.Channels;
using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Content.Factory;

/// <summary>A snapshot of the latest batch for the console.</summary>
/// <param name="Id">The batch id its stories carry.</param>
/// <param name="Requested">How many stories were asked for.</param>
/// <param name="Written">How many are now waiting for review.</param>
/// <param name="Discarded">How many attempts were thrown away as unsafe or malformed.</param>
/// <param name="Running">True until the batch has finished or stopped.</param>
/// <param name="Message">Why the batch fell short, or null when it did not.</param>
public sealed record StoryBatchProgress(string Id, int Requested, int Written, int Discarded, bool Running, string? Message);

/// <summary>Queues and runs story batches, one at a time.</summary>
public sealed class StoryBatchService : BackgroundService
{
    /// <summary>The most stories one batch may ask for.</summary>
    public const int MaxBatchSize = 10;

    private sealed record Job(string Id, int Count, string? Theme, bool FamilySafe);

    private readonly Channel<Job> _jobs = Channel.CreateUnbounded<Job>();
    private readonly object _gate = new();
    private StoryBatchProgress? _latest;

    private readonly StoryWriter _writer;
    private readonly IStoryCandidateStore _store;
    private readonly AiFeatureSwitch _switch;
    private readonly SystemFlagEvaluator _systemFlags;
    private readonly ILogger<StoryBatchService> _logger;

    public StoryBatchService(
        StoryWriter writer,
        IStoryCandidateStore store,
        AiFeatureSwitch featureSwitch,
        SystemFlagEvaluator systemFlags,
        ILogger<StoryBatchService> logger)
    {
        _writer = writer;
        _store = store;
        _switch = featureSwitch;
        _systemFlags = systemFlags;
        _logger = logger;
    }

    /// <summary>The most recent batch since the app started, or null.</summary>
    public StoryBatchProgress? Latest
    {
        get
        {
            lock (_gate)
            {
                return _latest;
            }
        }
    }

    /// <summary>
    /// Queues a batch, or returns null when one is already queued or running. The caller
    /// has already validated the count and theme and checked the feature switch.
    /// </summary>
    public StoryBatchProgress? TryStart(int count, string? theme, bool familySafe)
    {
        lock (_gate)
        {
            if (_latest is { Running: true })
            {
                return null;
            }

            var id = Guid.NewGuid().ToString("N")[..12];
            _latest = new StoryBatchProgress(id, count, Written: 0, Discarded: 0, Running: true, Message: null);
            _jobs.Writer.TryWrite(new Job(id, count, theme, familySafe));
            return _latest;
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _jobs.Reader.ReadAllAsync(stoppingToken))
        {
            string? message;
            try
            {
                message = await RunAsync(job, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // One failed batch must not take down the worker or the app.
                _logger.LogError(ex, "Story batch {BatchId} failed.", job.Id);
                message = "The batch stopped because of an unexpected error. Any stories already written are in the queue.";
            }

            Update(progress => progress with { Running = false, Message = message });
        }
    }

    /// <summary>Runs one batch to its end. Returns why it fell short, or null when it wrote everything asked for.</summary>
    private async Task<string?> RunAsync(Job job, CancellationToken cancellationToken)
    {
        var titles = new List<string>();
        for (var attempt = 0; titles.Count < job.Count && attempt < job.Count * 2; attempt++)
        {
            if (!await MayRunAsync(cancellationToken))
            {
                return "The batch stopped because AI stories were switched off.";
            }

            var result = await _writer.WriteAsync(job.Theme, job.FamilySafe, titles, $"story-batch:{job.Id}", cancellationToken);
            if (result.Outcome == StoryWriteOutcome.Unavailable)
            {
                return "The batch stopped because AI is unavailable or the spending cap or usage limit was reached.";
            }

            if (result.Draft is not { } draft)
            {
                Update(progress => progress with { Discarded = progress.Discarded + 1 });
                continue;
            }

            await _store.SaveAsync(
                new StoryCandidate(
                    Id: $"ai-{Guid.NewGuid():N}",
                    BatchId: job.Id,
                    Script: StoryScript.Format(draft),
                    FamilySafe: job.FamilySafe,
                    Status: StoryCandidateStatus.Pending,
                    ModelId: result.ModelId,
                    CreatedUtc: DateTimeOffset.UtcNow,
                    ReviewedUtc: null),
                cancellationToken);
            titles.Add(draft.Title);
            Update(progress => progress with { Written = progress.Written + 1 });
        }

        return titles.Count == job.Count ? null : "Some stories were thrown away because they were unsafe or badly formed.";
    }

    private async Task<bool> MayRunAsync(CancellationToken cancellationToken) =>
        (await _switch.GetStatusAsync(SettingsCatalog.AiStoriesEnabled, cancellationToken)).Enabled
        && await _systemFlags.IsEffectivelyEnabledAsync(SettingsCatalog.AiEnabled, cancellationToken);

    private void Update(Func<StoryBatchProgress, StoryBatchProgress> change)
    {
        lock (_gate)
        {
            if (_latest is not null)
            {
                _latest = change(_latest);
            }
        }
    }
}
