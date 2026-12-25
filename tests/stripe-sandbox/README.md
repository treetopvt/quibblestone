# Stripe sandbox test

Runs the paid plan against real Stripe, in test mode. No real card is ever charged: the test
refuses any key that is not a Stripe test key.

## What it proves

| Test | Checks |
|---|---|
| Yearly plan | Price comes from Stripe, hosted checkout works, the plan unlocks for a year, rooms hold 10, the customer portal cancels, access lasts until the plan ends |
| Spooky Pack | Buying it unlocks only the pack, a partial refund changes nothing, a full refund takes it back |
| Monthly plan | Renewal extends the plan, a declined card does not lock the family out, ending the plan does |

Every webhook must also be accepted by the API. Renewals take minutes, because Stripe's test
clock moves time forward for that one customer.

It does **not** check the qa or beta site's own Stripe settings. For those, see
[`paid-plan-go-live.md`](../../docs/runbooks/paid-plan-go-live.md).

## Setup, once

1. In a Stripe **sandbox**, copy the secret key (`sk_test_...`).
2. In GitHub, save it as the repository secret `STRIPE_SANDBOX_SECRET_KEY`.
3. In the same sandbox, save the customer portal settings, with cancelling allowed.

The test creates its own products and prices.

## Running it

GitHub, Actions, **Stripe sandbox**, Run workflow. Do this after any billing change.

## Files

- `paid-plan.spec.ts`: the three tests.
- `stripeApi.ts`: the test's own Stripe calls, and the test-key check.
- `prepare.ts`: creates the prices before the API starts.
- `../../playwright.stripe.config.ts` and `../../.github/workflows/stripe-sandbox.yml`: how it runs.
