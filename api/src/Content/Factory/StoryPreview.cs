// ----------------------------------------------------------------------------
//  StoryPreview - a draft story as readable text (ai-content-factory/02,
//  ai-on-demand-generation/01). Shared by the operator's review, the host's "Read it
//  first" and the whole-story safety check. Pure.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Content.Factory;

/// <summary>One piece of a story preview: an example word, or the text around it.</summary>
public sealed record StoryPreviewPartDto(bool IsWord, string Text);

/// <summary>Turns a draft into something a person, or a safety check, can read.</summary>
public static class StoryPreview
{
    /// <summary>
    /// The story filled in with its own example words. Rotates through the three examples so
    /// neighboring blanks do not all use the first one.
    /// </summary>
    public static IReadOnlyList<StoryPreviewPartDto> Parts(StoryDraft draft)
    {
        var blankIndex = 0;
        return draft.Body
            .Select(segment => segment.Blank is { } blank
                ? new StoryPreviewPartDto(true, blank.SparkWords[blankIndex++ % blank.SparkWords.Count])
                : new StoryPreviewPartDto(false, segment.Text ?? string.Empty))
            .ToArray();
    }

    /// <summary>The title and the filled-in story, as one passage.</summary>
    public static string Prose(StoryDraft draft) =>
        $"{draft.Title}\n{string.Concat(Parts(draft).Select(part => part.Text))}";

    /// <summary>Everything a player could ever see: the passage, then every prompt, hint and suggested word.</summary>
    public static string EveryWord(StoryDraft draft) =>
        string.Join('\n',
        [
            Prose(draft),
            .. draft.Body
                .Select(segment => segment.Blank)
                .OfType<StoryBlank>()
                .Select(blank => $"{blank.Prompt}. {blank.SubHint}. {string.Join(", ", blank.SparkWords)}"),
            .. draft.WordBank.Select(group => string.Join(", ", group.Words)),
        ]);
}
