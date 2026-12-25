// ----------------------------------------------------------------------------
//  stripeApi.ts - the few Stripe REST calls the sandbox test makes itself.
//
//  The APP talks to Stripe through Stripe.net; that is what is under test. This
//  file is the test's own hand on the other side: it creates the sandbox prices,
//  runs Stripe's test clock, and issues the refund or cancel an operator would
//  click in the dashboard. Plain fetch, so the test adds no dependency.
//
//  SAFETY: stripeKey() refuses anything but a TEST key, so this can never touch
//  real money even if the wrong secret is saved. The key is never printed, and
//  errors carry only Stripe's own code and message (this repository's workflow
//  logs are public).
// ----------------------------------------------------------------------------

/** The fields of the Stripe objects this test reads. Stripe returns many more. */
export interface StripeObject {
  id: string;
  status?: string | null;
  url?: string | null;
  lookup_key?: string | null;
  mode?: string;
  metadata?: Record<string, string>;
  success_url?: string;
  cancel_url?: string;
  subscription?: string | null;
  payment_intent?: string | null;
  frozen_time?: number;
  cancel_at?: number | null;
  cancel_at_period_end?: boolean;
}

/** Nested form parameters, in the shape Stripe's REST API takes. */
export type Params = { [key: string]: string | number | boolean | Params | (string | Params)[] };

const API = process.env.STRIPE_API_BASE ?? 'https://api.stripe.com';

/** The sandbox key. Throws unless it is a test key, before any request is made. */
export function stripeKey(): string {
  const key = process.env.STRIPE_SANDBOX_SECRET_KEY ?? '';
  if (!/^(sk|rk)_test_/.test(key)) {
    throw new Error(
      'STRIPE_SANDBOX_SECRET_KEY is missing or is not a test key (it must start with sk_test_ or rk_test_). Nothing was sent to Stripe.',
    );
  }
  return key;
}

/** Flattens nested params to Stripe's form encoding: line_items[0][price]=... */
export function encodeParams(params: Params, prefix = ''): [string, string][] {
  return Object.entries(params).flatMap(([name, value]): [string, string][] => {
    const key = prefix ? `${prefix}[${name}]` : name;
    if (Array.isArray(value)) {
      return value.flatMap((item, i): [string, string][] =>
        typeof item === 'object' ? encodeParams(item, `${key}[${i}]`) : [[`${key}[${i}]`, item]],
      );
    }
    return typeof value === 'object' ? encodeParams(value, key) : [[key, String(value)]];
  });
}

/** One Stripe call. Throws with Stripe's code and message on any refusal. */
export async function stripe<T = StripeObject>(
  method: 'GET' | 'POST' | 'DELETE',
  path: string,
  params: Params = {},
): Promise<T> {
  const form = new URLSearchParams(encodeParams(params));
  const query = method === 'GET' && form.size > 0 ? `?${form}` : '';
  const response = await fetch(`${API}/v1/${path}${query}`, {
    method,
    headers: { Authorization: `Bearer ${stripeKey()}` },
    body: method === 'POST' ? form : undefined,
  });
  const body = (await response.json()) as T & { error?: { code?: string; message?: string } };
  if (!response.ok) {
    throw new Error(`Stripe ${method} ${path} failed (${response.status}): ${body.error?.code ?? ''} ${body.error?.message ?? ''}`);
  }
  return body;
}

/** The catalog products under test, priced as they will be sold (US cents). */
const PRICES = [
  { product: 'family-plan-yearly', name: 'Family Plan, yearly', amount: 2999, interval: 'year' },
  { product: 'family-plan', name: 'Family Plan, monthly', amount: 499, interval: 'month' },
  { product: 'pack.spooky', name: 'Spooky Pack', amount: 299, interval: null },
] as const;

/** Finds or creates each price in the sandbox (by lookup key, so reruns reuse them). */
export async function ensurePrices(): Promise<{ product: string; priceId: string }[]> {
  const result: { product: string; priceId: string }[] = [];
  for (const { product, name, amount, interval } of PRICES) {
    const lookupKey = `qs-sandbox-${product}-${amount}`;
    const found = await stripe<{ data: StripeObject[] }>('GET', 'prices', { lookup_keys: [lookupKey], active: true });
    const existing = found.data.find((price) => price.lookup_key === lookupKey);
    const price: StripeObject =
      existing ??
      (await stripe('POST', 'prices', {
        currency: 'usd',
        unit_amount: amount,
        lookup_key: lookupKey,
        product_data: { name },
        ...(interval ? { recurring: { interval } } : {}),
      }));
    result.push({ product, priceId: price.id });
  }
  return result;
}
