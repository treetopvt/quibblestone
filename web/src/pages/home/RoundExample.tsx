// ----------------------------------------------------------------------------
//  RoundExample - "how a round works", shown instead of described (design-system/06).
//
//  Step 1 is the words a player gives, step 2 is the story those words land in. The words
//  keep the reveal's coral in both steps, so the eye connects them without reading much.
//  The content lives in roundExample.ts.
// ----------------------------------------------------------------------------

import type { ReactNode } from 'react';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Stack, Typography } from '@mui/material';
import { ROUND_EXAMPLE, isExampleWord } from './roundExample';

function Step({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box component="li">
      <Typography
        component="h2"
        sx={{ mb: 1, fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: { xs: 16, md: 19 }, color: 'primary.main' }}
      >
        {title}
      </Typography>
      {children}
    </Box>
  );
}

export function RoundExample() {
  const theme = useTheme();

  return (
    <Stack component="ol" aria-label="How to play" spacing={2.5} sx={{ listStyle: 'none', m: 0, p: 0 }}>
      <Step title="1. Pick words, no peeking">
        <Stack direction="row" spacing={1.5}>
          {ROUND_EXAMPLE.filter(isExampleWord).map(({ ask, word }) => (
            <Box
              key={ask}
              sx={{
                flex: '1 1 auto',
                px: 1.5,
                py: 1,
                textAlign: 'center',
                borderRadius: '12px',
                bgcolor: alpha(theme.palette.common.white, 0.55),
              }}
            >
              <Typography sx={{ fontSize: { xs: 12, md: 14 }, fontWeight: 700, lineHeight: 1.3, color: 'text.secondary' }}>
                {ask}
              </Typography>
              <Typography sx={{ fontSize: { xs: 16, md: 19 }, fontWeight: 800, lineHeight: 1.25, color: 'coral.main' }}>
                {word}
              </Typography>
            </Box>
          ))}
        </Stack>
      </Step>

      <Step title="2. They land in a silly story">
        <Typography sx={{ fontSize: { xs: 17, md: 21 }, fontWeight: 700, lineHeight: 1.35 }}>
          {ROUND_EXAMPLE.map((part) =>
            isExampleWord(part) ? (
              <Box
                key={part.ask}
                component="span"
                sx={{
                  color: 'coral.main',
                  fontWeight: 800,
                  borderBottom: `2px solid ${alpha(theme.palette.coral.main, 0.4)}`,
                }}
              >
                {part.word}
              </Box>
            ) : (
              part
            ),
          )}
        </Typography>
      </Step>
    </Stack>
  );
}
