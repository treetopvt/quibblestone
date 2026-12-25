// ----------------------------------------------------------------------------
//  StoryCandidatesController - the operator's side of the AI story factory
//  (ai-content-factory/01-02): start a batch, read the queue, and approve, edit or
//  reject each story. All under /api/admin/story-candidates, all requiring the
//  Content operator scope.
//
//    GET  .                 -> switch status, latest batch, pending stories
//    POST batches           -> start a batch
//    PUT  {id}              -> save an edited story (still pending)
//    POST {id}/approve      -> mark it fit to publish
//    POST {id}/reject       -> turn it down
//    POST {id}/withdraw     -> take an approved story out of the game, back to pending
//    DELETE {id}            -> delete a story a player reported, once it has been read
//
//  APPROVAL IS THE ONLY WAY FORWARD: nothing else in the codebase sets Approved. Edits
//  and approvals re-run the same moderation as generation, so a story cannot be edited
//  past the filter, and a story generated under an older filter cannot be approved
//  under a stricter one.
//
//  AGE TIER IS FIXED: it comes from the batch and cannot be changed here, because each
//  tier was written and moderated to its own rules.
//
//  WITHDRAWING always works, even with every AI switch off: taking a story away from
//  players must never be the thing that is refused.
//
//  Writes go through the operator action log BEFORE they take effect, like every other
//  admin controller.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Content.Factory;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Admin;

/// <summary>A pending story as the console shows it.</summary>
/// <param name="Id">The key the review actions target.</param>
/// <param name="Title">The story's title.</param>
/// <param name="FamilySafe">True for all-ages, false for teen-plus.</param>
/// <param name="Themes">Theme tags.</param>
/// <param name="BlankCount">How many words players will be asked for.</param>
/// <param name="Preview">The story filled in with its own example words, so the joke can be judged.</param>
/// <param name="Script">The editable source.</param>
public sealed record StoryCandidateDto(
    string Id,
    string Title,
    bool FamilySafe,
    IReadOnlyList<string> Themes,
    int BlankCount,
    IReadOnlyList<StoryPreviewPartDto> Preview,
    string Script);

/// <summary>An approved story, as the console lists it.</summary>
public sealed record ApprovedStoryDto(string Id, string Title, bool FamilySafe);

/// <summary>Everything the console needs to draw the story queue.</summary>
/// <param name="SwitchedOn">The operator's stored choice.</param>
/// <param name="SafetyReady">Whether the safety filter passes its self-check.</param>
/// <param name="AiAvailable">Whether AI is configured and not switched off system-wide.</param>
/// <param name="Batch">The latest batch, or null.</param>
/// <param name="Stories">Stories waiting for a decision, newest first.</param>
/// <param name="InPlay">Whether approved stories are being dealt to players.</param>
/// <param name="Approved">Approved stories, newest first.</param>
/// <param name="Reported">On-request stories a player reported, newest first. They can only be read and deleted.</param>
public sealed record StoryQueueDto(
    bool SwitchedOn,
    bool SafetyReady,
    bool AiAvailable,
    StoryBatchProgress? Batch,
    IReadOnlyList<StoryCandidateDto> Stories,
    bool InPlay,
    IReadOnlyList<ApprovedStoryDto> Approved,
    IReadOnlyList<StoryCandidateDto> Reported);

/// <summary>Body of POST batches.</summary>
public sealed record StartStoryBatchRequest(int Count, string? Theme, bool FamilySafe = true);

/// <summary>Body of PUT {id}.</summary>
public sealed record EditStoryRequest(string? Script);

/// <summary>A friendly outcome message for the console.</summary>
public sealed record StoryActionResult(string Message);

[ApiController]
[Route("api/admin/story-candidates")]
[Authorize(Policy = OperatorScopePolicy.Content)]
public sealed class StoryCandidatesController : ControllerBase
{
    private const int MaxThemeLength = 40;

    private readonly IStoryCandidateStore _store;
    private readonly StoryBatchService _batches;
    private readonly AiFeatureSwitch _switch;
    private readonly SystemFlagEvaluator _systemFlags;
    private readonly IAiOutputModerator _moderator;
    private readonly IOperatorActionLog _actionLog;
    private readonly ApprovedStoryLibrary _library;

    public StoryCandidatesController(
        IStoryCandidateStore store,
        StoryBatchService batches,
        AiFeatureSwitch featureSwitch,
        SystemFlagEvaluator systemFlags,
        IAiOutputModerator moderator,
        IOperatorActionLog actionLog,
        ApprovedStoryLibrary library)
    {
        _store = store;
        _batches = batches;
        _switch = featureSwitch;
        _systemFlags = systemFlags;
        _moderator = moderator;
        _actionLog = actionLog;
        _library = library;
    }

