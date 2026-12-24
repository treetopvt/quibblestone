// ----------------------------------------------------------------------------
//  reveal.spec.ts - the payoff, end to end on two devices: room code -> words ->
//  shared reveal, with sound, read-aloud, the vote counter, and skipping an idle
//  player (reveal-delight/05, ai-voice-narration/01, group-play/06).
//
//  Test browsers ship no speech voices, so `installSoundProbes` swaps in a small fake
//  narrator that "speaks" instantly and records what it was asked to say. Sound effects
//  use the REAL Web Audio engine; the probe only counts notes that start while audio is
//  running, which is how we know a player would hear them.
//
//  Needs the API on :5180, like the other specs.
// ----------------------------------------------------------------------------

import { test, expect, type Browser, type Page } from '@playwright/test';

interface SoundProbe {
  spoken: string[];
  notes: number;
}

/** Runs in the page before the app loads. */
function installSoundProbes() {
  const probe: SoundProbe = { spoken: [], notes: 0 };
  Object.assign(window, { __sound: probe });

  const start = OscillatorNode.prototype.start;
  OscillatorNode.prototype.start = function (when?: number) {
    if (this.context.state === 'running') probe.notes += 1;
    start.call(this, when);
  };

  let timer: ReturnType<typeof setTimeout> | undefined;
  const voice = { name: 'Test Guardian', lang: 'en-US', localService: true, default: true, voiceURI: 'test' };
  Object.assign(window, {
    SpeechSynthesisUtterance: class {
      constructor(public text: string) {}
    },
  });
  Object.defineProperty(window, 'speechSynthesis', {
    value: {
      getVoices: () => [voice],
      addEventListener() {},
      removeEventListener() {},
      cancel: () => clearTimeout(timer),
      speak(utterance: SpeechSynthesisUtterance & { onstart(): void; onend(): void }) {
        probe.spoken.push(utterance.text);
        utterance.onstart();
        timer = setTimeout(() => utterance.onend(), 700);
      },
    },
  });
}

const sound = (page: Page) => page.evaluate(() => (window as unknown as { __sound: SoundProbe }).__sound);

/** Opens two phones, creates a room on one, joins by code on the other, starts a round. */
async function startTwoPlayerRound(browser: Browser): Promise<{ host: Page; joiner: Page; close: () => Promise<void> }> {
  const contexts = await Promise.all([0, 1].map(() => browser.newContext({ viewport: { width: 390, height: 844 } })));
  const [host, joiner] = await Promise.all(contexts.map((context) => context.newPage()));
  if (!host || !joiner) throw new Error('Two pages are required');
  await Promise.all([host, joiner].map((page) => page.addInitScript(installSoundProbes)));

  await host.goto('/');
  await host.getByRole('button', { name: 'Create a game' }).click();
  await host.getByLabel('Display name').fill('Mossy');
  await host.getByRole('button', { name: 'Create game' }).click();
  const code = (await host.getByText(/^[A-HJ-NP-Z2-9]{4}$/).first().innerText()).trim();

  await joiner.goto('/');
  await joiner.getByRole('button', { name: 'Join a game' }).click();
  await joiner.getByLabel('Room code').fill(code);
  await joiner.getByLabel('Display name').fill('Maple');
  await joiner.getByRole('button', { name: new RegExp(`^Join ${code}$`) }).click();
  await expect(host.getByText('Maple', { exact: true })).toBeVisible();

  await host.getByRole('button', { name: 'Start game' }).click();
  await Promise.all([host, joiner].map((page) => expect(page).toHaveURL(/\/round$/)));
  return { host, joiner, close: async () => void (await Promise.all(contexts.map((c) => c.close()))) };
}

/** Types a word into every blank this player was dealt. */
async function carveAllWords(page: Page): Promise<void> {
  const total = Number((await page.getByText(/^Word 1 of \d+$/).innerText()).split(' of ')[1]);
  for (let i = 1; i <= total; i += 1) {
    await expect(page.getByText(`Word ${i} of ${total}`)).toBeVisible();
    await page.getByPlaceholder(/type a fun word/).fill('pickle');
    await page.getByRole('button', { name: /Next word|Finish|Done/ }).click();
  }
}

