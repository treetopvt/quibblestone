// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  StoryTrial.test - an operator can try ideas, see what happened to each, and take the
//  results away (ai-on-demand-generation/01).
// ----------------------------------------------------------------------------

import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { ThemeProvider } from '@mui/material/styles';
import { afterEach, expect, it, vi } from 'vitest';
import { theme } from '../theme';
import { StoryTrial } from './StoryTrial';
import { MAX_TRIAL_IDEAS, SAMPLE_IDEAS, trialAsText, type StoryTrial as Trial } from './storyTrialClient';

const FINISHED: Trial = {
  requested: 2,
  running: false,
  costUsd: 0.0042,
  items: [
    {
      idea: 'our dog in space',
      outcome: 'made',
      stoppedBy: null,
      title: 'Space Dog',
      preview: [
        { isWord: false, text: 'He ate ' },
        { isWord: true, text: 'socks' },
      ],
      seconds: 9.5,
    },
    { idea: 'be rude', outcome: 'refused', stoppedBy: 'the word filter on the idea', title: null, preview: [], seconds: 0 },
  ],
};

function stub(get: unknown, post: { ok: boolean; body: unknown } = { ok: true, body: {} }) {
  const fetchMock = vi.fn((_url: string, init?: RequestInit) =>
    Promise.resolve(
      (init?.method === 'POST'
        ? { ok: post.ok, json: () => Promise.resolve(post.body) }
        : { ok: true, json: () => Promise.resolve(get) }) as Response,
    ),
  );
  vi.stubGlobal('fetch', fetchMock);
  render(
    <ThemeProvider theme={theme}>
      <StoryTrial credential="token" />
    </ThemeProvider>,
  );
  return fetchMock;
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

it('sends one idea per line and shows a refusal from the server', async () => {
  const fetchMock = stub({ problem: null, trial: null }, { ok: false, body: { message: 'A trial is already running.' } });
  fireEvent.change(await screen.findByLabelText(/one on each line/), { target: { value: 'a cat\n\n  \na dog' } });
  fireEvent.click(screen.getByRole('button', { name: 'Try these ideas' }));

  expect((await screen.findByRole('alert')).textContent).toBe('A trial is already running.');
  const sent = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')?.[1]?.body;
  expect(sent).toBe(JSON.stringify({ ideas: ['a cat', 'a dog'], thinkFirst: false }));
});

it('shows each story, what stopped the others, and the cost', async () => {
  stub({ problem: null, trial: FINISHED });
  expect(await screen.findByText('Space Dog')).toBeTruthy();
  expect(screen.getByText(/Stopped by the word filter on the idea/)).toBeTruthy();
  expect(screen.getByRole('status').textContent).toBe('1 of 2 ideas became stories. Estimated AI cost: $0.0042');
});

it('explains why no trial can run instead of offering the button', async () => {
  stub({ problem: 'Content Safety is not connected on this server.', trial: null });
  await waitFor(() => expect(screen.getByText(/not connected/)).toBeTruthy());
  expect(screen.queryByRole('button')).toBeNull();
});

it('copies everything a reader needs', () => {
  const text = trialAsText(FINISHED);
  expect(text).toContain('Space Dog\nHe ate [socks]');
  expect(text).toContain('No story (refused). Stopped by: the word filter on the idea.');
});

it('starts with sample ideas that fit one trial', () => {
  expect(SAMPLE_IDEAS.length).toBeLessThanOrEqual(MAX_TRIAL_IDEAS);
  expect(SAMPLE_IDEAS.every((idea) => idea.length >= 3 && idea.length <= 120)).toBe(true);
});
