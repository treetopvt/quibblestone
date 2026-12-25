// ----------------------------------------------------------------------------
//  first-game.spec.ts - the paths a newcomer takes into their first round
//  (session-engine/14, group-play/07).
//
//  Everything runs on a small phone (375x667), because the bugs this guards against
//  were invisible on a desktop-sized window: a Join button below the fold, a Start
//  button that did nothing, a guest left with no idea what to do.
//
//  Needs the API on :5180, like the other specs.
// ----------------------------------------------------------------------------

import { test, expect, type Browser, type Page } from '@playwright/test';

const openPhone = async (browser: Browser): Promise<Page> => {
  const context = await browser.newContext({ viewport: { width: 375, height: 667 } });
  return context.newPage();
};

async function createRoom(page: Page, name: string): Promise<string> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Create a game' }).click();
  await page.getByLabel('Your name').fill(name);
  await page.getByRole('button', { name: 'Create game' }).click();
  const code = page.getByText(/^[A-HJ-NP-Z2-9]{4}$/).first();
  await expect(code).toBeVisible();
  return (await code.innerText()).trim();
}

/** Joins the way an invited person does: the link, a name, one button. */
async function joinByLink(page: Page, code: string, name: string): Promise<void> {
  await page.goto(`/join/${code}`);
  await expect(page.getByText("You're invited!")).toBeVisible();
  await page.getByLabel('Your name').fill(name);
  const join = page.getByRole('button', { name: `Join ${code}` });
  await expect(join).toBeInViewport({ ratio: 1 });
  await join.click();
}

/** Uses the first idea chip for every word, so nobody has to type. */
async function fillWithIdeas(page: Page): Promise<void> {
  const total = Number((await page.getByText(/^Word 1 of \d+$/).innerText()).split(' of ')[1]);
  for (let word = 1; word <= total; word += 1) {
    await expect(page.getByText(`Word ${word} of ${total}`)).toBeVisible();
    await page.getByText('Stuck for ideas? Tap one').locator('..').getByRole('button').first().click();
    await page.getByRole('button', { name: word === total ? 'Finish' : 'Next word' }).click();
  }
}

test('an invited newcomer is told what to do from the link to the story', async ({ browser }) => {
  test.setTimeout(60_000);
  const [host, guest] = [await openPhone(browser), await openPhone(browser)];

  const code = await createRoom(host, 'Mossy');
  // Alone, the button explains itself instead of doing nothing.
  await expect(host.getByRole('button', { name: 'Waiting for players' })).toBeDisabled();

  await joinByLink(guest, code, 'Maple');
  await expect(guest.getByText("You're in!")).toBeVisible();
  await expect(guest.getByText('Waiting for Mossy to start the game.')).toBeVisible();

  await host.getByRole('button', { name: 'Start game' }).click();
  await expect(guest.getByText('Your words go into a secret story!')).toBeVisible();
  await fillWithIdeas(guest);
  await fillWithIdeas(host);
  for (const page of [host, guest]) await expect(page).toHaveURL(/\/reveal$/);
});

test('someone who arrives mid-round is seated without pressing Join again', async ({ browser }) => {
  test.setTimeout(60_000);
  const [host, guest, late] = [await openPhone(browser), await openPhone(browser), await openPhone(browser)];
  const code = await createRoom(host, 'Mossy');
  await joinByLink(guest, code, 'Maple');
  await host.getByRole('button', { name: 'Start game' }).click();
  await expect(guest).toHaveURL(/\/round$/);

  await joinByLink(late, code, 'Fern');
  await expect(late.getByText("You're next!")).toBeVisible();

  await fillWithIdeas(host);
  await fillWithIdeas(guest);
  await expect(late.getByText('The others are finishing a story. You are in the next one!')).toBeVisible();

  // The next round starts from the reveal, never passing through the lobby.
  await host.getByRole('button', { name: 'Show it all' }).click();
  await expect(host.getByText('0 of 2 voted')).toBeVisible();
  await host.getByRole('button', { name: 'See the round recap' }).click();
  await host.getByRole('button', { name: /another round/i }).click();
  await expect(late).toHaveURL(/\/round$/);
  await expect(late.getByText(/^Word 1 of/)).toBeVisible();
});

test('one stray tap on the X does not drop a player out of the round', async ({ browser }) => {
  const [host, guest] = [await openPhone(browser), await openPhone(browser)];
  const code = await createRoom(host, 'Mossy');
  await joinByLink(guest, code, 'Maple');
  await host.getByRole('button', { name: 'Start game' }).click();

  await guest.getByRole('button', { name: 'Leave game' }).click();
  await expect(guest.getByRole('dialog', { name: 'Leave the game?' })).toBeVisible();
  await guest.getByRole('button', { name: 'Keep playing' }).click();
  await expect(guest.getByRole('dialog')).toHaveCount(0);
  await expect(guest).toHaveURL(/\/round$/);

  await guest.getByRole('button', { name: 'Leave game' }).click();
  await guest.getByRole('button', { name: 'Leave', exact: true }).click();
  await expect(guest.getByRole('button', { name: 'Create a game' })).toBeVisible();
});

test('the code box forgives a pasted link and explains a wrong letter', async ({ browser }) => {
  const page = await openPhone(browser);
  await page.goto('/join');
  const box = page.getByLabel('Room code');

  await box.pressSequentially('0');
  await expect(page.getByText('Codes never use O, 0, I, 1 or L.')).toBeVisible();

  await box.focus();
  await page.keyboard.insertText('https://quibblestone.com/join/WXYZ');
  await expect(box).toHaveValue('WXYZ');

  // An unknown room is explained right above the button, not below the fold.
  await page.getByLabel('Your name').fill('Maple');
  await page.getByRole('button', { name: 'Join WXYZ' }).click();
  await expect(page.getByRole('alert')).toBeInViewport({ ratio: 1 });
});

test('an idle host no longer strands the round', async ({ browser }) => {
  // The server really does wait a minute of silence, so this test does too.
  test.setTimeout(120_000);
  const [host, guest] = [await openPhone(browser), await openPhone(browser)];
  const code = await createRoom(host, 'Mossy');
  await joinByLink(guest, code, 'Maple');
  await host.getByRole('button', { name: 'Start game' }).click();
  await fillWithIdeas(guest);

  await expect(guest.getByText('1 of 2 players done')).toBeVisible();
  await expect(guest.getByRole('button', { name: 'Skip Mossy' })).toHaveCount(0);
  await guest.getByRole('button', { name: 'Skip Mossy' }).click({ timeout: 75_000 });
  await guest.getByRole('button', { name: 'Skip', exact: true }).click();
  await expect(guest).toHaveURL(/\/reveal$/);
});
