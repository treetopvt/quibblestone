// ----------------------------------------------------------------------------
//  StripeLifecycleTests - buying, renewing, failing to pay, canceling and refunding, told
//  through the REAL webhook endpoint with signed events in the JSON shape Stripe documents,
//  and checked the way the game checks it (EvaluateForSession: what is unlocked right now?).
//
//  WHY THIS SHAPE: earlier tests built the normalized BillingEvent by hand, so they passed
//  while a real purchase unlocked nothing (the buyer's email and the renewal metadata were
//  read from fields Stripe leaves empty). These start from Stripe's own payloads instead.
//
//  WHAT THEY DO NOT PROVE: that Stripe's live service sends exactly this. That needs the
//  test-mode pass in docs/runbooks/paid-plan-go-live.md.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Billing;
using QuibbleStone.Api.Controllers;
using QuibbleStone.Api.Entitlements;

namespace QuibbleStone.Api.Tests.Billing;

public class StripeLifecycleTests
{
    private const string Buyer = "buyer@example.com";
    private static readonly string[] Plan = [EntitlementCatalog.LibraryFull, EntitlementCatalog.PlayLargeGroup];
    private static readonly string[] Pack = ["pack.spooky"];

    // ---- the family plan ----------------------------------------------------------

    [Fact]
    public async Task Buying_the_plan_unlocks_it_through_the_paid_period()
    {
        var shop = new Shop();
        await shop.SignUp();

        await shop.Send(PlanCheckout("sub_1"));
        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(30)));

        Assert.True(await shop.Unlocked(Plan));
        Assert.All(await shop.Grants(), g => Assert.True(g.ValidThrough > DateTimeOffset.UtcNow.AddDays(30)));
    }

    [Fact]
    public async Task The_first_invoice_arriving_before_the_checkout_event_changes_nothing()
    {
        var shop = new Shop();
        await shop.SignUp();

        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(365)));
        await shop.Send(PlanCheckout("sub_1"));

        Assert.All(await shop.Grants(), g => Assert.True(g.ValidThrough > DateTimeOffset.UtcNow.AddDays(364)));
    }

    [Fact]
    public async Task A_renewal_extends_the_plan()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PlanCheckout("sub_1"));
        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(1)));

        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(31)));

        Assert.All(await shop.Grants(), g => Assert.True(g.ValidThrough > DateTimeOffset.UtcNow.AddDays(31)));
    }

    [Fact]
    public async Task A_failed_card_keeps_the_plan_for_a_grace_week_and_then_cancellation_ends_it()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PlanCheckout("sub_1"));
        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow));

        await shop.Send(SubscriptionEvent("customer.subscription.updated", "sub_1", "past_due"));
        Assert.True(await shop.Unlocked(Plan));
        Assert.All(await shop.Grants(), g => Assert.InRange(g.ValidThrough!.Value, DateTimeOffset.UtcNow.AddDays(6), DateTimeOffset.UtcNow.AddDays(8)));

        await shop.Send(SubscriptionEvent("customer.subscription.deleted", "sub_1", "canceled"));
        Assert.False(await shop.Unlocked(Plan));
    }

    [Fact]
    public async Task Choosing_cancel_at_period_end_does_not_cut_the_paid_time_short()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PlanCheckout("sub_1"));
        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(20)));

        // The portal's default: still active, flagged to end later. "deleted" comes at the end.
        await shop.Send(SubscriptionEvent("customer.subscription.updated", "sub_1", "active"));

        Assert.True(await shop.Unlocked(Plan));
    }

    [Fact]
    public async Task Canceling_an_old_subscription_leaves_its_replacement_alone()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PlanCheckout("sub_old"));
        await shop.Send(PlanCheckout("sub_new"));
        await shop.Send(InvoicePaid("sub_new", DateTimeOffset.UtcNow.AddDays(365)));

        await shop.Send(SubscriptionEvent("customer.subscription.deleted", "sub_old", "canceled"));

        Assert.True(await shop.Unlocked(Plan));
    }

    // ---- the one-time pack ----------------------------------------------------------

    [Fact]
    public async Task A_pack_is_permanent_until_it_is_fully_refunded()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PackCheckout("paid"));
        Assert.Null(Assert.Single(await shop.Grants()).ValidThrough);

        await shop.Send(ChargeRefunded(Pack, full: false));
        Assert.True(await shop.Unlocked(Pack));

        await shop.Send(ChargeRefunded(Pack, full: true));
        Assert.False(await shop.Unlocked(Pack));
    }

    [Fact]
    public async Task An_unpaid_checkout_unlocks_nothing_until_the_money_arrives()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PackCheckout("unpaid"));
        Assert.False(await shop.Unlocked(Pack));

        await shop.Send(PackCheckout("paid", type: "checkout.session.async_payment_succeeded"));
        Assert.True(await shop.Unlocked(Pack));
    }

    [Fact]
    public async Task Refunding_a_pack_leaves_the_plan_untouched()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PackCheckout("paid"));
        await shop.Send(PlanCheckout("sub_1"));
        await shop.Send(InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(30)));

        await shop.Send(ChargeRefunded(Pack, full: true));

        Assert.True(await shop.Unlocked(Plan));
        Assert.False(await shop.Unlocked(Pack));
    }

    // ---- test cards, comps and deleted accounts ---------------------------------------

    [Fact]
    public async Task A_test_card_purchase_never_touches_a_live_one_and_stops_counting_once_live()
    {
        var shop = new Shop();
        await shop.SignUp();
        await shop.Send(PackCheckout("paid"), StripeMode.Test);
        Assert.True(await shop.Unlocked(Pack));

        await shop.Stripe.SetModeAsync(StripeMode.Live);
        Assert.False(await shop.Unlocked(Pack));

        await shop.Send(PackCheckout("paid"), StripeMode.Live);
        await shop.Send(ChargeRefunded(Pack, full: true), StripeMode.Test);
        Assert.True(await shop.Unlocked(Pack));
    }

    [Fact]
    public async Task A_plan_given_for_free_survives_a_subscription_that_comes_and_goes()
    {
        var shop = new Shop();
        var account = await shop.SignUp();
        foreach (var key in Plan)
        {
            await shop.GrantStore.PutGrantAsync(account.Id, new EntitlementGrant(key, null, GrantSource.Operator));
        }

        await shop.Send(PlanCheckout("sub_1"));
        await shop.Send(SubscriptionEvent("customer.subscription.deleted", "sub_1", "canceled"));

        Assert.True(await shop.Unlocked(Plan));
    }

    [Theory]
    [InlineData("invoice")]
    [InlineData("past_due")]
    [InlineData("canceled")]
    [InlineData("refund")]
    public async Task A_late_event_never_brings_a_deleted_account_back(string kind)
    {
        var shop = new Shop(); // no sign-up: the account does not exist (any more)

        await shop.Send(kind switch
        {
            "invoice" => InvoicePaid("sub_1", DateTimeOffset.UtcNow.AddDays(30)),
            "past_due" => SubscriptionEvent("customer.subscription.updated", "sub_1", "past_due"),
            "canceled" => SubscriptionEvent("customer.subscription.deleted", "sub_1", "canceled"),
            _ => ChargeRefunded(Pack, full: true),
        });

        Assert.Null(await shop.Accounts.GetByIdentityAsync(Buyer));
    }

    // ---- Stripe payloads (only the fields that matter, in Stripe's own places) ----------

    private static Dictionary<string, string> Metadata(string[] capabilities, string product) => new()
    {
        [BillingMetadata.CapabilitiesKey] = string.Join(',', capabilities),
        [BillingMetadata.PurchaserKey] = Buyer,
        [BillingMetadata.ProductKey] = product,
    };

    private static (string, object) PlanCheckout(string subscription) => ("checkout.session.completed", new
    {
        id = "cs_1", @object = "checkout.session", mode = "subscription", payment_status = "paid", subscription,
        customer_details = new { email = Buyer }, metadata = Metadata(Plan, "family-plan-yearly"),
    });

    private static (string, object) PackCheckout(string paymentStatus, string type = "checkout.session.completed") => (type, new
    {
        id = "cs_2", @object = "checkout.session", mode = "payment", payment_status = paymentStatus,
        customer_details = new { email = Buyer }, metadata = Metadata(Pack, "pack.spooky"),
    });

    // The subscription's metadata is under parent.subscription_details; the invoice's own is empty.
    private static (string, object) InvoicePaid(string subscription, DateTimeOffset periodEnd) => ("invoice.paid", new
    {
        id = "in_1", @object = "invoice", customer_email = Buyer, metadata = new { },
        parent = new { type = "subscription_details", subscription_details = new { subscription, metadata = Metadata(Plan, "family-plan-yearly") } },
        lines = new
        {
            @object = "list",
            data = new[] { new { id = "il_1", @object = "line_item", period = new { start = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), end = periodEnd.ToUnixTimeSeconds() } } },
        },
    });

    private static (string, object) SubscriptionEvent(string type, string subscription, string status) =>
        (type, new { id = subscription, @object = "subscription", status, metadata = Metadata(Plan, "family-plan-yearly") });

    // Stripe copies the payment intent's metadata onto its charge.
    private static (string, object) ChargeRefunded(string[] capabilities, bool full) =>
        ("charge.refunded", new { id = "ch_1", @object = "charge", refunded = full, metadata = Metadata(capabilities, "pack.spooky") });

    /// <summary>The webhook endpoint plus the entitlement service over one set of in-memory stores.</summary>
    private sealed class Shop
    {
        private int _events;
        private readonly StripeOptions _options = new()
        {
            Test = new StripeModeConfig { SecretKey = "sk_test_x", WebhookSigningSecret = "whsec_test_0123456789" },
            Live = new StripeModeConfig { SecretKey = "sk_live_x", WebhookSigningSecret = "whsec_live_0123456789" },
        };
        private readonly StripeWebhookController _webhook;
        private readonly StoredValueEntitlementService _entitlements;

        public Shop()
        {
            Stripe = new ActiveStripeContext(new InMemoryActiveStripeModeStore(), _options);
            _webhook = new StripeWebhookController(
                new StripeWebhookHandler(GrantStore, Accounts, new InMemoryProcessedEventStore(), _options),
                _options,
                NullLogger<StripeWebhookController>.Instance);
            _entitlements = new StoredValueEntitlementService(
                new DefaultUnlockedEntitlementService(), Accounts, GrantStore, TestSystemFlags.AllEnabled(), Stripe);
        }

        public InMemoryAccountStore Accounts { get; } = new();
        public InMemoryEntitlementGrantStore GrantStore { get; } = new();
        public ActiveStripeContext Stripe { get; }

        public Task<Account> SignUp() => Accounts.CreateOrGetAsync(Buyer);

        public async Task<IReadOnlyList<EntitlementGrant>> Grants() =>
            await GrantStore.GetGrantsAsync((await Accounts.GetByIdentityAsync(Buyer))!.Id);

        public async Task<bool> Unlocked(string[] capabilities)
        {
            var session = await _entitlements.EvaluateForSession(Buyer);
            return capabilities.All(session.IsUnlocked);
        }

        public async Task Send((string Type, object Object) stripeEvent, StripeMode mode = StripeMode.Test)
        {
            var payload = JsonSerializer.Serialize(new
            {
                id = $"evt_{++_events}", @object = "event", api_version = "2025-03-31.basil",
                type = stripeEvent.Type, data = new { @object = stripeEvent.Object },
            });
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var signature = Convert.ToHexStringLower(HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(_options.ForMode(mode).WebhookSigningSecret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}")));

            var http = new DefaultHttpContext();
            http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(payload));
            http.Request.Headers["Stripe-Signature"] = $"t={timestamp},v1={signature}";
            _webhook.ControllerContext = new ControllerContext { HttpContext = http };
            Assert.IsType<OkObjectResult>(await _webhook.Webhook(CancellationToken.None));
        }
    }
}
