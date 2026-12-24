// ----------------------------------------------------------------------------
//  Celebration - the reveal's headline and confetti.
//
//  The celebration waits for the tale to finish. While words are still landing the
//  headline says so; the confetti falls ONCE when the last word is in. (It used to
//  drift forever from the first frame, which gave the ending nothing to add and kept
//  moving behind text people were reading.)
//
//  CSS only: no canvas, no library. Reduced motion shows no confetti at all.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { keyframes, useTheme } from '@mui/material/styles';
import { Box, Stack, Typography } from '@mui/material';

const twinkle = keyframes`
  0%, 100% { opacity: .3; transform: scale(.8); }
  50% { opacity: 1; transform: scale(1.2); }
`;

const confettiFall = keyframes`
  0% { transform: translate(0, -8vh) rotate(0deg); }
  100% { transform: translate(var(--qs-drift), 108vh) rotate(var(--qs-spin)); }
`;

const CONFETTI_COLORS = ['coral', 'teal', 'primary', 'gold'] as const;

/** Spread evenly, with offsets that look scattered but render the same every time. */
const CONFETTI_PIECES = Array.from({ length: 28 }, (_, i) => ({
  left: `${(i * 37) % 100}%`,
  size: 7 + (i % 4),
  round: i % 3 === 0,
  color: CONFETTI_COLORS[i % CONFETTI_COLORS.length],
  drift: `${((i * 29) % 90) - 45}px`,
  spin: `${360 + ((i * 83) % 540)}deg`,
  duration: 2.2 + (i % 5) * 0.3,
  delay: (i % 7) * 0.09,
}));

/** One shower of confetti. Mount it at the moment to celebrate. */
export function ConfettiShower() {
  const theme = useTheme();
  return (
    <Box
      aria-hidden
      sx={{
        position: 'fixed',
        inset: 0,
        overflow: 'hidden',
        pointerEvents: 'none',
        zIndex: 2,
        '@media (prefers-reduced-motion: reduce)': { display: 'none' },
      }}
    >
      {CONFETTI_PIECES.map((piece, index) => (
        <Box
          key={index}
          sx={{
            position: 'absolute',
            top: 0,
            left: piece.left,
            width: piece.size,
            height: piece.round ? piece.size : piece.size * 1.5,
            bgcolor: theme.palette[piece.color].main,
            borderRadius: piece.round ? '50%' : '2px',
            '--qs-drift': piece.drift,
            '--qs-spin': piece.spin,
            // "both" parks each piece off screen before its turn and after it lands.
            animation: `${confettiFall} ${piece.duration}s cubic-bezier(.3,.2,.7,1) ${piece.delay}s both`,
          }}
        />
      ))}
    </Box>
  );
}

function TwinklingStar({ delay }: { delay: number }) {
  return (
    <Box
      aria-hidden
      sx={{
        color: 'gold.main',
        fontSize: 18,
        display: 'flex',
        animation: `${twinkle} 2.4s ease-in-out ${delay}s infinite`,
        '@media (prefers-reduced-motion: reduce)': { animation: 'none' },
      }}
    >
      <FontAwesomeIcon icon="star" />
    </Box>
  );
}

/**
 * One fixed-height headline line, so the story below never jumps when the words
 * change. Announced to screen readers when the tale is finished.
 */
export function CelebrationHeader({ carved }: { carved: boolean }) {
  return (
    <Stack direction="row" alignItems="center" justifyContent="center" spacing={1.25} sx={{ px: 5.5, py: 0.5 }}>
      {carved && <TwinklingStar delay={0} />}
      <Typography
        component="h2"
        role="status"
        sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 700, fontSize: 23, color: 'text.primary' }}
      >
        {carved ? 'Your tale is carved!' : 'Carving your tale...'}
      </Typography>
      {carved && <TwinklingStar delay={0.8} />}
    </Stack>
  );
}
