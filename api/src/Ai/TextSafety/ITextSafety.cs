// ----------------------------------------------------------------------------
//  ITextSafety - judges the MEANING of a whole piece of text, which a word list cannot
//  (ai-on-demand-generation/01).
//
//  HOW IT DIFFERS FROM IAiContentSafetyScreen: that seam runs once per line of every AI
//  reply. A story is about thirty lines, so a remote call there would use up the free
//  tier in no time and would judge each line without its context. This one is called
//  twice per story: once on what the family typed, once on the finished story.
//
//  THREE ANSWERS, NOT TWO: "could not tell" is its own verdict, so a caller can say
//  "try again later" instead of blaming the words. Only Safe ever lets text through.
//
//  WITHOUT AZURE CONFIGURED the default says it is not configured and answers Unknown to
//  everything, so a feature that needs it stays off.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Ai.TextSafety;

/// <summary>The outcome of one check. Anything but <see cref="Safe"/> must be treated as "do not show".</summary>
public enum TextSafetyVerdict
{
    /// <summary>The service answered, and found nothing at all in any category.</summary>
    Safe,

    /// <summary>The service answered, and objected.</summary>
    Unsafe,

    /// <summary>No usable answer: not configured, unreachable, over its limit, or unreadable.</summary>
    Unknown,
}

/// <summary>Checks text for harmful meaning and for attempts to take over the AI. Never throws except on cancellation.</summary>
public interface ITextSafety
{
    /// <summary>Whether a real service is connected. A feature that depends on it must stay off when false.</summary>
    bool IsConfigured { get; }

    /// <summary>Checks for hate, violence, sexual content and self-harm, at the strictest setting.</summary>
    Task<TextSafetyVerdict> CheckContentAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>Checks whether text typed by a person tries to override the AI's instructions.</summary>
    Task<TextSafetyVerdict> CheckForTakeoverAsync(string text, CancellationToken cancellationToken = default);
}

/// <summary>The default when no service is configured: vouches for nothing.</summary>
public sealed class NoTextSafety : ITextSafety
{
    /// <inheritdoc />
    public bool IsConfigured => false;

    /// <inheritdoc />
    public Task<TextSafetyVerdict> CheckContentAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(TextSafetyVerdict.Unknown);

    /// <inheritdoc />
    public Task<TextSafetyVerdict> CheckForTakeoverAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(TextSafetyVerdict.Unknown);
}
