// ----------------------------------------------------------------------------
//  AiFeatureSwitch - the one question every new AI feature asks before it runs:
//  "am I switched on, and is it safe to be?"
//
//  TWO CONDITIONS, BOTH REQUIRED:
//    1. The operator turned the feature on (an opt-in runtime setting that defaults
//       to false, e.g. ai.awards.enabled).
//    2. The child-safety filter passes AiSafetySelfCheck.
//
//  Condition 2 cannot be overridden from the console: flipping the setting while the
//  filter is too weak leaves the feature off, and the status says why so the console
//  can explain it instead of looking broken.
//
//  WHAT THIS IS NOT: it says nothing about whether AI is configured, entitled, within
//  quota, or under the spend cap. Those stay with the shared gate
//  (GatedAiCompletionClient) and the entitlement seam, and each feature decides how to
//  fall back when they say no.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Ai;

/// <summary>The two inputs behind an AI feature's effective on/off state.</summary>
/// <param name="SwitchedOn">The operator's stored choice.</param>
/// <param name="SafetyReady">Whether the safety filter passes <see cref="AiSafetySelfCheck"/>.</param>
public sealed record AiFeatureStatus(bool SwitchedOn, bool SafetyReady)
{
    /// <summary>True only when the feature may actually run.</summary>
    public bool Enabled => SwitchedOn && SafetyReady;
}

/// <summary>Resolves the effective state of an opt-in AI feature. Stateless singleton.</summary>
public sealed class AiFeatureSwitch
{
    private readonly IRuntimeSettingsService _settings;
    private readonly AiSafetySelfCheck _selfCheck;

    public AiFeatureSwitch(IRuntimeSettingsService settings, AiSafetySelfCheck selfCheck)
    {
        _settings = settings;
        _selfCheck = selfCheck;
    }

    /// <summary>Reads the operator's choice and the safety self-check for one feature key.</summary>
    /// <param name="settingKey">A Bool key such as <see cref="SettingsCatalog.AiAwardsEnabled"/>.</param>
    /// <param name="cancellationToken">Cancellation for the settings read.</param>
    public async ValueTask<AiFeatureStatus> GetStatusAsync(string settingKey, CancellationToken cancellationToken = default) =>
        new(
            SwitchedOn: await _settings.GetBoolAsync(settingKey, cancellationToken),
            SafetyReady: await _selfCheck.IsPassingAsync(cancellationToken));
}
