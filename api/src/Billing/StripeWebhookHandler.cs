// ----------------------------------------------------------------------------
//  StripeWebhookHandler - the ISOLATED, Stripe-SDK-free domain core of the billing
//  webhook (billing-entitlements/03, issue #72). It acts on a normalized
//  BillingEvent (produced once at the edge by StripeEventMapper from a verified
//  Stripe.Event), so all of its logic is unit-testable without live Stripe or signed
//  payloads, and lifting it into an Azure Function later is a move of this class, not
//  a rewrite (AC-04).
//
//  WHAT IT DOES:
//    - Idempotency (AC-05): skips an event id already processed (Stripe delivers
//      at-least-once); records the id after a successful apply.
//    - Grants keyed to the account (AC-06): ensures the purchaser Account exists
//      (checkout naturally creates it - story 04) and writes grants keyed off the
//      stable account.Id (accounts-identity/05), the SAME id billing-entitlements/01's
//      session-creation gate reads (an email change never orphans the grants).
//    - Grants NOTHING when there is nothing to grant: a tip (empty capability keys,
//      story 02 AC-02) or an anonymous purchase is acknowledged but writes no grant.
//    - Subscription lifecycle (AC-08, ADR 0002 Decisions C/D):
//        * CheckoutCompleted / SubscriptionRenewed -> write/extend the lease to the
//          period end (a one-time pack is permanent: validThrough = null).
//        * SubscriptionPastDue -> extend the lease by the grace window, never expire
//          it mid-ride (a failed card must not lock a family in the car).
//        * SubscriptionCanceled -> set validThrough to now so the lease reads expired
//          at the NEXT session-creation - a read-time consequence, never a live
//          mid-session revoke (billing-entitlements/01 AC-03).
//        * PurchaseRefunded -> the same lapse, for a one-time pack refunded in full.
//    - Out-of-order and overlapping events are safe: see MayReplace and ResolveLease.
//
//  DEFENSIVE INVARIANT: a subscription grant is NEVER written with a null (permanent)
//  lease - if a subscription event somehow lacks a period end, it falls back to a
//  grace-window lease, so a subscription can never accidentally become permanent.
//
//  GRANT METADATA (billing-entitlements/08): every grant this handler writes carries a
//  fresh GrantId, the PlanId + Stripe subscription id the event supplied, and the Mode
//  that VERIFIED this specific event (passed in by the controller's dual-secret verify -
//  the event's own true provenance, NEVER "whichever mode is currently active"). The
//  lease math is the shared BillingLeaseMath the resync service also uses (not duplicated).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Entitlements;

namespace QuibbleStone.Api.Billing;

/// <summary>
/// Applies a verified, normalized <see cref="BillingEvent"/> to the entitlement grant
/// store (billing-entitlements/03): idempotent (AC-05), keyed to the purchaser account
/// (AC-06), grants nothing for a tip (story 02 AC-02), and runs the subscription
/// lifecycle lease math (AC-08). No Stripe SDK dependency - unit-testable in isolation.
/// </summary>
public sealed class StripeWebhookHandler
{
    private readonly IEntitlementGrantStore _grants;
    private readonly IAccountStore _accounts;
    private readonly IProcessedEventStore _processed;
    private readonly StripeOptions _options;

    /// <summary>Constructs the handler over the grant store, account store, idempotency ledger, and options (grace window).</summary>
    public StripeWebhookHandler(
        IEntitlementGrantStore grants,
        IAccountStore accounts,
        IProcessedEventStore processed,
        StripeOptions options)
    {
        _grants = grants;
        _accounts = accounts;
        _processed = processed;
        _options = options;
    }

    /// <summary>
    /// Applies <paramref name="billingEvent"/> to the grant store and returns the outcome.
    /// Idempotent per event id (AC-05). Never throws on a benign / unrecognized event -
    /// it is acknowledged as <see cref="WebhookOutcome.Ignored"/>.
    /// </summary>
    /// <param name="billingEvent">The verified, normalized event to apply.</param>
    /// <param name="mode">
    /// The Stripe mode that VERIFIED this specific event's signature (billing-entitlements/08
    /// AC-02) - stamped onto every grant this event writes. This is the event's own true
    /// provenance (the controller's dual-secret verify already knows which secret matched);
    /// it is NEVER inferred from "whichever mode is currently active", because the two can
    /// differ (a Live event can arrive while Test is the active mode). Defaults to Test so the
    /// existing single-mode / test-only call sites and tests are unaffected.
    /// </param>
    /// <param name="ct">Cancellation for the storage writes.</param>
    public async Task<WebhookOutcome> HandleAsync(BillingEvent billingEvent, StripeMode mode = StripeMode.Test, CancellationToken ct = default)
    {
        if (billingEvent.Kind == BillingEventKind.Ignored)
        {
            // An event type we do not act on - acknowledge without recording it.
            return WebhookOutcome.Ignored;
        }

        // Idempotency (AC-05): a redelivered event id is a no-op.
        if (await _processed.HasProcessedAsync(billingEvent.EventId, ct))
        {
            return WebhookOutcome.AlreadyProcessed;
        }

        var email = billingEvent.PurchaserEmail?.Trim();
        if (string.IsNullOrEmpty(email) || billingEvent.CapabilityKeys.Count == 0)
        {
            // Nothing to grant: an anonymous purchase, or an entitlement-neutral one
            // (a tip - story 02 AC-02, which passes no capability keys). Record the id
            // so a redelivery stays a no-op, then acknowledge.
            await _processed.MarkProcessedAsync(billingEvent.EventId, ct);
            return WebhookOutcome.Ignored;
        }

        // Grants are keyed off the account's stable id (AC-06 / billing-01 contract). Only a
        // completed PURCHASE may create the account. Every later event is about an account
        // that must already exist: if it does not, the person deleted it, and a trailing
        // Stripe event must not bring their email back.
        var account = billingEvent.Kind == BillingEventKind.CheckoutCompleted
            ? await _accounts.CreateOrGetAsync(email, ct)
            : await _accounts.GetByIdentityAsync(email, ct);
        if (account is null)
        {
            await _processed.MarkProcessedAsync(billingEvent.EventId, ct);
            return WebhookOutcome.Ignored;
        }
        var now = DateTimeOffset.UtcNow;

        var held = (await _grants.GetGrantsAsync(account.Id, ct))
            .ToDictionary(g => g.CapabilityKey, StringComparer.Ordinal);

        foreach (var capability in billingEvent.CapabilityKeys)
        {
            var current = held.GetValueOrDefault(capability);
            if (!MayReplace(current, billingEvent, mode))
            {
                continue;
            }
            var leaseEnd = ResolveLease(current, billingEvent, now);
            await _grants.PutGrantAsync(account.Id, NewGrant(billingEvent, capability, leaseEnd, billingEvent.Source, mode), ct);
        }

        await _processed.MarkProcessedAsync(billingEvent.EventId, ct);
        return WebhookOutcome.Processed;
    }

