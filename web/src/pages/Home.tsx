// ----------------------------------------------------------------------------
//  Home - the landing page, and the first thing a stranger sees.
//
//  Its job is to explain the game and get someone into a round within seconds
//  (design-system/06). The pieces live in ./home:
//    - HomeHero: what the game is, with a worked example of a round
//    - PlayChoices: play solo, create a game, join a game
//    - UtilityBar: favorites, saved tales, account, shop, tip jar
//
//  Layout: one column on a phone or an upright tablet, two on anything wide (a desktop or
//  a phone on its side). At 375 x 667 the explanation and all three play buttons fit
//  without scrolling. Shorter screens scroll: the root uses minHeight, never a fixed
//  height, so nothing is ever cut off.
//
//  All navigation is passed in by App.
// ----------------------------------------------------------------------------

import { Box, Stack, Typography } from '@mui/material';
import { LegalLinks } from '../legal/LegalLinks';
import { HomeHero } from './home/HomeHero';
import { PlayChoices, type PlayChoicesProps } from './home/PlayChoices';
import { UtilityBar, type UtilityBarProps } from './home/UtilityBar';

const WIDE = '@media (orientation: landscape) and (min-width: 640px)';

export interface HomeProps extends Omit<PlayChoicesProps, 'creating'>, UtilityBarProps {
  /** A room is being created: blocks a double tap. */
  creating?: boolean;
  /** Why a failed rejoin sent the player back here, or null. */
  rejoinFailedNotice?: string | null;
}

export function Home({
  onPlaySolo,
  onCreateGame,
  onJoinGame,
  creating = false,
  connectionStatus,
  onRetryConnection,
  rejoinFailedNotice = null,
  ...utilityBar
}: HomeProps) {
  return (
    <Box
      sx={{
        minHeight: '100dvh',
        // The hero's glow is wider than a phone and would add a sideways scroll.
        overflowX: 'hidden',
        display: 'grid',
        alignContent: 'center',
        justifyContent: 'center',
        gridTemplateColumns: 'minmax(0, 430px)',
        gap: 4,
        px: 5,
        py: 3,
        [WIDE]: { gridTemplateColumns: 'repeat(2, minmax(0, 460px))', columnGap: { xs: 8, md: 16 }, alignItems: 'center' },
      }}
    >
      <HomeHero />

      <Stack alignItems="center">
        {rejoinFailedNotice && (
          <Typography role="alert" sx={{ mb: 2, textAlign: 'center', fontSize: 14, fontWeight: 700, color: 'error.main' }}>
            {rejoinFailedNotice}
          </Typography>
        )}
        <PlayChoices
          onPlaySolo={onPlaySolo}
          onCreateGame={onCreateGame}
          onJoinGame={onJoinGame}
          creating={creating}
          connectionStatus={connectionStatus}
          onRetryConnection={onRetryConnection}
        />
        <UtilityBar {...utilityBar} />
        <LegalLinks />
      </Stack>
    </Box>
  );
}
