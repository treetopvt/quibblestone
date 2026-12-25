// ----------------------------------------------------------------------------
//  AwardJudgeTests - every player gets exactly one hand-written award, whatever the AI
//  does, and nothing about a player reaches the AI beyond their words
//  (reveal-delight/06).
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Ai.Awards;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests.Ai;

public class AwardJudgeTests
{
    private static readonly RevealWord[] Round =
    [
        new("spatula", "Mossy", "teal"),
        new("wobbly", "Maple", "gold"),
        new("thunderpants", "Mossy", "teal"),
        new(string.Empty, "Pebble", "plum"),
        new(string.Empty, string.Empty, string.Empty),
    ];

    private static Task<IReadOnlyList<PlayerAward>> Judge(IAiCompletionClient model, bool useAi = true, IAiSpendGuard? spendGuard = null) =>
        new AwardJudge(AiFeatureTestKit.Gate(model, spendGuard)).JudgeAsync(Round, useAi, "room-1", seed: 0);

    [Fact]
    public async Task Uses_the_awards_the_model_picked()
    {
        var awards = await Judge(new ScriptedModel("3 :: mighty-mouthful\n2 :: head-scratcher"));

        Assert.Equal(["Mossy", "Maple", "Pebble"], awards.Select(a => a.Nickname));
        Assert.Equal("The Mighty Mouthful", awards[0].Title);
        Assert.Contains("thunderpants", awards[0].Line);
        Assert.Equal("The Head Scratcher", awards[1].Title);
        Assert.Equal(AwardCatalog.QuietStone.Title, awards[2].Title); // skipped every blank, still included
    }

    [Theory]
    [InlineData("")]
    [InlineData("99 :: golden-giggle\n0 :: wild-card\n1 :: best-player-ever\n1 golden-giggle\nhello")]
    [InlineData("1 :: wild-card\n2 :: wild-card")]
    [InlineData("1 :: wild-card\n3 :: golden-giggle")]
    public async Task Fills_in_whatever_the_model_left_out_or_got_wrong(string reply)
    {
        var awards = await Judge(new ScriptedModel(reply));

        Assert.Equal(3, awards.Count);
        Assert.Equal(3, awards.Select(a => a.Title).Distinct().Count());
        Assert.All(awards, award => Assert.DoesNotContain("{word}", award.Line));
    }

    [Fact]
    public async Task Falls_back_when_ai_is_unavailable_or_over_the_spend_cap()
    {
        Assert.Equal(3, (await Judge(new ScriptedModel())).Count);

        var model = new ScriptedModel("1 :: wild-card");
        Assert.Equal(3, (await Judge(model, spendGuard: new ClosedAiSpendGuard())).Count);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Never_calls_the_model_for_a_session_without_ai()
    {
        var model = new ScriptedModel("1 :: wild-card");

        Assert.Equal(3, (await Judge(model, useAi: false)).Count);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Sends_words_but_never_nicknames()
    {
        var model = new ScriptedModel("1 :: wild-card");
        await Judge(model);

        var request = Assert.Single(model.Requests);
        Assert.Contains("spatula", request.Prompt);
        Assert.All(Round.Where(w => w.Nickname.Length > 0), word => Assert.DoesNotContain(word.Nickname, request.Prompt));
    }

    [Fact]
    public async Task Every_catalog_award_survives_the_gates_own_moderation()
    {
        // A filter change that blocks an award id would silently retire that award.
        var filter = new ContentSafetyFilter();
        foreach (var award in AwardCatalog.All)
        {
            Assert.True((await filter.CheckAsync($"12 :: {award.Id}")).IsAllowed, award.Id);
        }

        Assert.Equal(AwardCatalog.All.Count, AwardCatalog.All.Select(a => a.Id).Distinct().Count());
        Assert.All(AwardCatalog.All, award => Assert.Contains("{word}", award.LineTemplate));
    }
}
