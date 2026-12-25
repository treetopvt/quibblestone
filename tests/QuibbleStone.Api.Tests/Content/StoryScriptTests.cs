// ----------------------------------------------------------------------------
//  StoryScriptTests - the story format's rules, and that a story survives a round trip
//  (ai-content-factory/01).
// ----------------------------------------------------------------------------

using Azure.Data.Tables;
using QuibbleStone.Api.Content.Factory;

namespace QuibbleStone.Api.Tests.Content;

public class StoryScriptTests
{
    /// <summary>A small valid story, shared with the other factory tests.</summary>
    internal const string Valid =
        """
        TITLE: The Runaway Pancake
        THEMES: breakfast, Road Trip
        TEXT: One morning Dad flipped a pancake so
        BLANK: adjective :: Give me a describing word :: How big is it? :: giant, floppy, sticky
        TEXT: it flew out the window, landed on
        BLANK: name :: Give me a name :: Anyone at all :: Bob, Grandma, Zed
        TEXT: , and began to
        BLANK: verb :: Give me an action word :: Something you do outside :: dance, roll, hop
        TEXT: all the way to
        BLANK: place :: Give me a place :: Near or far :: the moon, Ohio, a pond
        TEXT: . We had toast instead.
        BANK: adjective :: giant, floppy, sticky
        BANK: name :: Bob, Grandma, Zed
        BANK: verb :: dance, roll, hop
        BANK: place :: the moon, Ohio, a pond
        """;

    [Fact]
    public void Parses_a_valid_story_and_restores_the_spacing_around_blanks()
    {
        var draft = StoryScript.Parse(Valid).Draft!;

        Assert.Equal("The Runaway Pancake", draft.Title);
        Assert.Equal(["breakfast", "road-trip"], draft.Themes);
        Assert.Equal(4, draft.BlankCount);
        Assert.Equal(
            "One morning Dad flipped a pancake so giant it flew out the window, landed on Bob, and began to dance all the way to the moon. We had toast instead.",
            string.Concat(draft.Body.Select(segment => segment.Text ?? segment.Blank!.SparkWords[0])));
    }

    [Fact]
    public void Formatting_and_parsing_again_changes_nothing()
    {
        var script = StoryScript.Format(StoryScript.Parse(Valid).Draft!);

        Assert.Equal(script, StoryScript.Format(StoryScript.Parse(script).Draft!));
    }

    [Theory]
    [InlineData("TITLE: The Runaway Pancake\n", "", "TITLE")]
    [InlineData("TITLE:", "Sure! Here it is:\nTITLE:", "start with")]
    [InlineData("BLANK: verb", "BLANK: adverb", "unknown category")]
    [InlineData("dance, roll, hop\nTEXT", "dance, roll\nTEXT", "3 short example words")]
    [InlineData("TEXT: , and began to\n", "", "take turns")]
    [InlineData("TEXT: . We had toast instead.\n", "", "end with a TEXT")]
    [InlineData("BANK: verb :: dance, roll, hop\n", "", "no words for verb")]
    [InlineData("THEMES: breakfast", "THEMES: br3akfast", "letters and hyphens")]
    public void Rejects_a_broken_story_with_a_reason(string find, string replace, string expected)
    {
        var broken = Valid.ReplaceLineEndings("\n").Replace(find, replace);
        Assert.NotEqual(Valid.ReplaceLineEndings("\n"), broken);

        var result = StoryScript.Parse(broken);

        Assert.Null(result.Draft);
        Assert.Contains(expected, result.Error);
    }

    [Fact]
    public void Table_rows_round_trip_and_an_unreadable_row_is_refused()
    {
        var candidate = new StoryCandidate(
            "ai-1", "batch-1", Valid, FamilySafe: false, StoryCandidateStatus.Approved, "m", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var entity = TableStorageStoryCandidateStore.ToEntity(candidate);
        Assert.Equal(candidate, TableStorageStoryCandidateStore.FromEntity(entity));

        // An age tier is never guessed.
        entity.Remove(nameof(StoryCandidate.FamilySafe));
        Assert.Null(TableStorageStoryCandidateStore.FromEntity(entity));
    }
}
