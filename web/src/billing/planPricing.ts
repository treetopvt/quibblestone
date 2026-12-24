// ----------------------------------------------------------------------------
//  planPricing.ts - turns Stripe prices into the words on the shop screen.
//
//  Pure functions, so the renewal terms a buyer reads are unit-tested. Every amount comes
//  from Stripe (via GET /api/billing/products); nothing here knows a price.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import type { ProductPrice } from './billingClient';

/** "$29.99", in the reader's own number format. Whole amounts drop the decimals. */
export function formatAmount(amountMinor: number, currency: string): string {
  const formatter = new Intl.NumberFormat(undefined, { style: 'currency', currency });
  const digits = formatter.resolvedOptions().maximumFractionDigits ?? 2;
  return formatter.format(amountMinor / 10 ** digits);
}

/** "$29.99 a year", "$2.99 once", or a pointer to checkout when the price is not known. */
export function priceLabel(price: ProductPrice | null): string {
  if (price === null) return 'Price shown at checkout';
  const amount = formatAmount(price.amountMinor, price.currency);
  return price.interval ? `${amount} a ${price.interval}` : `${amount} once`;
}

/** How much cheaper a year is than twelve months, as a whole percent; null when not cheaper. */
export function yearlySavingPercent(yearly: ProductPrice | null, monthly: ProductPrice | null): number | null {
  if (!yearly || !monthly || yearly.currency !== monthly.currency || monthly.amountMinor <= 0) return null;
  const saving = Math.floor((1 - yearly.amountMinor / (monthly.amountMinor * 12)) * 100);
  return saving > 0 ? saving : null;
}

/** The terms shown right by the button, before anyone reaches Stripe. */
export function renewalTerms(price: ProductPrice | null, mode: string): string {
  if (mode !== 'subscription') return 'Pay once and keep it. No subscription.';
  const charge = price === null ? 'The plan' : `${priceLabel(price)}. It`;
  return `${charge} renews by itself until you cancel. Cancel any time from your Account page and keep it until the paid time ends.`;
}
