// ----------------------------------------------------------------------------
//  RoundAwardsService - one shared set of awards per finished round
//  (reveal-delight/06).
//
//  WHY A SERVICE IN FRONT OF THE JUDGE: every phone in the room asks for awards when it
//  reaches the recap, but the room must see ONE result and pay for ONE AI call. The
//  first request starts the judging and the rest share the same task.
//
//  WHEN IT JUDGES AGAIN: only if the round or its words changed. A one-word remix is a
//  new set of words, so it earns fresh awards.
//
//  LIFETIME: results hang off the Room object through a ConditionalWeakTable, so they
//  disappear with the room and need no cleanup of their own.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Runtime.CompilerServices;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Ai.Awards;

/// <summary>Judges each finished round once and shares the result. Singleton.</summary>
public sealed class RoundAwardsService
{
    /// <summary>The latest judging for one room, and the exact round and words it was for.</summary>
    private sealed class RoomAwards
    {
        public string? Key { get; set; }
        public Task<IReadOnlyList<PlayerAward>>? Judging { get; set; }
    }

    private readonly ConditionalWeakTable<Room, RoomAwards> _byRoom = [];
    private readonly AwardJudge _judge;
    private readonly AiFeatureSwitch _switch;

    public RoundAwardsService(AwardJudge judge, AiFeatureSwitch featureSwitch)
    {
        _judge = judge;
        _switch = featureSwitch;
    }

    /// <summary>
    /// The awards for the room's finished round, or null when the feature is off or there
    /// is no finished round. Deliberately takes no cancellation token: the work is shared,
    /// so one player leaving must not cancel it for the rest.
    /// </summary>
    public async Task<IReadOnlyList<PlayerAward>?> GetAsync(Room room)
    {
        if (!(await _switch.GetStatusAsync(SettingsCatalog.AiAwardsEnabled)).Enabled || KeyFor(room) is not { } key)
        {
            return null;
        }

        var entry = _byRoom.GetOrCreateValue(room);
        Task<IReadOnlyList<PlayerAward>> judging;
        lock (entry)
        {
            if (entry.Key != key || entry.Judging is null or { IsFaulted: true })
            {
                entry.Key = key;
                entry.Judging = _judge.JudgeAsync(
                    room.BuildReveal(),
                    // child-safety/03: a party room's words never go to the model. It still gets the hand-written awards.
                    useAi: !room.AdultsOnly && (room.Entitlements?.IsUnlocked(EntitlementCatalog.AiOnDemand) ?? false),
                    room.InstanceId,
                    seed: string.GetHashCode(key, StringComparison.Ordinal));
            }

            judging = entry.Judging;
        }

        var awards = await judging;

        // The host may have started another round, or someone may have remixed a word, while
        // the judge was thinking. Awards for words no longer on screen are worse than none.
        return KeyFor(room) == key ? awards : null;
    }

    /// <summary>Identifies the finished round and its exact words, or null when no round is revealed.</summary>
    private static string? KeyFor(Room room) =>
        room.CurrentRound is { Phase: "reveal" } round
            ? $"{round.StartedUtc.UtcTicks}|{string.Join('|', room.BuildReveal().Select(word => $"{word.Nickname}={word.Word}"))}"
            : null;
}
