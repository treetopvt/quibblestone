// ----------------------------------------------------------------------------
//  FriendlyNote - a short message the player must not miss (session-engine/14).
//
//  Dark text on a tinted card with an icon. Coral text on parchment is too faint to
//  read easily, so the color lives in the card and the icon and never carries the
//  meaning alone. "problem" is announced at once by screen readers; "info" politely.
// ----------------------------------------------------------------------------

import type { ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Stack, Typography } from '@mui/material';

export interface FriendlyNoteProps {
  tone: 'problem' | 'info';
  children: ReactNode;
}

export function FriendlyNote({ tone, children }: FriendlyNoteProps) {
  const theme = useTheme();
  const accent = tone === 'problem' ? theme.palette.coral.main : theme.palette.teal.main;

  return (
    <Stack
      direction="row"
      alignItems="center"
      spacing={2.5}
      role={tone === 'problem' ? 'alert' : 'status'}
      sx={{
        px: 3.5,
        py: 2.5,
        borderRadius: '16px',
        // Layered over the card color so it stays solid above scrolling content.
        background: `linear-gradient(${alpha(accent, 0.16)}, ${alpha(accent, 0.16)}), ${theme.palette.card.main}`,
        border: `1.5px solid ${alpha(accent, 0.5)}`,
        color: 'text.primary',
      }}
    >
      <FontAwesomeIcon
        icon={tone === 'problem' ? 'triangle-exclamation' : 'circle-info'}
        color={accent}
        style={{ width: 20, height: 20, flexShrink: 0 }}
      />
      <Typography sx={{ fontSize: 16, fontWeight: 700, lineHeight: 1.35 }}>{children}</Typography>
    </Stack>
  );
}
