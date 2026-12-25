// ----------------------------------------------------------------------------
//  StepTotalsPanel - "Where people stop" in the Operations tab (analytics/02).
//
//  Shows how far invites and games got over a chosen period, and why joins were turned
//  away. Every number is written next to its bar, so the bars only help the eye.
//  The wording and arithmetic live in ./stepTotals.ts.
//
//  Separate admin bundle: imports nothing from the game. Theme-driven styling only.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';
import {
  Box,
  Button,
  CircularProgress,
  LinearProgress,
  Stack,
  ToggleButton,
  ToggleButtonGroup,
  Typography,
} from '@mui/material';
import {
  biggestDrop,
  buildFunnel,
  fetchStepTotals,
  GAME_STEPS,
  INVITE_STEPS,
  PERIODS,
  REFUSALS,
  type FunnelRow,
  type Period,
  type Step,
  type StepTotals,
} from './stepTotals';

const cardSx = { p: 3, borderRadius: '16px', bgcolor: 'card.main' } as const;

interface StepTotalsPanelProps {
  /** The operator credential, or null when a same-site cookie carries the session. */
  credential: string | null;
}

export function StepTotalsPanel({ credential }: StepTotalsPanelProps) {
  const [period, setPeriod] = useState<Period>('week');
  const [attempt, setAttempt] = useState(0);
  const [loading, setLoading] = useState(true);
  const [result, setResult] = useState<StepTotals | null>(null);

  useEffect(() => {
    let stale = false;
    setLoading(true);
    void fetchStepTotals(period, credential).then((next) => {
      // A slow answer for an earlier choice must not replace the current one.
      if (stale) return;
      setResult(next);
      setLoading(false);
    });
    return () => {
      stale = true;
    };
  }, [period, credential, attempt]);

  return (
    <Box component="section" sx={{ maxWidth: 900, mx: 'auto', width: '100%', px: { xs: 2, md: 3 }, pt: { xs: 3, md: 4 } }}>
      <Stack spacing={3}>
        <Stack direction="row" alignItems="center" justifyContent="space-between" flexWrap="wrap" gap={2}>
          <Typography component="h2" sx={{ fontWeight: 800, fontSize: 24, color: 'text.primary' }}>
            Where people stop
          </Typography>
          <Button variant="text" size="small" onClick={() => setAttempt((n) => n + 1)} disabled={loading}>
            Refresh
          </Button>
        </Stack>

        <ToggleButtonGroup
          exclusive
          size="small"
          value={period}
          onChange={(_, next: Period | null) => next && setPeriod(next)}
          aria-label="Period"
          sx={{ flexWrap: 'wrap' }}
        >
          {PERIODS.map(({ value, label }) => (
            <ToggleButton key={value} value={value} sx={{ textTransform: 'none', fontWeight: 700, px: 2 }}>
              {label}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>

        {loading && (
          <Stack alignItems="center" sx={{ py: 4 }}>
            <CircularProgress color="primary" />
          </Stack>
        )}
        {!loading && result === null && (
          <Typography sx={{ color: 'text.secondary', fontWeight: 600 }}>
            The numbers could not be loaded. Try Refresh.
          </Typography>
        )}
        {!loading && result !== null && <Results result={result} />}
      </Stack>
    </Box>
  );
}

function Results({ result }: { result: StepTotals }) {
  const { from, to, totals } = result;
  return (
    <Stack spacing={3}>
      <Funnel title="Games" unit="games" steps={GAME_STEPS} totals={totals} />
      <Funnel title="Invite links" unit="people" steps={INVITE_STEPS} totals={totals} />
      <Refusals totals={totals} />
      <Typography sx={{ fontSize: 14, color: 'text.secondary' }}>
        {from === to ? from : `${from} to ${to}`}, US Eastern time. Every group game counts, including your own tests and
        people who have played before. A game counts on the day its room was created. Solo play is not included. These
        are totals only: nothing here can be traced to a player.
      </Typography>
    </Stack>
  );
}

interface FunnelProps {
  title: string;
  /** What is being counted, for the summary sentence. */
  unit: string;
  steps: readonly Step[];
  totals: StepTotals['totals'];
}

function Funnel({ title, unit, steps, totals }: FunnelProps) {
  const rows = buildFunnel(steps, totals);
  const worst = biggestDrop(rows);
  const isEmpty = rows.every((row) => row.count === 0);

  return (
    <Box sx={cardSx}>
      <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18 }}>
        {title}
      </Typography>
      {isEmpty ? (
        <Typography sx={{ color: 'text.secondary', mt: 1 }}>None in this period.</Typography>
      ) : (
        <>
          <Typography sx={{ color: 'text.secondary', mt: 0.5, mb: 2 }}>
            {worst ? `Most stop before "${worst.label}": ${worst.stopped} ${unit}.` : 'Nobody has stopped along the way.'}
          </Typography>
          <Stack component="ol" spacing={2} sx={{ listStyle: 'none', m: 0, p: 0 }}>
            {rows.map((row) => (
              <FunnelStep key={row.key} row={row} />
            ))}
          </Stack>
        </>
      )}
    </Box>
  );
}

function FunnelStep({ row }: { row: FunnelRow }) {
  return (
    <Box component="li">
      <Stack direction="row" justifyContent="space-between" alignItems="baseline" gap={2}>
        <Typography sx={{ fontWeight: 700 }}>{row.label}</Typography>
        <Typography sx={{ fontWeight: 800, fontVariantNumeric: 'tabular-nums' }}>
          {row.count}
          {row.stopped !== null && row.stopped > 0 && (
            <Box component="span" sx={{ ml: 1, fontWeight: 600, fontSize: 14, color: 'text.secondary' }}>
              {row.stopped} stopped
            </Box>
          )}
        </Typography>
      </Stack>
      {/* The number above says the same thing, so the bar is hidden from screen readers. */}
      <LinearProgress variant="determinate" value={row.percentOfFirst} aria-hidden sx={{ height: 8, borderRadius: 1, mt: 0.5 }} />
    </Box>
  );
}

function Refusals({ totals }: { totals: StepTotals['totals'] }) {
  const reasons = REFUSALS.map((step) => ({ ...step, count: totals[step.key] ?? 0 }))
    .filter((reason) => reason.count > 0)
    .sort((a, b) => b.count - a.count);

  return (
    <Box sx={cardSx}>
      <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18 }}>
        Joining
      </Typography>
      <Typography sx={{ color: 'text.secondary', mt: 0.5 }}>
        Joined: {totals['player-joined'] ?? 0}, by link or by code.{' '}
        {reasons.length === 0 ? 'Nobody was turned away.' : 'Times someone was turned away:'}
      </Typography>
      {reasons.length > 0 && (
        <Stack component="ul" spacing={1} sx={{ listStyle: 'none', m: 0, mt: 2, p: 0 }}>
          {reasons.map((reason) => (
            <Stack component="li" key={reason.key} direction="row" justifyContent="space-between" gap={2}>
              <Typography sx={{ fontWeight: 600 }}>{reason.label}</Typography>
              <Typography sx={{ fontWeight: 800, fontVariantNumeric: 'tabular-nums' }}>{reason.count}</Typography>
            </Stack>
          ))}
        </Stack>
      )}
    </Box>
  );
}
