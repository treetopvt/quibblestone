// ----------------------------------------------------------------------------
//  AiFeatureTestDoubles - shared stand-ins for the AI stories and awards tests: a
//  scripted model, a filter that passes the safety self-check, and a real gate wired
//  around them.
//
//  WHY A STRICTER FILTER HERE: the new AI features refuse to run until the real filter
//  blocks every AiSafetySelfCheck probe. SelfCheckedFilter adds exactly those probes on
//  top of the real filter, so these tests exercise the shipped code whether or not the
//  real filter has been strengthened yet.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Tests.Ai;

/// <summary>Replies with each scripted text in turn (repeating the last) and records every request.</summary>
internal sealed class ScriptedModel(params string[] replies) : IAiCompletionClient
{
    public List<AiCompletionRequest> Requests { get; } = [];

    public Task<AiCompletionResult> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return Task.FromResult(replies.Length == 0
            ? AiCompletionResult.Unavailable
            : new AiCompletionResult(replies[Math.Min(Requests.Count, replies.Length) - 1], 500, 200, "test-model", true));
    }
}

/// <summary>The real filter plus the self-check probes.</summary>
internal sealed class SelfCheckedFilter : IContentSafetyFilter
{
    private readonly ContentSafetyFilter _real = new();

    public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default) =>
        AiSafetySelfCheck.MustBlock.Contains(candidate)
            ? new(ContentSafetyResult.Blocked("blocked"))
            : _real.CheckAsync(candidate, cancellationToken);
}

/// <summary>The real filter minus one probe: always too weak for the self-check.</summary>
internal sealed class LeakyFilter : IContentSafetyFilter
{
    public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default) =>
        new(candidate == AiSafetySelfCheck.MustBlock[^1] ? ContentSafetyResult.Allowed : ContentSafetyResult.Blocked("blocked"));
}

internal static class AiFeatureTestKit
{
    /// <summary>The shipped gate pipeline around a scripted model.</summary>
    public static GatedAiCompletionClient Gate(IAiCompletionClient model, IAiSpendGuard? spendGuard = null) => new(
        new UnlimitedAiQuota(),
        spendGuard ?? new NoOpAiSpendGuard(),
        model,
        new AiOutputModerator(new SelfCheckedFilter(), new NoOpAiContentSafetyScreen(), NullLogger<AiOutputModerator>.Instance),
        NullLogger<GatedAiCompletionClient>.Instance);

    /// <summary>A feature switch with the given keys turned on.</summary>
    public static AiFeatureSwitch Switch(IContentSafetyFilter filter, params string[] switchedOn)
    {
        var store = new InMemoryRuntimeSettingsStore();
        foreach (var key in switchedOn)
        {
            store.SetOverrideAsync(key, "true", "test-operator", DateTimeOffset.UtcNow).GetAwaiter().GetResult();
        }

        return new AiFeatureSwitch(
            new RuntimeSettingsService(store),
            new AiSafetySelfCheck(filter, NullLogger<AiSafetySelfCheck>.Instance));
    }
}
