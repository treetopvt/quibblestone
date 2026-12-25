// ----------------------------------------------------------------------------
//  GameHubStoryMakerTests - "Make us a story" through the hub (ai-on-demand-generation/01):
//  who may ask, that a requested story is played only when the host picks it, and that a
//  report by any player ends it for the room.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Ai.OnDemand;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Hubs;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Tests.Ai.OnDemand;

namespace QuibbleStone.Api.Tests;

public class GameHubStoryMakerTests
{
    [Fact]
    public async Task Only_the_host_on_a_signed_in_adults_phone_is_offered_a_story()
    {
        var game = new Game();

        Assert.Equal(StoryMakerStates.Open, (await game.AskAsync("conn-1", adult: true)).State);
        Assert.Equal(StoryMakerStates.NeedsGrownUp, (await game.AskAsync("conn-1", adult: false)).State);
        Assert.Equal(StoryMakerStates.Off, (await game.AskAsync("conn-2", adult: true)).State);
        Assert.Equal(StoryMakerStates.Off, (await game.AskAsync("stranger", adult: true)).State);
    }

    [Fact]
    public async Task A_child_handed_the_host_role_cannot_ask()
    {
        var game = new Game();
        game.Room.PassHost("conn-1", "Maple");

        Assert.Equal(StoryMakerStates.NeedsGrownUp, (await game.AskAsync("conn-2", adult: false)).State);
    }

    [Fact]
    public async Task A_party_room_is_never_offered_one()
    {
        var game = new Game(adultsOnly: true);

        Assert.Equal(StoryMakerStates.Off, (await game.AskAsync("conn-1", adult: true)).State);
    }

    [Fact]
    public async Task The_host_plays_a_requested_story_and_everyone_gets_its_text()
    {
        var game = new Game();
        var story = (await game.Kit.MakeAsync(game.Room)).Story!;

        var started = await game.As("conn-1").StartRound(game.Room.Code, true, "any", "word-bank", story.Id);

        Assert.True(started.Ok, started.Error);
        Assert.Equal(story.Id, game.Room.CurrentRound!.TemplateId);
        var round = Assert.IsType<RoundStartedDto>(Assert.Single(game.Sent, message => message.Method == "RoundStarted").Payload);
        Assert.Equal(story.Title, round.Story!.Title);
        // It is now playing, so it is no longer offered.
        Assert.Null((await game.AskAsync("conn-1", adult: true)).Story);
    }

    [Fact]
    public async Task A_waiting_story_is_never_dealt_at_random()
    {
        var game = new Game();
        await game.Kit.MakeAsync(game.Room);

        for (var round = 0; round < 80; round++)
        {
            Assert.True((await game.As("conn-1").StartRound(game.Room.Code, true, "any")).Ok);
            Assert.False(game.Room.CurrentRound!.TemplateId.StartsWith(StoryMakerService.IdPrefix, StringComparison.Ordinal));
            game.Room.BackToLobby();
        }
    }

    [Fact]
    public async Task Any_player_can_report_the_story_and_the_whole_room_leaves_it()
    {
        var game = new Game();
        var story = (await game.Kit.MakeAsync(game.Room)).Story!;
        await game.As("conn-1").StartRound(game.Room.Code, true, "any", null, story.Id);

        Assert.False(await game.As("stranger").ReportStory(game.Room.Code, story.Id, game.Kit.Service));
        Assert.NotNull(game.Room.CurrentRound);

        Assert.True(await game.As("conn-2").ReportStory(game.Room.Code, story.Id, game.Kit.Service));
        Assert.Null(game.Room.CurrentRound);
        Assert.Contains(game.Sent, message => message.Method == "RoundAborted");
        Assert.False((await game.As("conn-1").StartRound(game.Room.Code, true, "any", null, story.Id)).Ok);
    }

    /// <summary>A two-player room, a working story maker, and a hub for whoever is calling.</summary>
    private sealed class Game
    {
        private readonly RoomRegistry _rooms = new();
        private readonly PurchaserCredentialService _credentials = new(new EphemeralDataProtectionProvider());

        public StoryMakerTestKit Kit { get; } = new();
        public Room Room { get; }
        public List<(string Method, object? Payload)> Sent { get; } = [];

        public Game(bool adultsOnly = false)
        {
            Room = _rooms.CreateRoom("conn-1", "Mossy", "teal", adultsOnly);
            Room.CaptureEntitlements(new SessionEntitlements([EntitlementCatalog.AiStoryOnRequest]));
            Room.TryAddPlayer("Maple", "gold", "conn-2");
        }

        /// <summary>What this phone is offered. The sign-in travels with the call, as it does from the web app.</summary>
        public Task<StoryMakerDto> AskAsync(string connectionId, bool adult) =>
            As(connectionId).GetStoryMaker(
                Room.Code, adult ? _credentials.Protect(StoryMakerTestKit.Family) : null, Kit.Service);

        public GameHub As(string connectionId)
        {
            var devices = new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore());
            return new GameHub(
                _rooms, new ContentSafetyFilter(), new TemplateCatalog(), new FamilySafeContentSelector(), new LengthContentSelector(),
                new FreshnessContentSelector(), new FakeTelemetrySink(), TestTelemetry.NoOp, new DefaultUnlockedEntitlementService(),
                TestSeatGrace.NoOp(_rooms), _credentials, new ConnectionEntitlementStore(), devices, new InMemoryAccountStore(),
                new AdultSignalResolutionService(_credentials, devices), NullLogger<GameHub>.Instance, storyMaker: Kit.Service)
            {
                Context = new Caller(connectionId),
                Clients = new Recorder(Sent),
            };
        }
    }

    /// <summary>A connection with an id and nothing else.</summary>
    private sealed class Caller(string connectionId) : HubCallerContext
    {
        public override string ConnectionId { get; } = connectionId;
        public override string? UserIdentifier => null;
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }

    /// <summary>Records every message, whoever it was addressed to.</summary>
    private sealed class Recorder(List<(string Method, object? Payload)> sent) : IHubCallerClients, IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            sent.Add((method, args.FirstOrDefault()));
            return Task.CompletedTask;
        }

        public IClientProxy All => this;
        public IClientProxy Caller => this;
        public IClientProxy Others => this;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;
        public IClientProxy Client(string connectionId) => this;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => this;
        public IClientProxy Group(string groupName) => this;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => this;
        public IClientProxy OthersInGroup(string groupName) => this;
        public IClientProxy User(string userId) => this;
        public IClientProxy Users(IReadOnlyList<string> userIds) => this;
    }
}
