import { describe, expect, it } from 'vitest';
import { priceLabel, renewalTerms, yearlySavingPercent } from './planPricing';

const usd = (amountMinor: number, interval: string | null) => ({ amountMinor, currency: 'usd', interval });

describe('planPricing', () => {
  it('labels subscription, one-time and unknown prices', () => {
    expect(priceLabel(usd(2999, 'year'))).toMatch(/29\.99 a year$/);
    expect(priceLabel(usd(299, null))).toMatch(/2\.99 once$/);
    expect(priceLabel(null)).toBe('Price shown at checkout');
  });

  it('respects currencies without decimals', () => {
    expect(priceLabel({ amountMinor: 500, currency: 'jpy', interval: 'month' })).toMatch(/500 a month$/);
  });

  it('works out the yearly saving, rounding down, and only when it is real', () => {
    expect(yearlySavingPercent(usd(2999, 'year'), usd(499, 'month'))).toBe(49);
    expect(yearlySavingPercent(usd(5988, 'year'), usd(499, 'month'))).toBeNull();
    expect(yearlySavingPercent(null, usd(499, 'month'))).toBeNull();
  });

  it('states the amount, the renewal and how to stop for a plan, and neither for a pack', () => {
    const plan = renewalTerms(usd(499, 'month'), 'subscription');
    expect(plan).toMatch(/4\.99 a month\. It renews by itself until you cancel\. Cancel any time/);
    expect(renewalTerms(null, 'subscription')).toMatch(/^The plan renews by itself/);
    expect(renewalTerms(usd(299, null), 'payment')).toBe('Pay once and keep it. No subscription.');
  });
});
