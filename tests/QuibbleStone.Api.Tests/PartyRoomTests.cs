// ----------------------------------------------------------------------------
//  PartyRoomTests - the adults-only party room, driven through the REAL hub, filter and
//  story catalog (child-safety/03, game-modes/09).
//
//  What must hold:
//    1. Only a grown-up can open one (and only with a plan, when the setting asks for it).
//    2. Nobody lands in one from a code or link without the age question, and a family
//       device not marked as an adult's is refused whatever it says.
//    3. A party room deals only party stories; every other room can never get one.
//    4. The looser word filter applies to words in a party room and nowhere else.
//
//  Connections are given their adult or child standing directly in the
//  ConnectionEntitlementStore, which is what OnConnectedAsync fills in production
//  (GameHubEntitlementTests covers that step).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Hubs;
using QuibbleStone.Api.Party;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Tests;

public class PartyRoomTests
{
    private readonly RoomRegistry _rooms = new();
    private readonly ConnectionEntitlementStore _connections = new();
    private readonly PurchaserCredentialService _purchasers = new(new EphemeralDataProtectionProvider());
    private readonly List<(string Method, object? Payload)> _sent = [];

    // ---- opening a party room ---------------------------------------------------

    [Fact]
    public async Task A_grown_up_opens_a_party_room_and_everyone_can_see_what_it_is()
    {
        SeatStanding("host", adult: true);

        var created = await HubFor("host").CreatePartyRoom("Mossy", "teal", null, Policy());

        Assert.True(created.Ok, created.Error);
        Assert.True(created.Room!.AdultsOnly);
    }

    [Fact]
    public async Task An_ordinary_room_is_never_adults_only_even_for_a_grown_up()
    {
        SeatStanding("host", adult: true);
        Assert.False((await HubFor("host").CreateRoom("Mossy", "teal")).Room!.AdultsOnly);
    }

    [Fact]
    public async Task Nobody_else_can_open_one()
    {
        SeatStanding("kid-tablet", adult: false);

        var anonymous = await HubFor("stranger").CreatePartyRoom("Mossy", "teal", null, Policy());
        var childDevice = await HubFor("kid-tablet").CreatePartyRoom("Mossy", "teal", null, Policy());

        Assert.False(anonymous.Ok);
        Assert.False(childDevice.Ok);
        Assert.Equal(0, _rooms.ActiveRoomCount);
    }

    [Theory]
    // setting overridden, capability held, expected answer
    [InlineData(null, null, PartyHosting.Allowed)]                                               // free is the default
    [InlineData(SettingsCatalog.PartyRequiresPlan, null, PartyHosting.NeedsPlan)]
    [InlineData(SettingsCatalog.PartyRequiresPlan, EntitlementCatalog.LibraryFull, PartyHosting.Allowed)]
    [InlineData(SettingsCatalog.PartyRequiresPlan, EntitlementCatalog.PlayParty, PartyHosting.Allowed)]
    [InlineData(SettingsCatalog.PartyEnabled, EntitlementCatalog.LibraryFull, PartyHosting.Unavailable)]
    public async Task Free_paid_and_off_are_settings_not_code(string? flippedSetting, string? capability, PartyHosting expected)
    {
        var adult = new ResolvedConnectionIdentity(new SessionEntitlements(capability is null ? [] : [capability]), AdultUnlocked: true);
        Assert.Equal(expected, await Policy(flippedSetting).EvaluateAsync(adult));
    }

    [Fact]
    public async Task A_signed_out_visitor_is_pointed_to_sign_in_but_a_childs_device_is_told_nothing()
    {
        Assert.Equal(PartyHosting.NeedsAdult, await Policy().EvaluateAsync(null));
        Assert.Equal(PartyHosting.Unavailable, await Policy().EvaluateAsync(Standing(adult: false)));
    }

    // ---- joining ----------------------------------------------------------------

    [Fact]
    public async Task A_code_alone_does_not_get_anyone_into_a_party_room()
    {
        var code = await OpenPartyRoom();

        var joined = await HubFor("guest").JoinRoom(code, "Maple", "gold");

        Assert.False(joined.Ok);
        Assert.True(joined.NeedsAgeCheck);
        Assert.Null(joined.Room); // nothing about who is inside
        Assert.Equal(1, _rooms.TryGet(code)!.PlayerCount);
    }