    /// <summary>The switch status, the latest batch, and every pending story.</summary>
    [HttpGet]
    public async Task<IActionResult> Queue(CancellationToken cancellationToken)
    {
        var status = await _switch.GetStatusAsync(SettingsCatalog.AiStoriesEnabled, cancellationToken);
        var aiAvailable = await _systemFlags.IsEffectivelyEnabledAsync(SettingsCatalog.AiEnabled, cancellationToken);
        var approved = await _store.ListAsync(StoryCandidateStatus.Approved, cancellationToken);
        var pending = await _store.ListAsync(StoryCandidateStatus.Pending, cancellationToken);
        var reported = await _store.ListAsync(StoryCandidateStatus.Reported, cancellationToken);
        return Ok(new StoryQueueDto(
            status.SwitchedOn,
            status.SafetyReady,
            aiAvailable,
            _batches.Latest,
            pending.Select(ToDto).OfType<StoryCandidateDto>().ToArray(),
            await IsInPlayAsync(cancellationToken),
            approved.Select(ToApprovedDto).ToArray(),
            reported.Select(ToDto).OfType<StoryCandidateDto>().ToArray()));
    }

    /// <summary>Starts a batch. Refused while the feature is off or another batch is running.</summary>
    [HttpPost("batches")]
    public async Task<IActionResult> StartBatch([FromBody] StartStoryBatchRequest request, CancellationToken cancellationToken)
    {
        if (request.Count is < 1 or > StoryBatchService.MaxBatchSize)
        {
            return BadRequest(new StoryActionResult($"Ask for between 1 and {StoryBatchService.MaxBatchSize} stories."));
        }

        // The theme goes into the prompt, so keep it to plain words.
        var theme = request.Theme?.Trim() ?? string.Empty;
        if (theme.Length > MaxThemeLength || !theme.All(ch => char.IsLetter(ch) || ch is ' ' or '-'))
        {
            return BadRequest(new StoryActionResult($"A theme can only use letters, spaces and hyphens, up to {MaxThemeLength} characters."));
        }

        if (await RefuseIfOffAsync(cancellationToken) is { } refusal)
        {
            return refusal;
        }

        if (!await _systemFlags.IsEffectivelyEnabledAsync(SettingsCatalog.AiEnabled, cancellationToken))
        {
            return Conflict(new StoryActionResult("AI is not available right now, so no batch was started."));
        }

        if (_batches.Latest is { Running: true })
        {
            return AlreadyRunning();
        }

        await LogAsync("stories.generate", "story-batch", $"{request.Count} stories", cancellationToken);
        var batch = _batches.TryStart(request.Count, theme.Length == 0 ? null : theme, request.FamilySafe);
        return batch is null ? AlreadyRunning() : Accepted(batch);
    }

    /// <summary>Saves an edited story. It stays pending and still needs approval.</summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Edit(string id, [FromBody] EditStoryRequest request, CancellationToken cancellationToken)
    {
        if (await RefuseIfOffAsync(cancellationToken) is { } refusal)
        {
            return refusal;
        }

        if (await GetPendingAsync(id, cancellationToken) is not { } candidate)
        {
            return NotPending();
        }

        var parsed = StoryScript.Parse(request.Script);
        if (parsed.Draft is not { } draft)
        {
            return UnprocessableEntity(new StoryActionResult(parsed.Error ?? "That story could not be read."));
        }

        var script = StoryScript.Format(draft);
        if (!await PassesModerationAsync(script, candidate.FamilySafe, cancellationToken))
        {
            return FailedModeration();
        }

        await LogAsync("story.edit", id, "edited", cancellationToken);
        await _store.SaveAsync(candidate with { Script = script }, cancellationToken);
        return Ok(new StoryActionResult("Saved. The story still needs your approval."));
    }

    /// <summary>Approves a pending story after moderating it one last time.</summary>
    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(string id, CancellationToken cancellationToken)
    {
        if (await RefuseIfOffAsync(cancellationToken) is { } refusal)
        {
            return refusal;
        }

        if (await GetPendingAsync(id, cancellationToken) is not { } candidate)
        {
            return NotPending();
        }

        if (!await PassesModerationAsync(candidate.Script, candidate.FamilySafe, cancellationToken))
        {
            return FailedModeration();
        }

        await LogAsync("story.approve", id, "approved", cancellationToken);
        await DecideAsync(candidate, StoryCandidateStatus.Approved, cancellationToken);
        await _library.RefreshAsync(cancellationToken);
        return Ok(new StoryActionResult(await IsInPlayAsync(cancellationToken)
            ? "Approved. Players can get this story within a minute."
            : "Approved. Players will get it once approved stories are switched on."));
    }

