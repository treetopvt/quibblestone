// ----------------------------------------------------------------------------
//  ISubscriptionCanceller - ends every live Stripe subscription an account holds, so
//  that deleting the account can never leave someone being charged for something they
//  can no longer sign in to (accounts-identity/11).
//
//  FINDING THE SUBSCRIPTIONS, two ways, because either alone can miss one:
//    1. The subscription id + mode stored on each of the account's grants.
//    2. Stripe's own list for the account's email, keeping ONLY subscriptions whose
//       qs_purchaser metadata OUR checkout stamped for this account. A bare email match
//       is never trusted (the billing-entitlements/08 AC-04 rule). This catches a
//       purchase whose webhook has not arrived and an older overlapping subscription.
//
//  FAILS LOUDLY: any subscription that could not be ended throws, and the caller must
//  then delete nothing.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Entitlements;
using Stripe;
using Account = QuibbleStone.Api.Accounts.Account;

namespace QuibbleStone.Api.Billing;

/// <summary>Cancels an account's live subscriptions immediately, without a refund.</summary>
public interface ISubscriptionCanceller
{
    /// <summary>Ends every live subscription. Idempotent; throws if any could not be ended.</summary>
    Task CancelAllAsync(Account account, CancellationToken ct = default);
}

/// <summary>The one Stripe call the canceller makes, split out so its rules are testable without Stripe.</summary>
public interface IStripeSubscriptionTerminator
{
    /// <summary>Ends one subscription now. A subscription that is already gone is a success.</summary>
    Task CancelAsync(string subscriptionId, StripeMode mode, CancellationToken ct = default);
}

/// <summary>Default <see cref="ISubscriptionCanceller"/>: collects the subscriptions, then ends each one.</summary>
public sealed class SubscriptionCanceller : ISubscriptionCanceller
{
    // Stripe statuses that can never charge again.
    private static readonly HashSet<string> Finished = new(StringComparer.Ordinal) { "canceled", "incomplete_expired" };

    private readonly IEntitlementGrantStore _grants;
    private readonly IStripeSubscriptionSource _source;
    private readonly IStripeSubscriptionTerminator _terminator;

    /// <summary>Constructs the canceller over the grant store and the two Stripe seams.</summary>
    public SubscriptionCanceller(
        IEntitlementGrantStore grants, IStripeSubscriptionSource source, IStripeSubscriptionTerminator terminator)
    {
        _grants = grants;
        _source = source;
        _terminator = terminator;
    }

    /// <inheritdoc />
    public async Task CancelAllAsync(Account account, CancellationToken ct = default)
    {
        var live = new HashSet<(string Id, StripeMode Mode)>();

        foreach (var grant in await _grants.GetGrantsAsync(account.Id, ct))
        {
            if (!string.IsNullOrWhiteSpace(grant.StripeSubscriptionId) && grant.Mode is { } mode)
            {
                live.Add((grant.StripeSubscriptionId, mode));
            }
        }

        foreach (var mode in Enum.GetValues<StripeMode>())
        {
            var candidates = await _source.ListCandidatesAsync(account.Email, mode, ct);
            foreach (var candidate in candidates.Where(candidate => IsOurs(candidate, account)))
            {
                if (Finished.Contains(candidate.Status))
                {
                    live.Remove((candidate.SubscriptionId, mode));
                }
                else
                {
                    live.Add((candidate.SubscriptionId, mode));
                }
            }
        }

        foreach (var (id, mode) in live)
        {
            await _terminator.CancelAsync(id, mode, ct);
        }
    }

    private static bool IsOurs(ReconciliationCandidate candidate, Account account) =>
        candidate.PurchaserMetadata is { } purchaser
        && AccountIdentity.Normalize(purchaser) == AccountIdentity.Normalize(account.Email);
}

/// <summary>Live <see cref="IStripeSubscriptionTerminator"/> over the Stripe SDK.</summary>
public sealed class StripeSubscriptionTerminator : IStripeSubscriptionTerminator
{
    private readonly IActiveStripeContext _context;

    /// <summary>Constructs the terminator over the per-mode Stripe credentials.</summary>
    public StripeSubscriptionTerminator(IActiveStripeContext context) => _context = context;

    /// <inheritdoc />
    public async Task CancelAsync(string subscriptionId, StripeMode mode, CancellationToken ct = default)
    {
        var secretKey = _context.ForMode(mode).SecretKey;
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            if (mode == StripeMode.Test)
            {
                return; // Test mode never moves real money, so a removed test key blocks nothing.
            }
            throw new InvalidOperationException("A live subscription cannot be ended: Stripe live mode has no secret key.");
        }

        try
        {
            await new SubscriptionService(new StripeClient(secretKey)).CancelAsync(subscriptionId, cancellationToken: ct);
        }
        catch (StripeException ex) when (ex.StripeError?.Code == "resource_missing")
        {
            // Already canceled or never existed in this mode: nothing left to charge.
        }
    }
}
