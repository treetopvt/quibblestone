// ----------------------------------------------------------------------------
//  StoryReplyTests - reading the AI's prose format, and turning down stories that are
//  unfinished or badly written (ai-content-factory/01, ai-on-demand-generation/01).
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Content.Factory;

namespace QuibbleStone.Api.Tests.Content;

public class StoryReplyTests
{
    /// <summary>A small usable reply, shared with every test that needs a model to write a story.</summary>
    internal const string Valid =
        """
        TITLE: The Runaway Pancake
        THEMES: breakfast, Road Trip
        STORY: One morning Dad flipped a [1 adjective] pancake. It flew out the window and landed on [2 name]. Then it began to [3 verb] all the way to [4 place]. We had toast instead.
        WORD 1 :: Give me a describing word :: How big is it? :: giant, floppy, sticky, loud, tiny
        WORD 2 :: Give me a name :: Anyone at all :: Bob, Grandma, Zed, Aunt May, Rex
        WORD 3 :: Give me an action word :: Something you do outside :: dance, roll, hop, skip, wave
        WORD 4 :: Give me a place :: Near or far :: the moon, Ohio, a pond, the shop, a cave
        """;

    private static StoryScriptResult Parse(string reply) => StoryReply.Parse(StoryScript.Lines(reply));

    [Fact]
    public void Cuts_the_prose_into_blanks_and_builds_the_word_bank()
    {
        var draft = Parse(Valid).Draft!;

        Assert.Equal(
            "The Runaway Pancake\nOne morning Dad flipped a giant pancake. It flew out the window and landed on Grandma. "
            + "Then it began to hop all the way to the moon. We had toast instead.",
            StoryPreview.Prose(draft));
        Assert.Equal(["giant", "floppy", "sticky", "loud", "tiny"], draft.WordBank.Single(group => group.Category == "adjective").Words);
        Assert.Equal(4, draft.WordBank.Count);
        // It can be stored and edited like any other story.
        Assert.NotNull(StoryScript.Parse(StoryScript.Format(draft)).Draft);
    }

    [Fact]
    public void Blanks_of_one_category_share_a_bank_that_has_words_from_each()
    {
        var draft = Parse(Valid.Replace("[2 name]", "a [2 adjective] cat")).Draft!;

        Assert.Equal(
            ["giant", "Bob", "floppy", "Grandma", "sticky", "Zed", "loud", "Aunt May"],
            draft.WordBank.Single(group => group.Category == "adjective").Words);
    }

    [Theory]
    [InlineData("TITLE:", "**TITLE:**")]
    [InlineData("WORD 1 ::", "WORD 1:")]
    [InlineData("WORD 1 ::", "WORD 1 :: adjective ::")]
    [InlineData("[4 place]", "[4: place]")]
    [InlineData("[3 verb]", "[3 verb ending in ing]")]
    [InlineData("landed on [2 name]. Then", "landed on [2 name].\nThen")]
    [InlineData("We had toast instead.", "\"We had toast instead.\"")]
    [InlineData("THEMES: breakfast, Road Trip", "THEMES: br3akfast")]
    public void Forgives_small_variations(string find, string replace) => Assert.NotNull(Parse(Change(find, replace)).Draft);

    [Theory]
    [InlineData(" We had toast instead.", " The cook only fixed", "stops before it is finished")]
    [InlineData("[4 place]. We had toast instead.", "[4 place]", "stops before it is finished")]
    [InlineData("pancake. It flew out the window and landed on [2 name]. Then", "pancake it flew out the window and landed on [2 name] then", "at least 4 full sentences")]
    [InlineData("We had toast", "We had one toast(s)", "(s)")]
    [InlineData("[3 verb]", "[3 adverb]", "unknown category")]
    [InlineData("[3 verb]", "[2 verb]", "own number")]
    [InlineData("[3 verb]", "[9 verb]", "WORD line with the same number")]
    [InlineData("[3 verb]", "[verb]", "square brackets")]
    [InlineData("One morning Dad flipped a [1", "[1", "before the first blank")]
    [InlineData("dance, roll, hop, skip, wave", "dance, roll", "five example words")]
    [InlineData("TITLE:", "Sure! Here it is:\nTITLE:", "start with")]
    [InlineData("STORY:", "TEXT:", "start with")]
    public void Turns_down_a_bad_reply_with_a_reason(string find, string replace, string expected)
    {
        var result = Parse(Change(find, replace));

        Assert.Null(result.Draft);
        Assert.Contains(expected, result.Error);
    }

    [Fact]
    public void Turns_down_a_sentence_that_never_ends()
    {
        var result = Parse(Change("We had toast", string.Concat(Enumerable.Repeat("and then ", 25)) + "we had toast"));

        Assert.Contains("runs on", result.Error);
    }

    [Fact]
    public async Task The_example_in_the_instructions_follows_its_own_rules()
    {
        var model = new Ai.ScriptedModel();
        await new StoryWriter(Ai.AiFeatureTestKit.Gate(model), Microsoft.Extensions.Logging.Abstractions.NullLogger<StoryWriter>.Instance)
            .WriteAsync(null, true, [], "test");
        var lines = StoryScript.Lines(Assert.Single(model.Requests).SystemInstruction).ToList();
        var start = lines.FindIndex(line => line.StartsWith("TITLE:", StringComparison.Ordinal));
        var end = lines.FindIndex(line => line == "Rules:");

        var result = StoryReply.Parse(lines[start..end]);

        Assert.Null(result.Error);
        Assert.Equal(7, result.Draft!.BlankCount);
    }

    private static string Change(string find, string replace)
    {
        var changed = Valid.ReplaceLineEndings("\n").Replace(find, replace);
        Assert.NotEqual(Valid.ReplaceLineEndings("\n"), changed);
        return changed;
    }
}
