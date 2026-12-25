// ----------------------------------------------------------------------------
//  BillingStorageGuard - never take money the app cannot remember taking.
//
//  Without Entitlements:StorageConnectionString the grant store is in memory, which is
//  right for local work and wrong for customers: every purchase would vanish at the next
//  restart. So in a deployed environment with no durable storage, billing is switched OFF.
//  Free play carries on, the shop says purchases are not available, and the webhook answers
//  503 so Stripe keeps retrying anything already paid until the setting is fixed.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Billing;

/// <summary>Decides whether the configured Stripe options may be used.</summary>
public static class BillingStorageGuard
{
    /// <summary>The setting a deployed environment needs before it may sell anything.</summary>
    public const string StorageSetting = "Entitlements:StorageConnectionString";

    /// <summary>True when Stripe is configured but purchases would be kept in memory outside Development.</summary>
    public static bool MustDisable(StripeOptions options, bool isDevelopment, string? storageConnectionString) =>
        options.IsConfigured && !isDevelopment && string.IsNullOrWhiteSpace(storageConnectionString);
}
