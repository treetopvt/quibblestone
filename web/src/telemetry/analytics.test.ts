// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  analytics.test.ts - proves tracking is OFF until someone allows it
//  (analytics/01, AC-05): no provider script is even requested before a yes, a
//  yes loads both, a no loads neither, and a returning visitor's choice sticks.
//
//  analytics.ts reads its ids once at import, so each test stubs the env and
//  imports a fresh copy of the module.
// ----------------------------------------------------------------------------

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const CONSENT_KEY = 'qs.analytics.consent.v1';

const trackerScripts = () =>
  Array.from(document.querySelectorAll('script'))
    .map((el) => el.src)
    .filter((src) => src.includes('googletagmanager.com') || src.includes('clarity.ms'));

const loadModule = () => import('./analytics');

beforeEach(() => {
  vi.resetModules();
  vi.stubEnv('VITE_GA4_MEASUREMENT_ID', 'G-TEST');
  vi.stubEnv('VITE_CLARITY_PROJECT_ID', 'clarity-test');
  window.localStorage.clear();
  document.head.innerHTML = '';
  delete window.gtag;
  delete window.clarity;
  delete window.dataLayer;
});

afterEach(() => {
  vi.unstubAllEnvs();
});

describe('analytics consent', () => {
  it('requests no tracker and queues nothing before a choice, and asks', async () => {
    const analytics = await loadModule();
    analytics.initAnalytics();
    analytics.trackPageView('/join/ABCD');
    analytics.trackEvent('round_started');

    expect(trackerScripts()).toEqual([]);
    expect(window.dataLayer).toBeUndefined();
    expect(analytics.shouldPromptConsent()).toBe(true);
  });

  it('loads both trackers once when allowed, and stops asking', async () => {
    const analytics = await loadModule();
    analytics.initAnalytics();
    analytics.setAnalyticsConsent(true);
    analytics.setAnalyticsConsent(true);

    expect(trackerScripts()).toHaveLength(2);
    expect(analytics.shouldPromptConsent()).toBe(false);
  });

  it('loads nothing when declined, now or on the next visit', async () => {
    const analytics = await loadModule();
    analytics.initAnalytics();
    analytics.setAnalyticsConsent(false);
    vi.resetModules();
    const nextVisit = await loadModule();
    nextVisit.initAnalytics();

    expect(trackerScripts()).toEqual([]);
    expect(nextVisit.shouldPromptConsent()).toBe(false);
  });

  it('loads at startup for a returning visitor who allowed it', async () => {
    window.localStorage.setItem(CONSENT_KEY, 'granted');
    const analytics = await loadModule();
    analytics.initAnalytics();

    expect(trackerScripts()).toHaveLength(2);
  });

  it('never prompts or loads when no tracker is configured', async () => {
    vi.stubEnv('VITE_GA4_MEASUREMENT_ID', '');
    vi.stubEnv('VITE_CLARITY_PROJECT_ID', '');
    const analytics = await loadModule();
    analytics.initAnalytics();
    analytics.setAnalyticsConsent(true);

    expect(trackerScripts()).toEqual([]);
    expect(analytics.shouldPromptConsent()).toBe(false);
  });
});
