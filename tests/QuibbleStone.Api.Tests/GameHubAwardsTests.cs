// ----------------------------------------------------------------------------
//  GameHubAwardsTests - who RequestRoundAwards answers (reveal-delight/06): a seated
//  player gets the awards on their own connection, and a stranger who guessed the join
//  code gets nothing, because awards quote players' names and words.
// ----------------------------------------------------------------------------

using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Ai.Awards;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Hubs;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;
using QuibbleStone.Api.Tests.Ai;

namespace QuibbleStone.Api.Tests;

public class GameHubAwardsTests
{
    [Fact]
    public async Task A_seated_player_receives_the_awards_on_their_own_connection()
    {
        var sent = await RequestAsync("conn-2");

        var (connectionId, method, awards) = Assert.Single(sent);
        Assert.Equal("conn-2", connectionId);
        Assert.Equal("RoundAwards", method);
        Assert.Equal(["Mossy", "Maple"], awards.Select(award => award.Nickname));
    }

    [Fact]
    public async Task Someone_outside_the_room_receives_nothing() =>
        Assert.Empty(await RequestAsync("conn-stranger"));

    private static async Task<List<(string ConnectionId, string Method, RoundAwardDto[] Awards)>> RequestAsync(string connectionId)
    {
        var registry = new RoomRegistry();
        var room = registry.CreateRoom("conn-1", "Mossy", "teal");
        room.TryAddPlayer("Maple", "gold", "conn-2");
        room.StartRound("wobbly-wizard", "classic-blind", blankCount: 2);
        room.RecordSubmission("conn-1", 0, "spatula");
        room.RecordSubmission("conn-2", 1, "wobbly");

        // Not entitled to AI, so the fallback answers synchronously and nothing races.
        var awards = new RoundAwardsService(
            new AwardJudge(AiFeatureTestKit.Gate(new ScriptedModel())),
            AiFeatureTestKit.Switch(new SelfCheckedFilter(), SettingsCatalog.AiAwardsEnabled));
        var context = new RecordingHubContext();
        var hub = new GameHub(registry, new ContentSafetyFilter(), new TemplateCatalog(), new FamilySafeContentSelector(), new LengthContentSelector(), new FreshnessContentSelector(), new FakeTelemetrySink(), TestTelemetry.NoOp, new DefaultUnlockedEntitlementService(), TestSeatGrace.NoOp(registry), new PurchaserCredentialService(new EphemeralDataProtectionProvider()), new ConnectionEntitlementStore(), new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore()), new InMemoryAccountStore(), new AdultSignalResolutionService(new PurchaserCredentialService(new EphemeralDataProtectionProvider()), new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore())), NullLogger<GameHub>.Instance)
        {
            Context = new CallerContext(connectionId),
        };

        await hub.RequestRoundAwards(room.Code, awards, context);
        return context.Sent;
    }

    /// <summary>Records what is sent through Clients.Client(id): the only call the method makes.</summary>
    private sealed class RecordingHubContext : IHubContext<GameHub>
    {
        public List<(string ConnectionId, string Method, RoundAwardDto[] Awards)> Sent { get; } = [];

        public IHubClients Clients
        {
            get
            {
                var clients = DispatchProxy.Create<IHubClients, ClientsProxy>();
                ((ClientsProxy)clients).Owner = this;
                return clients;
            }
        }

        public IGroupManager Groups => throw new NotSupportedException();
    }

    /// <summary>Answers Client(id) with a recorder. Any wider send (All, Group) fails the test.</summary>
    public class ClientsProxy : DispatchProxy
    {
        internal object? Owner { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == nameof(IHubClients.Client)
                ? new Recorder((RecordingHubContext)Owner!, (string)args![0]!)
                : throw new NotSupportedException(targetMethod?.Name);
    }

    private sealed class Recorder(RecordingHubContext owner, string connectionId) : ISingleClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            owner.Sent.Add((connectionId, method, (RoundAwardDto[])args[0]!));
            return Task.CompletedTask;
        }

        public Task<T> InvokeCoreAsync<T>(string method, object?[] args, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CallerContext(string connectionId) : HubCallerContext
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
