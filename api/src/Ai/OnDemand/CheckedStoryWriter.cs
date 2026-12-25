// ----------------------------------------------------------------------------
//  CheckedStoryWriter - turns a family's typed idea into a story that passed every
//  check, or into nothing (ai-on-demand-generation/01).
//
//  THE CHECKS, IN ORDER. The first to say anything but "safe" ends it:
//    1. Content Safety reads the idea, and looks for an attempt to take over the AI.
//    2. The AI writes the story. It may refuse the idea. The gate runs the word filter
//       on every line, and one bad line throws the whole story away.
//    3. The word filter reads the finished story as one passage, to catch anything split
//       across two lines.
//    4. Content Safety reads everything a player could see.
//    5. A separate AI call answers "is this fit for young children?".
//  (The word filter on the idea itself runs earlier, in StoryMakerService, because its
//  answer is instant and comes with a helpful message.)
//
//  NO HUMAN READS THESE STORIES FIRST, so every doubt is a no: a check that cannot answer
//  stops the story just as a bad answer does.
//
//  RETRIES: one, only for a story that is unfinished or in the wrong format, and it tells the
//  AI what was wrong. An unsafe result is never
//  tried again, because repeating it is how a bad idea would eventually get through.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Ai.TextSafety;
using QuibbleStone.Api.Content.Factory;
using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Ai.OnDemand;

/// <summary>How a request ended.</summary>
public enum StoryRequestOutcome
{
    /// <summary>A story passed every check.</summary>
    Made,

    /// <summary>The idea or the story was not safe enough. Another idea may work.</summary>
    Refused,

    /// <summary>Something was unreachable, over a limit, or kept failing. The idea is not to blame.</summary>
    Unavailable,
}

/// <summary>The result of <see cref="CheckedStoryWriter.WriteAsync"/>. Draft is set only when Made.</summary>
/// <param name="Outcome">How the request ended.</param>
/// <param name="Draft">The story, when one was made.</param>
/// <param name="ModelId">The model that wrote it.</param>
/// <param name="StoppedBy">What ended a request with no story. For operators only: a family is never told which check said no.</param>
public sealed record StoryRequestResult(StoryRequestOutcome Outcome, StoryDraft? Draft = null, string ModelId = "", string? StoppedBy = null);

/// <summary>Runs the whole chain for one idea. Stateless singleton.</summary>
public sealed class CheckedStoryWriter
{
    private const int MaxAttempts = 2;

    private readonly ITextSafety _textSafety;
    private readonly StoryWriter _writer;
    private readonly IContentSafetyFilter _wordFilter;
    private readonly ChildFitJudge _judge;

    public CheckedStoryWriter(ITextSafety textSafety, StoryWriter writer, IContentSafetyFilter wordFilter, ChildFitJudge judge)
    {
        _textSafety = textSafety;
        _writer = writer;
        _wordFilter = wordFilter;
        _judge = judge;
    }

    /// <summary>Writes and checks one story.</summary>
    /// <param name="idea">The cleaned idea, already past the word filter.</param>
    /// <param name="meterKey">The key the gate meters quota and cost against.</param>
    /// <param name="thinkFirst">Lets the model think before writing. For operator trials only: it costs more.</param>
    /// <param name="cancellationToken">Cancellation for every remote call.</param>
    public async Task<StoryRequestResult> WriteAsync(
        string idea, string meterKey, bool thinkFirst = false, CancellationToken cancellationToken = default)
    {
        if (await FirstObjectionAsync(
                ("Content Safety, looking for a takeover attempt in the idea", () => _textSafety.CheckForTakeoverAsync(idea, cancellationToken)),
                ("Content Safety, reading the idea", () => _textSafety.CheckContentAsync(idea, cancellationToken))) is { } objection)
        {
            return objection;
        }

        string? problem = null;
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var written = await _writer.WriteForIdeaAsync(idea, meterKey, problem, thinkFirst, cancellationToken);
            switch (written.Outcome)
            {
                case StoryWriteOutcome.Unavailable:
                    return Unavailable("the AI, or its spending or usage limit");
                case StoryWriteOutcome.Unsafe:
                    return Refused("the AI or its own safety filter refusing the idea, or the word filter on its reply");
                case StoryWriteOutcome.Written when written.Draft is { } draft:
                    return await CheckStoryAsync(draft, meterKey, cancellationToken)
                        ?? new StoryRequestResult(StoryRequestOutcome.Made, draft, written.ModelId);
                default:
                    problem = written.Problem;
                    break;
            }
        }

        return Unavailable($"two tries that could not be used. The last problem: {problem}");
    }

    /// <summary>Checks a finished story. Null means nothing objected.</summary>
    private Task<StoryRequestResult?> CheckStoryAsync(StoryDraft draft, string meterKey, CancellationToken cancellationToken)
    {
        var everyWord = StoryPreview.EveryWord(draft);
        return FirstObjectionAsync(
            ("the word filter on the finished story", async () =>
                (await _wordFilter.CheckAsync(StoryPreview.Prose(draft), cancellationToken)).IsAllowed
                    ? TextSafetyVerdict.Safe
                    : TextSafetyVerdict.Unsafe),
            ("Content Safety, reading the finished story", () => _textSafety.CheckContentAsync(everyWord, cancellationToken)),
            ("the second AI's opinion on whether it suits young children", () => _judge.JudgeAsync(everyWord, meterKey, cancellationToken)));
    }

    /// <summary>Runs checks one at a time and stops at the first that does not say Safe.</summary>
    private static async Task<StoryRequestResult?> FirstObjectionAsync(
        params (string Name, Func<Task<TextSafetyVerdict>> Run)[] checks)
    {
        foreach (var check in checks)
        {
            switch (await check.Run())
            {
                case TextSafetyVerdict.Safe:
                    continue;
                case TextSafetyVerdict.Unsafe:
                    return Refused(check.Name);
                default:
                    return Unavailable(check.Name);
            }
        }

        return null;
    }

    private static StoryRequestResult Refused(string by) => new(StoryRequestOutcome.Refused, StoppedBy: by);

    private static StoryRequestResult Unavailable(string by) => new(StoryRequestOutcome.Unavailable, StoppedBy: by);
}
