// ----------------------------------------------------------------------------
//  IStripePortalService - opens Stripe's hosted Customer Portal, where a buyer can
//  cancel the plan, change their card and read invoices without emailing anyone.
//
//  WHY STRIPE'S PORTAL RATHER THAN OUR OWN SCREENS: selling a subscription online means
//  offering an equally simple way to stop it. The portal is that, kept current by
//  Stripe, and it needs no card or invoice handling here. Cancellation comes back
//  through the same webhook as every other lifecycle event.
//
//  HOW THE CUSTOMER IS FOUND: grants store the Stripe subscription id, not a customer
//  id, so the portal session is opened for the customer who owns that subscription. The
//  grant's own Mode picks the API key: a Test subscription does not exist in Live.
//
//  The portal must be switched on once per mode in the Stripe dashboard (Settings ->
//  Billing -> Customer portal). See docs/runbooks/enable-stripe-billing.md.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Stripe;

namespace QuibbleStone.Api.Billing;

/// <summary>Creates a Customer Portal session for the owner of a subscription.</summary>
public interface IStripePortalService
{
    /// <summary>
    /// The portal URL to send the buyer to, or null when it cannot be opened (billing not
    /// configured for that mode, or Stripe refused). Never throws for a Stripe error.
    /// </summary>
    /// <param name="subscriptionId">The Stripe subscription id recorded on the buyer's grant.</param>
    /// <param name="mode">The mode that produced the grant.</param>
    /// <param name="returnUrl">Where the portal's "back" link goes.</param>
    /// <param name="ct">Cancellation for the Stripe calls.</param>
    Task<string?> CreatePortalUrlAsync(string subscriptionId, StripeMode mode, string returnUrl, CancellationToken ct = default);
}

/// <summary>The live <see cref="IStripePortalService"/>. Safe to register with no Stripe setup: it returns null.</summary>
public sealed class StripePortalService : IStripePortalService
{
    private readonly IActiveStripeContext _context;
    private readonly ILogger<StripePortalService> _logger;

    /// <summary>Constructs the service over the per-mode credentials.</summary>
    public StripePortalService(IActiveStripeContext context, ILogger<StripePortalService> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<string?> CreatePortalUrlAsync(string subscriptionId, StripeMode mode, string returnUrl, CancellationToken ct = default)
    {
        var secretKey = _context.ForMode(mode).SecretKey;
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            return null;
        }

        try
        {
            var client = new StripeClient(secretKey);
            var subscription = await new SubscriptionService(client).GetAsync(subscriptionId, cancellationToken: ct);
            var session = await new Stripe.BillingPortal.SessionService(client).CreateAsync(
                new Stripe.BillingPortal.SessionCreateOptions { Customer = subscription.CustomerId, ReturnUrl = returnUrl },
                cancellationToken: ct);
            return session.Url;
        }
        catch (StripeException ex)
        {
            // The usual cause is the portal not being switched on for this mode.
            _logger.LogWarning(ex, "Could not open the Stripe customer portal in {Mode} mode.", mode);
            return null;
        }
    }
}
