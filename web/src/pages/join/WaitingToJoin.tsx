// ----------------------------------------------------------------------------
//  WaitingToJoin - shown while a running story finishes (session-engine/14, AC-03).
//
//  The player has done everything right and only has to wait, so this says so and asks
//  for nothing. ./useJoinWhenReady.ts seats them in the background.
// ----------------------------------------------------------------------------

import { Button, Stack, Typography } from '@mui/material';
import { HeroGuardian } from '../../components';

export function WaitingToJoin({ onStop }: { onStop: () => void }) {
  return (
    <Stack role="status" spacing={3} alignItems="center" sx={{ px: 5.5, pt: 6, textAlign: 'center' }}>
      <HeroGuardian width={150} />
      <Typography component="h2" sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 26 }}>
        You're next!
      </Typography>
      <Typography sx={{ fontSize: 18, fontWeight: 600, lineHeight: 1.4 }}>
        They're in the middle of a story. Keep this screen open and you'll join by yourself as soon as it ends.
      </Typography>
      <Button variant="text" onClick={onStop} sx={{ minHeight: 48, fontSize: 17 }}>
        Stop waiting
      </Button>
    </Stack>
  );
}
