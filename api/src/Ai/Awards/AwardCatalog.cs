// ----------------------------------------------------------------------------
//  AwardCatalog - every end-of-round award the game can give (reveal-delight/06).
//
//  HAND-WRITTEN ON PURPOSE: the AI judge only chooses WHICH award fits WHICH word. It
//  never writes text a player sees, so there is no live AI prose for a child to read
//  and nothing for a word-list filter to misjudge.
//
//  AWARDS, NOT SCORES: every award is a compliment, none outranks another, and there
//  is no tally. Keep it that way when adding entries (feature.md: no leaderboard).
//
//  TO ADD ONE: append an entry with a unique kebab-case id, a "best for" note that
//  helps the judge choose, and a line that reads well with any word in {word}.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Ai.Awards;

/// <summary>One award.</summary>
/// <param name="Id">Stable kebab-case id: what the judge answers with.</param>
/// <param name="Title">The award's name on screen.</param>
/// <param name="BestFor">Tells the judge what kind of word deserves it. Never shown.</param>
/// <param name="LineTemplate">The line under the title. {word} becomes the player's word.</param>
public sealed record Award(string Id, string Title, string BestFor, string LineTemplate)
{
    /// <summary>The finished line for one word.</summary>
    public string LineFor(string word) => LineTemplate.Replace("{word}", word, StringComparison.Ordinal);
}

/// <summary>The fixed list of awards.</summary>
public static class AwardCatalog
{
    /// <summary>Every award. Must stay longer than the largest room, so nobody has to share.</summary>
    public static readonly IReadOnlyList<Award> All =
    [
        new("golden-giggle", "The Golden Giggle", "the word most likely to make everyone laugh", "\"{word}\" got a snort out of the stones."),
        new("mighty-mouthful", "The Mighty Mouthful", "a long or tongue-twisting word", "Say \"{word}\" three times fast. We dare you."),
        new("tiny-but-mighty", "Tiny but Mighty", "a short word that packs a punch", "\"{word}\": small word, big trouble."),
        new("wild-card", "The Wild Card", "the most unexpected or random word", "Nobody saw \"{word}\" coming. Nobody."),
        new("snack-attack", "The Snack Attack", "anything to do with food or eating", "\"{word}\" made the whole crew hungry."),
        new("beast-tamer", "The Beast Tamer", "an animal, monster or creature", "\"{word}\" is loose. Please close the gate."),
        new("noise-maker", "The Noise Maker", "a loud word, a sound or an exclamation", "\"{word}\" could be heard three caves away."),
        new("silver-tongue", "The Silver Tongue", "a fancy, elegant or grown-up word", "\"{word}\"? How very sophisticated."),
        new("mess-maker", "The Marvelous Mess", "something sticky, slimy, gooey or untidy", "Somebody has to clean up after \"{word}\"."),
        new("sky-high", "The Sky-High Star", "something huge, far away or out of this world", "\"{word}\" was too big for one tablet."),
        new("cozy-stone", "The Cozy Stone", "something soft, sweet or comforting", "\"{word}\" gave the whole cave a warm glow."),
        new("fast-feet", "The Fast Feet", "an action, movement or sport", "Try to keep up with \"{word}\"."),
        new("head-scratcher", "The Head Scratcher", "a puzzling, odd or made-up word", "The stones are still thinking about \"{word}\"."),
        new("grand-adventurer", "The Grand Adventurer", "a place or a journey", "Next stop: \"{word}\". Pack a sandwich."),
        new("number-cruncher", "The Number Cruncher", "a number or an amount", "We counted. \"{word}\" checks out."),
        new("scene-stealer", "The Scene Stealer", "a name or a big personality", "\"{word}\" walked in and stole the story."),
    ];

    /// <summary>Awarded to a player who skipped every blank, so nobody is left out.</summary>
    public static readonly Award QuietStone = new(
        "quiet-stone", "The Quiet Stone", string.Empty, "Kept everyone guessing until the very end.");

    /// <summary>Looks up an award by id, ignoring case. Null for an id the judge made up.</summary>
    public static Award? Find(string id) =>
        All.FirstOrDefault(award => string.Equals(award.Id, id, StringComparison.OrdinalIgnoreCase));
}
