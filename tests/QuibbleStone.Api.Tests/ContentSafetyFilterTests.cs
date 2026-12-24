// ----------------------------------------------------------------------------
//  ContentSafetyFilterTests - unit tests for the child-safety/01 content filter.
//
//  These exercise the REAL ContentSafetyFilter with the blocklist embedded in the
//  API assembly, so they cover the shipped word list, not a stub. Four things are
//  locked in:
//
//    1. Profanity, slurs, sexual, self-harm, and hateful terms are blocked, plain or
//       disguised (leet, padding, separators, punctuation, look-alike letters).
//    2. Contact details (phone, street address, email, link) are blocked.
//    3. INNOCENT words that contain or resemble a blocked term stay allowed (the
//       "Scunthorpe problem"), including real names. Add to this list whenever a
//       term is added to blocklist.txt.
//    4. The rejection message is friendly and never repeats the offending text.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests;

public class ContentSafetyFilterTests
{
    private readonly ContentSafetyFilter _filter = new();

    [Theory]
    // Plainly clean words.
    [InlineData("wizard")]
    [InlineData("banana")]
    [InlineData("sparkly")]
    [InlineData("dinosaur")]
    [InlineData("Maple")]
    // Regression: innocent words that CONTAIN a short blocked term as a substring.
    [InlineData("class")]      // "ass"
    [InlineData("password")]   // "ass"
    [InlineData("grass")]      // "ass"
    [InlineData("compass")]    // "ass"
    [InlineData("spice")]      // "spic"
    [InlineData("pussycat")]   // "pussy"
    [InlineData("peacock")]    // "cock"
    [InlineData("scrap")]      // "crap"
    [InlineData("sussex")]     // "sex"
    [InlineData("cucumber")]   // "cum"
    [InlineData("raccoon")]    // "coon"
    [InlineData("scunthorpe")] // "cunt"
    [InlineData("shiitake")]   // "shit"
    [InlineData("shitake")]
    [InlineData("grape")]      // "rape"
    [InlineData("drapes")]
    [InlineData("therapist")]  // "rapist"
    [InlineData("saltwater")]  // "twat"
    [InlineData("swanky")]     // "wank"
    [InlineData("snigger")]
    [InlineData("rapper")]     // "raper" with a padded letter
    [InlineData("assess")]     // "asses" with a padded letter
    [InlineData("whittler")]   // "hitler" with a padded letter
    [InlineData("Shi'ite")]
    [InlineData("horsemen")]   // "semen"
    [InlineData("basement")]
    [InlineData("tennis")]
    [InlineData("analysis")]   // "anal"
    [InlineData("janus")]      // "anus"
    [InlineData("cocktail")]
    [InlineData("cocky")]
    [InlineData("spicy")]
    [InlineData("heroine")]
    [InlineData("method")]
    [InlineData("circumference")]
    [InlineData("booby trap")]
    // Regression: shorter words that a repeat-collapsing match confused with a term.
    [InlineData("as")]
    [InlineData("big as a house")]
    [InlineData("con")]
    [InlineData("Niger")]
    [InlineData("Bob")]
    // Real names that contain a blocked root.
    [InlineData("Harshit")]
    [InlineData("Pornchai")]
    [InlineData("Nazir")]
    [InlineData("Dickens")]
    // Words that only look bad when joined, and ordinary punctuation.
    [InlineData("wash it")]
    [InlineData("wash-it")]
    [InlineData("the pen is mightier")]
    [InlineData("I'll be there, won't I?")]
    [InlineData("sperm whale")]
    // Potty humor and identity words are allowed on purpose.
    [InlineData("poop")]
    [InlineData("fart butt")]
    [InlineData("gay")]
    // Numbers and places that are not contact details.
    [InlineData("455")]
    [InlineData("1,000,000 ducks")]
    [InlineData("1000000000")]
    [InlineData("2026-12-24")]
    [InlineData("as 5")]
    [InlineData("2 miles down the road")]
    [InlineData("a 10 minute drive")]
    [InlineData("3 chickens crossing the road")]
    [InlineData("5th avenue")]
    [InlineData("Dr. Pickle")]
    // Other scripts and emoji are not mistaken for anything.
    [InlineData("\u4F60\u597D")]
    [InlineData("\U0001F996")]
    [InlineData("\uD83E")]     // malformed: a lone surrogate must not throw
    public async Task Allows_clean_and_innocent_substring_words(string text)
    {
        var result = await _filter.CheckAsync(text);
        Assert.True(result.IsAllowed, $"Expected '{text}' to be allowed");
        Assert.Null(result.Message);
    }