    [Fact]
    public async Task The_age_question_comes_before_the_wait_for_the_next_round()
    {
        var code = await OpenPartyRoom();
        await HubFor("guest").JoinPartyRoom(code, "Maple", "gold", null);
        await HubFor("host").StartRound(code, familySafe: false, "any", "classic-blind");

        Assert.True((await HubFor("late").JoinRoom(code, "Fern", "teal")).NeedsAgeCheck);
    }

    [Fact]
    public async Task A_guest_who_passes_the_age_question_joins_without_an_account()
    {
        var code = await OpenPartyRoom();
        var joined = await HubFor("guest").JoinPartyRoom(code, "Maple", "gold", null);
        Assert.True(joined.Ok, joined.Error);
    }

    [Fact]
    public async Task A_childs_family_device_is_refused_whatever_age_it_claims()
    {
        var code = await OpenPartyRoom();
        SeatStanding("kid-tablet", adult: false);

        var joined = await HubFor("kid-tablet").JoinPartyRoom(code, "Maple", "gold", null);

        Assert.False(joined.Ok);
        Assert.False(joined.NeedsAgeCheck); // no question to retry with a different answer
        Assert.Equal(1, _rooms.TryGet(code)!.PlayerCount);
    }

    [Fact]
    public async Task Signing_in_after_the_page_connected_counts_at_once()
    {
        var code = await OpenPartyRoom();
        SeatStanding("family-phone", adult: false); // linked at checkout, never marked as an adult's
        var signedIn = _purchasers.Protect("grown-up@example.com");

        Assert.True((await HubFor("family-phone").JoinPartyRoom(code, "Maple", "gold", signedIn)).Ok);
        Assert.True((await HubFor("stranger").CreatePartyRoom("Fern", "teal", signedIn, Policy())).Ok);
        Assert.False((await HubFor("someone").CreatePartyRoom("Fern", "teal", "not-a-credential", Policy())).Ok);
    }

    [Fact]
    public async Task A_family_room_never_asks_for_an_age()
    {
        var created = await HubFor("host").CreateRoom("Mossy", "teal");
        SeatStanding("kid-tablet", adult: false);

        Assert.True((await HubFor("kid-tablet").JoinRoom(created.Room!.Code, "Maple", "gold")).Ok);
    }

    // ---- stories ----------------------------------------------------------------

