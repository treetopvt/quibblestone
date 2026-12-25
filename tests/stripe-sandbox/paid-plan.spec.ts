// ----------------------------------------------------------------------------
//  paid-plan.spec.ts - the paid plan against REAL Stripe, in a sandbox.
//
//  The xUnit suite replays events in Stripe's documented format; it cannot notice
//  if Stripe behaves differently from the docs. This does: it buys through the
//  hosted checkout page with Stripe's test cards, lets Stripe send its own webhooks
//  (forwarded by the Stripe CLI), and checks what the buyer ends up with.
//
//  Two days of renewals take minutes because Stripe's TEST CLOCK moves time forward
//  for one customer. The app does not use clocks, so the renewal test copies the
//  checkout session the app made and attaches a clock customer to the copy. The
//  yearly test covers the app's own session unmodified, metadata included.
//
//  Not covered: the qa and beta sites' own keys, webhook endpoint and storage. Those
//  are in docs/runbooks/paid-plan-go-live.md.
//
//  Runs only from .github/workflows/stripe-sandbox.yml (see README.md beside this).
// ----------------------------------------------------------------------------

import { expect, test, type Page } from '@playwright/test';
import { stripe, type StripeObject } from './stripeApi.ts';

const API = 'http://localhost:5180';
const DAY = 24 * 60 * 60;
const PLAN = ['library.full', 'play.largeGroup'];

// Webhooks travel Stripe -> CLI -> API, and a clock takes a while to settle.
const WEBHOOK = { timeout: 90_000 };
const REDIRECT = { timeout: 60_000 };

/** A fresh buyer per run, so earlier runs in the same sandbox never matter. */
const buyer = (name: string) => `${name}-${Date.now()}@example.com`;

/** Signs in through the UI (Development shows the link) and returns the credential. */
async function signIn(page: Page, email: string): Promise<string> {
  await page.goto('/account');
  await page.getByLabel('Email').fill(email);
  await page.getByRole('button', { name: 'Email me a link' }).click();
  const verified = page.waitForResponse('**/api/accounts/signin/verify');
  await page.getByRole('button', { name: /Continue \(dev link\)/ }).click();
  const { credential } = (await (await verified).json()) as { credential?: string };
  expect(credential, 'sign-in returns a credential').toBeTruthy();
  return credential ?? '';
}

/** The PAID things this buyer has right now, as the server sees it (free account extras left out). */
async function unlocks(credential: string): Promise<string[]> {
  const response = await fetch(`${API}/api/unlocks`, { headers: { Authorization: `Bearer ${credential}` } });
  const { unlocked } = (await response.json()) as { unlocked: string[] };
  return unlocked.filter((key) => PLAN.includes(key) || key.startsWith('pack.'));
}

/** When the plan runs out (epoch seconds), or 0 when there is none. */
async function planEnds(credential: string): Promise<number> {
  const response = await fetch(`${API}/api/account/entitlements`, { headers: { Authorization: `Bearer ${credential}` } });
  const { entitlements } = (await response.json()) as { entitlements: { key: string; validThrough: string | null }[] };
  const end = entitlements.find((e) => e.key === 'play.largeGroup')?.validThrough;
  return end ? Date.parse(end) / 1000 : 0;
}

/** Fills in Stripe's hosted checkout page with a test card and pays. */
async function payWithTestCard(page: Page): Promise<void> {
  const cardNumber = page.locator('#cardNumber');
  const cardOption = page.getByTestId('card-accordion-item-button');
  // With several payment methods on offer the card form is folded away.
  await expect(cardNumber.or(cardOption).first()).toBeVisible(REDIRECT);
  if (!(await cardNumber.isVisible())) {
    await cardOption.click({ force: true });
  }
  await cardNumber.fill('4242424242424242');
  await page.locator('#cardExpiry').fill('12 / 40');
  await page.locator('#cardCvc').fill('123');
  await page.locator('#billingName').fill('Test Buyer');
  const country = page.locator('#billingCountry');
  if (await country.isVisible()) {
    await country.selectOption('US');
  }
  const postalCode = page.locator('#billingPostalCode');
  if (await postalCode.isVisible()) {
    await postalCode.fill('12345');
  }
  // Saving details with Link would make a phone number compulsory.
  const saveDetails = page.locator('#enableStripePass');
  if (await saveDetails.isVisible() && (await saveDetails.isChecked())) {
    await saveDetails.uncheck({ force: true });
  }
  await page.getByTestId('hosted-payment-submit-button').click();
}

