// ----------------------------------------------------------------------------
//  GoldenGuardianStatus - the line under the story for the funniest-word vote
//  (reveal-delight/03): the prompt and "N of M voted" while voting, then the one
//  winner. Never a ranked list, never a loser callout.
//
//  Kept to a single row while voting so the story keeps the space. The words
//  themselves are the vote buttons; see ./StoryBody.tsx.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha } from '@mui/material/styles';
import { Box, Button, Stack, Typography } from '@mui/material';
import type { GoldenGuardianVote } from '../Reveal';

export interface GoldenGuardianStatusProps {
  vote: GoldenGuardianVote;
  /** The winning word's text once resolved, or an empty string when nobody voted. */
  winningWord: string;
}

export function GoldenGuardianStatus({ vote, winningWord }: GoldenGuardianStatusProps) {
  if (vote.phase === 'off') return null;

  if (vote.phase === 'resolved') {
    return (
      <Stack direction="row" alignItems="center" justifyContent="center" sx={{ mt: 2 }}>
        <Box
          role="status"
          sx={{
            display: 'inline-flex',
            alignItems: 'center',
            gap: 1.5,
            px: 3,
            py: 1,
            borderRadius: 999,
            bgcolor: (theme) => alpha(theme.palette.gold.main, 0.22),
            fontFamily: '"Fredoka", sans-serif',
            fontWeight: 600,
            fontSize: 16,
          }}
        >
          <Box sx={{ color: 'gold.dark', display: 'flex' }}>
            <FontAwesomeIcon icon="crown" style={{ width: 18, height: 18 }} />
          </Box>
          {winningWord ? `Funniest word: "${winningWord}"` : 'No favorite picked this round'}
        </Box>
      </Stack>
    );
  }

  return (
    <Stack direction="row" alignItems="center" justifyContent="space-between" spacing={2} sx={{ mt: 1.5, px: 1 }}>
      <Box sx={{ minWidth: 0 }}>
        <Stack direction="row" alignItems="center" spacing={1.25}>
          <Box sx={{ color: 'gold.main', display: 'flex' }}>
            <FontAwesomeIcon icon="hand-pointer" style={{ width: 16, height: 16 }} />
          </Box>
          <Typography sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 16 }}>
            Tap the funniest word
          </Typography>
        </Stack>
        <Typography role="status" sx={{ fontWeight: 700, fontSize: 12.5, color: 'text.secondary' }}>
          {vote.votedCount} of {vote.totalVoters} voted
        </Typography>
      </Box>
      {/* Host only (AC-03): the caller omits onCloseVoting for everyone else. */}
      {vote.onCloseVoting && (
        <Button variant="text" onClick={vote.onCloseVoting} sx={{ flexShrink: 0, minHeight: 44, fontSize: 14 }}>
          Reveal the winner
        </Button>
      )}
    </Stack>
  );
}
