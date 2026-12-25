<!--
  Runbook: the ordered checklist for selling the Family Plan and the story packs for real.
  The code ships with billing off or in Test. Every step here is the owner's to do.

  Prose uses hyphens, colons, parentheses - never em dashes.
-->

# Runbook: Paid plan go-live

How the wiring works is in [`enable-stripe-billing.md`](enable-stripe-billing.md). This is
the order to do things in. Finish the test pass before touching Live.

**Never paste a Stripe key into a chat, an issue, a commit or a GitHub variable.** Keys go
straight into Azure Key Vault.

## What is for sale

| Product id | What it unlocks | Suggested price | Stripe price type |
|---|---|---|---|
| `family-plan-yearly` | Every story pack, 10-player rooms | $29.99 | Recurring, yearly |
| `family-plan` | The same | $4.99 | Recurring, monthly |
| `pack.spooky` | Spooky Pack, 12 tales, forever | $2.99 | One-time |
| `pack.road-trip` | Road Trip Pack, 12 tales, forever | $2.99 (assumed, not yet decided) | One-time |
| `tip` | Nothing | $3.00 | One-time |

The amount is set only in Stripe. The shop reads it from there. A pack with no price id is
not listed for sale, but the Family Plan still opens it.

## 1. Before you charge anyone

- [ ] The safety and privacy work is live: privacy policy, terms, account deletion, stronger
      word filter.
- [ ] A lawyer has read the terms, the renewal wording under the shop buttons, and the
      children's privacy position. US federal law and many states require clear renewal terms
      and an easy way to cancel. California also requires a yearly reminder with the price and
      how to cancel.
- [ ] You have decided on a refund policy and put it in the terms.
- [ ] You have decided how to handle sales tax (Stripe Tax or a tax adviser). The app does
      not turn on tax collection.

## 2. Stripe, in Test mode

- [ ] Create the five products and prices from the table. Note each `price_...` id.
- [ ] Add a webhook endpoint at `https://<api-host>/api/stripe/webhook` with these events:
  - `checkout.session.completed`
  - `checkout.session.async_payment_succeeded`
  - `invoice.paid`
  - `customer.subscription.updated`
  - `customer.subscription.deleted`
  - `charge.refunded`
- [ ] Settings, Billing, Customer portal: turn it on. Allow canceling **at the end of the
      billing period**, changing the card and seeing invoices. Leave plan switching off.
      Add the terms and privacy links.
- [ ] Settings, Billing, Subscriptions and emails: turn on emails for failed payments and for
      upcoming renewals. Set failed payments to **cancel the subscription** after the last
      retry. The app keeps a plan working for 7 days after a failed payment.

## 3. Azure and GitHub, for Test on qa

- [ ] In the qa Key Vault, set `StripeTestSecretKey` and `StripeTestWebhookSigningSecret`.
- [ ] In GitHub, set these variables on the qa environment:
  - `STRIPE_ENABLED` = `true`
  - `STRIPE_TEST_TIP_PRICE_ID` (required: the deploy step uses it to turn Test on)
  - `STRIPE_TEST_FAMILY_PLAN_YEARLY_PRICE_ID`
  - `STRIPE_TEST_FAMILY_PLAN_PRICE_ID`
  - `STRIPE_TEST_PACK_SPOOKY_PRICE_ID`
  - `STRIPE_TEST_PACK_ROAD_TRIP_PRICE_ID`
- [ ] Sign-in email works on qa ([`enable-magic-link-email.md`](enable-magic-link-email.md)).
      Buying needs a sign-in.
- [ ] Deploy qa. This deploy also gives the API its permanent purchase storage
      (`Entitlements__StorageConnectionString` in `infra/main.bicep`). Until then a deployed
      app keeps billing off, because purchases would be lost at the next restart. In the App
      Service settings, check that the value is there.

## 4. The test pass on qa

The automated tests replay signed events in Stripe's documented format. They do not talk to
Stripe, so this pass is the only proof that the real service behaves the same way.

**Purchase**
- [ ] Get more, signed out: the yearly button shows the right price and leads to sign-in.
- [ ] Sign in, buy yearly with card `4242 4242 4242 4242`, any future date, any code. You
      return to "It is unlocked and ready".
- [ ] Start playing, create a game: the room says "1 of 10". Game settings says the Spooky
      Pack is in the mix.
- [ ] A second phone that has bought nothing joins and plays a Spooky tale.
- [ ] Get more now says "You have this".
- [ ] With another email, buy only the Spooky Pack. Solo offers Spooky tales, and rooms still
      hold 6.
- [ ] In Stripe, every webhook delivery shows `200`.

- [ ] Restart the qa App Service, then create a game with the plan: the room still holds 10.

**Renewal and a failed card** (takes two days, a few minutes each)
- [ ] Create a **daily** Test price, point `STRIPE_TEST_FAMILY_PLAN_PRICE_ID` at it, deploy,
      and buy monthly with a fresh email.
- [ ] Next day: Stripe shows a second paid invoice, and a new room still holds 10.
- [ ] In Manage or cancel plan, change the card to `4000 0000 0000 0341` (it saves, then
      fails to charge). After the next renewal fails, a new room still holds 10 (grace week).
- [ ] Put the monthly price id back and deploy.

**Cancellation**
- [ ] Account, Manage or cancel plan, cancel. New rooms still hold 10 until the period ends.
- [ ] In the Stripe dashboard, cancel that subscription immediately. The next new room holds 6.

**Refund**
- [ ] Refund the Spooky Pack in full in Stripe. The next new game has no Spooky tales.
- [ ] Refund a plan and cancel it immediately. The next new room holds 6. A plan refund alone
      does not end access: always do both.

## 5. Live

- [ ] Finish Stripe account activation (business details, bank account, statement name).
- [ ] Repeat step 2 in Live mode. Products, webhook and portal settings are separate there.
- [ ] In the beta Key Vault, set `StripeLiveSecretKey` and `StripeLiveWebhookSigningSecret`.
- [ ] On the beta environment, set `STRIPE_ENABLED` and the five `STRIPE_LIVE_..._PRICE_ID`
      variables, including the tip.
- [ ] Promote the version you tested on qa.
- [ ] Sign in to the operator console, open Stripe mode, and switch to Live. **Real cards are
      charged from this moment.** Purchases made with test cards stop counting.
- [ ] Buy the Spooky Pack with your own card, check it unlocks, then refund it.

## 6. Looking after it

- **Refund a pack:** full refund in Stripe. **Refund a plan:** refund, then cancel immediately.
- **Dispute (chargeback):** the app does not react to one. Cancel the plan in Stripe, or
  revoke the pack in the operator console.
- **Someone paid but nothing unlocked:** check the webhook delivery in Stripe and resend it,
  or use the resync button in the operator console.
- **Stop selling now:** switch the operator console back to Test. Existing plans keep renewing
  in Stripe, but Live is where they count, so live purchases still work.
- **Give a plan away:** grant `library.full` and `play.largeGroup` in the operator console.
