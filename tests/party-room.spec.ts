// ----------------------------------------------------------------------------
//  party-room.spec.ts - an adults-only party room from sign-in to story
//  (child-safety/03).
//
//  Covers what only a browser can: the host's switch, the age question a guest
//  meets, and a child being turned away. The rules behind them are covered by
//  tests/QuibbleStone.Api.Tests/PartyRoomTests.cs.
//
//  Needs the API on :5180 in Development, which echoes the sign-in token.
// ----------------------------------------------------------------------------

import { test, expect, type Browser, type Page } from '@playwright/test';
import { readQrCode } from './support/readQrCode';

const API = process.env.PW_API_BASE_URL ?? 'http://localhost:5180';
const THIS_YEAR = new Date().getFullYear();

// A missing control fails in seconds, not at the end of the test's time.
test.use({ actionTimeout: 8_000 });

const openPhone = async (browser: Browser): Promise<Page> => {
  const context = await browser.newContext({ viewport: { width: 375, height: 667 } });
  return context.newPage();
};

/** Signs in as an adult, then goes Home inside the app: a reload would sign out again. */
async function signIn(page: Page): Promise<void> {
  const response = await page.request.post(`${API}/api/accounts/signin/request`, {
    data: { email: `host-${Date.now()}@example.com`, intent: 'signup' },
  });
  const { devToken } = (await response.json()) as { devToken: string };
  await page.goto(`/account?token=${encodeURIComponent(devToken)}&intent=signup`);
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
  await page.getByRole('button', { name: 'Back to home' }).click();
}

async function answerAge(page: Page, birthYear: number): Promise<void> {
  await expect(page.getByRole('dialog', { name: 'When were you born?' })).toBeVisible();
  await page.getByLabel('Month').selectOption('1');
  await page.getByLabel('Year').selectOption(String(birthYear));
  await page.getByRole('button', { name: 'Continue' }).click();
}

async function createPartyRoom(page: Page): Promise<string> {
  await signIn(page);
  await page.getByRole('button', { name: 'Create a game' }).click();
  await page.getByLabel('Your name').fill('Mossy');
  await page.getByRole('switch', { name: /Party room/ }).click();
  await answerAge(page, THIS_YEAR - 35);
  await page.getByRole('button', { name: 'Make it a party room' }).click();
  await page.getByRole('button', { name: 'Create party room' }).click();
  await expect(page.getByText('Party room').first()).toBeVisible();
  return (await page.getByText(/^[A-HJ-NP-Z2-9]{4}$/).first().innerText()).trim();
}

async function askToJoin(page: Page, code: string, name: string): Promise<void> {
  await page.goto(`/join/${code}`);
  await page.getByLabel('Your name').fill(name);
  await page.getByRole('button', { name: `Join ${code}` }).click();
}

async function fillWithWord(page: Page, answer: string): Promise<void> {
  const total = Number((await page.getByText(/^Word 1 of \d+$/).innerText()).split(' of ')[1]);
  for (let word = 1; word <= total; word += 1) {
    await expect(page.getByText(`Word ${word} of ${total}`)).toBeVisible();
    await page.getByRole('textbox').fill(answer);
    await page.getByRole('button', { name: word === total ? 'Finish' : 'Next word' }).click();
  }
}

test('grown-ups pass the age question, play with cheeky words, and keep nothing', async ({ browser }) => {
  test.setTimeout(60_000);
  const [host, guest] = [await openPhone(browser), await openPhone(browser)];
  const code = await createPartyRoom(host);

  await askToJoin(guest, code, 'Maple');
  await answerAge(guest, THIS_YEAR - 30);
  await guest.getByRole('button', { name: 'Join the party' }).click();
  await expect(guest.getByText("You're in!")).toBeVisible();

  await host.getByRole('button', { name: 'Start game' }).click();
  await fillWithWord(guest, 'badass');
  await fillWithWord(host, 'sexy');
  await expect(host).toHaveURL(/\/reveal$/);
  await host.getByRole('button', { name: 'Show it all' }).click();
  await expect(host.getByText('sexy').first()).toBeVisible();
  await expect(host.getByText('badass').first()).toBeVisible();
  await expect(host.getByRole('button', { name: /share link|save to/i })).toHaveCount(0);
});

test('someone too young is turned away, and asking again does not help', async ({ browser }) => {
  const [host, child] = [await openPhone(browser), await openPhone(browser)];
  const code = await createPartyRoom(host);

  await askToJoin(child, code, 'Fern');
  await answerAge(child, THIS_YEAR - 11);
  await expect(child.getByRole('dialog', { name: 'This one is for grown-ups' })).toBeVisible();

  await askToJoin(child, code, 'Fern');
  await expect(child.getByRole('dialog', { name: 'This one is for grown-ups' })).toBeVisible();
  await expect(host.getByText('Fern')).toHaveCount(0);
});

test('scanning the QR code does not skip the age question', async ({ browser }) => {
  const [host, guest] = [await openPhone(browser), await openPhone(browser)];
  const code = await createPartyRoom(host);
  await host.getByRole('button', { name: 'Show QR code' }).click();

  const link = await readQrCode(host.getByRole('img', { name: `QR code to join room ${code}` }));
  expect(link).toMatch(new RegExp(`/join/${code}$`));
  await guest.goto(link ?? '');
  await guest.getByLabel('Your name').fill('Maple');
  await guest.getByRole('button', { name: `Join ${code}` }).click();
  await expect(guest.getByRole('dialog', { name: 'When were you born?' })).toBeVisible();
  await expect(host.getByText('Maple')).toHaveCount(0);
});

test('someone who is not signed in cannot open a party room', async ({ browser }) => {
  const page = await openPhone(browser);
  await page.goto('/');
  await page.getByRole('button', { name: 'Create a game' }).click();
  await expect(page.getByText(/Sign in under Account/)).toBeVisible();
  await expect(page.getByRole('switch', { name: /Party room/ })).toHaveCount(0);
});
