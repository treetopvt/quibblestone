// ----------------------------------------------------------------------------
//  StoryMakerTestKit - a full "Make us a story" service around a scripted model and a
//  scripted Content Safety (ai-on-demand-generation/01). Everything in between is the
//  shipped code.
// ----------------------------------------------------------------------------

using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Ai.OnDemand;
using QuibbleStone.Api.Ai.TextSafety;
using QuibbleStone.Api.Content.Factory;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Rooms;
using QuibbleStone.Api.Settings;
using QuibbleStone.Api.Tests.Content;

namespace QuibbleStone.Api.Tests.Ai.OnDemand;

/// <summary>Content Safety that answers as told and remembers what it was shown.</summary>
internal sealed class ScriptedTextSafety : ITextSafety
{
    public bool IsConfigured { get; init; } = true;
    public Func<string, TextSafetyVerdict> Content { get; init; } = _ => TextSafetyVerdict.Safe;
    public Func<string, TextSafetyVerdict> Takeover { get; init; } = _ => TextSafetyVerdict.Safe;
    public List<string> Seen { get; } = [];

    public Task<TextSafetyVerdict> CheckContentAsync(string text, CancellationToken cancellationToken = default)
    {
        Seen.Add(text);
        return Task.FromResult(Content(text));
    }

    public Task<TextSafetyVerdict> CheckForTakeoverAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(Takeover(text));
}

internal sealed class StoryMakerTestKit
{
    public const string Family = "family@example.com";

    /// <summary>The replies of a model that writes one good story and judges it fit.</summary>
    public static readonly string[] GoodStory = [StoryScriptTests.Valid, "YES"];

    public ScriptedModel Model { get; }
    public ScriptedTextSafety TextSafety { get; }
    public InMemoryStoryCandidateStore Reports { get; } = new();
    public StoryMakerService Service { get; }

    public StoryMakerTestKit(string[]? replies = null, ScriptedTextSafety? textSafety = null, bool switchedOn = true)
    {
        Model = new ScriptedModel(replies ?? GoodStory);
        TextSafety = textSafety ?? new ScriptedTextSafety();
        var filter = new SelfCheckedFilter();
        var gate = AiFeatureTestKit.Gate(Model);
        Service = new StoryMakerService(
            new CheckedStoryWriter(TextSafety, new StoryWriter(gate, NullLogger<StoryWriter>.Instance), filter, new ChildFitJudge(gate)),
            new StoryAllowance(),
            filter,
            TextSafety,
            AiFeatureTestKit.Switch(filter, switchedOn ? [SettingsCatalog.AiStoryRequestsEnabled] : []),
            TestSystemFlags.AllEnabled(),
            Reports,
            NullLogger<StoryMakerService>.Instance);
    }

    public static Room NewRoom(params string[] capabilities)
    {
        var room = new RoomRegistry().CreateRoom("conn-1", "Mossy", "teal");
        room.CaptureEntitlements(new SessionEntitlements(capabilities.Length > 0 ? capabilities : [EntitlementCatalog.AiStoryOnRequest]));
        return room;
    }

    /// <summary>Asks for a story and waits for the finished state (or returns the immediate one when nothing started).</summary>
    public async Task<StoryMakerDto> MakeAsync(Room room, string idea = "our dog Biscuit in space", string? family = Family)
    {
        var done = new TaskCompletionSource<StoryMakerDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = await Service.StartAsync(room, family, idea, state =>
        {
            done.TrySetResult(state);
            return Task.CompletedTask;
        });
        return started.Message is not null || started.State is StoryMakerStates.Off or StoryMakerStates.NeedsGrownUp
            ? started
            : await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
