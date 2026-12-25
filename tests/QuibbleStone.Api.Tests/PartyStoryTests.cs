// ----------------------------------------------------------------------------
//  PartyStoryTests - the adults-only stories hold up to the authoring bar, and their text
//  leaves the server only with a party round (game-modes/09).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Content;
using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests;

public class PartyStoryTests
{
    // The web's BlankCategory union (web/src/engine/template.ts).
    private static readonly HashSet<string> Categories =
        ["adjective", "noun", "plural-noun", "verb", "name", "place", "exclamation", "number"];

    private readonly ContentSafetyFilter _filter = new();

    public static TheoryData<string> StoryIds() => new(PartyStoryLibrary.Stories.Select(story => story.Id));

    [Theory]
    [MemberData(nameof(StoryIds))]
    public void Every_story_is_complete_and_marked_for_adults(string id)
    {
        var story = PartyStoryLibrary.FindStory(id)!;
        var blanks = story.Blanks;

        Assert.StartsWith("party-", story.Id);
        Assert.True(story.Tags is { FamilySafe: false, AgeRating: "adults-only" });
        Assert.True(blanks.Count is (>= 4 and <= 6) or (>= 8 and <= 12), $"{blanks.Count} blanks");
        Assert.Equal(blanks.Count, blanks.Select(blank => blank.Id).Distinct().Count());
        Assert.All(story.Body, segment => Assert.True(
            segment is { Type: "text", Text.Length: > 0, Blank: null } or { Type: "blank", Text: null, Blank: not null }));
        Assert.All(blanks, blank =>
        {
            Assert.Contains(blank.Category, Categories);
            Assert.Equal(3, blank.SparkWords.Count);
        });
        // Word Bank mode shows only words of the blank's own type, so each type needs some.
        Assert.All(story.WordBank is null ? [] : blanks, blank => Assert.Contains(story.WordBank!, word => word.Category == blank.Category));
    }

    // The narrator plays by the party rules too: no word it suggests is refused, and nothing
    // it says is a slur, explicit, or about a child.
    [Theory]
    [MemberData(nameof(StoryIds))]
    public async Task Every_word_of_a_story_passes_the_party_filter(string id)
    {
        var story = PartyStoryLibrary.FindStory(id)!;
        string[] copy =
        [
            story.Title,
            .. story.Body.Select(segment => segment.Text).OfType<string>(),
            .. story.Blanks.SelectMany(blank => new[] { blank.Prompt, blank.SubHint }.Concat(blank.SparkWords)),
            .. (story.WordBank ?? []).Select(entry => entry.Word),
        ];

        foreach (var text in copy)
        {
            Assert.True((await _filter.CheckAsync(text, SafetyAudience.AdultParty)).IsAllowed, text);
        }
    }

    [Fact]
    public void Every_mode_and_length_has_party_stories_to_deal()
    {
        var entries = PartyStoryLibrary.CatalogEntries;

        Assert.All(entries, entry => Assert.True(entry is { AdultsOnly: true, FamilySafe: false, PackId: null }));
        Assert.True(entries.Count(entry => entry.BlankCount <= LengthContentSelector.QuickMaxBlanks) >= 4);
        Assert.True(entries.Count(entry => entry.BlankCount >= Rooms.Room.LargeGroupMaxPlayers) >= 3); // a blank each in a full room
        Assert.Contains(entries, entry => entry is { HasWordBank: true, BlankCount: <= LengthContentSelector.QuickMaxBlanks });
        Assert.Contains(entries, entry => entry is { HasWordBank: true, BlankCount: > LengthContentSelector.QuickMaxBlanks });
    }

    [Fact]
    public void Party_stories_are_not_a_pack_so_the_shop_and_solo_play_never_see_them()
    {
        Assert.DoesNotContain(StoryPackLibrary.Packs.SelectMany(pack => pack.Stories), story => PartyStoryLibrary.FindStory(story.Id) is not null);
    }
}
