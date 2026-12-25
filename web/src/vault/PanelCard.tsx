// ----------------------------------------------------------------------------
//  PanelCard - the teal-bordered card, with an icon and heading, shared by the panels
//  above the gallery (OnlineSavingPanel, VaultClaimPanel).
// ----------------------------------------------------------------------------

import type { ReactNode } from 'react';
import type { IconProp } from '@fortawesome/fontawesome-svg-core';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Stack, Typography } from '@mui/material';

export function PanelCard({ icon, title, children }: { icon: IconProp; title: string; children: ReactNode }) {
  const theme = useTheme();
  return (
    <Stack
      spacing={2}
      sx={{
        p: 3,
        borderRadius: '20px',
        bgcolor: 'background.paper',
        border: `2px solid ${alpha(theme.palette.teal.main, 0.24)}`,
      }}
    >
      <Stack direction="row" spacing={1.5} alignItems="center">
        <FontAwesomeIcon icon={icon} style={{ width: 18, height: 18, color: theme.palette.primary.main }} />
        <Typography component="h2" sx={{ fontWeight: 800, fontSize: 15, color: 'text.primary' }}>
          {title}
        </Typography>
      </Stack>
      {children}
    </Stack>
  );
}
