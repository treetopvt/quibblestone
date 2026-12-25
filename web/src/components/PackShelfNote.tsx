// ----------------------------------------------------------------------------
//  PackShelfNote.tsx - one quiet line per story pack inside the game settings sheet.
//
//  Owned: says the pack's tales are in the mix. Locked: says it exists and that a grown-up
//  can unlock it. No price, no button, no lock covering anything a child can tap: buying
//  happens on the Get more screen, after an adult signs in. Kids see this sheet too.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Box, Stack, Typography } from '@mui/material';
import type { StoryPack } from '../content/packsClient';

/** Props for {@link PackShelfNote}. */
export interface PackShelfNoteProps {
  /** The packs on the shelf; renders nothing when empty (offline, or none exist). */
  packs: readonly StoryPack[];
}

/** The story-pack lines in the settings sheet. */
export function PackShelfNote({ packs }: PackShelfNoteProps) {
  if (packs.length === 0) return null;
  return (
    <Stack spacing={1.5} component="section" aria-label="Story packs">
      {packs.map((pack) => (
        <Stack key={pack.packId} direction="row" spacing={1.5} alignItems="center">
          <Box aria-hidden sx={{ color: pack.owned ? 'teal.main' : 'gold.dark', fontSize: 16, display: 'flex' }}>
            <FontAwesomeIcon icon={pack.owned ? 'circle-check' : 'gift'} />
          </Box>
          <Typography sx={{ fontWeight: 700, fontSize: 13, color: 'text.secondary' }}>
            {pack.owned
              ? `${pack.title}: ${pack.storyCount} extra tales are in the mix.`
              : `${pack.title}: ${pack.storyCount} more tales. A grown-up can add them from Get more.`}
          </Typography>
        </Stack>
      ))}
    </Stack>
  );
}
