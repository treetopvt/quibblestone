// ----------------------------------------------------------------------------
//  PartyRoomOption - the host's switch for an adults-only party room, on "Create a game"
//  (child-safety/05).
//
//  Off every time the screen opens, and switching it on asks the age question first. What
//  it shows follows the server's answer (./usePartyHosting.ts):
//    allowed       the switch
//    needs-plan    one line saying where the plan is
//    needs-adult   one quiet line for a signed-out grown-up
//    unavailable   nothing at all, which is what a child's linked device gets
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Box, Stack, Switch, Typography } from '@mui/material';
import { AgeCheckDialog } from './AgeCheckDialog';
import type { PartyHosting } from './partyClient';

export interface PartyRoomOptionProps {
  hosting: PartyHosting;
  checked: boolean;
  onChange: (checked: boolean) => void;
}

const HINTS: Partial<Record<PartyHosting, string>> = {
  'needs-adult': 'Hosting a grown-ups-only party? Sign in under Account on the home screen first.',
  'needs-plan': 'Party rooms for grown-ups come with the Family Plan. Find it under Get more on the home screen.',
};

export function PartyRoomOption({ hosting, checked, onChange }: PartyRoomOptionProps) {
  const [asking, setAsking] = useState(false);

  if (hosting !== 'allowed') {
    const hint = HINTS[hosting];
    return hint ? (
      <Typography sx={{ textAlign: 'center', fontSize: 15, color: 'text.secondary' }}>{hint}</Typography>
    ) : null;
  }

  return (
    <>
      <Stack
        component="label"
        direction="row"
        alignItems="center"
        spacing={3}
        sx={{ px: 5, py: 4, borderRadius: '24px', bgcolor: 'card.main', cursor: 'pointer' }}
      >
        <Box sx={{ color: 'primary.main', fontSize: 24, display: 'flex' }}>
          <FontAwesomeIcon icon="champagne-glasses" />
        </Box>
        <Box sx={{ flex: 1 }}>
          <Typography sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 18 }}>Party room</Typography>
          <Typography sx={{ fontSize: 15, color: 'text.secondary' }}>Adults only. Cheeky stories, mild swearing.</Typography>
        </Box>
        <Switch
          checked={checked}
          onChange={(event) => (event.target.checked ? setAsking(true) : onChange(false))}
          inputProps={{ 'aria-label': 'Party room, adults only' }}
        />
      </Stack>
      {asking && (
        <AgeCheckDialog
          confirmLabel="Make it a party room"
          onConfirm={() => {
            setAsking(false);
            onChange(true);
          }}
          onClose={() => setAsking(false)}
        />
      )}
    </>
  );
}
