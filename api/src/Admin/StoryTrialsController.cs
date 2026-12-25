// ----------------------------------------------------------------------------
//  StoryTrialsController - the operator's "Try story ideas" tool
//  (ai-on-demand-generation/01). Requires the Content operator scope.
//
//    GET  /api/admin/story-trials  -> whether a trial can run, and the latest one
//    POST /api/admin/story-trials  -> start one from a list of ideas
//
//  The rules and the limits live in StoryTrialService. The action log records how many ideas
//  were tried, never the ideas.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Ai.OnDemand;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Admin;

/// <summary>Everything the tool shows.</summary>
/// <param name="Problem">Why no trial can start, or null.</param>
/// <param name="Trial">The latest trial, or null.</param>
public sealed record StoryTrialsDto(string? Problem, StoryTrial? Trial);

/// <summary>Body of POST: one idea per entry. Empty entries are ignored.</summary>
public sealed record StartStoryTrialRequest(IReadOnlyList<string?>? Ideas, bool ThinkFirst = false);

[ApiController]
[Route("api/admin/story-trials")]
[Authorize(Policy = OperatorScopePolicy.Content)]
public sealed class StoryTrialsController(StoryTrialService trials, IOperatorActionLog actionLog) : ControllerBase
{
    /// <summary>Whether a trial can run, and the latest one.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Ok(new StoryTrialsDto(await trials.ProblemAsync(cancellationToken), trials.Latest));

    /// <summary>Starts a trial. Refused while one is running or a safety check is missing.</summary>
    [HttpPost]
    public async Task<IActionResult> Start([FromBody] StartStoryTrialRequest request, CancellationToken cancellationToken)
    {
        var ideas = (request.Ideas ?? []).Select(StoryWish.Clean).Where(idea => idea.Length > 0).ToArray();
        if (ideas.Length is < 1 or > StoryTrialService.MaxIdeas)
        {
            return BadRequest(new StoryActionResult($"Give between 1 and {StoryTrialService.MaxIdeas} ideas, one on each line."));
        }

        if (ideas.FirstOrDefault(idea => StoryWish.LengthProblem(idea) is not null) is { } odd)
        {
            return BadRequest(new StoryActionResult($"{StoryWish.LengthProblem(odd)} (\"{odd}\")"));
        }

        if (await trials.ProblemAsync(cancellationToken) is { } problem)
        {
            return Conflict(new StoryActionResult(problem));
        }

        if (trials.Latest is { Running: true })
        {
            return AlreadyRunning();
        }

        await actionLog.AppendAsync(User.Identity?.Name ?? string.Empty, "stories.trial", "story-trial", $"{ideas.Length} ideas", cancellationToken);
        return trials.TryStart(ideas, request.ThinkFirst) is { } trial ? Accepted(trial) : AlreadyRunning();
    }

    private IActionResult AlreadyRunning() =>
        Conflict(new StoryActionResult("A trial is already running. Wait for it to finish."));
}
