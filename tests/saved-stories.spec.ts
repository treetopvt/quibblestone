// ----------------------------------------------------------------------------
//  saved-stories.spec.ts - where a finished story is kept (keepsake-vault/05): on the
//  device by default, and online only after a signed-in adult chooses it.
//
//  Signs in with the development-only link, so it needs the API in Development on :5180,
//  like the other specs.
// ----------------------------------------------------------------------------

import { test, expect, type Browser, type Page } from '@playwright/test';

const PHONE = { width: 390, height: 844 };

/** Plays one solo round to the finished story. */
async function finishSoloRound(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'Play solo right now' }).click();
  await page.getByRole('button', { name: /^Start/ }).click();
  const total = Number((await page.getByText(/^Word 1 of \d+$/).innerText()).split(' of ')[1]);
  for (let word = 1; word <= total; word += 1) {
    await expect(page.getByText(`Word ${word} of ${total}`)).toBeVisible();
    await page.getByRole('textbox').fill('pickle');
    await page.getByRole('button', { name: /Next word|Finish|Done/ }).click();
  }
  await page.getByRole('button', { name: 'Show it all' }).click();
}

/** Signs a grown-up in from the gallery, then returns to the gallery without a reload. */
async function signInFromGallery(page: Page, email: string): Promise<void> {
  await page.getByRole('button', { name: 'Sign in to save online' }).click();
  await page.getByLabel('Email').fill(email);
  await page.getByRole('button', { name: 'Email me a link' }).click();
  await page.getByRole('button', { name: 'Continue (dev link)' }).click();
  await expect(page.getByText("You're signed in", { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Back to home' }).click();
  await page.getByText('Our tales', { exact: true }).click();
}

/** Opens a new phone and records every story-saving request it makes. */
async function openPhone(browser: Browser): Promise<{ page: Page; vaultCalls: string[] }> {
  const page = await (await browser.newContext({ viewport: PHONE })).newPage();
  const vaultCalls: string[] = [];
  page.on('request', (request) => {
    if (request.url().includes('/api/vault')) vaultCalls.push(`${request.method()} ${new URL(request.url()).pathname}`);
  });
  await page.goto('/');
  return { page, vaultCalls };
}

test('a saved story stays on the device until an adult chooses online saving', async ({ browser }) => {
  test.setTimeout(90_000);
  const email = `grown-up-${Date.now()}@example.com`;
  const { page, vaultCalls } = await openPhone(browser);

  // By default the story is kept here, and nothing goes to the server.
  await finishSoloRound(page);
  await page.getByRole('button', { name: 'Save image' }).click();
  await expect(page.getByText('Story saved on this device only. If the device is lost, the story is too.')).toBeVisible();
  expect(vaultCalls).toEqual([]);

  await page.getByRole('button', { name: 'Home', exact: true }).click();
  await page.getByText('Our tales', { exact: true }).click();
  await expect(page.getByRole('button', { name: /^Open "/ })).toHaveCount(1);
  await expect(page.getByText(/gone for good/)).toBeVisible();

  // A signed-in adult turns it on. The next story goes to both places.
  await signInFromGallery(page, email);
  await page.getByRole('button', { name: 'Save new stories online too' }).click();
  await expect(page.getByText('New stories are saved online too')).toBeVisible();
  await expect(page.getByText('Your recovery code')).toBeVisible();
  await page.getByRole('button', { name: 'Back to home' }).click();
  await finishSoloRound(page);
  await page.getByRole('button', { name: 'Save image' }).click();
  await expect(page.getByText('Story saved on this device and online.')).toBeVisible();
  expect(vaultCalls.filter((call) => call === 'POST /api/vault/tales')).toHaveLength(1);

  // On another phone, the same adult finds the online story and can read it.
  const { page: other } = await openPhone(browser);
  await other.getByText('Our tales', { exact: true }).click();
  await expect(other.getByText('No tales carved yet')).toBeVisible();
  await signInFromGallery(other, email);
  await other.getByRole('button', { name: /^Open "/ }).click();
  await expect(other.getByText('pickle').first()).toBeVisible();
});
