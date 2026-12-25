// Pins the rule that a deployed app never sells while purchases would live only in memory.
using QuibbleStone.Api.Billing;

namespace QuibbleStone.Api.Tests.Billing;

public class BillingStorageGuardTests
{
    private static readonly StripeOptions Configured = new() { Test = new StripeModeConfig { SecretKey = "sk_test_x" } };

    [Theory]
    [InlineData(false, null, true)]        // deployed, nowhere to keep purchases
    [InlineData(false, " ", true)]
    [InlineData(false, "UseStorage", false)] // deployed properly
    [InlineData(true, null, false)]        // local work keeps the in-memory store
    public void Billing_is_disabled_only_when_deployed_without_storage(bool isDevelopment, string? storage, bool disabled) =>
        Assert.Equal(disabled, BillingStorageGuard.MustDisable(Configured, isDevelopment, storage));

    [Fact]
    public void An_app_without_Stripe_has_nothing_to_disable() =>
        Assert.False(BillingStorageGuard.MustDisable(new StripeOptions(), isDevelopment: false, storageConnectionString: null));

    [Fact]
    public void The_infrastructure_template_sets_the_storage_the_guard_asks_for()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "QuibbleStone.slnx")))
        {
            directory = directory.Parent;
        }
        var template = File.ReadAllText(Path.Combine(directory!.FullName, "infra", "main.bicep"));

        Assert.Contains($"'{BillingStorageGuard.StorageSetting.Replace(":", "__")}'", template);
    }
}
