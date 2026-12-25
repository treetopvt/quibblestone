// ----------------------------------------------------------------------------
//  StoryTemplate - a full story as the SERVER holds it.
//
//  The free library's text lives in the web bundle (web/src/content/seedLibrary.ts) and
//  the server knows only ids and counts (TemplateCatalog). A story that must NOT be in the
//  public bundle, such as a paid pack story, lives here instead and is sent to the players
//  who may play it.
//
//  WIRE CONTRACT: these records serialize (camelCase, nulls omitted) to exactly the web's
//  `Template` in web/src/engine/template.ts. The client renders a delivered story with the
//  same engine as a bundled one. Change the two together.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace QuibbleStone.Api.Content;

/// <summary>A complete story: text and typed blanks in order, plus tags and an optional word bank.</summary>
/// <param name="Id">Stable, globally unique id. Pack stories start with their pack id.</param>
/// <param name="Title">The title players see at the reveal.</param>
/// <param name="Body">Text and blanks, in the order they are read.</param>
/// <param name="Tags">Safety and discovery tags.</param>
/// <param name="WordBank">Tappable words for Word Bank mode, or null when the story does not offer it.</param>
public sealed record StoryTemplate(
    string Id,
    string Title,
    IReadOnlyList<StorySegment> Body,
    StoryTags Tags,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<StoryWord>? WordBank = null)
{
    /// <summary>The blanks in story order (the order the round deals them out).</summary>
    [JsonIgnore]
    public IReadOnlyList<StoryBlank> Blanks => Body.Select(segment => segment.Blank).OfType<StoryBlank>().ToList();
}

/// <summary>One piece of a story: literal text ("text") or a blank to fill ("blank").</summary>
/// <param name="Type">"text" or "blank".</param>
/// <param name="Text">The literal text, for a text segment.</param>
/// <param name="Blank">The blank, for a blank segment.</param>
public sealed record StorySegment(
    string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StoryBlank? Blank = null);

/// <summary>A typed blank with everything its prompt card shows.</summary>
/// <param name="Id">Unique within the story.</param>
/// <param name="Category">The word type, one of the web's BlankCategory values.</param>
/// <param name="CategoryLabel">The label on the prompt card, e.g. "ADJECTIVE".</param>
/// <param name="Prompt">What the player is asked for.</param>
/// <param name="SubHint">A friendly hint under the prompt.</param>
/// <param name="SparkWords">Exactly three example words.</param>
public sealed record StoryBlank(
    string Id,
    string Category,
    string CategoryLabel,
    string Prompt,
    string SubHint,
    IReadOnlyList<string> SparkWords);

/// <summary>Safety and discovery tags.</summary>
/// <param name="FamilySafe">The one flag the family-safe gate reads.</param>
/// <param name="AgeRating">"all-ages" for family-safe stories, "teen-plus" otherwise.</param>
/// <param name="Themes">Free-form discovery tags.</param>
public sealed record StoryTags(bool FamilySafe, string AgeRating, IReadOnlyList<string> Themes);

/// <summary>One word-bank entry.</summary>
/// <param name="Category">The blank category this word can fill.</param>
/// <param name="Word">The word.</param>
public sealed record StoryWord(string Category, string Word);
