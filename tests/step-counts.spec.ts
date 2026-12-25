// ----------------------------------------------------------------------------
//  step-counts.spec.ts - opening an invite and joining reports each step once, and the
//  request holds the step name and nothing else (analytics/02, AC-02 and AC-04).
//
//  Needs the API on :5180, like the other specs.
// ----------------------------------------------------------------------------

import { test, expect, type Page } from '@playwright/test';

function recordSteps(page: Page): { body: string | null; url: string; status: Promise<number | undefined> }[] {
  const steps: { body: string | null; url: string; status: Promise<number | undefined> }[] = [];
  page.on('request', (request) => {
    if (request.method() !== 'POST' || !request.url().includes('/api/steps')) return;
    steps.push({
      body: request.postData(),
      url: request.url(),
      status: request.response().then((response) => response?.status()),
    });
  });
  return steps;
}

test('an invited person is counted without sending anything about them', async ({ browser }) => {
  const host = await (await browser.newContext()).newPage();
  const guest = await (await browser.newContext()).newPage();
  // Playwright cannot read the body of a sendBeacon, so make the page use its fetch fallback.
  await guest.addInitScript(() => Object.defineProperty(navigator, 'sendBeacon', { value: undefined }));
  const [hostSteps, guestSteps] = [recordSteps(host), recordSteps(guest)];

  await host.goto('/');
  await host.getByRole('button', { name: 'Create a game' }).click();
  await host.getByLabel('Your name').fill('Mossy');
  await host.getByRole('button', { name: 'Create game' }).click();
  const code = (await host.getByText(/^[A-HJ-NP-Z2-9]{4}$/).first().innerText()).trim();

  await guest.goto(`/join/${code}`);
  await guest.getByLabel('Your name').fill('Maple');
  await guest.getByRole('button', { name: `Join ${code}` }).click();
  await expect(guest.getByText("You're in!")).toBeVisible();

  await expect.poll(() => guestSteps.length).toBe(3);
  expect(guestSteps.map((step) => step.body)).toEqual([
    '{"step":"invite-opened"}',
    '{"step":"invite-tried"}',
    '{"step":"invite-joined"}',
  ]);
  for (const step of guestSteps) {
    expect(new URL(step.url).search).toBe('');
    expect(await step.status).toBe(202);
  }
  expect(hostSteps).toEqual([]);
});
