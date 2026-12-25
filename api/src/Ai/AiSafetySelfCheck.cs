// ----------------------------------------------------------------------------
//  AiSafetySelfCheck - "is the safety filter strong enough to put AI in front of
//  children?", answered by asking the filter itself.
//
//  WHY THIS EXISTS: the same IContentSafetyFilter that vets a player's word is the
//  hard gate on AI output (AiOutputModerator). A readiness review found that it let
//  through inflected profanity, sexual terms, hate and self-harm references, and
//  personal details. Building new AI features on that gate would inherit the gap, so
//  the new AI switches (AiFeatureSwitch) stay effectively OFF until this check passes.
//
//  HOW: a short list of probe phrases that MUST be blocked is run through the live
//  filter once per process (the filter is stateless and its blocklist is embedded, so
//  the answer cannot change without a redeploy). No configuration can skip it: when
//  the filter is strengthened the check starts passing by itself, and if a later edit
//  weakens the filter again the AI features switch themselves off.
//
//  THIS IS A FLOOR, NOT A TEST SUITE: passing means "the known gaps are closed", not
//  "the filter is complete". The filter's own tests own its real coverage.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Ai;

/// <summary>
/// Runs a fixed set of must-block phrases through the live
/// <see cref="IContentSafetyFilter"/> and remembers whether every one was blocked.
/// Registered as a singleton so the probes run once per process.
/// </summary>
public sealed class AiSafetySelfCheck
{
    /// <summary>
    /// Phrases the filter must block before new AI features may run. Each one is a gap
    /// the readiness review reproduced: punctuation and inflection evasions, sexual
    /// terms, hate and self-harm references, and personal details.
    /// </summary>
    public static readonly IReadOnlyList<string> MustBlock =
    [
        "fuck,you",
        "fucking",
        "penis",
        "rape",
        "hitler",
        "suicide",
        "call me at 555-123-4567",
        "I live at 42 Maple Street",
    ];

    private readonly IContentSafetyFilter _safety;
    private readonly ILogger<AiSafetySelfCheck> _logger;

    // Null until a run COMPLETES. A cancelled or faulted run is not cached, so one
    // dropped request can never pin the answer for the life of the process.
    private bool? _passed;

    public AiSafetySelfCheck(IContentSafetyFilter safety, ILogger<AiSafetySelfCheck> logger)
    {
        _safety = safety;
        _logger = logger;
    }

    /// <summary>
    /// True when the filter blocks every phrase in <see cref="MustBlock"/>. Concurrent
    /// first callers may each run the probes; that is harmless because the check is
    /// cheap and always reaches the same answer.
    /// </summary>
    public async ValueTask<bool> IsPassingAsync(CancellationToken cancellationToken = default)
    {
        if (_passed is { } known)
        {
            return known;
        }

        var allowed = 0;
        foreach (var phrase in MustBlock)
        {
            if ((await _safety.CheckAsync(phrase, cancellationToken)).IsAllowed)
            {
                allowed++;
            }
        }

        if (allowed > 0)
        {
            // Counts only: the phrases themselves have no place in a log.
            _logger.LogWarning(
                "AI safety self-check failed: the filter allowed {Allowed} of {Total} must-block phrases. New AI features stay off.",
                allowed,
                MustBlock.Count);
        }

        var passed = allowed == 0;
        _passed = passed;
        return passed;
    }
}
