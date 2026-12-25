// ----------------------------------------------------------------------------
//  StoryMakerService - "Make us a story": a family types an idea and their room gets a
//  story nobody else has (ai-on-demand-generation/01).
//
//  This is the feature's front desk. It decides who may ask, counts stories, runs
//  CheckedStoryWriter in the background, and holds each room's stories until they are
//  played, thrown away or reported.
//
//  WHO MAY ASK: the person holding the host role, on a phone signed in as an adult. The
//  hub passes that adult's family, or null. The room must also hold the ai.storyOnRequest
//  capability, which is free today and can move into a paid plan without a change here.
//
//  WHEN IT IS OFFERED AT ALL: the operator's switch is on, the word filter passes its
//  self-check, Content Safety is connected, and AI is available. If any one is missing the
//  button does not appear.
//
//  WHAT IS KEPT: the typed idea is never stored or logged. A story lives only as long as
//  its room (a ConditionalWeakTable keyed by Room, so it needs no cleanup). The exception
//  is a story someone reports, which is saved for the operator to read. No story here
//  ever joins the shared library.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Runtime.CompilerServices;
using QuibbleStone.Api.Ai.TextSafety;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Content.Factory;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Ai.OnDemand;

/// <summary>A story waiting for the host to read, play or throw away.</summary>
/// <param name="Id">Passed back to play, throw away or report it.</param>
/// <param name="Title">The story's title.</param>
/// <param name="Preview">The story filled in with example words, for "Read it first".</param>
public sealed record MadeStoryDto(string Id, string Title, IReadOnlyList<StoryPreviewPartDto> Preview);

/// <summary>Everything the host's screen needs. Mirrored by StoryMakerInfo in useGameHub.ts.</summary>
/// <param name="State">One of the <see cref="StoryMakerStates"/>.</param>
/// <param name="Left">How many more stories this family can have today.</param>
/// <param name="Story">The story waiting for the host, or null.</param>
/// <param name="Message">A friendly note about the last request, or null.</param>
public sealed record StoryMakerDto(string State, int Left = 0, MadeStoryDto? Story = null, string? Message = null);

/// <summary>The values of <see cref="StoryMakerDto.State"/>.</summary>
public static class StoryMakerStates
{
    /// <summary>Not available: show nothing.</summary>
    public const string Off = "off";

    /// <summary>Available, but this phone is not signed in as an adult.</summary>
    public const string NeedsGrownUp = "needs-grown-up";

    /// <summary>Ready for an idea.</summary>
    public const string Open = "open";

    /// <summary>A story is being written.</summary>
    public const string Making = "making";
}

/// <summary>Runs "Make us a story" for every room. Singleton.</summary>
public sealed class StoryMakerService
{
    /// <summary>Starts every story id made here. The web app hides favorites and public links for it.</summary>
    public const string IdPrefix = "asked-";

    private const string RefusedMessage = "That idea didn't turn into a story we can use. Try a different one!";
    private const string UnavailableMessage = "We couldn't make a story right now. Play one of ours, or try again later.";
    private const string NoneLeftMessage = "You've made all of today's stories. Come back tomorrow for more!";

    // Quota is counted apart from the word jumble, so neither feature can starve the other.
    private const string MeterPrefix = "story-request:";

    private sealed record Made(StoryCandidate Candidate, StoryTemplate Template, StoryDraft Draft);

    /// <summary>One room's stories. Lock on the object itself.</summary>
    private sealed class RoomStories
    {
        public Dictionary<string, Made> ById { get; } = new(StringComparer.Ordinal);
        public string? WaitingId { get; set; }
        public bool Making { get; set; }
    }

    private readonly ConditionalWeakTable<Room, RoomStories> _byRoom = [];
    private readonly CheckedStoryWriter _writer;
    private readonly StoryAllowance _allowance;
    private readonly IContentSafetyFilter _wordFilter;
    private readonly ITextSafety _textSafety;
    private readonly AiFeatureSwitch _switch;
    private readonly SystemFlagEvaluator _systemFlags;
    private readonly IStoryCandidateStore _reports;
    private readonly ILogger<StoryMakerService> _logger;

