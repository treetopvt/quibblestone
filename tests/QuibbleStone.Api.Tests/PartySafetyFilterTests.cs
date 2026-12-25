// ----------------------------------------------------------------------------
//  PartySafetyFilterTests - what an adults-only party room lets through and what it never
//  does (child-safety/03). ContentSafetyFilterTests covers every other surface.
//
//  Each party-only word is also checked against the everyone filter, so loosening the
//  party list can never loosen a family room unnoticed.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests;

public class PartySafetyFilterTests
{
    private readonly ContentSafetyFilter _filter = new();

    [Theory]
    [InlineData("damn")]
    [InlineData("holy shit")]
    [InlineData("badass")]
    [InlineData("what a load of bullshit")]
    [InlineData("pissed")]
    [InlineData("sexy")]
    [InlineData("boobs")]
    [InlineData("horny accountant")]
    [InlineData("stripper pole")]
    [InlineData("nude beach")]
    public async Task Mild_words_pass_at_a_party_and_nowhere_else(string text)
    {
        Assert.True((await _filter.CheckAsync(text, SafetyAudience.AdultParty)).IsAllowed);
        Assert.False((await _filter.CheckAsync(text)).IsAllowed);
        Assert.False((await _filter.CheckAsync(text, SafetyAudience.Everyone)).IsAllowed);
    }

    [Theory]
    // Strong swearing and insults aimed at who someone is.
    [InlineData("fuck")]
    [InlineData("motherfucker")]
    [InlineData("f-u-c-k")]
    [InlineData("bitch")]
    [InlineData("slut")]
    // Slurs and hate.
    [InlineData("n1gger")]
    [InlineData("faggot")]
    [InlineData("retard")]
    [InlineData("nazi")]
    // Explicit, or sexual violence.
    [InlineData("cunt")]
    [InlineData("blowjob")]
    [InlineData("oral sex")]
    [InlineData("porn")]
    [InlineData("rape")]
    [InlineData("roofied")]
    // Threats and self-harm.
    [InlineData("I will kill you")]
    [InlineData("kill yourself")]
    [InlineData("suicide")]
    // Contact details.
    [InlineData("555-123-4567")]
    [InlineData("42 Maple Street")]
    [InlineData("sam@example.com")]
    // A mild word does not excuse the one next to it.
    [InlineData("damn faggot")]
    public async Task The_firm_limits_hold_at_a_party_too(string text)
    {
        Assert.False((await _filter.CheckAsync(text, SafetyAudience.AdultParty)).IsAllowed);
    }

    [Theory]
    // Clearly a child, with or without a suggestive word beside it.
    [InlineData("teenager")]
    [InlineData("my kids")]
    [InlineData("a schoolgirl")]
    [InlineData("school girl")]
    [InlineData("t33nager")]
    [InlineData("t e e n")]
    [InlineData("underage")]
    [InlineData("15 year old")]
    [InlineData("15-year-old")]
    [InlineData("a fifteen year old")]
    [InlineData("16yo")]
    [InlineData("aged 14")]
    [InlineData("my niece")]
    [InlineData("high school")]
    // Often an adult, but not next to these.
    [InlineData("sexy student")]
    [InlineData("naked boy")]
    [InlineData("horny schoolboy")]
    public async Task Children_stay_out_of_party_stories(string text)
    {
        var verdict = await _filter.CheckAsync(text, SafetyAudience.AdultParty);
        Assert.False(verdict.IsAllowed);
        Assert.DoesNotContain(text, verdict.Message!);
    }

    [Theory]
    [InlineData("girls night")]
    [InlineData("cowboy")]
    [InlineData("oh baby")]
    [InlineData("just kidding")]
    [InlineData("canteen")]
    [InlineData("Kid Rock")]
    [InlineData("a 12 year old scotch")]
    [InlineData("30 year old")]
    [InlineData("a 115 year old")]
    [InlineData("college student")]
    [InlineData("naked yoga")]
    public async Task Ordinary_grown_up_answers_pass_at_a_party(string text)
    {
        Assert.True((await _filter.CheckAsync(text, SafetyAudience.AdultParty)).IsAllowed, text);
    }

    [Fact]
    public async Task Kids_are_still_welcome_in_every_other_room()
    {
        Assert.True((await _filter.CheckAsync("a very loud teenager")).IsAllowed);
    }
}
