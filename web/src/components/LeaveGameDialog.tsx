// ----------------------------------------------------------------------------
//  LeaveGameDialog - asks before the X takes a player out of a live game
//  (session-engine/14, AC-05).
//
//  Leaving mid-round can end the round for everyone, so one stray tap must not do it.
//  Staying is the big gold button and the default focus; closing the dialog any other
//  way also stays.
// ----------------------------------------------------------------------------

import { Button, Dialog, Stack, Typography } from '@mui/material';

export interface LeaveGameDialogProps {
  open: boolean;
  /** True while words are being written, when leaving can stop the round for others. */
  midRound: boolean;
  onStay: () => void;
  onLeave: () => void;
}

export function LeaveGameDialog({ open, midRound, onStay, onLeave }: LeaveGameDialogProps) {
  return (
    <Dialog
      open={open}
      onClose={onStay}
      aria-labelledby="leave-game-title"
      aria-describedby="leave-game-text"
      slotProps={{ paper: { sx: { bgcolor: 'card.main', borderRadius: '26px', m: 4, maxWidth: 380 } } }}
    >
      <Stack spacing={3} sx={{ p: 6, textAlign: 'center' }}>
        <Typography id="leave-game-title" component="h2" sx={{ fontFamily: '"Fredoka", sans-serif', fontWeight: 600, fontSize: 24 }}>
          Leave the game?
        </Typography>
        <Typography id="leave-game-text" sx={{ fontSize: 17, fontWeight: 600, color: 'text.secondary' }}>
          {midRound
            ? 'The story may stop for everyone else too.'
            : 'You can come back with the same room code while others are still here.'}
        </Typography>
        <Button variant="contained" fullWidth autoFocus onClick={onStay}>
          Keep playing
        </Button>
        <Button variant="outlined" fullWidth onClick={onLeave}>
          Leave
        </Button>
      </Stack>
    </Dialog>
  );
}