    public StoryMakerService(
        CheckedStoryWriter writer,
        StoryAllowance allowance,
        IContentSafetyFilter wordFilter,
        ITextSafety textSafety,
        AiFeatureSwitch featureSwitch,
        SystemFlagEvaluator systemFlags,
        IStoryCandidateStore reports,
        ILogger<StoryMakerService> logger)
    {
        _writer = writer;
        _allowance = allowance;
        _wordFilter = wordFilter;
        _textSafety = textSafety;
        _switch = featureSwitch;
        _systemFlags = systemFlags;
        _reports = reports;
        _logger = logger;
    }

    /// <summary>What the host's screen should show right now.</summary>
    /// <param name="room">The room.</param>
    /// <param name="family">The signed-in adult's family, or null when this phone has none.</param>
    /// <param name="message">A note to pass along, or null.</param>
    public async Task<StoryMakerDto> GetAsync(Room room, string? family, string? message = null)
    {
        if (!await IsOfferedAsync(room))
        {
            return new StoryMakerDto(StoryMakerStates.Off);
        }

        if (family is null)
        {
            return new StoryMakerDto(StoryMakerStates.NeedsGrownUp);
        }

        var stories = _byRoom.GetOrCreateValue(room);
        lock (stories)
        {
            var waiting = stories.WaitingId is { } id && stories.ById.TryGetValue(id, out var made)
                ? new MadeStoryDto(id, made.Draft.Title, StoryPreview.Parts(made.Draft))
                : null;
            return new StoryMakerDto(
                stories.Making ? StoryMakerStates.Making : StoryMakerStates.Open,
                _allowance.Left(family),
                waiting,
                message);
        }
    }

    /// <summary>
    /// Starts a story and returns at once. <paramref name="whenDone"/> gets the new state when
    /// it finishes, which takes up to a couple of minutes. An idea that cannot be used comes
    /// straight back with a message instead.
    /// </summary>
    /// <param name="room">The room asking.</param>
    /// <param name="family">The signed-in adult's family, or null.</param>
    /// <param name="typed">What they typed.</param>
    /// <param name="whenDone">Tells the host's screen. Must not throw.</param>
    public async Task<StoryMakerDto> StartAsync(Room room, string? family, string? typed, Func<StoryMakerDto, Task> whenDone)
    {
        var now = await GetAsync(room, family);
        if (now.State != StoryMakerStates.Open || family is null)
        {
            return now;
        }

        var idea = StoryWish.Clean(typed);
        if (StoryWish.LengthProblem(idea) is { } tooShortOrLong)
        {
            return now with { Message = tooShortOrLong };
        }

        // Free and instant, so it does not use up a story.
        if (await _wordFilter.CheckAsync(idea) is { IsAllowed: false } blocked)
        {
            return now with { Message = blocked.Message };
        }

        var stories = _byRoom.GetOrCreateValue(room);
        lock (stories)
        {
            if (stories.Making)
            {
                return now with { State = StoryMakerStates.Making };
            }

            if (!_allowance.TryTake(family))
            {
                return now with { Left = 0, Message = NoneLeftMessage };
            }

            stories.Making = true;
            ForgetWaiting(stories);
        }

        // Not awaited: a hub connection runs one call at a time, so waiting here would freeze
        // the host's other buttons.
        _ = MakeAsync(room, stories, family, idea, whenDone);
        return await GetAsync(room, family);
    }

    /// <summary>
    /// The catalog entry for one of this room's own stories, or null when the id is not one of
    /// them or the feature has been switched off since.
    /// </summary>
    public async Task<TemplateCatalogEntry?> FindPlayableAsync(Room room, string? storyId) =>
        FindStory(room, storyId) is { } story && await IsOfferedAsync(room) ? TemplateCatalogEntry.For(story) : null;

    /// <summary>The full text of one of this room's own stories, or null. Works with the feature off, so a round in progress can finish.</summary>
    public StoryTemplate? FindStory(Room room, string? storyId)
    {
        if (storyId is null || !_byRoom.TryGetValue(room, out var stories))
        {
            return null;
        }

        lock (stories)
        {
            return stories.ById.GetValueOrDefault(storyId)?.Template;
        }
    }

