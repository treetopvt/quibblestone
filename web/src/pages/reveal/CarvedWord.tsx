// ----------------------------------------------------------------------------
//  CarvedWord - one player's word inside the revealed story.
//
//  It moves through three looks:
//    1. An empty carved slot, before its turn. The slot is already the size of the
//       word, so nothing on the page shifts when the word lands.
//    2. The coral word, dropping in like a chisel strike.
//    3. The gold-ringed winner, once the funniest-word vote resolves.
//
//  One tap target, two meanings, never both at once: while voting is open a tap votes
//  (reveal-delight/03). Otherwise it shows who carved the word (reveal-delight/04).
//
//  Animations are transform only. An opacity animation on a re-rendered word can
//  leave it stuck invisible (see docs/features/reveal-delight/feature.md).
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { alpha, keyframes, useTheme } from '@mui/material/styles';
import { Box } from '@mui/material';
import { Guardian, type GuardianVariant } from '../../components';

const chiselDrop = keyframes`
  0% { transform: translateY(-10px) scale(1.5) rotate(-4deg); }
  55% { transform: translateY(2px) scale(.94) rotate(1deg); }
  100% { transform: none; }
`;

const winnerPop = keyframes`
  0%, 100% { transform: scale(1); }
  45% { transform: scale(1.14); }
`;

const chipPop = keyframes`
  from { transform: scale(.6); }
  to { transform: scale(1); }
`;

const NO_MOTION = { '@media (prefers-reduced-motion: reduce)': { animation: 'none' } };

export interface CarvedWordProps {
  word: string;
  /** False while the slot is still empty. */
  landed: boolean;
  /** Casts my vote for this word. Omit when voting is not open. */
  onVote?: () => void;
  isMyVote: boolean;
  isWinner: boolean;
  /** Who carved it. Omit when unknown (solo, a skipped player, someone who left). */
  contributor?: { nickname: string; variant: GuardianVariant };
}

export function CarvedWord({ word, landed, onVote, isMyVote, isWinner, contributor }: CarvedWordProps) {
  const theme = useTheme();
  const [showContributor, setShowContributor] = useState(false);

  if (!landed) {
    return (
      <Box component="span" sx={{
          borderRadius: '8px',
          bgcolor: alpha(theme.palette.stoneEdge.main, 0.38),
          boxShadow: `inset 0 2px 3px ${alpha(theme.palette.text.primary, 0.18)}`,
        }}>
        <Box component="span" sx={{ visibility: 'hidden', fontWeight: 800 }}>
          {word}
        </Box>
      </Box>
    );
  }

  const onTap = onVote ?? (contributor ? () => setShowContributor((shown) => !shown) : undefined);
  const chipVisible = !onVote && contributor !== undefined && showContributor;
  const label = onVote ? `Vote for "${word}" as the funniest word` : `Show who carved "${word}"`;

  return (
    <>
      <Box
        component="span"
        // A span, not a <button>, so a long answer still wraps with the sentence.
        {...(onTap && {
          role: 'button',
          tabIndex: 0,
          'aria-label': label,
          'aria-pressed': onVote ? isMyVote : chipVisible,
          onClick: onTap,
          onKeyDown: (event: React.KeyboardEvent) => {
            if (event.key !== 'Enter' && event.key !== ' ') return;
            event.preventDefault();
            onTap();
          },
        })}
        sx={{
          // inline-block, because transforms do nothing on plain inline text.
          display: 'inline-block',
          color: 'coral.main',
          fontWeight: 800,
          borderBottom: `2px solid ${alpha(theme.palette.coral.main, 0.4)}`,
          borderRadius: '8px',
          cursor: onTap ? 'pointer' : undefined,
          animation: `${chiselDrop} .32s ease-out`,
          '&:focus-visible': { outline: `2px solid ${theme.palette.primary.main}`, outlineOffset: '2px' },
          ...(onVote &&
            isMyVote && {
              bgcolor: alpha(theme.palette.gold.main, 0.22),
              outline: `2px solid ${theme.palette.gold.main}`,
              outlineOffset: '1px',
            }),
          ...(isWinner && {
            px: 0.5,
            bgcolor: alpha(theme.palette.gold.main, 0.2),
            boxShadow: `0 0 0 3px ${theme.palette.gold.main}, 0 0 14px ${alpha(theme.palette.gold.main, 0.7)}`,
            animation: `${winnerPop} .5s ease-out`,
          }),
          ...NO_MOTION,
        }}
      >
        {word}
      </Box>
      {chipVisible && (
        <Box
          component="span"
          sx={{
            display: 'inline-flex',
            alignItems: 'center',
            gap: 0.5,
            ml: 0.5,
            px: 1,
            py: 0.25,
            borderRadius: 999,
            bgcolor: alpha(theme.palette.primary.main, 0.12),
            color: 'primary.dark',
            fontWeight: 800,
            fontSize: 11.5,
            verticalAlign: 'middle',
            transformOrigin: 'left center',
            animation: `${chipPop} .2s ease-out`,
            ...NO_MOTION,
          }}
        >
          <Guardian variant={contributor.variant} size={16} />
          carved by {contributor.nickname}
        </Box>
      )}
    </>
  );
}
