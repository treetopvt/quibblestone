// ----------------------------------------------------------------------------
//  NarrationBar - the strip across the top of the reveal tablet: play / pause the
//  read-aloud, see that it is speaking, and mute every sound.
//
//  Presentation only. What is read, and when, lives in ./useNarration.ts; the mute
//  flag lives in ../../audio/soundPreference.ts and covers sound effects as well.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, keyframes, useTheme } from '@mui/material/styles';
import { Box, IconButton, Stack, Typography } from '@mui/material';
import { setSoundMuted, useSoundMuted } from '../../audio/soundPreference';
import type { Narration, NarrationStatus } from './useNarration';

const STATUS_TEXT: Record<NarrationStatus, string> = {
  idle: "Hear it in the Guardian's voice",
  playing: 'The Guardian is reading...',
  paused: 'Paused - tap to carry on',
  failed: "Couldn't start - tap to try again",
  unavailable: 'This device has no story voice',
};

// Transform only (see feature.md: never animate opacity on the reveal).
const speakingWave = keyframes`
  0%, 100% { transform: scaleY(.45); }
  50% { transform: scaleY(1.1); }
`;

const WAVE_COLORS = [
  'primary.main', 'teal.main', 'primary.main', 'gold.main', 'coral.main', 'primary.main', 'teal.main',
] as const;

/** Decorative bars that move only while the Guardian is speaking. */
function Waveform({ active }: { active: boolean }) {
  return (
    <Stack aria-hidden direction="row" alignItems="center" spacing={0.5} sx={{ height: 20, flexShrink: 0 }}>
      {WAVE_COLORS.map((color, index) => (
        <Box
          key={index}
          sx={{
            width: 3,
            height: index % 2 === 0 ? 12 : 18,
            bgcolor: color,
            borderRadius: '2px',
            animation: active ? `${speakingWave} .8s ease-in-out ${index * 0.11}s infinite` : 'none',
            '@media (prefers-reduced-motion: reduce)': { animation: 'none' },
          }}
        />
      ))}
    </Stack>
  );
}

export function NarrationBar({ narration }: { narration: Narration }) {
  const theme = useTheme();
  const muted = useSoundMuted();
  const { status, toggle } = narration;
  const playing = status === 'playing';

  return (
    <Stack
      direction="row"
      alignItems="center"
      spacing={2}
      sx={{
        flexShrink: 0,
        px: 3.5,
        py: 2,
        bgcolor: alpha(theme.palette.primary.main, 0.1),
        borderBottom: `1.5px solid ${alpha(theme.palette.stoneEdge.main, 0.22)}`,
      }}
    >
      <IconButton
        onClick={toggle}
        disabled={status === 'unavailable'}
        aria-label={playing ? 'Pause the story' : 'Read the story aloud'}
        sx={{
          flexShrink: 0,
          width: 48,
          height: 48,
          bgcolor: 'primary.main',
          color: 'common.white',
          '&:hover': { bgcolor: 'primary.dark' },
          '&.Mui-disabled': { bgcolor: 'stoneSlot.main', color: 'text.secondary' },
        }}
      >
        <FontAwesomeIcon icon={playing ? 'pause' : 'play'} style={{ width: 18, height: 18 }} />
      </IconButton>
      <Box sx={{ minWidth: 0, flex: 1 }}>
        <Typography sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 15, lineHeight: 1.2 }}>
          Read it aloud
        </Typography>
        <Typography role="status" sx={{ fontWeight: 700, fontSize: 12, lineHeight: 1.3, color: 'text.secondary', mt: 0.25 }}>
          {STATUS_TEXT[status]}
        </Typography>
      </Box>
      <Waveform active={playing} />
      <IconButton
        onClick={() => setSoundMuted(!muted)}
        aria-label="Mute all sound"
        aria-pressed={muted}
        sx={{ flexShrink: 0, width: 44, height: 44, color: muted ? 'text.secondary' : 'primary.main' }}
      >
        <FontAwesomeIcon icon={muted ? 'volume-xmark' : 'volume-high'} style={{ width: 20, height: 20 }} />
      </IconButton>
    </Stack>
  );
}
