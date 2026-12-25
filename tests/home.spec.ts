// ----------------------------------------------------------------------------
//  home.spec.ts - Home explains the game and starts one without scrolling
//  (design-system/06), measured in a real browser. Needs the API on :5180, like the
//  other specs.
// ----------------------------------------------------------------------------

import { test, expect, type Page } from '@playwright/test';

const PLAY_BUTTONS = ['Play solo right now', 'Create a game', 'Join a game'];

async function openHome(page: Page, width: number, height: number) {
  await page.setViewportSize({ width, height });
  await page.goto('/');
  await expect(page.getByRole('button', { name: 'Create a game' })).toBeEnabled();
  await page.evaluate(() => document.fonts.ready);
}

for (const [name, width, height] of [
  ['a small phone', 375, 667],
  ['a phone on its side', 844, 390],
  ['a desktop', 1280, 800],
] as const) {
  test(`the example and every play button fit on ${name}`, async ({ page }) => {
    await openHome(page, width, height);

    await expect(page.getByRole('list', { name: 'How to play' })).toBeInViewport({ ratio: 1 });
    for (const button of PLAY_BUTTONS) {
      await expect(page.getByRole('button', { name: button })).toBeInViewport({ ratio: 1 });
    }
  });
}

test('the narrowest phone has no sideways scroll and no cut-off label', async ({ page }) => {
  await openHome(page, 320, 568);

  const overflowing = await page.evaluate(() =>
    [document.documentElement, ...document.querySelectorAll('h1, button, button p')]
      .filter((element) => element.scrollWidth > element.clientWidth + 1)
      .map((element) => element.textContent),
  );
  expect(overflowing).toEqual([]);
});

test('the bottom row is readable', async ({ page }) => {
  await openHome(page, 375, 667);
  for (const label of ['Favorites', 'Our tales', 'Account', 'Get more', 'Support']) {
    const size = await page.getByText(label, { exact: true }).evaluate((el) => parseFloat(getComputedStyle(el).fontSize));
    expect(size, label).toBeGreaterThanOrEqual(13);
  }
});

test('the brand fonts load from our own site, not Google', async ({ page }) => {
  const googleRequests: string[] = [];
  page.on('request', (request) => {
    if (/fonts\.(googleapis|gstatic)\.com/.test(request.url())) googleRequests.push(request.url());
  });

  await openHome(page, 375, 667);

  const loaded = await page.evaluate(() =>
    [...document.fonts].filter((font) => font.status === 'loaded').map((font) => font.family.replace(/["']/g, '')),
  );
  expect(loaded).toEqual(expect.arrayContaining(['Fredoka', 'Nunito']));
  expect(googleRequests).toEqual([]);
});

test('a newcomer goes from Home to the first word of a solo round', async ({ page }) => {
  await openHome(page, 375, 667);

  await page.getByRole('button', { name: 'Play solo right now' }).click();
  await page.getByRole('button', { name: /^Start/ }).click();

  await expect(page.getByRole('textbox')).toBeVisible();
});
