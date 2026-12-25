// ----------------------------------------------------------------------------
//  GameHubSkipPlayerTests - the host skipping an idle player (group-play/06),
//  plus the mid-reveal departure refresh of the Golden Guardian vote.
//
//  What matters here:
//    - The server decides who may skip whom (the UI hiding a button is not a
//      guard): the host anyone, a finished player only an idle host.
//    - It fills ONLY what the idle player still owes, credits nobody for those
//      words, and completes the round through the same broadcast as a normal
//      last submission.
//    - Filler words come from the host's client, so they pass the child-safety
//      filter like any other text. A blocked one becomes a gap, never a failure.
//    - When a player leaves during the reveal, "N of M voted" follows the people
//      still in the room, and resolves if they have all voted.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Hubs;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests;

public class GameHubSkipPlayerTests
{
    private static readonly string[] Sparks = ["squishy", "sock", "Bob", "wiggle"];

    // Builds a hub wired to the given registry + the given safety filter, with a
    // fake SignalR surface for the given connection id.
    private static (GameHub Hub, RecordingClients Clients) BuildHub(
        RoomRegistry registry,
        IContentSafetyFilter safety,
        string connectionId)
    {
        var hub = new GameHub(registry, safety, new TemplateCatalog(), new FamilySafeContentSelector(), new LengthContentSelector(), new FreshnessContentSelector(), new FakeTelemetrySink(), TestTelemetry.NoOp, new DefaultUnlockedEntitlementService(), TestSeatGrace.NoOp(registry), new PurchaserCredentialService(new EphemeralDataProtectionProvider()), new ConnectionEntitlementStore(), new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore()), new InMemoryAccountStore(), new AdultSignalResolutionService(new PurchaserCredentialService(new EphemeralDataProtectionProvider()), new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore())), NullLogger<GameHub>.Instance);
        var clients = new RecordingClients();
        hub.Clients = clients;
        hub.Groups = new RecordingGroups();
        hub.Context = new FakeHubCallerContext(connectionId);
        return (hub, clients);
    }

    // Mossy (host) owns blanks 0 + 2 and has filled both; Maple owns 1 + 3.
    private static (RoomRegistry Registry, Room Room) RoomWaitingOnMaple()
    {
        var registry = new RoomRegistry();
        var room = registry.CreateRoom("conn-host", "Mossy", "teal");
        Assert.True(room.TryAddPlayer("Maple", "gold", "conn-joiner"));
        room.StartRound("wobbly-wizard", "classic-blind", 4);
        room.RecordSubmission("conn-host", 0, "banana");
        room.RecordSubmission("conn-host", 2, "Grandpa");
        return (registry, room);
    }

    [Fact]
    public async Task Host_skip_fills_the_idle_players_blanks_and_reveals_for_everyone()
    {
        var (registry, room) = RoomWaitingOnMaple();
        room.RecordSubmission("conn-joiner", 1, "teapot"); // Maple's own word must survive.
        var (hub, clients) = BuildHub(registry, new BlockingFilter(), "conn-host");

        var result = await hub.SkipPlayer(room.Code, "maple", Sparks);

        Assert.True(result.Ok);
        Assert.Equal(new[] { "CollectProgress", "RevealReady" }, clients.Methods);
        Assert.Equal(new[] { "banana", "teapot", "Grandpa", "wiggle" }, room.BuildReveal().Select(w => w.Word));
        Assert.Equal("Maple", room.BuildReveal()[1].Nickname);
        Assert.Equal(string.Empty, room.BuildReveal()[3].Nickname); // nobody carved the filler
    }

    [Fact]
    public async Task Non_host_cannot_skip_anyone()
    {
        var (registry, room) = RoomWaitingOnMaple();
        var (hub, clients) = BuildHub(registry, new BlockingFilter(), "conn-joiner");

        var result = await hub.SkipPlayer(room.Code, "Maple", Sparks);

        Assert.False(result.Ok);
        Assert.Empty(clients.Methods);
        Assert.Equal("prompting", room.CurrentRound!.Phase);
    }

    // Maple has finished; Mossy (host) owes blanks 0 + 2.
    private static (RoomRegistry Registry, Room Room) RoomWaitingOnHost()
    {
        var registry = new RoomRegistry();
        var room = registry.CreateRoom("conn-host", "Mossy", "teal");
        Assert.True(room.TryAddPlayer("Maple", "gold", "conn-joiner"));
        Assert.True(room.TryAddPlayer("Fern", "plum", "conn-third"));
        room.StartRound("wobbly-wizard", "classic-blind", 3);
        room.RecordSubmission("conn-joiner", 1, "teapot");
        return (registry, room);
    }

    [Fact]
    public async Task A_finished_player_cannot_skip_a_host_who_was_active_a_moment_ago()
    {
        var (registry, room) = RoomWaitingOnHost();
        var (hub, clients) = BuildHub(registry, new BlockingFilter(), "conn-joiner");

        var result = await hub.SkipPlayer(room.Code, "Mossy", Sparks);

        Assert.False(result.Ok);
        Assert.Empty(clients.Methods);
    }

    [Fact]
    public void Once_the_room_is_quiet_a_finished_player_may_skip_the_host_and_nobody_else()
    {
        var (_, room) = RoomWaitingOnHost();

        Assert.True(room.CanSkip("conn-joiner", "mossy", TimeSpan.Zero));
        Assert.False(room.CanSkip("conn-joiner", "Mossy", TimeSpan.FromMinutes(1))); // too soon
        Assert.False(room.CanSkip("conn-joiner", "Fern", TimeSpan.Zero));            // not the host
        Assert.False(room.CanSkip("conn-third", "Mossy", TimeSpan.Zero));            // still owes a word
        Assert.False(room.CanSkip("conn-stranger", "Mossy", TimeSpan.Zero));         // not in the room
    }

    [Fact]
    public async Task Blocked_filler_becomes_a_gap_and_still_unblocks_the_round()
    {
        var (registry, room) = RoomWaitingOnMaple();
        var (hub, _) = BuildHub(registry, new BlockingFilter("sock"), "conn-host");

        var result = await hub.SkipPlayer(room.Code, "Maple", Sparks);

        Assert.True(result.Ok);
        Assert.Equal("reveal", room.CurrentRound!.Phase);
        Assert.Equal(string.Empty, room.BuildReveal()[1].Word);
        Assert.Equal("wiggle", room.BuildReveal()[3].Word);
    }

    [Fact]
    public async Task Skip_without_fillers_still_completes_the_round()
    {
        var (registry, room) = RoomWaitingOnMaple();
        var (hub, _) = BuildHub(registry, new BlockingFilter(), "conn-host");

        Assert.True((await hub.SkipPlayer(room.Code, "Maple", null)).Ok);
        Assert.Equal("reveal", room.CurrentRound!.Phase);
    }

    [Theory]
    [InlineData("Mossy")] // already finished
    [InlineData("Nobody")]
    public async Task Skipping_someone_with_nothing_left_is_a_friendly_no_op(string nickname)
    {
        var (registry, room) = RoomWaitingOnMaple();
        var (hub, clients) = BuildHub(registry, new BlockingFilter(), "conn-host");

        Assert.False((await hub.SkipPlayer(room.Code, nickname, Sparks)).Ok);
        Assert.Empty(clients.Methods);
    }

    [Fact]
    public void Skipped_player_who_wakes_up_can_still_replace_a_filler_while_others_write()
    {
        var room = Room.CreateHosted("ABCD", "conn-0", "Host", "teal");
        Assert.True(room.TryAddPlayer("Idle", "gold", "conn-1"));
        Assert.True(room.TryAddPlayer("Busy", "coral", "conn-2"));
        room.StartRound("tmpl-1", "classic-blind", blankCount: 3);
        room.RecordSubmission("conn-0", 0, "alpha");

        Assert.Equal(Room.SubmitOutcome.Recorded, room.SkipPlayer("Idle", new Dictionary<int, string> { [1] = "filler" }));
        Assert.Equal(Room.SubmitOutcome.Recorded, room.RecordSubmission("conn-1", 1, "bravo"));
        Assert.Equal(Room.SubmitOutcome.RoundComplete, room.RecordSubmission("conn-2", 2, "charlie"));

        Assert.Equal(("bravo", "Idle"), (room.BuildReveal()[1].Word, room.BuildReveal()[1].Nickname));
    }

    [Fact]
    public async Task Leaving_mid_reveal_resolves_the_vote_when_everyone_left_has_voted()
    {
        var (registry, room) = RoomWaitingOnMaple();
        room.SkipPlayer("Maple", new Dictionary<int, string>());
        Assert.False(room.CastGoldenGuardianVote("conn-host", "0").Resolved); // 1 of 2

        var (hub, clients) = BuildHub(registry, new BlockingFilter(), "conn-joiner");
        await hub.LeaveRoom(room.Code);

        Assert.Equal(new[] { "RosterChanged", "GoldenGuardianVoteCast", "GoldenGuardianResolved" }, clients.Methods);
    }

    // Blocks only the given words, so a test can fail one filler and pass the rest.
    private sealed class BlockingFilter(params string[] blocked) : IContentSafetyFilter
    {
        public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default) =>
            new(blocked.Contains(candidate) ? ContentSafetyResult.Blocked("blocked") : ContentSafetyResult.Allowed);
    }

    // --- Minimal SignalR fakes (copied from GameHubSubmitWordTests.cs) ----------------

    private sealed class RecordingClients : IHubCallerClients
    {
        public string? LastGroupName { get; private set; }
        public string? LastMethod { get; private set; }
        public object?[]? LastArgs { get; private set; }
        public List<string> Methods { get; } = [];

        private IClientProxy MakeProxy(string? groupName) => new RecordingProxy(this, groupName);

        public IClientProxy Group(string groupName) => MakeProxy(groupName);

        public IClientProxy All => MakeProxy(null);
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => MakeProxy(null);
        public IClientProxy Caller => MakeProxy(null);
        public IClientProxy Client(string connectionId) => MakeProxy(null);
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => MakeProxy(null);
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => MakeProxy(groupName);
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => MakeProxy(null);
        public IClientProxy OthersInGroup(string groupName) => MakeProxy(groupName);
        public IClientProxy Others => MakeProxy(null);
        public IClientProxy User(string userId) => MakeProxy(null);
        public IClientProxy Users(IReadOnlyList<string> userIds) => MakeProxy(null);

        private sealed class RecordingProxy(RecordingClients owner, string? groupName) : IClientProxy, ISingleClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                owner.LastGroupName = groupName;
                owner.LastMethod = method;
                owner.Methods.Add(method);
                owner.LastArgs = args;
                return Task.CompletedTask;
            }

            public Task<T> InvokeCoreAsync<T>(string method, object?[] args, CancellationToken cancellationToken = default)
                => Task.FromResult(default(T)!);
        }
    }

    private sealed class RecordingGroups : IGroupManager
    {
        public List<(string Group, string Connection)> Added { get; } = [];

        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            Added.Add((groupName, connectionId));
            return Task.CompletedTask;
        }

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeHubCallerContext(string connectionId) : HubCallerContext
    {
        public override string ConnectionId { get; } = connectionId;
        public override string? UserIdentifier => null;
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }
}
