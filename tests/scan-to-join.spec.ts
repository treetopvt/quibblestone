// ----------------------------------------------------------------------------
//  scan-to-join.spec.ts - joining by QR code in the same room (session-engine/15).
//
//  The code is read back from a picture of the screen, then its link is followed, so the
//  test fails if the code is unreadable as well as if it points somewhere wrong. The
//  party-room version, with its age step, is in party-room.spec.ts.
//
//  Needs the API on :5180, like the other specs.
// ----------------------------------------------------------------------------

import { test, expect, type Browser, type Page } from '@playwright/test';
import { readQrCode } from './support/readQrCode';

const SMALL_PHONE = { width: 375, height: 667 };

const openPhone = async (browser: Browser, viewport = SMALL_PHONE): Promise<Page> =>
  (await browser.newContext({ viewport })).newPage();

async function createRoom(page: Page): Promise<string> {
  await page.goto('/');
  await page.getByRole('button', { name: 'Create a game' }).click();
  await page.getByLabel('Your name').fill('Mossy');
  await page.getByRole('button', { name: 'Create game' }).click();
  const code = page.getByText(/^[A-HJ-NP-Z2-9]{4}$/).first();
  await expect(code).toBeVisible();
  return (await code.innerText()).trim();
}

test('a guest scans the host screen, types a name and is in', async ({ browser, baseURL }) => {
  const [host, guest] = [await openPhone(browser), await openPhone(browser)];
  const code = await createRoom(host);
  await host.getByRole('button', { name: 'Show QR code' }).click();
  const qr = host.getByRole('img', { name: `QR code to join room ${code}` });
  await expect(host.getByRole('button', { name: 'Done' })).toBeInViewport({ ratio: 1 });

  const link = await readQrCode(qr);
  expect(link).toBe(`${baseURL}/join/${code}`);

  await guest.goto(link ?? '');
  await expect(guest.getByText("You're invited!")).toBeVisible();
  await guest.getByLabel('Your name').fill('Maple');
  await guest.getByRole('button', { name: `Join ${code}` }).click();
  await expect(guest.getByText("You're in!")).toBeVisible();

  // The code stays up for the next person, and the host still hears who arrived.
  await expect(host.getByText('Maple is here!')).toBeVisible();
  await expect(qr).toBeVisible();
  await host.getByRole('button', { name: 'Done' }).click();
  await expect(host.getByRole('button', { name: 'Start game' })).toBeEnabled();
});

for (const viewport of [{ width: 320, height: 568 }, SMALL_PHONE, { width: 667, height: 375 }]) {
  test(`the code fits a ${viewport.width}x${viewport.height} screen whole`, async ({ browser }) => {
    const host = await openPhone(browser, viewport);
    await createRoom(host);
    await host.getByRole('button', { name: 'Show QR code' }).click();
    const qr = host.getByRole('img', { name: /QR code/ });
    await expect(qr).toBeInViewport({ ratio: 1 });
    // Wide enough to scan from across a table: most of the screen's shorter side.
    const box = await qr.boundingBox();
    expect(box?.width ?? 0).toBeGreaterThan(Math.min(viewport.width, viewport.height) * 0.55);
  });
}