/** Starts a checkout through the app and returns the Stripe session it created. */
async function appCheckout(credential: string, productId: string): Promise<StripeObject> {
  const response = await fetch(`${API}/api/billing/checkout`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${credential}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ productId }),
  });
  const { url } = (await response.json()) as { url: string | null };
  const sessionId = url?.match(/cs_test_\w+/)?.[0];
  expect(sessionId, 'the app opens a Stripe test checkout').toBeTruthy();
  return stripe('GET', `checkout/sessions/${sessionId}`);
}

/** Moves a test clock to `time` and waits for Stripe to finish everything due by then. */
async function advanceClock(clockId: string, time: number): Promise<void> {
  await stripe('POST', `test_helpers/test_clocks/${clockId}/advance`, { frozen_time: Math.floor(time) });
  await expect
    .poll(async () => (await stripe('GET', `test_helpers/test_clocks/${clockId}`)).status, { timeout: 180_000, intervals: [3000] })
    .toBe('ready');
}

/** Creates a game from Home and checks how many seats the room has. */
async function expectNewRoomToHold(page: Page, seats: number): Promise<void> {
  // A reload would rejoin the last room, so forget it first.
  await page.evaluate(() => {
    sessionStorage.clear();
    Object.keys(localStorage).filter((k) => /reconnect/i.test(k)).forEach((k) => localStorage.removeItem(k));
  });
  await page.goto('/');
  const create = page.getByRole('button', { name: 'Create a game' });
  await expect(create).toBeEnabled();
  await create.click();
  await page.getByLabel('Display name').fill('Mossy');
  await page.getByRole('button', { name: 'Create game' }).click();
  await expect(page.getByText(`1 of ${seats}`)).toBeVisible();
}

test('yearly plan: buy, play in a big room, cancel in the portal, then lose it', async ({ page }) => {
  const email = buyer('yearly');
  const credential = await signIn(page, email);
  await page.getByRole('button', { name: 'See the Family Plan and packs' }).click();
  // The price on the button comes from Stripe, not from the app.
  await page.getByRole('button', { name: /Get it: \$29\.99 a year/ }).click();
  await payWithTestCard(page);

  await page.waitForURL(/purchase=success/, REDIRECT);
  await expect(page.getByText('It is unlocked and ready')).toBeVisible(WEBHOOK);
  expect(await unlocks(credential)).toEqual(expect.arrayContaining(PLAN));
  // invoice.paid, not just the purchase, must have landed: a year, not the grace week.
  await expect.poll(() => planEnds(credential), WEBHOOK).toBeGreaterThan(Date.now() / 1000 + 360 * DAY);
  await expectNewRoomToHold(page, 10);

  const portal = await fetch(`${API}/api/billing/portal`, { method: 'POST', headers: { Authorization: `Bearer ${credential}` } });
  const { url } = (await portal.json()) as { url: string | null };
  expect(url, 'the customer portal opens (its settings must be saved once in the sandbox dashboard)').toBeTruthy();
  const portalPage = await page.context().newPage();
  await portalPage.goto(url ?? '');
  await portalPage.getByRole('link', { name: /cancel/i }).or(portalPage.getByRole('button', { name: /cancel/i })).first().click();
  await portalPage.getByTestId('confirm').click();

  const customers = await stripe<{ data: StripeObject[] }>('GET', 'customers', { email });
  const listed = await stripe<{ data: StripeObject[] }>('GET', 'subscriptions', { customer: customers.data[0].id });
  const subscription = listed.data[0];
  expect(subscription.metadata?.qs_purchaser, 'Stripe keeps our metadata on the subscription').toBe(email);
  await expect
    .poll(async () => {
      const now = await stripe('GET', `subscriptions/${subscription.id}`);
      return Boolean(now.cancel_at_period_end || now.cancel_at);
    }, WEBHOOK)
    .toBe(true);
  expect(await unlocks(credential), 'a cancelled plan lasts until the paid period ends').toEqual(expect.arrayContaining(PLAN));

  await stripe('DELETE', `subscriptions/${subscription.id}`);
  await expect.poll(() => unlocks(credential), WEBHOOK).toEqual([]);
  await expectNewRoomToHold(page, 6);
});