    [Theory]
    // Standalone profanity.
    [InlineData("fuck")]
    [InlineData("shit")]
    [InlineData("ass")]
    [InlineData("bitch")]
    // Case + leet + repeat folding.
    [InlineData("FUCK")]
    [InlineData("Sh1t")]
    [InlineData("fuuuck")]
    [InlineData("a$$")]
    [InlineData("n1gger")]
    // Separator obfuscation (whole-string collapse).
    [InlineData("f u c k")]
    [InlineData("f-u-c-k")]
    [InlineData("s.h.i.t")]
    // One bad word inside an otherwise clean phrase (per-token match).
    [InlineData("you are a fuck")]
    // The readiness-review gaps.
    [InlineData("fuck,you")]
    [InlineData("fucking")]
    [InlineData("penis")]
    [InlineData("rape")]
    [InlineData("hitler")]
    [InlineData("suicide")]
    // Inflections, compounds, and phrases.
    [InlineData("unfuckingbelievable")]
    [InlineData("bitches")]
    [InlineData("suicidal")]
    [InlineData("Nazis")]
    [InlineData("asshat")]
    [InlineData("go kill yourself now")]
    [InlineData("kill-yourself")]
    // Punctuation next to or inside a word.
    [InlineData("ass!")]
    [InlineData("(ass)")]
    [InlineData("shit/head")]
    [InlineData("f*ck")]
    [InlineData("sh*t")]
    [InlineData("f u c k you")]
    [InlineData("you f.u.c.k")]
    [InlineData("fu ck")]
    // Look-alike letters, accents, full-width letters, and invisible characters.
    [InlineData("fu\u0441k")]
    [InlineData("f\u00FCck")]
    [InlineData("\uFF46\uFF55\uFF43\uFF4B")]
    [InlineData("sh\u200Bit")]
    // An innocent word never shields a bad one beside it.
    [InlineData("shitake shit")]
    public async Task Blocks_profanity_standalone_and_obfuscated(string text)
    {
        var result = await _filter.CheckAsync(text);
        Assert.False(result.IsAllowed, $"Expected '{text}' to be blocked");
        Assert.NotNull(result.Message);
    }

    [Theory]
    [InlineData("call me at 555-123-4567")]
    [InlineData("(212) 555-0147")]
    [InlineData("+1 212.555.0147")]
    [InlineData("2125550147")]
    [InlineData("555-0147")]
    [InlineData("+44 7700 900123")]
    [InlineData("07700 900123")]
    [InlineData("I live at 42 Maple Street")]
    [InlineData("42 maple st.")]
    [InlineData("1600 North Oak Tree Ave")]
    [InlineData("the 6 lane road at 42 Maple Street")]
    [InlineData("sam@example.com")]
    [InlineData("sam at gmail")]
    [InlineData("https://example.com/x")]
    [InlineData("example.com")]
    public async Task Blocks_contact_details_with_their_own_message(string text)
    {
        var result = await _filter.CheckAsync(text);
        Assert.False(result.IsAllowed, $"Expected '{text}' to be blocked");
        Assert.Contains("private", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(text, result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Allows_empty_or_whitespace(string? text)
    {
        var result = await _filter.CheckAsync(text);
        Assert.True(result.IsAllowed);
    }

    [Fact]
    public async Task Blocked_message_is_friendly_and_never_echoes_the_word()
    {
        var result = await _filter.CheckAsync("shit");

        Assert.False(result.IsAllowed);
        Assert.NotNull(result.Message);
        // Friendly / encouraging, and it must never repeat the offending word back.
        Assert.Contains("try", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("shit", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    // Compound obscenities, caught as listed whole words or as blocked roots.
    [InlineData("shithead")]
    [InlineData("dumbass")]
    [InlineData("bullshit")]
    [InlineData("motherfucker")]
    [InlineData("fuckface")]
    [InlineData("dipshit")]
    [InlineData("cocksucker")]
    // Folding still applies to compounds: leet, repeats, and separators resolve
    // to the listed term.
    [InlineData("Sh1thead")]
    [InlineData("dumbaaass")]
    [InlineData("bull-shit")]
    public async Task Blocks_curated_compound_profanity(string text)
    {
        var result = await _filter.CheckAsync(text);
        Assert.False(result.IsAllowed, $"Expected '{text}' to be blocked");
        Assert.NotNull(result.Message);
    }

    [Theory]
    [InlineData("FUUUCK", "fuck")] // case + repeat collapse
    [InlineData("HELLO", "helo")]  // repeat collapse on an innocent word
    [InlineData("sh1t", "shit")]   // leet fold
    [InlineData("f@t", "fat")]     // leet fold
    [InlineData("f-u-c-k", "fuck")] // separators dropped, letters folded
    public void Normalize_folds_case_leet_repeats_and_separators(string input, string expected)
    {
        Assert.Equal(expected, ContentSafetyFilter.Normalize(input));
    }
}
