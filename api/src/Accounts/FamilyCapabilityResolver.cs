// ----------------------------------------------------------------------------
//  FamilyCapabilityResolver - turns the one credential a browser presents into "what
//  may this family's games use". Extracted from GameHub.OnConnectedAsync so the hub
//  (group play) and the story-pack endpoint (solo play) apply the SAME rule and cannot
//  drift.
//
//  THE RULE, in order:
//    1. A signed-in PURCHASER credential -> that purchaser's capabilities, and
//       AdultUnlocked = true (only an adult completes a magic-link sign-in).
//    2. A linked FAMILY-DEVICE token -> the family's capabilities, and AdultUnlocked =
//       that device's own opt-in flag (off by default).
//    3. Anything else -> null. The caller falls back to the free baseline.
//
//  The AdultUnlocked half is NOT decided here: it is asked of IAdultSignalResolver, the
//  one definition solo play's adult-signal endpoint also uses (accounts-identity/10,
//  AC-06). On the family-device path the token is therefore resolved twice, which is
//  harmless (the rolling expiry is just set to the same value again).
//
//  IT NEVER THROWS FOR A BAD TOKEN: a stale or tampered credential must never stop a
//  family from playing, so every failure falls through to null.
//
//  IDENTITY IS DISCARDED HERE (ADR 0002): the email / account id exists only as a local
//  for the single entitlement evaluation. Only capabilities leave this class.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Entitlements;

namespace QuibbleStone.Api.Accounts;

/// <summary>Resolves a presented credential to a family's capabilities, or null for an anonymous caller.</summary>
public sealed class FamilyCapabilityResolver
{
    private readonly PurchaserCredentialService _purchasers;
    private readonly FamilyDeviceLinkService _devices;
    private readonly IAccountStore _accounts;
    private readonly IEntitlementService _entitlements;
    private readonly IAdultSignalResolver _adultSignal;

    /// <summary>Constructs the resolver over the two credential services, the account store, the entitlement seam and the shared adult-signal rule.</summary>
    public FamilyCapabilityResolver(
        PurchaserCredentialService purchasers,
        FamilyDeviceLinkService devices,
        IAccountStore accounts,
        IEntitlementService entitlements,
        IAdultSignalResolver adultSignal)
    {
        _purchasers = purchasers;
        _devices = devices;
        _accounts = accounts;
        _entitlements = entitlements;
        _adultSignal = adultSignal;
    }

    /// <summary>Applies the rule in the file header to <paramref name="credential"/>.</summary>
    /// <param name="credential">The raw purchaser credential or family-device token, or null.</param>
    /// <param name="ct">Cancellation for the storage reads.</param>
    public async Task<ResolvedConnectionIdentity?> ResolveAsync(string? credential, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(credential))
        {
            return null;
        }

        var purchaser = TryResolvePurchaser(credential);
        if (!string.IsNullOrEmpty(purchaser))
        {
            return new ResolvedConnectionIdentity(
                await _entitlements.EvaluateForSession(purchaser, ct),
                await _adultSignal.ResolveAdultSignalAsync(credential, ct));
        }

        var device = await TryResolveDeviceAsync(credential, ct);
        if (device is not { } linked)
        {
            return null;
        }

        // A family whose account row cannot be read gets the free baseline, but keeps the
        // device's own adult setting: the two answers are independent.
        var family = await TryReadEmailAsync(linked.AccountId, ct);
        return new ResolvedConnectionIdentity(
            await _entitlements.EvaluateForSession(family, ct),
            await _adultSignal.ResolveAdultSignalAsync(credential, ct));
    }

    /// <summary>
    /// The family behind an ADULT credential (its account email), or null when the credential
    /// is missing, is not an adult's, or its family cannot be read. For counting per-family
    /// limits only: the caller must use it at once and never store, log or send it.
    /// </summary>
    /// <param name="credential">The raw purchaser credential or family-device token, or null.</param>
    /// <param name="ct">Cancellation for the storage reads.</param>
    public async Task<string?> ResolveAdultFamilyAsync(string? credential, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(credential) || !await _adultSignal.ResolveAdultSignalAsync(credential, ct))
        {
            return null;
        }

        return TryResolvePurchaser(credential) is { Length: > 0 } purchaser ? purchaser
            : await TryResolveDeviceAsync(credential, ct) is { } linked ? await TryReadEmailAsync(linked.AccountId, ct)
            : null;
    }

    private string? TryResolvePurchaser(string credential)
    {
        try
        {
            return _purchasers.ResolvePurchaserEmail(credential);
        }
        catch
        {
            return null;
        }
    }

    private async Task<ResolvedDeviceToken?> TryResolveDeviceAsync(string credential, CancellationToken ct)
    {
        try
        {
            return await _devices.ResolveAsync(credential, ct);
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> TryReadEmailAsync(Guid accountId, CancellationToken ct)
    {
        try
        {
            return (await _accounts.GetByIdAsync(accountId, ct))?.Email;
        }
        catch
        {
            return null;
        }
    }
}
