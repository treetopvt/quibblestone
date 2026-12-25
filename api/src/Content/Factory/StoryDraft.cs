// ----------------------------------------------------------------------------
//  StoryDraft - a complete story as the SERVER holds it (ai-content-factory/01).
//
//  Mirrors the shape of web/src/engine/template.ts (title, ordered text and blank
//  segments, tags, optional word bank) so an approved draft can become a playable
//  template without translation. The hand-written library still lives in the web
//  bundle; this shape exists because generated stories are born on the server.
//
//  A draft is always valid: the only way to build one from text is StoryScript.Parse,
//  which enforces the rules. Pure data, no behavior beyond simple projections.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Content.Factory;

/// <summary>One typed blank (mirrors the web Blank type).</summary>
/// <param name="Category">A <see cref="StoryScript.Categories"/> value, e.g. "plural-noun".</param>
/// <param name="Prompt">The question the player sees.</param>
/// <param name="SubHint">The smaller hint under the prompt.</param>
/// <param name="SparkWords">Exactly three example words.</param>
public sealed record StoryBlank(string Category, string Prompt, string SubHint, IReadOnlyList<string> SparkWords);

/// <summary>One ordered body segment: literal <see cref="Text"/> or a <see cref="Blank"/>, never both.</summary>
public sealed record StorySegment(string? Text, StoryBlank? Blank);

/// <summary>The suggested words for one category (mirrors the web word bank, grouped).</summary>
public sealed record StoryWordBankGroup(string Category, IReadOnlyList<string> Words);

/// <summary>A whole story: title, theme tags, ordered body, and optional word bank.</summary>
public sealed record StoryDraft(
    string Title,
    IReadOnlyList<string> Themes,
    IReadOnlyList<StorySegment> Body,
    IReadOnlyList<StoryWordBankGroup> WordBank)
{
    /// <summary>How many words the players will be asked for.</summary>
    public int BlankCount => Body.Count(segment => segment.Blank is not null);
}
