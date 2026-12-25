// ----------------------------------------------------------------------------
//  ApprovedStoryLibrary - the approved AI stories players may be dealt
//  (ai-content-factory/03).
//
//  WHERE IT SITS: the candidate store holds every generated story; this class keeps an
//  in-memory copy of the playable ones, in the same StoryTemplate shape as pack stories.
//  TemplateCatalog adds them to the ONE selection pipeline, so the age gate, mode rules,
//  length and freshness treat them exactly like a hand-written story. Solo play reads
//  them through GET /api/stories.
//
//  A STORY IS PLAYABLE ONLY WHEN ALL OF THESE HOLD:
//    1. An operator approved it.
//    2. The ai.stories.play.enabled setting is on and the safety self-check passes.
//    3. Every line passes moderation again when it is loaded, so a story approved under
//       an older filter drops out when a stricter one ships.
//
//  WHY A COPY: starting a round must never wait on storage. The copy refreshes at once
//  when an operator approves or withdraws a story, and every minute otherwise, which is
//  how other app instances and a changed setting catch up. If a refresh fails, the last
//  good copy stays in play.
//
//  WITHDRAWN MID-ROUND: Find still answers for a story that has left the pool, because a
//  player who reconnects to a round already using it needs the text to finish.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Collections.Concurrent;
using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Content.Factory;

/// <summary>Holds the approved stories in memory and keeps them fresh. Singleton and background worker.</summary>
public sealed class ApprovedStoryLibrary : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

    private sealed record Snapshot(IReadOnlyList<StoryTemplate> Stories, IReadOnlyList<TemplateCatalogEntry> Entries)
    {
        public static readonly Snapshot Empty = new([], []);
    }

    private readonly IStoryCandidateStore _store;
    private readonly AiFeatureSwitch _switch;
    private readonly IAiOutputModerator _moderator;
    private readonly ILogger<ApprovedStoryLibrary> _logger;

    // One refresh at a time, so a slow older read can never overwrite a newer one.
    private readonly SemaphoreSlim _refreshing = new(1, 1);

    // Every story that has been playable since the app started (see WITHDRAWN MID-ROUND).
    private readonly ConcurrentDictionary<string, StoryTemplate> _known = new(StringComparer.Ordinal);

    // The script last found safe, by candidate id, so an unchanged story is not checked every
    // minute. Failures are not remembered: a moderation outage must not bench a story for good.
    private Dictionary<string, string> _passed = [];

    private volatile Snapshot _current = Snapshot.Empty;

    public ApprovedStoryLibrary(
        IStoryCandidateStore store,
        AiFeatureSwitch featureSwitch,
        IAiOutputModerator moderator,
        ILogger<ApprovedStoryLibrary> logger)
    {
        _store = store;
        _switch = featureSwitch;
        _moderator = moderator;
        _logger = logger;
    }

    /// <summary>The stories players may be dealt right now. Empty while the feature is off.</summary>
    public IReadOnlyList<StoryTemplate> Stories => _current.Stories;

    /// <summary><see cref="Stories"/> as selection-pipeline entries.</summary>
    public IReadOnlyList<TemplateCatalogEntry> Entries => _current.Entries;

    /// <summary>The text of a story that is, or recently was, playable. Null for anything else.</summary>
    public StoryTemplate? Find(string templateId) => _known.GetValueOrDefault(templateId);

    /// <summary>
    /// Reloads the playable stories. Never throws for a storage or moderation fault: the last
    /// good copy stays in play and the next refresh tries again.
    /// </summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _refreshing.WaitAsync(cancellationToken);
        try
        {
            var status = await _switch.GetStatusAsync(SettingsCatalog.AiStoriesPlayEnabled, cancellationToken);
            _current = status.Enabled ? await LoadAsync(cancellationToken) : Snapshot.Empty;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Approved stories could not be refreshed. Keeping the last good copy.");
        }
        finally
        {
            _refreshing.Release();
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(RefreshInterval);
        try
        {
            do
            {
                await RefreshAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down.
        }
    }

    private async Task<Snapshot> LoadAsync(CancellationToken cancellationToken)
    {
        var stories = new List<StoryTemplate>();
        var passed = new Dictionary<string, string>();
        foreach (var candidate in await _store.ListAsync(StoryCandidateStatus.Approved, cancellationToken))
        {
            var safe = _passed.GetValueOrDefault(candidate.Id) == candidate.Script || await IsSafeAsync(candidate, cancellationToken);
            if (!safe || StoryScript.Parse(candidate.Script).Draft is not { } draft)
            {
                _logger.LogWarning("Approved story {StoryId} is not playable: it no longer passes the checks.", candidate.Id);
                continue;
            }

            passed[candidate.Id] = candidate.Script;
            stories.Add(ToTemplate(candidate, draft));
        }

        _passed = passed;
        foreach (var story in stories)
        {
            _known[story.Id] = story;
        }

        return new Snapshot(stories, stories.Select(TemplateCatalogEntry.For).ToArray());
    }

    private async Task<bool> IsSafeAsync(StoryCandidate candidate, CancellationToken cancellationToken)
    {
        var lines = StoryScript.Lines(candidate.Script);
        var moderation = await _moderator.ModerateAsync(lines, candidate.FamilySafe, cancellationToken);
        return moderation.Safe.Count == lines.Count;
    }

    /// <summary>
    /// Maps a draft to the shape every player's screen renders. Public and pure so the
    /// mapping is testable without a store. The age tier comes from the candidate, never
    /// from the generated text.
    /// </summary>
    public static StoryTemplate ToTemplate(StoryCandidate candidate, StoryDraft draft)
    {
        var blankNumber = 0;
        var body = draft.Body
            .Select(segment => segment.Blank is { } blank
                ? new Content.StorySegment("blank", Blank: new Content.StoryBlank(
                    $"b{++blankNumber}",
                    blank.Category,
                    blank.Category.Replace('-', ' ').ToUpperInvariant(),
                    blank.Prompt,
                    blank.SubHint,
                    blank.SparkWords))
                : new Content.StorySegment("text", Text: segment.Text))
            .ToArray();
        var bank = draft.WordBank
            .SelectMany(group => group.Words.Select(word => new StoryWord(group.Category, word)))
            .ToArray();
        return new StoryTemplate(
            candidate.Id,
            draft.Title,
            body,
            new StoryTags(candidate.FamilySafe, candidate.FamilySafe ? "all-ages" : "teen-plus", draft.Themes),
            bank.Length > 0 ? bank : null);
    }
}
