// ----------------------------------------------------------------------------
//  RoundAwards - the playful end-of-round awards on RoundComplete
//  (reveal-delight/06): one card per player with their Guardian, an award title, and
//  a line about the word that earned it.
//
//  AWARDS, NOT SCORES: every card looks the same size and weight, and nothing is
//  numbered or ordered by merit. Please keep it that way (feature.md: no leaderboard).
//
//  ALL TEXT IS HAND-WRITTEN: titles and lines come from the server's AwardCatalog. The
//  AI only matches words to awards, so this component never shows AI-written text.
//
//  Renders nothing for an empty list, which is also what a switched-off feature looks
//  like, so the screen can mount it unconditionally. Entrance is transform-only: the
//  design pack's rule is never to animate opacity.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { keyframes, useTheme } from '@mui/material/styles';
import { Box, Stack, Typography } from '@mui/material';
import { Guardian } from './Guardian';
import { toGuardianVariant } from './PlayerIdentityFields';

/** One player's award, exactly as the hub's "RoundAwards" message carries it. */
export interface RoundAward {
  /** The winner's in-room name. */
  nickname: string;
  /** The winner's Guardian variant, as the wire's plain string. */
  variant: string;
  /** The award's name, e.g. "The Golden Giggle". */
  title: string;
  /** The line under it, which quotes the winning word. */
  line: string;
}

export interface RoundAwardsProps {
  /** The awards to show, one per player. */
  awards: readonly RoundAward[];
}

const popIn = keyframes`
  0% { transform: scale(0.85); }
  60% { transform: scale(1.04); }
  100% { transform: scale(1); }
`;

/** One award card. `index` staggers the entrance so the cards land one after another. */
function AwardCard({ award, index }: { award: RoundAward; index: number }) {
  const theme = useTheme();
  return (
    <Stack
      component="li"
      direction="row"
      alignItems="center"
      spacing={2}
      sx={{
        px: 2.5,
        py: 2,
        borderRadius: '20px',
        bgcolor: 'rosterTile.fill',
        border: `2px solid ${theme.palette.rosterTile.border}`,
        animation: `${popIn} 420ms ease-out ${index * 120}ms backwards`,
        '@media (prefers-reduced-motion: reduce)': { animation: 'none' },
      }}
    >
      <Box sx={{ flexShrink: 0, display: 'flex' }}>
        <Guardian variant={toGuardianVariant(award.variant)} size={48} />
      </Box>
      <Box sx={{ minWidth: 0 }}>
        <Typography
          sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 17, lineHeight: 1.2, color: 'primary.main' }}
        >
          {award.title}
        </Typography>
        <Typography sx={{ fontWeight: 800, fontSize: 12.5, color: theme.palette.teal.dark }}>{award.nickname}</Typography>
        <Typography sx={{ mt: 0.25, fontWeight: 600, fontSize: 14, lineHeight: 1.35, color: 'text.primary', overflowWrap: 'anywhere' }}>
          {award.line}
        </Typography>
      </Box>
    </Stack>
  );
}

/** The awards section, or nothing when there are none. */
export function RoundAwards({ awards }: RoundAwardsProps) {
  if (awards.length === 0) return null;
  return (
    <Box>
      <Typography
        component="h3"
        sx={{ mb: 2, fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 18, color: 'text.primary' }}
      >
        The Stonecarver's awards
      </Typography>
      <Stack component="ul" spacing={1.5} sx={{ m: 0, p: 0, listStyle: 'none' }}>
        {awards.map((award, index) => (
          <AwardCard key={award.nickname} award={award} index={index} />
        ))}
      </Stack>
    </Box>
  );
}
