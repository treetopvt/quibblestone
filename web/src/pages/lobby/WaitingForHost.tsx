// ----------------------------------------------------------------------------
//  WaitingForHost - what a guest sees after joining (session-engine/14, AC-02).
//
//  A guest has nothing to do in the lobby, so this card says exactly that: you are in,
//  who we are waiting for, and what will happen next. The three steps double as the
//  rules of the game, shown at the one moment a newcomer has time to read them.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Stack, Typography } from '@mui/material';
import type { Player } from '../../signalr/useGameHub';

const STEPS = [
  'We ask you for a few words, like a place or an animal.',
  'Your words drop into a secret story.',
  'Everyone reads it together. Silly words win!',
] as const;

/** One calm sentence about what the room is waiting for. */
export function waitingMessage(host: Player | undefined, joinedMidRound: boolean): string {
  if (joinedMidRound) return 'The others are finishing a story. You are in the next one!';
  if (!host) return 'Waiting for the game to start.';
  if (!host.connected) return `${host.nickname} stepped away for a moment. Hang on!`;
  return `Waiting for ${host.nickname} to start the game.`;
}

export interface WaitingForHostProps {
  host: Player | undefined;
  /** Seated while the others were reading their reveal (session-engine/14, AC-03). */
  joinedMidRound: boolean;
}

export function WaitingForHost({ host, joinedMidRound }: WaitingForHostProps) {
  const theme = useTheme();

  return (
    <Box
      sx={{
        px: 6,
        py: 5,
        borderRadius: '26px',
        background: theme.palette.tablet.gradient,
        boxShadow: `0 18px 36px -22px ${alpha(theme.palette.primary.main, 0.5)}, inset 0 2px 0 ${alpha(theme.palette.common.white, 0.5)}`,
      }}
    >
      <Stack direction="row" spacing={2} alignItems="center" justifyContent="center">
        <FontAwesomeIcon icon="circle-check" color={theme.palette.teal.dark} style={{ width: 26, height: 26 }} />
        <Typography component="h2" sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 700, fontSize: 28, color: 'primary.main' }}>
          You're in!
        </Typography>
      </Stack>
      <Typography role="status" sx={{ mt: 1.5, textAlign: 'center', fontSize: 18, fontWeight: 700, lineHeight: 1.35 }}>
        {waitingMessage(host, joinedMidRound)}
      </Typography>

      <Stack
        component="ol"
        spacing={2.5}
        aria-label="How to play"
        sx={{ listStyle: 'none', p: 0, m: 0, mt: 4, pt: 4, borderTop: `1.5px dashed ${alpha(theme.palette.stoneEdge.main, 0.4)}` }}
      >
        {STEPS.map((step, index) => (
          <Stack key={step} component="li" direction="row" spacing={2.5} alignItems="center">
            <Box
              aria-hidden
              sx={{
                flexShrink: 0,
                width: 32,
                height: 32,
                borderRadius: '50%',
                display: 'grid',
                placeItems: 'center',
                bgcolor: 'primary.main',
                color: 'common.white',
                fontFamily: '"Fredoka", sans-serif',
                fontWeight: 600,
                fontSize: 17,
              }}
            >
              {index + 1}
            </Box>
            <Typography sx={{ fontSize: 16.5, fontWeight: 600, lineHeight: 1.35 }}>{step}</Typography>
          </Stack>
        ))}
      </Stack>
    </Box>
  );
}
