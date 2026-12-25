// ----------------------------------------------------------------------------
//  playwright.stripe.config.ts - runs tests/stripe-sandbox against real Stripe.
//
//  Same browser and web server as playwright.config.ts, with room for Stripe's
//  hosted pages and test clocks, one test at a time, and no retries: a retry would
//  buy again and hide a real failure. No trace or screenshot is kept, because the
//  artifacts of this public repository can be downloaded by anyone.
// ----------------------------------------------------------------------------

import { defineConfig } from '@playwright/test';
import base from './playwright.config';

export default defineConfig(base, {
  testDir: './tests/stripe-sandbox',
  testIgnore: [],
  timeout: 10 * 60_000,
  workers: 1,
  retries: 0,
  reporter: 'list',
  use: { trace: 'off', screenshot: 'off' },
});