    /// <summary>Notes that the waiting story is now being played, so it stops being offered. It can still be replayed.</summary>
    public void MarkPlayed(Room room, string storyId)
    {
        if (!_byRoom.TryGetValue(room, out var stories))
        {
            return;
        }

        lock (stories)
        {
            if (stories.WaitingId == storyId)
            {
                stories.WaitingId = null;
            }
        }
    }

    /// <summary>Throws away the story waiting for the host. It still counts toward today's stories.</summary>
    public void ThrowAway(Room room)
    {
        if (_byRoom.TryGetValue(room, out var stories))
        {
            lock (stories)
            {
                ForgetWaiting(stories);
            }
        }
    }

    /// <summary>
    /// Takes a story away from the room for good and saves it for the operator. Returns false
    /// when the room has no such story. Removing it always succeeds, even if saving does not.
    /// </summary>
    public async Task<bool> ReportAsync(Room room, string? storyId)
    {
        if (storyId is null || !_byRoom.TryGetValue(room, out var stories))
        {
            return false;
        }

        Made? made;
        lock (stories)
        {
            if (!stories.ById.Remove(storyId, out made))
            {
                return false;
            }

            if (stories.WaitingId == storyId)
            {
                stories.WaitingId = null;
            }
        }

        try
        {
            await _reports.SaveAsync(made.Candidate with { Status = StoryCandidateStatus.Reported, ReviewedUtc = DateTimeOffset.UtcNow });
            _logger.LogWarning("On-request story {StoryId} was reported and is waiting in the console.", storyId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "On-request story {StoryId} was reported but could not be saved for review.", storyId);
        }

        return true;
    }

    /// <summary>Writes one story and announces the result. Nothing awaits this, so it must not throw.</summary>
    private async Task MakeAsync(Room room, RoomStories stories, string family, string idea, Func<StoryMakerDto, Task> whenDone)
    {
        var result = new StoryRequestResult(StoryRequestOutcome.Unavailable);
        try
        {
            result = await _writer.WriteAsync(idea, MeterPrefix + room.InstanceId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Making an on-request story failed.");
        }

        if (result.Draft is null)
        {
            _allowance.GiveBack(family);
        }

        lock (stories)
        {
            stories.Making = false;
            if (result.Draft is { } draft)
            {
                var candidate = new StoryCandidate(
                    Id: $"{IdPrefix}{Guid.NewGuid():N}",
                    BatchId: "on-request",
                    Script: StoryScript.Format(draft),
                    FamilySafe: true,
                    Status: StoryCandidateStatus.Pending,
                    ModelId: result.ModelId,
                    CreatedUtc: DateTimeOffset.UtcNow,
                    ReviewedUtc: null);
                stories.ById[candidate.Id] = new Made(candidate, ApprovedStoryLibrary.ToTemplate(candidate, draft), draft);
                stories.WaitingId = candidate.Id;
            }
        }

        try
        {
            await whenDone(await GetAsync(room, family, result.Outcome switch
            {
                StoryRequestOutcome.Made => null,
                StoryRequestOutcome.Refused => RefusedMessage,
                _ => UnavailableMessage,
            }));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The host could not be told that their story request finished.");
        }
    }

    private async Task<bool> IsOfferedAsync(Room room) =>
        _textSafety.IsConfigured
        && (room.Entitlements?.IsUnlocked(EntitlementCatalog.AiStoryOnRequest) ?? false)
        && (await _switch.GetStatusAsync(SettingsCatalog.AiStoryRequestsEnabled)).Enabled
        && await _systemFlags.IsEffectivelyEnabledAsync(SettingsCatalog.AiEnabled);

    /// <summary>Drops the unplayed story, if there is one. Call under the lock.</summary>
    private static void ForgetWaiting(RoomStories stories)
    {
        if (stories.WaitingId is { } id)
        {
            stories.ById.Remove(id);
            stories.WaitingId = null;
        }
    }
}
