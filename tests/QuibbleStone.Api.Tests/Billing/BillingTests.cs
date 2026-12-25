// ----------------------------------------------------------------------------
//  BillingTests - the product -> capability map (billing-entitlements/04) and the
//  BillingController checkout/tip surface (billing-04 + billing-02). Uses the real
//  ProductCatalog and a capturing fake checkout service (no Stripe network), so the
//  load-bearing rules are pinned:
//    - family-plan maps to the FULL bundle; a pack maps to its single key; the tip
//      maps to EMPTY capabilities (AC-01 / story-02 AC-02).
//    - the client can only buy a KNOWN product (unknown -> 404; a tip cannot be
//      bought via the paywall /checkout path).
//    - a tip's message is safety-filtered before checkout (story-02 AC-05).
//    - config-off (disabled checkout) returns a clean not-enabled result.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Billing;
using QuibbleStone.Api.Controllers;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests.Billing;

public class BillingTests
{
    private static StripeOptions ConfiguredOptions() => new()
    {
        PriceIds = new Dictionary<string, string>
        {
            ["family-plan"] = "price_family",
            ["family-plan-yearly"] = "price_family_yearly",
            ["pack.spooky"] = "price_spooky",
            ["tip"] = "price_tip",
        },
    };

    // The active mode's credential set the mode-aware catalog resolves price ids against
    // (billing-entitlements/06). ConfiguredOptions wires the flat fields, which ForMode
    // falls back to for either mode, so the Test default resolves the price ids above.
    private static StripeModeConfig ConfiguredModeConfig() => ConfiguredOptions().ForMode(StripeMode.Test);

    // A real active-mode context over an in-memory store (defaults to Test) - the price ids
    // resolve from the flat fallback exactly as they did in the single-mode shape.
    private static IActiveStripeContext Context(StripeOptions options) =>
        new ActiveStripeContext(new InMemoryActiveStripeModeStore(), options);

    // ---- ProductCatalog: the capability map (AC-01 / story-02 AC-02) ----------

    [Fact]
    public void FamilyPlan_maps_to_the_full_bundle_as_a_subscription()
    {
        var catalog = new ProductCatalog();

        var plan = catalog.Resolve("family-plan", ConfiguredModeConfig());

        Assert.NotNull(plan);
        Assert.Equal(CheckoutMode.Subscription, plan!.Mode);
        Assert.Equal(
            new[] { EntitlementCatalog.LibraryFull, EntitlementCatalog.PlayLargeGroup },
            plan.CapabilityKeys);
        Assert.True(plan.IsPurchasable);
    }

    [Theory]
    [InlineData("pack.spooky")]
    [InlineData("pack.road-trip")]
    public void Pack_maps_to_its_single_capability_key_as_a_one_time_payment(string productId)
    {
        var catalog = new ProductCatalog();

        var pack = catalog.Resolve(productId, ConfiguredModeConfig());

        Assert.NotNull(pack);
        Assert.Equal(CheckoutMode.Payment, pack!.Mode);
        Assert.Equal(new[] { productId }, pack.CapabilityKeys);
    }

    [Fact]
    public void Tip_maps_to_no_capabilities_and_is_excluded_from_the_paywall()
    {
        var catalog = new ProductCatalog();

        var tip = catalog.Resolve(catalog.TipProductId, ConfiguredModeConfig());

        Assert.NotNull(tip);
        Assert.Empty(tip!.CapabilityKeys); // entitlement-neutral (story 02 AC-02)
        Assert.DoesNotContain(catalog.PaywallProducts(ConfiguredModeConfig()), p => p.ProductId == catalog.TipProductId);
    }

    [Fact]
    public void Products_are_not_purchasable_without_a_configured_price_id()
    {
        var catalog = new ProductCatalog(); // resolve against a mode with no price ids

        Assert.All(catalog.PaywallProducts(new StripeOptions().ForMode(StripeMode.Test)), p => Assert.False(p.IsPurchasable));
    }

    // ---- BillingController: checkout resolves capabilities server-side (AC-01) -

