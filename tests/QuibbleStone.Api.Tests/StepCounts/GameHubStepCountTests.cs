// ----------------------------------------------------------------------------
//  GameHubStepCountTests - real games played through the real hub, checked against the
//  step totals they leave behind (analytics/02, AC-01, AC-03, AC-04).
//
//  The hub comes from the running app's own services, so this also proves the counter is
//  wired up in Program.cs and not just accepted by the constructor.
// ----------------------------------------------------------------------------

using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Hubs;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.StepCounts;

namespace QuibbleStone.Api.Tests.StepCounts;

public sealed class GameHubStepCountTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _app =
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

    private readonly GameHub _hub;
    private readonly Dictionary<string, HubCallerContext> _connections = [];

    public GameHubStepCountTests()
    {
        _hub = ActivatorUtilities.CreateInstance<GameHub>(_app.Services);
        _hub.Clients = new SilentClients();
        _hub.Groups = new SilentGroups();
    }

    public void Dispose()
    {
        _hub.Dispose();
        _app.Dispose();
    }

    [Fact]
    public async Task A_game_counts_each_step_once_however_long_it_is_played()
    {
        var code = await CreateRoomAsync();
        await As("guest").JoinRoom(code, "Maple", "gold");
        await As("late").JoinRoom(code, "Fern", "gold");
        for (var round = 0; round < 3; round++)
        {
            await PlayRoundAsync(code);
        }

        AssertTotals(
            await TotalsAsync(),
            (StepNames.RoomCreated, 1),
            (StepNames.CrewJoined, 1),
            (StepNames.PlayerJoined, 2),
            (StepNames.FirstRoundStarted, 1),
            (StepNames.FirstRoundFinished, 1),
            (StepNames.PlayedAgain, 1));
    }

    [Fact]
    public async Task An_unfinished_first_round_followed_by_another_is_not_played_again()
    {
        var code = await CreateRoomAsync();
        await As("guest").JoinRoom(code, "Maple", "gold");
        await As("host").StartRound(code, true, "any");
        await As("host").BackToLobby(code);
        await As("host").StartRound(code, true, "any");

        AssertTotals(
            await TotalsAsync(),
            (StepNames.RoomCreated, 1),
            (StepNames.CrewJoined, 1),
            (StepNames.PlayerJoined, 1),
            (StepNames.FirstRoundStarted, 1));
    }

    [Fact]
    public async Task A_refused_join_is_counted_by_reason()
    {
        var code = await CreateRoomAsync();
        await As("guest").JoinRoom("ZZZZ", "Maple", "gold");
        await As("guest").JoinRoom(code, " ", "gold");
        await As("guest").JoinRoom(code, "a name that is far too long", "gold");
        await As("guest").JoinRoom(code, "fuck", "gold");
        await As("guest").JoinRoom(code, "mossy", "gold");
        for (var seat = 2; seat <= Room.MaxPlayers; seat++)
        {
            await As($"guest-{seat}").JoinRoom(code, $"Player {seat}", "gold");
        }

        await As("guest").JoinRoom(code, "Maple", "gold");

        AssertTotals(
            await TotalsAsync(),
            (StepNames.RoomCreated, 1),
            (StepNames.CrewJoined, 1),
            (StepNames.PlayerJoined, Room.MaxPlayers - 1),
            (StepNames.RefusedRoomNotFound, 1),
            (StepNames.RefusedNameLength, 2),
            (StepNames.RefusedNameBlocked, 1),
            (StepNames.RefusedNameTaken, 1),
            (StepNames.RefusedRoomFull, 1));
    }

    [Fact]
    public async Task Waiting_for_a_round_to_finish_counts_once_however_often_the_phone_asks()
    {
        var code = await CreateRoomAsync();
        await As("guest").JoinRoom(code, "Maple", "gold");
        await As("host").StartRound(code, true, "any");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.True((await As("late").JoinRoom(code, "Fern", "gold")).RoundInProgress);
        }

        Assert.Equal(1, (await TotalsAsync())[StepNames.RefusedRoundRunning]);
    }

    [Fact]
    public async Task An_adults_only_room_counts_the_question_and_a_refused_family_device()
    {
        var code = _app.Services.GetRequiredService<RoomRegistry>()
            .CreateRoom("host", "Mossy", "teal", adultsOnly: true).Code;
        _app.Services.GetRequiredService<IConnectionEntitlementStore>()
            .Set("kid-tablet", new ResolvedConnectionIdentity(new SessionEntitlements([]), AdultUnlocked: false));

        await As("guest").JoinRoom(code, "Maple", "gold");
        await As("guest").JoinPartyRoom(code, "Maple", "gold", null);
        await As("kid-tablet").JoinPartyRoom(code, "Fern", "gold", null);

        AssertTotals(
            await TotalsAsync(),
            (StepNames.AskedAge, 1),
            (StepNames.RefusedFamilyDevice, 1),
            (StepNames.PlayerJoined, 1),
            (StepNames.CrewJoined, 1));
    }

    [Fact]
    public async Task Only_known_step_names_are_ever_stored()
    {
        var code = await CreateRoomAsync();
        await As("guest").JoinRoom(code, "Maple", "gold");
        await As("late").JoinRoom("ZZZZ", "Fern", "gold");
        await PlayRoundAsync(code);

        var known = typeof(StepNames).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToHashSet();
        Assert.Subset(known, (await TotalsAsync()).Keys.ToHashSet());
    }

    private async Task<string> CreateRoomAsync() =>
        (await As("host").CreateRoom("Mossy", "teal")).Room!.Code;

    private async Task PlayRoundAsync(string code)
    {
        Assert.True((await As("host").StartRound(code, true, "any")).Ok);
        var round = _app.Services.GetRequiredService<RoomRegistry>().TryGet(code)!.CurrentRound!;
        foreach (var assignment in round.Assignments)
        {
            foreach (var blank in assignment.BlankIndices)
            {
                Assert.True((await As(assignment.ConnectionId).SubmitWord(code, blank, "banana")).Ok);
            }
        }
    }

    private async Task<IReadOnlyDictionary<string, long>> TotalsAsync()
    {
        await _app.Services.GetRequiredService<StepCounter>().FlushAsync(CancellationToken.None);
        return await _app.Services.GetRequiredService<IStepTotalsStore>()
            .SumAsync(DateOnly.MinValue, DateOnly.MaxValue, CancellationToken.None);
    }

    private static void AssertTotals(IReadOnlyDictionary<string, long> actual, params (string Step, long Count)[] expected) =>
        Assert.Equal(
            expected.OrderBy(entry => entry.Step, StringComparer.Ordinal),
            actual.Select(entry => (entry.Key, entry.Value)).OrderBy(entry => entry.Key, StringComparer.Ordinal));

    /// <summary>Makes the next hub call come from the given connection, which keeps its own Items.</summary>
    private GameHub As(string connectionId)
    {
        if (!_connections.TryGetValue(connectionId, out var context))
        {
            _connections[connectionId] = context = new Connection(connectionId);
        }

        _hub.Context = context;
        return _hub;
    }

    private sealed class Connection(string connectionId) : HubCallerContext
    {
        public override string ConnectionId { get; } = connectionId;
        public override string? UserIdentifier => null;
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }

    private sealed class SilentClients : IHubCallerClients
    {
        private static readonly IClientProxy Nobody = new SilentProxy();
        public IClientProxy Caller => Nobody;
        public IClientProxy Others => Nobody;
        public IClientProxy All => Nobody;
        public IClientProxy OthersInGroup(string groupName) => Nobody;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Nobody;
        public IClientProxy Client(string connectionId) => Nobody;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Nobody;
        public IClientProxy Group(string groupName) => Nobody;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Nobody;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => Nobody;
        public IClientProxy User(string userId) => Nobody;
        public IClientProxy Users(IReadOnlyList<string> userIds) => Nobody;
    }

    private sealed class SilentProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SilentGroups : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