    /// <summary>
    /// Whether this event may overwrite the grant the purchaser already holds for a
    /// capability (the store keeps one row per capability):
    ///  - A Test-mode event never touches an active Live grant (test cards are free).
    ///  - A subscription event never replaces a PERMANENT grant (an operator comp): the
    ///    comp would silently become a lease and vanish on cancel.
    ///  - A cancel or refund only ends the purchase it belongs to. Canceling an old
    ///    subscription must not end the newer one that replaced it.
    /// </summary>
    private static bool MayReplace(EntitlementGrant? current, BillingEvent billingEvent, StripeMode mode)
    {
        var ends = billingEvent.Kind is BillingEventKind.SubscriptionCanceled or BillingEventKind.PurchaseRefunded;
        if (current is null)
        {
            // Nothing held: a purchase grants, but an ending has nothing to end.
            return !ends;
        }
        if (mode == StripeMode.Test && current.Mode == StripeMode.Live && current.IsActiveAt(DateTimeOffset.UtcNow))
        {
            return false;
        }
        if (billingEvent.Source == GrantSource.Subscription && current.Source != GrantSource.Subscription && current.ValidThrough is null)
        {
            return false;
        }
        if (!ends)
        {
            return true;
        }
        var samePurchase = current.StripeSubscriptionId is null
            || billingEvent.StripeSubscriptionId is null
            || string.Equals(current.StripeSubscriptionId, billingEvent.StripeSubscriptionId, StringComparison.Ordinal);
        return current.Source == billingEvent.Source && samePurchase;
    }

    /// <summary>
    /// The lease end this event produces. Stripe does not deliver events in order
    /// (invoice.paid often lands BEFORE checkout.session.completed), so a purchase,
    /// renewal or grace extension never shortens a lease that already runs longer.
    /// Only a cancel or refund ends one early, and only for the NEXT session created.
    /// The past-due anchor is wall-clock now on purpose: a failed card always buys a full
    /// grace window from the failure, at the cost of a few extra hours on a redelivery.
    /// </summary>
    private DateTimeOffset? ResolveLease(EntitlementGrant? current, BillingEvent billingEvent, DateTimeOffset now)
    {
        DateTimeOffset? leaseEnd = billingEvent.Kind switch
        {
            BillingEventKind.SubscriptionCanceled or BillingEventKind.PurchaseRefunded => now,
            BillingEventKind.SubscriptionPastDue => now.AddDays(_options.PastDueGraceDays),
            _ => BillingLeaseMath.ResolveLeaseEnd(billingEvent.Source, billingEvent.PeriodEnd, now, _options.PastDueGraceDays),
        };
        var ends = billingEvent.Kind is BillingEventKind.SubscriptionCanceled or BillingEventKind.PurchaseRefunded;
        return !ends && leaseEnd is not null && current?.ValidThrough > leaseEnd ? current.ValidThrough : leaseEnd;
    }

    /// <summary>
    /// Builds an <see cref="EntitlementGrant"/> for a webhook write (billing-entitlements/08),
    /// stamping the recovery / support metadata every grant now carries: the plan id +
    /// Stripe subscription id carried through the event, and the <paramref name="mode"/> that
    /// verified this event (its true provenance, AC-02). A fresh GrantId is auto-minted by the
    /// record. Keeps the three write sites above from repeating the metadata plumbing.
    /// </summary>
    private static EntitlementGrant NewGrant(BillingEvent billingEvent, string capability, DateTimeOffset? validThrough, GrantSource source, StripeMode mode) =>
        new(capability, validThrough, source,
            PlanId: billingEvent.PlanId,
            StripeSubscriptionId: billingEvent.StripeSubscriptionId,
            Mode: mode);
}