    [Fact]
    public async Task Checkout_family_plan_starts_a_session_with_the_full_bundle()
    {
        var checkout = new CapturingCheckoutService();
        var controller = NewController(checkout);

        var action = await controller.Checkout(new CheckoutRequestBody("family-plan"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(action);
        var result = Assert.IsType<CheckoutStartResult>(ok.Value);
        Assert.True(result.Enabled);
        Assert.NotNull(checkout.LastRequest);
        Assert.Equal(CheckoutMode.Subscription, checkout.LastRequest!.Mode);
        Assert.Equal(
            new[] { EntitlementCatalog.LibraryFull, EntitlementCatalog.PlayLargeGroup },
            checkout.LastRequest.CapabilityKeys);
        Assert.Equal("buyer@example.com", checkout.LastRequest.PurchaserEmail);
        // Return URLs must target the paywall route that reads ?purchase (GetMore).
        Assert.EndsWith("/get-more?purchase=success&item=family-plan", checkout.LastRequest.SuccessUrl);
        Assert.EndsWith("/get-more?purchase=cancel", checkout.LastRequest.CancelUrl);
    }

    [Fact]
    public async Task Checkout_rejects_an_unknown_product()
    {
        var controller = NewController(new CapturingCheckoutService());

        var action = await controller.Checkout(new CheckoutRequestBody("no-such-product"), CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(action);
    }

    [Fact]
    public async Task Checkout_refuses_to_sell_the_tip_via_the_paywall_path()
    {
        var checkout = new CapturingCheckoutService();
        var controller = NewController(checkout);

        var action = await controller.Checkout(new CheckoutRequestBody("tip"), CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(action);
        Assert.Null(checkout.LastRequest); // never started a session
    }

    // ---- BillingController: tip is entitlement-neutral + safety-filtered ---------

    [Fact]
    public async Task Tip_starts_a_session_with_no_capabilities()
    {
        var checkout = new CapturingCheckoutService();
        var controller = NewController(checkout);

        await controller.Tip(new TipRequestBody("You all are the best!"), CancellationToken.None);

        Assert.NotNull(checkout.LastRequest);
        Assert.Empty(checkout.LastRequest!.CapabilityKeys); // grants nothing (story 02 AC-02)
        Assert.Equal(CheckoutMode.Payment, checkout.LastRequest.Mode);
        // Return URLs must target /support (where Support reads ?tip), NOT Home - so the
        // gold-Guardian thank-you / cancel state actually shows (Copilot review fix).
        Assert.EndsWith("/support?tip=success", checkout.LastRequest.SuccessUrl);
        Assert.EndsWith("/support?tip=cancel", checkout.LastRequest.CancelUrl);
    }

    [Fact]
    public async Task Tip_blocks_an_unsafe_message_before_checkout()
    {
        var checkout = new CapturingCheckoutService();
        var controller = NewController(checkout, safety: new BlockingSafetyFilter());

        var action = await controller.Tip(new TipRequestBody("something blocked"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(action);
        var result = Assert.IsType<CheckoutStartResult>(ok.Value);
        Assert.Null(result.Url);
        Assert.Null(checkout.LastRequest); // never reached checkout (AC-05)
    }

    // ---- BillingController: config-off is a clean not-enabled result ------------

    [Fact]
    public async Task Checkout_when_billing_disabled_returns_not_enabled()
    {
        var controller = NewController(new DisabledStripeCheckoutService());

        var action = await controller.Checkout(new CheckoutRequestBody("family-plan"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(action);
        var result = Assert.IsType<CheckoutStartResult>(ok.Value);
        Assert.False(result.Enabled);
        Assert.Null(result.Url);
    }

    [Fact]
    public async Task Tip_when_billing_disabled_returns_not_enabled()
    {
        var controller = NewController(new DisabledStripeCheckoutService());

        var action = await controller.Tip(new TipRequestBody(null), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(action);
        var result = Assert.IsType<CheckoutStartResult>(ok.Value);
        Assert.False(result.Enabled);
        Assert.Null(result.Url);
    }

    // ---- helpers ----------------------------------------------------------------

    private const string Buyer = "buyer@example.com";

    private static BillingController NewController(
        IStripeCheckoutService checkout,
        IContentSafetyFilter? safety = null,
        string? signedInAs = Buyer,
        InMemoryAccountStore? accounts = null,
        InMemoryEntitlementGrantStore? grants = null,
        IStripePortalService? portal = null)
    {
        var options = ConfiguredOptions();
        accounts ??= new InMemoryAccountStore();
        grants ??= new InMemoryEntitlementGrantStore();
        var credentials = new PurchaserCredentialService(new EphemeralDataProtectionProvider());
        var entitlements = new StoredValueEntitlementService(new DefaultUnlockedEntitlementService(), accounts, grants, TestSystemFlags.AllEnabled());
        var http = new DefaultHttpContext();
        if (signedInAs is not null)
        {
            http.Request.Headers.Authorization = "Bearer " + credentials.Protect(signedInAs);
        }
        return new BillingController(
            checkout, new ProductCatalog(), safety ?? new AllowAllSafetyFilter(), Context(options), options,
            credentials, entitlements, accounts, grants, new FixedPriceSource(), portal ?? new RecordingPortal())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static async Task<InMemoryEntitlementGrantStore> GrantsFor(InMemoryAccountStore accounts, params EntitlementGrant[] held)
    {
        var account = await accounts.CreateOrGetAsync(Buyer);
        var grants = new InMemoryEntitlementGrantStore();
        foreach (var grant in held)
        {
            await grants.PutGrantAsync(account.Id, grant);
        }
        return grants;
    }

    private static CheckoutStartResult Body(IActionResult action) =>
        Assert.IsType<CheckoutStartResult>(Assert.IsAssignableFrom<ObjectResult>(action).Value);

    // ---- buying needs a sign-in, and nothing is sold twice ------------------------

    [Fact]
    public async Task Checkout_without_a_sign_in_is_refused_and_never_reaches_Stripe()
    {
        var checkout = new CapturingCheckoutService();

        var action = await NewController(checkout, signedInAs: null).Checkout(new CheckoutRequestBody("pack.spooky"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(action);
        Assert.Null(checkout.LastRequest);
    }

    [Theory]
    [InlineData("family-plan")]
    [InlineData("family-plan-yearly")]
    [InlineData("pack.spooky")] // the plan already opens every pack
    public async Task A_family_plan_holder_is_not_sold_anything_they_already_have(string productId)
    {
        var accounts = new InMemoryAccountStore();
        var nextMonth = DateTimeOffset.UtcNow.AddDays(30);
        var grants = await GrantsFor(accounts,
            new EntitlementGrant(EntitlementCatalog.LibraryFull, nextMonth, GrantSource.Subscription),
            new EntitlementGrant(EntitlementCatalog.PlayLargeGroup, nextMonth, GrantSource.Subscription));
        var checkout = new CapturingCheckoutService();

        var action = await NewController(checkout, accounts: accounts, grants: grants).Checkout(new CheckoutRequestBody(productId), CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(action);
        Assert.Null(checkout.LastRequest);
    }

    [Fact]
    public async Task A_pack_owner_can_still_buy_the_family_plan()
    {
        var accounts = new InMemoryAccountStore();
        var grants = await GrantsFor(accounts, new EntitlementGrant(EntitlementCatalog.Pack("spooky"), null, GrantSource.OneTime));
        var checkout = new CapturingCheckoutService();

        await NewController(checkout, accounts: accounts, grants: grants).Checkout(new CheckoutRequestBody("family-plan-yearly"), CancellationToken.None);

        Assert.NotNull(checkout.LastRequest);
    }

    [Fact]
    public async Task Products_show_the_price_Stripe_reports()
    {
        var action = await NewController(new CapturingCheckoutService()).Products(CancellationToken.None);

        var result = Assert.IsType<ProductsResult>(Assert.IsType<OkObjectResult>(action).Value);
        Assert.Contains(result.Products, p => p is { Purchasable: true, Price.AmountMinor: 499 });
    }

    // ---- the self-serve portal ----------------------------------------------------

    [Fact]
    public async Task Portal_opens_the_buyers_own_subscription_even_after_it_lapsed()
    {
        var accounts = new InMemoryAccountStore();
        var grants = await GrantsFor(accounts,
            new EntitlementGrant(EntitlementCatalog.LibraryFull, DateTimeOffset.UtcNow.AddDays(-1), GrantSource.Subscription,
                StripeSubscriptionId: "sub_mine", Mode: StripeMode.Live));
        var portal = new RecordingPortal();

        var action = await NewController(new CapturingCheckoutService(), accounts: accounts, grants: grants, portal: portal).Portal(CancellationToken.None);

        Assert.Equal("https://stripe.test/portal", Body(action).Url);
        Assert.Equal(("sub_mine", StripeMode.Live), portal.Opened);
    }

    [Fact]
    public async Task Portal_needs_a_sign_in_and_a_subscription()
    {
        Assert.IsType<UnauthorizedObjectResult>(
            await NewController(new CapturingCheckoutService(), signedInAs: null).Portal(CancellationToken.None));
        Assert.IsType<NotFoundObjectResult>(
            await NewController(new CapturingCheckoutService()).Portal(CancellationToken.None));
    }

    private sealed class FixedPriceSource : IStripePriceSource
    {
        public Task<ProductPrice?> GetAsync(string priceId, string secretKey, CancellationToken ct = default) =>
            Task.FromResult<ProductPrice?>(new ProductPrice(499, "usd", "month"));
    }

    private sealed class RecordingPortal : IStripePortalService
    {
        public (string, StripeMode)? Opened { get; private set; }

        public Task<string?> CreatePortalUrlAsync(string subscriptionId, StripeMode mode, string returnUrl, CancellationToken ct = default)
        {
            Opened = (subscriptionId, mode);
            return Task.FromResult<string?>("https://stripe.test/portal");
        }
    }

    /// <summary>An enabled checkout that captures the last request instead of calling Stripe.</summary>
    private sealed class CapturingCheckoutService : IStripeCheckoutService
    {
        public CheckoutRequest? LastRequest { get; private set; }
        public bool IsEnabled => true;

        public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CheckoutRequest request, CancellationToken ct = default)
        {
            LastRequest = request;
            return Task.FromResult(new CheckoutSessionResult(Enabled: true, Url: "https://stripe.test/session", SessionId: "cs_test"));
        }
    }

    private sealed class AllowAllSafetyFilter : IContentSafetyFilter
    {
        public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default)
            => new(ContentSafetyResult.Allowed);
    }

    private sealed class BlockingSafetyFilter : IContentSafetyFilter
    {
        public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default)
            => new(ContentSafetyResult.Blocked("Let's keep it friendly."));
    }
}