test('a two-player round runs from room code to a reveal with sound, read-aloud and a working vote', async ({ browser }) => {
  test.setTimeout(60_000);
  const { host, joiner, close } = await startTwoPlayerRound(browser);
  try {
    await carveAllWords(host);
    await carveAllWords(joiner);

    // Words land one at a time: the reveal opens before they are all in.
    await expect(host.getByText('Carving your tale...')).toBeVisible();
    await expect(host.getByText('Your tale is carved!')).toBeVisible();
    // At least one tap per word plus the closing chime, actually audible.
    expect((await sound(host)).notes).toBeGreaterThan(4);

    // The counter knows the room size before anyone has voted.
    await expect(host.getByText('0 of 2 voted')).toBeVisible();
    await expect(joiner.getByText('0 of 2 voted')).toBeVisible();

    // Read aloud: title first, then sentence by sentence; pause and resume repeat a line.
    await host.getByRole('button', { name: 'Read the story aloud' }).click();
    await expect.poll(async () => (await sound(host)).spoken.length).toBeGreaterThan(1);
    await host.getByRole('button', { name: 'Pause the story' }).click();
    await expect(host.getByText('Paused - tap to carry on')).toBeVisible();
    const paused = (await sound(host)).spoken;
    await host.getByRole('button', { name: 'Read the story aloud' }).click();
    expect((await sound(host)).spoken[paused.length]).toBe(paused.at(-1));
    // Only the phone that was tapped speaks.
    expect((await sound(joiner)).spoken).toEqual([]);

    // Mute stops the narrator and every effect, and the choice survives a new visit.
    await host.getByRole('button', { name: 'Mute all sound' }).click();
    await expect(host.getByText('Paused - tap to carry on')).toBeVisible();
    const mutedAt = (await sound(host)).notes;

    await host.getByRole('button', { name: /^Vote for/ }).first().click();
    await expect(joiner.getByText('1 of 2 voted')).toBeVisible();
    await joiner.getByRole('button', { name: /^Vote for/ }).first().click();
    await expect(host.getByText('Funniest word: "pickle"')).toBeVisible();
    expect((await sound(host)).notes).toBe(mutedAt);

    await host.goto('/');
    expect(await host.evaluate(() => localStorage.getItem('qs.soundMuted.v1'))).toBe('true');
  } finally {
    await close();
  }
});

test('the host can finish the round without an idle player', async ({ browser }) => {
  test.setTimeout(60_000);
  const { host, joiner, close } = await startTwoPlayerRound(browser);
  try {
    // Maple never types anything.
    await carveAllWords(host);
    await host.getByRole('button', { name: 'Skip Maple' }).click();
    await expect(host).toHaveURL(/\/round$/); // the first tap only asks
    await host.getByRole('button', { name: 'Skip', exact: true }).click();

    // Both phones land on the same finished tale, with no holes in it.
    for (const page of [host, joiner]) {
      await expect(page).toHaveURL(/\/reveal$/);
      await page.getByRole('button', { name: 'Show it all' }).click();
      await expect(page.getByText('Your tale is carved!')).toBeVisible();
    }
    const votes = host.getByRole('button', { name: /^Vote for/ });
    expect(await votes.count()).toBeGreaterThan(await host.getByRole('button', { name: 'Vote for "pickle"' }).count());
  } finally {
    await close();
  }
});

test('reduced motion shows the finished tale at once, without confetti', async ({ browser }) => {
  test.setTimeout(60_000);
  const { host, joiner, close } = await startTwoPlayerRound(browser);
  try {
    await host.emulateMedia({ reducedMotion: 'reduce' });
    await carveAllWords(joiner);
    await carveAllWords(host);
    await expect(host.getByText('Your tale is carved!')).toBeVisible();
    await expect(host.getByRole('button', { name: 'Show it all' })).toHaveCount(0);
    const moving = await host.evaluate(
      () => document.getAnimations().filter((a) => a.effect?.getComputedTiming().iterations === Infinity).length,
    );
    expect(moving).toBe(0);
    // The other phone, without the setting, is still carving.
    await expect(joiner.getByRole('button', { name: 'Show it all' })).toBeVisible();
  } finally {
    await close();
  }
});
