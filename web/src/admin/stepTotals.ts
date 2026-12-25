// ----------------------------------------------------------------------------
//  stepTotals.ts - the wording, order and arithmetic behind the "Where people stop"
//  panel, plus its one API call (analytics/02).
//
//  The step names mirror api/src/StepCounts/StepNames.cs. Keep the two in step by hand.
//  Separate admin bundle: imports nothing from the game.
// ----------------------------------------------------------------------------

export type Period = 'today' | 'yesterday' | 'week' | 'month' | 'year';

export const PERIODS: readonly { value: Period; label: string }[] = [
  { value: 'today', label: 'Today' },
  { value: 'yesterday', label: 'Yesterday' },
  { value: 'week', label: '7 days' },
  { value: 'month', label: '30 days' },
  { value: 'year', label: '12 months' },
];

export type Totals = Readonly<Record<string, number>>;

export interface Step {
  key: string;
  label: string;
}

/** One person's path from a tapped link to a seat. */
export const INVITE_STEPS: readonly Step[] = [
  { key: 'invite-opened', label: 'Opened an invite' },
  { key: 'invite-tried', label: 'Pressed Join' },
  { key: 'invite-joined', label: 'Got into the game' },
];

/** One game's path from a new room to a second round. */
export const GAME_STEPS: readonly Step[] = [
  { key: 'room-created', label: 'Room created' },
  { key: 'crew-joined', label: 'Someone joined' },
  { key: 'first-round-started', label: 'First round started' },
  { key: 'first-round-finished', label: 'First round finished' },
  { key: 'played-again', label: 'Played another round' },
];

export const REFUSALS: readonly Step[] = [
  { key: 'refused-room-not-found', label: 'No room with that code' },
  { key: 'refused-round-running', label: 'Had to wait for a round to finish' },
  { key: 'refused-room-full', label: 'Room was full' },
  { key: 'refused-name-taken', label: 'Name already taken' },
  { key: 'refused-name-blocked', label: 'Name blocked by the word filter' },
  { key: 'refused-name-length', label: 'Name missing or too long' },
  { key: 'asked-age', label: 'Asked their age for an adults-only room' },
  { key: 'refused-family-device', label: 'Family device, adults-only room' },
];

export interface FunnelRow extends Step {
  count: number;
  /** Bar length against the first step, 0 to 100. */
  percentOfFirst: number;
  /** How many reached the step before but not this one. Null for the first step. */
  stopped: number | null;
}

/** Turns totals into rows, each compared with the step before it. */
export function buildFunnel(steps: readonly Step[], totals: Totals): FunnelRow[] {
  const counts = steps.map((step) => totals[step.key] ?? 0);
  const first = counts[0] ?? 0;
  return steps.map((step, index) => {
    const count = counts[index] ?? 0;
    return {
      ...step,
      count,
      percentOfFirst: first > 0 ? Math.min(100, Math.round((count / first) * 100)) : 0,
      // A lost report can leave a later step slightly higher. Never show a negative.
      stopped: index === 0 ? null : Math.max(0, (counts[index - 1] ?? 0) - count),
    };
  });
}

/** The step where the most stop, or null when nobody has. The first one wins a tie. */
export function biggestDrop(rows: readonly FunnelRow[]): FunnelRow | null {
  return rows.reduce<FunnelRow | null>(
    (worst, row) => ((row.stopped ?? 0) > (worst?.stopped ?? 0) ? row : worst),
    null,
  );
}

export interface StepTotals {
  /** First and last day covered, as yyyy-MM-dd. */
  from: string;
  to: string;
  totals: Totals;
}

function parseStepTotals(body: unknown): StepTotals | null {
  if (typeof body !== 'object' || body === null) return null;
  const { from, to, totals } = body as Record<string, unknown>;
  if (typeof from !== 'string' || typeof to !== 'string') return null;
  if (typeof totals !== 'object' || totals === null) return null;
  const numbers = Object.entries(totals).filter(
    (entry): entry is [string, number] => typeof entry[1] === 'number',
  );
  return { from, to, totals: Object.fromEntries(numbers) };
}

/** Reads the totals for a period. Null when they cannot be loaded. Never throws. */
export async function fetchStepTotals(period: Period, credential: string | null): Promise<StepTotals | null> {
  try {
    const response = await fetch(
      `${import.meta.env.VITE_API_BASE_URL}/api/admin/step-totals?period=${period}`,
      { headers: credential ? { Authorization: `Bearer ${credential}` } : undefined, credentials: 'include' },
    );
    return response.ok ? parseStepTotals(await response.json()) : null;
  } catch {
    return null;
  }
}
