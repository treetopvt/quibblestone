// ----------------------------------------------------------------------------
//  RoundAwardsServiceTests - one shared result and one AI call per finished round, and
//  nothing at all when the feature is off or the caller is not in the room
//  (reveal-delight/06).
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Ai.Awards;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Tests.Ai;

public class RoundAwardsServiceTests
{
    private static RoundAwardsService Service(IAiCompletionClient model, IContentSafetyFilter? filter = null, bool switchedOn = true) => new(
        new AwardJudge(AiFeatureTestKit.Gate(model)),
        AiFeatureTestKit.Switch(filter ?? new SelfCheckedFilter(), switchedOn ? [SettingsCatalog.AiAwardsEnabled] : []));

    private static Room FinishedRoom(bool adultsOnly = false)
    {
        var room = new RoomRegistry().CreateRoom("conn-1", "Mossy", "teal", adultsOnly);
        room.CaptureEntitlements(new SessionEntitlements([EntitlementCatalog.AiOnDemand]));
        Assert.True(room.TryAddPlayer("Maple", "gold", "conn-2"));
        PlayRound(room);
        return room;
    }

    private static void PlayRound(Room room)
    {
        room.StartRound("wobbly-wizard", "classic-blind", blankCount: 2);
        room.RecordSubmission("conn-1", 0, "spatula");
        room.RecordSubmission("conn-2", 1, "wobbly");
    }

    [Fact]
    public async Task The_whole_room_shares_one_result_and_one_call()
    {
        var model = new ScriptedModel("1 :: wild-card\n2 :: golden-giggle");
        var service = Service(model);
        var room = FinishedRoom();

        var results = await Task.WhenAll(service.GetAsync(room), service.GetAsync(room), service.GetAsync(room));

        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Equal(2, results[0]!.Count);
        Assert.Single(model.Requests);
    }

    [Fact]
    public async Task A_party_room_gets_awards_but_its_words_never_reach_the_model()
    {
        var model = new ScriptedModel("1 :: wild-card\n2 :: golden-giggle");

        var awards = await Service(model).GetAsync(FinishedRoom(adultsOnly: true));

        Assert.Equal(2, awards!.Count);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task A_remixed_word_or_a_new_round_is_judged_again()
    {
        var model = new ScriptedModel("1 :: wild-card\n2 :: golden-giggle");
        var service = Service(model);
        var room = FinishedRoom();
        await service.GetAsync(room);

        room.RemixSubmission("conn-1", 0, "trombone");
        Assert.Contains(await service.GetAsync(room) ?? [], award => award.Line.Contains("trombone"));

        PlayRound(room);
        await service.GetAsync(room);
        Assert.Equal(3, model.Requests.Count);
    }

    [Fact]
    public async Task Nothing_when_off_when_the_filter_is_weak_or_before_the_reveal()
    {
        var model = new ScriptedModel("1 :: wild-card");
        var room = FinishedRoom();

        Assert.Null(await Service(model, switchedOn: false).GetAsync(room));
        Assert.Null(await Service(model, new LeakyFilter()).GetAsync(room));

        room.StartRound("wobbly-wizard", "classic-blind", blankCount: 2);
        Assert.Null(await Service(model).GetAsync(room));
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Awards_still_arrive_without_ai_when_the_session_is_not_entitled()
    {
        var model = new ScriptedModel("1 :: wild-card");
        var room = new RoomRegistry().CreateRoom("conn-1", "Mossy", "teal");
        room.TryAddPlayer("Maple", "gold", "conn-2");
        PlayRound(room);

        Assert.Equal(2, (await Service(model).GetAsync(room))!.Count);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Awards_are_dropped_if_the_round_moves_on_while_judging()
    {
        var model = new HeldModel();
        var room = FinishedRoom();
        var pending = Service(model).GetAsync(room);

        room.BackToLobby();
        model.Release.SetResult();

        Assert.Null(await pending);
    }

    private sealed class HeldModel : IAiCompletionClient
    {
        public TaskCompletionSource Release { get; } = new();

        public async Task<AiCompletionResult> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken = default)
        {
            await Release.Task;
            return AiCompletionResult.Unavailable;
        }
    }
}
