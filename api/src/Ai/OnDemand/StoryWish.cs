// ----------------------------------------------------------------------------
//  StoryWish - tidies what a family typed before anything else looks at it
//  (ai-on-demand-generation/01). Pure.
//
//  Line breaks and invisible characters are removed first, so the checks and the AI all
//  see the same single line that the family sees.
// ----------------------------------------------------------------------------

using System.Globalization;

namespace QuibbleStone.Api.Ai.OnDemand;

/// <summary>Cleans and measures a typed story idea.</summary>
public static class StoryWish
{
    /// <summary>The shortest idea worth writing about.</summary>
    public const int MinLength = 3;

    /// <summary>The longest idea accepted. Mirrored by the web text field.</summary>
    public const int MaxLength = 120;

    /// <summary>One line, single spaces, no control or invisible formatting characters.</summary>
    public static string Clean(string? typed)
    {
        var visible = (typed ?? string.Empty)
            .Select(ch => char.IsWhiteSpace(ch) || char.IsControl(ch) ? ' ' : ch)
            .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.Format);
        return string.Join(' ', string.Concat(visible).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>A friendly reason the cleaned idea cannot be used, or null when its length is fine.</summary>
    public static string? LengthProblem(string cleaned) =>
        cleaned.Length < MinLength ? "Tell us a little about your story first."
        : cleaned.Length > MaxLength ? $"Keep your idea to {MaxLength} characters or fewer."
        : null;
}