test('Spooky Pack: buy, keep six seats, then a full refund takes it back', async ({ page }) => {
  const credential = await signIn(page, buyer('pack'));
  const session = await appCheckout(credential, 'pack.spooky');
  await page.goto(session.url ?? '');
  await payWithTestCard(page);

  await expect(page.getByText('It is unlocked and ready')).toBeVisible(WEBHOOK);
  expect(await unlocks(credential)).toEqual(['pack.spooky']);
  await expectNewRoomToHold(page, 6);

  const paid = await stripe('GET', `checkout/sessions/${session.id}`);
  const paymentIntent = paid.payment_intent ?? '';
  await stripe('POST', 'refunds', { payment_intent: paymentIntent, amount: 100 });
  // Long enough for the webhook to arrive: a partial refund must change nothing.
  await page.waitForTimeout(10_000);
  expect(await unlocks(credential), 'a partial refund keeps the pack').toEqual(['pack.spooky']);

  await stripe('POST', 'refunds', { payment_intent: paymentIntent });
  await expect.poll(() => unlocks(credential), WEBHOOK).toEqual([]);
});

test('monthly plan: renews, survives a failed card, and ends when cancelled', async ({ page }) => {
  const email = buyer('monthly');
  const credential = await signIn(page, email);
  const start = Math.floor(Date.now() / 1000);
  const clock = await stripe('POST', 'test_helpers/test_clocks', { frozen_time: start, name: 'QuibbleStone renewal' });

  try {
    const customer = await stripe('POST', 'customers', { email, test_clock: clock.id });
    const original = await appCheckout(credential, 'family-plan');
    const items = await stripe<{ data: { price: { id: string } }[] }>('GET', `checkout/sessions/${original.id}/line_items`);
    const metadata = original.metadata ?? {};
    const session = await stripe('POST', 'checkout/sessions', {
      mode: 'subscription',
      customer: customer.id,
      line_items: [{ price: items.data[0].price.id, quantity: 1 }],
      success_url: original.success_url ?? '',
      cancel_url: original.cancel_url ?? '',
      metadata,
      subscription_data: { metadata },
    });
    await page.goto(session.url ?? '');
    await payWithTestCard(page);
    await page.waitForURL(/purchase=success/, REDIRECT);

    // First month paid.
    await expect.poll(() => planEnds(credential), WEBHOOK).toBeGreaterThan(start + 28 * DAY);
    const firstEnd = await planEnds(credential);
    expect(firstEnd).toBeLessThan(start + 35 * DAY);

    // Renewal. Stripe drafts the invoice at the period end and charges an hour later.
    await advanceClock(clock.id, start + 32 * DAY);
    await expect.poll(() => planEnds(credential), WEBHOOK).toBeGreaterThan(firstEnd + 27 * DAY);
    const secondEnd = await planEnds(credential);

    // The next renewal is declined.
    const subscriptionId = (await stripe('GET', `checkout/sessions/${session.id}`)).subscription ?? '';
    const badCard = await stripe('POST', 'payment_methods/pm_card_chargeCustomerFail/attach', { customer: customer.id });
    await stripe('POST', `subscriptions/${subscriptionId}`, { default_payment_method: badCard.id });
    await advanceClock(clock.id, start + 63 * DAY);
    await expect.poll(async () => (await stripe('GET', `subscriptions/${subscriptionId}`)).status, WEBHOOK).toBe('past_due');
    expect(await unlocks(credential), 'a failed card does not lock the family out').toEqual(expect.arrayContaining(PLAN));
    expect(await planEnds(credential), 'a failed charge is not a renewal').toBe(secondEnd);

    await stripe('DELETE', `subscriptions/${subscriptionId}`);
    await expect.poll(() => unlocks(credential), WEBHOOK).toEqual([]);
  } finally {
    // Also deletes the clock's customer and subscription.
    await stripe('DELETE', `test_helpers/test_clocks/${clock.id}`);
  }
});
