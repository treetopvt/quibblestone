// ----------------------------------------------------------------------------
//  AccountDeletionService - permanently erases a family account and everything the
//  server keeps under it (accounts-identity/11).
//
//  THE ORDER MATTERS:
//    1. Subscriptions. If billing cannot be stopped, nothing is deleted.
//    2. Everything keyed to the account: cloud gallery, claimed vaults, seat presets,
//       linked devices.
//    3. Grants, which carry the subscription ids step 1 needs on a retry.
//    4. The account row itself, LAST, because signing in resolves through it.
//  Every step is safe to repeat, so an interrupted deletion is finished by asking again.
//
//  NOT COVERED, because it is not held under the account (say so wherever deletion is
//  described to people):
//    - Tales saved on a device itself, and vaults nobody claimed (they expire).
//    - Public tale links: anonymous by design, with no record of who made them.
//    - Payment records, which Stripe keeps under its own legal duties.
//
//  Logs carry no email and no id.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Billing;
using QuibbleStone.Api.CloudGallery;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Vault;

namespace QuibbleStone.Api.Accounts;

/// <summary>Erases an account across every store that keys data to it.</summary>
public sealed class AccountDeletionService
{
    private readonly ISubscriptionCanceller _subscriptions;
    private readonly ICloudGalleryStore _gallery;
    private readonly IVaultStore _vault;
    private readonly ISeatPresetStore _presets;
    private readonly IFamilyDeviceTokenStore _devices;
    private readonly IEntitlementGrantStore _grants;
    private readonly IAccountStore _accounts;
    private readonly ILogger<AccountDeletionService> _logger;

    /// <summary>Constructs the service over every account-keyed store.</summary>
    public AccountDeletionService(
        ISubscriptionCanceller subscriptions,
        ICloudGalleryStore gallery,
        IVaultStore vault,
        ISeatPresetStore presets,
        IFamilyDeviceTokenStore devices,
        IEntitlementGrantStore grants,
        IAccountStore accounts,
        ILogger<AccountDeletionService> logger)
    {
        _subscriptions = subscriptions;
        _gallery = gallery;
        _vault = vault;
        _presets = presets;
        _devices = devices;
        _grants = grants;
        _accounts = accounts;
        _logger = logger;
    }

    /// <summary>
    /// Deletes the account and its data. Returns only when everything is gone; any
    /// failure throws, leaving the account in place so the person can try again.
    /// </summary>
    public async Task DeleteAsync(Account account, CancellationToken ct = default)
    {
        await _subscriptions.CancelAllAsync(account, ct);

        await _gallery.DeleteAllForOwnerAsync(account.Id.ToString(), ct);
        await _vault.DeleteAllForAccountAsync(account.Id, ct);
        await _presets.DeleteAllForAccountAsync(account.Id, ct);
        await _devices.DeleteAllForAccountAsync(account.Id, ct);

        await _grants.DeleteAllForAccountAsync(account.Id, ct);
        await _accounts.DeleteAsync(account, ct);

        _logger.LogInformation("A family account was deleted at its holder's request.");
    }
}
