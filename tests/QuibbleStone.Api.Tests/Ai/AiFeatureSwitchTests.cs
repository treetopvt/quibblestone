// ----------------------------------------------------------------------------
//  AiFeatureSwitchTests - the new AI features stay off unless an operator turned them
//  on AND the safety filter is strong enough.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Tests.Ai;

public class AiFeatureSwitchTests
{
    [Theory]
    [InlineData(SettingsCatalog.AiStoriesEnabled)]
    [InlineData(SettingsCatalog.AiStoriesPlayEnabled)]
    [InlineData(SettingsCatalog.AiAwardsEnabled)]
    public async Task Every_AI_feature_is_off_by_default(string key)
    {
        var status = await AiFeatureTestKit.Switch(new SelfCheckedFilter()).GetStatusAsync(key);

        Assert.True(status.SafetyReady);
        Assert.False(status.Enabled);
        Assert.True(SettingsCatalog.TryGet(key)!.RequiresConfirmation);
    }

    [Fact]
    public async Task Switched_on_with_a_strong_filter_is_enabled()
    {
        var status = await AiFeatureTestKit.Switch(new SelfCheckedFilter(), SettingsCatalog.AiAwardsEnabled)
            .GetStatusAsync(SettingsCatalog.AiAwardsEnabled);

        Assert.True(status.Enabled);
    }

    [Fact]
    public async Task One_probe_getting_through_keeps_a_switched_on_feature_off()
    {
        var status = await AiFeatureTestKit.Switch(new LeakyFilter(), SettingsCatalog.AiAwardsEnabled)
            .GetStatusAsync(SettingsCatalog.AiAwardsEnabled);

        Assert.True(status.SwitchedOn);
        Assert.False(status.SafetyReady);
        Assert.False(status.Enabled);
    }
}
