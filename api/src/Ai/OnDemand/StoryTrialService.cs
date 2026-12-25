// ----------------------------------------------------------------------------
//  StoryTrialService - lets an operator see what "Make us a story" would do with a list of
//  ideas, before any family can use it (ai-on-demand-generation/01).
//
//  SAME CHECKS AS FAMILIES GET: every idea goes through the word filter and
//  CheckedStoryWriter, so a trial shows what players would really see. It also says which
//  check stopped an idea, which a family is never told.
//
//  WORKS WHILE THE FEATURE IS SWITCHED OFF, because its purpose is deciding whether to switch
//  it on. It still needs the word filter's self-check, Content Safety and AI.
//
//  SPENDING: one trial at a time, ten ideas at most, all inside the monthly spending cap. The
//  cost shown is how much the month's estimated total grew, so it includes any other AI use
//  in those minutes.
//
//  KEPT IN MEMORY ONLY, until the next trial or a restart. Nothing here can reach a player.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Ai.TextSafety;
using QuibbleStone.Api.Content.Factory;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Ai.OnDemand;

/// <summary>What happened to one idea.</summary>
/// <param name="Idea">The idea as the operator typed it, tidied.</param>
/// <param name="Outcome">"made", "refused" (a check said no) or "unavailable" (something could not answer).</param>
/// <param name="StoppedBy">What stopped it, or null when a story was made.</param>
/// <param name="Title">The story's title, or null.</param>
/// <param name="Preview">The story with example words filled in, or empty.</param>
/// <param name="Seconds">How long a family would have waited.</param>
public sealed record StoryTrialItem(
    string Idea, string Outcome, string? StoppedBy, string? Title, IReadOnlyList<StoryPreviewPartDto> Preview, double Seconds);

/// <summary>The latest trial, finished or not.</summary>
/// <param name="Requested">How many ideas it was given.</param>
/// <param name="Items">The ideas finished so far, in order.</param>
/// <param name="Running">True until the last idea is done.</param>
/// <param name="CostUsd">The estimated AI cost, or null while running or when it could not be read.</param>
public sealed record StoryTrial(int Requested, IReadOnlyList<StoryTrialItem> Items, bool Running, decimal? CostUsd);

/// <summary>Runs one trial at a time in the background. Singleton.</summary>
public sealed class StoryTrialService
{
    /// <summary>The most ideas one trial may hold.</summary>
    public const int MaxIdeas = 10;

    private readonly object _gate = new();
    private StoryTrial? _latest;

    private readonly CheckedStoryWriter _writer;
    private readonly IContentSafetyFilter _wordFilter;
    private readonly ITextSafety _textSafety;
    private readonly AiSafetySelfCheck _selfCheck;
    private readonly SystemFlagEvaluator _systemFlags;
    private readonly IMonthlySpendStore? _spend;
    private readonly ILogger<StoryTrialService> _logger;

    /// <param name="spend">Missing when no storage is configured (local development). The cost is then unknown.</param>
    public StoryTrialService(
        CheckedStoryWriter writer,
        IContentSafetyFilter wordFilter,
        ITextSafety textSafety,
        AiSafetySelfCheck selfCheck,
        SystemFlagEvaluator systemFlags,
        ILogger<StoryTrialService> logger,
        IMonthlySpendStore? spend = null)
    {
        _writer = writer;
        _wordFilter = wordFilter;
        _textSafety = textSafety;
        _selfCheck = selfCheck;
        _systemFlags = systemFlags;
        _logger = logger;
        _spend = spend;
    }

    /// <summary>The latest trial since the app started, or null.</summary>
    public StoryTrial? Latest
    {
        get
        {
            lock (_gate)
            {
                return _latest;
            }
        }
    }

    /// <summary>Why no trial can start, in words for the console, or null when one can.</summary>
    public async Task<string?> ProblemAsync(CancellationToken cancellationToken = default) =>
        !_textSafety.IsConfigured ? "Content Safety is not connected on this server."
        : !await _selfCheck.IsPassingAsync(cancellationToken) ? "The word filter is not strong enough for AI stories."
        : !await _systemFlags.IsEffectivelyEnabledAsync(SettingsCatalog.AiEnabled, cancellationToken) ? "AI is not set up or is switched off."
        : null;

    /// <summary>
    /// Starts a trial and returns it, or null when one is already running. The caller has
    /// checked <see cref="ProblemAsync"/> and the ideas' number and length.
    /// </summary>
    /// <param name="ideas">Between one and <see cref="MaxIdeas"/> cleaned ideas.</param>
    /// <param name="thinkFirst">Lets the AI think before writing, to compare its quality and cost. Families never get this.</param>
    public StoryTrial? TryStart(IReadOnlyList<string> ideas, bool thinkFirst)
    {
        lock (_gate)
        {
            if (_latest is { Running: true })
            {
                return null;
            }

            _latest = new StoryTrial(ideas.Count, [], Running: true, CostUsd: null);
        }

        // Not awaited: ten stories take minutes, so the console polls instead.
        _ = Task.Run(() => RunAsync(ideas, thinkFirst));
        return Latest;
    }

    /// <summary>Runs every idea in turn. Nothing awaits this, so it must not throw.</summary>
    private async Task RunAsync(IReadOnlyList<string> ideas, bool thinkFirst)
    {
        var before = await ReadSpendAsync();
        foreach (var idea in ideas)
        {
            var item = await TryIdeaAsync(idea, thinkFirst);
            Update(trial => trial with { Items = [.. trial.Items, item] });
        }

        var after = await ReadSpendAsync();
        // A total that went down means a new month began part-way through.
        Update(trial => trial with { Running = false, CostUsd = after >= before ? after - before : null });
    }

    private async Task<StoryTrialItem> TryIdeaAsync(string idea, bool thinkFirst)
    {
        var started = TimeProvider.System.GetTimestamp();
        StoryRequestResult result;
        try
        {
            result = (await _wordFilter.CheckAsync(idea)).IsAllowed
                // A key of its own per idea, as each would be the first request of a new room.
                ? await _writer.WriteAsync(idea, $"story-trial:{Guid.NewGuid():N}", thinkFirst)
                : new StoryRequestResult(StoryRequestOutcome.Refused, StoppedBy: "the word filter on the idea");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "A story trial idea failed.");
            result = new StoryRequestResult(StoryRequestOutcome.Unavailable, StoppedBy: "an unexpected error");
        }

        return new StoryTrialItem(
            idea,
            result.Outcome.ToString().ToLowerInvariant(),
            result.StoppedBy,
            result.Draft?.Title,
            result.Draft is { } draft ? StoryPreview.Parts(draft) : [],
            Math.Round(TimeProvider.System.GetElapsedTime(started).TotalSeconds, 1));
    }

    private async Task<decimal?> ReadSpendAsync()
    {
        try
        {
            return _spend is null ? null : await _spend.TryReadMonthTotalUsdAsync(DateTimeOffset.UtcNow.ToString("yyyy-MM"));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The AI spend total could not be read for a story trial.");
            return null;
        }
    }

    private void Update(Func<StoryTrial, StoryTrial> change)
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