    [Theory]
    [InlineData(true)]  // a client cannot talk a party room into family stories
    [InlineData(false)]
    public async Task A_party_room_deals_only_party_stories_and_sends_their_text(bool familySafe)
    {
        var code = await StartedPartyRoom(familySafe);

        var round = Assert.IsType<RoundStartedDto>(_sent.Last(message => message.Method == "RoundStarted").Payload);
        Assert.NotNull(PartyStoryLibrary.FindStory(round.TemplateId));
        Assert.Equal(round.TemplateId, round.Story!.Id);
        Assert.Equal(round.TemplateId, _rooms.TryGet(code)!.CurrentRound!.TemplateId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void No_other_room_can_draw_a_party_story(bool familySafe)
    {
        var pool = new FamilySafeContentSelector().SelectForRoom(new TemplateCatalog().Entries, adultsOnlyRoom: false, familySafe);

        Assert.NotEmpty(pool);
        Assert.DoesNotContain(pool, entry => PartyStoryLibrary.FindStory(entry.Id) is not null);
    }

    [Fact]
    public async Task Asking_for_a_party_story_by_id_in_a_family_room_fails()
    {
        SeatStanding("host", adult: true); // the most permissive ordinary room there is
        var code = (await HubFor("host").CreateRoom("Mossy", "teal")).Room!.Code;
        await HubFor("guest").JoinRoom(code, "Maple", "gold");

        var started = await HubFor("host").StartRound(
            code, familySafe: false, "any", "classic-blind", PartyStoryLibrary.Stories[0].Id);

        Assert.False(started.Ok);
        Assert.Null(_rooms.TryGet(code)!.CurrentRound);
    }

    // ---- words ------------------------------------------------------------------

    [Fact]
    public async Task Mild_swearing_lands_in_a_party_room_and_slurs_do_not()
    {
        var code = await StartedPartyRoom();

        Assert.True((await SubmitFirstBlank(code, "damn fine ass")).Ok);
        Assert.False((await SubmitFirstBlank(code, "faggot")).Ok);
    }

    [Fact]
    public async Task The_same_word_is_still_blocked_in_a_grown_ups_ordinary_room()
    {
        SeatStanding("host", adult: true);
        var code = (await HubFor("host").CreateRoom("Mossy", "teal")).Room!.Code;
        await HubFor("guest").JoinRoom(code, "Maple", "gold");
        await HubFor("host").StartRound(code, familySafe: false, "any", "classic-blind");

        Assert.False((await SubmitFirstBlank(code, "damn fine ass")).Ok);
    }

    [Fact]
    public async Task Names_keep_the_everyone_filter_because_a_device_reuses_them()
    {
        var code = await OpenPartyRoom();
        Assert.False((await HubFor("guest").JoinPartyRoom(code, "Smartass", "gold", null)).Ok);
    }

    // ---- harness ----------------------------------------------------------------

    private static ResolvedConnectionIdentity Standing(bool adult) =>
        new(new SessionEntitlements(EntitlementCatalog.DefaultUnlockedCapabilities), adult);

    private void SeatStanding(string connectionId, bool adult) => _connections.Set(connectionId, Standing(adult));

    private static PartyRoomPolicy Policy(string? flippedSetting = null) => new(flippedSetting is null
        ? TestRuntimeSettings.Defaults()
        : TestRuntimeSettings.WithBool(flippedSetting, !(bool)SettingsCatalog.TryGet(flippedSetting)!.CodeDefault));

    private async Task<string> OpenPartyRoom()
    {
        SeatStanding("host", adult: true);
        return (await HubFor("host").CreatePartyRoom("Mossy", "teal", null, Policy())).Room!.Code;
    }

    private async Task<string> StartedPartyRoom(bool familySafe = false)
    {
        var code = await OpenPartyRoom();
        await HubFor("guest").JoinPartyRoom(code, "Maple", "gold", null);
        var started = await HubFor("host").StartRound(code, familySafe, "any", "classic-blind");
        Assert.True(started.Ok, started.Error);
        return code;
    }

    private Task<SubmitWordResultDto> SubmitFirstBlank(string code, string word)
    {
        var mine = _rooms.TryGet(code)!.CurrentRound!.Assignments.Single(a => a.ConnectionId == "host");
        return HubFor("host").SubmitWord(code, mine.BlankIndices[0], word);
    }

    private GameHub HubFor(string connectionId)
    {
        var devices = new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore());
        return new GameHub(
            _rooms, new ContentSafetyFilter(), new TemplateCatalog(), new FamilySafeContentSelector(),
            new LengthContentSelector(), new FreshnessContentSelector(), new FakeTelemetrySink(), TestTelemetry.NoOp,
            new DefaultUnlockedEntitlementService(), TestSeatGrace.NoOp(_rooms), _purchasers, _connections, devices,
            new InMemoryAccountStore(), new AdultSignalResolutionService(_purchasers, devices), NullLogger<GameHub>.Instance)
        {
            Clients = new RecordingClients(_sent),
            Groups = new NoOpGroups(),
            Context = new ConnectionOnly(connectionId),
        };
    }

    private sealed class NoOpGroups : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    // Every target is the same recorder: these tests care what was sent, not to whom.
    private sealed class RecordingClients(List<(string, object?)> sent) : IHubCallerClients, ISingleClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            sent.Add((method, args.FirstOrDefault()));
            return Task.CompletedTask;
        }

        public Task<T> InvokeCoreAsync<T>(string method, object?[] args, CancellationToken cancellationToken) => throw new NotSupportedException();
        public IClientProxy All => this;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;
        public IClientProxy Caller => this;
        public IClientProxy Client(string connectionId) => this;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => this;
        public IClientProxy Group(string groupName) => this;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => this;
        public IClientProxy Others => this;
        public IClientProxy OthersInGroup(string groupName) => this;
        public IClientProxy User(string userId) => this;
        public IClientProxy Users(IReadOnlyList<string> userIds) => this;
    }

    private sealed class ConnectionOnly(string connectionId) : HubCallerContext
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
