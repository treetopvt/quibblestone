// @vitest-environment jsdom
// ----------------------------------------------------------------------------
//  StepTotalsPanel.test.tsx - the operator can read where people stop (analytics/02,
//  AC-05): the arithmetic, the period choice, and the empty and failed states.
// ----------------------------------------------------------------------------

import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material/styles';
import { theme } from '../theme';
import { StepTotalsPanel } from './StepTotalsPanel';
import { biggestDrop, buildFunnel, GAME_STEPS, INVITE_STEPS } from './stepTotals';

const totals = {
  'room-created': 10,
  'crew-joined': 8,
  'first-round-started': 3,
  'first-round-finished': 3,
  'refused-room-full': 2,
  'player-joined': 14,
};

function stubTotals(respond: (url: string) => unknown) {
  const fetchMock = vi.fn((url: string) => {
    const body = respond(url);
    return Promise.resolve({ ok: body !== null, json: () => Promise.resolve(body) } as Response);
  });
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

const renderPanel = () =>
  render(
    <ThemeProvider theme={theme}>
      <StepTotalsPanel credential="token" />
    </ThemeProvider>,
  );

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe('buildFunnel', () => {
  it('compares each step with the one before it', () => {
    const rows = buildFunnel(GAME_STEPS, totals);
    expect(rows.map((row) => row.count)).toEqual([10, 8, 3, 3, 0]);
    expect(rows.map((row) => row.stopped)).toEqual([null, 2, 5, 0, 3]);
    expect(rows.map((row) => row.percentOfFirst)).toEqual([100, 80, 30, 30, 0]);
    expect(biggestDrop(rows)?.key).toBe('first-round-started');
  });

  it('copes with a lost report and with no data', () => {
    const rows = buildFunnel(INVITE_STEPS, { 'invite-opened': 2, 'invite-tried': 3 });
    expect(rows.map((row) => row.stopped)).toEqual([null, 0, 3]);
    expect(rows[1]?.percentOfFirst).toBe(100);
    expect(biggestDrop(buildFunnel(INVITE_STEPS, {}))).toBeNull();
  });
});

describe('StepTotalsPanel', () => {
  it('names the biggest drop and the reasons joins were turned away', async () => {
    stubTotals(() => ({ from: '2026-12-19', to: '2026-12-25', totals }));
    renderPanel();

    expect(await screen.findByText('Biggest drop: 5 stopped before "First round started".')).toBeTruthy();
    expect(screen.getByText('Room was full')).toBeTruthy();
    expect(screen.queryByText('Name already taken')).toBeNull();
    expect(screen.getByText('None in this period.')).toBeTruthy(); // no invites opened
  });

  it('asks for another period when one is chosen', async () => {
    const fetchMock = stubTotals(() => ({ from: '2026-12-24', to: '2026-12-24', totals: {} }));
    renderPanel();
    fireEvent.click(screen.getByRole('button', { name: 'Yesterday' }));

    await screen.findByText(/^2026-12-24, US Eastern/);
    expect(fetchMock.mock.lastCall?.[0]).toMatch(/period=yesterday$/);
  });

  it('says so when the numbers cannot be loaded', async () => {
    stubTotals(() => null);
    renderPanel();
    expect(await screen.findByText('The numbers could not be loaded. Try Refresh.')).toBeTruthy();
  });
});