    /// <summary>Rejects a pending story. Allowed even while the feature is off, since it only removes content.</summary>
    [HttpPost("{id}/reject")]
    public async Task<IActionResult> Reject(string id, CancellationToken cancellationToken)
    {
        if (await GetPendingAsync(id, cancellationToken) is not { } candidate)
        {
            return NotPending();
        }

        await LogAsync("story.reject", id, "rejected", cancellationToken);
        await DecideAsync(candidate, StoryCandidateStatus.Rejected, cancellationToken);
        return Ok(new StoryActionResult("Rejected. It will not be shown again."));
    }

    /// <summary>Takes an approved story out of the game. It goes back to pending, where it can be edited, re-approved or rejected.</summary>
    [HttpPost("{id}/withdraw")]
    public async Task<IActionResult> Withdraw(string id, CancellationToken cancellationToken)
    {
        if (await _store.GetAsync(id, cancellationToken) is not { Status: StoryCandidateStatus.Approved } candidate)
        {
            return NotFound(new StoryActionResult("That story is not in the game."));
        }

        await LogAsync("story.withdraw", id, "withdrawn", cancellationToken);
        await _store.SaveAsync(candidate with { Status = StoryCandidateStatus.Pending, ReviewedUtc = null }, cancellationToken);
        await _library.RefreshAsync(cancellationToken);
        return Ok(new StoryActionResult("This story leaves the game within a minute. It is waiting for review again."));
    }

    /// <summary>Deletes a reported story for good, since it may hold a child's first name. Works with every switch off.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteReported(string id, CancellationToken cancellationToken)
    {
        if (await _store.GetAsync(id, cancellationToken) is not { Status: StoryCandidateStatus.Reported })
        {
            return NotFound(new StoryActionResult("That story is not in the reported list."));
        }

        await LogAsync("story.delete-reported", id, "deleted", cancellationToken);
        await _store.DeleteAsync(id, cancellationToken);
        return Ok(new StoryActionResult("Deleted."));
    }

    private async Task<bool> IsInPlayAsync(CancellationToken cancellationToken) =>
        (await _switch.GetStatusAsync(SettingsCatalog.AiStoriesPlayEnabled, cancellationToken)).Enabled;

    /// <summary>Lists even a script that no longer parses (by id), so it can still be withdrawn.</summary>
    private static ApprovedStoryDto ToApprovedDto(StoryCandidate candidate) =>
        new(candidate.Id, StoryScript.Parse(candidate.Script).Draft?.Title ?? candidate.Id, candidate.FamilySafe);

    private Task DecideAsync(StoryCandidate candidate, StoryCandidateStatus status, CancellationToken cancellationToken) =>
        _store.SaveAsync(candidate with { Status = status, ReviewedUtc = DateTimeOffset.UtcNow }, cancellationToken);

    private async Task<StoryCandidate?> GetPendingAsync(string id, CancellationToken cancellationToken) =>
        await _store.GetAsync(id, cancellationToken) is { Status: StoryCandidateStatus.Pending } candidate ? candidate : null;

    private async Task<IActionResult?> RefuseIfOffAsync(CancellationToken cancellationToken)
    {
        var status = await _switch.GetStatusAsync(SettingsCatalog.AiStoriesEnabled, cancellationToken);
        return status.Enabled ? null
            : Conflict(new StoryActionResult(status.SwitchedOn
                ? "AI stories are paused until the word filter is strengthened."
                : "AI stories are switched off."));
    }

    /// <summary>Every line must survive the same moderation AI output gets. One dropped line fails the story.</summary>
    private async Task<bool> PassesModerationAsync(string script, bool familySafe, CancellationToken cancellationToken)
    {
        var lines = StoryScript.Lines(script);
        var moderation = await _moderator.ModerateAsync(lines, familySafe, cancellationToken);
        return moderation.Safe.Count == lines.Count;
    }

    private Task LogAsync(string action, string target, string note, CancellationToken cancellationToken) =>
        _actionLog.AppendAsync(User.Identity?.Name ?? string.Empty, action, target, note, cancellationToken);

    private IActionResult AlreadyRunning() =>
        Conflict(new StoryActionResult("A batch is already running. Wait for it to finish."));

    private IActionResult NotPending() =>
        NotFound(new StoryActionResult("That story is not waiting for review."));

    private IActionResult FailedModeration() =>
        UnprocessableEntity(new StoryActionResult("The safety filter blocked part of this story. Edit it or reject it."));

    /// <summary>Builds the console view. Null for a stored script that no longer parses, which cannot be reviewed.</summary>
    private static StoryCandidateDto? ToDto(StoryCandidate candidate)
    {
        if (StoryScript.Parse(candidate.Script).Draft is not { } draft)
        {
            return null;
        }

        return new StoryCandidateDto(
            candidate.Id, draft.Title, candidate.FamilySafe, draft.Themes, draft.BlankCount, StoryPreview.Parts(draft), candidate.Script);
    }
}
