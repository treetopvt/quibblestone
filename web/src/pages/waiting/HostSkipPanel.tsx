// ----------------------------------------------------------------------------
//  HostSkipPanel - finishes the round without an idle player (group-play/06, 07).
//
//  Shown on the Waiting screen: to the host for anyone still writing, and to everyone
//  else for a host who has gone quiet (./skippablePlayers.ts decides).
//  Each player still writing gets one quiet "Skip" button. The first tap asks for
//  confirmation and explains what happens, because hurrying a kid who is still
//  thinking would be a poor surprise. The server enforces who may skip whom;
//  hiding the panel is not the guard.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Button, Stack, Typography } from '@mui/material';

export interface HostSkipPanelProps {
  /** Nicknames of the players who still owe words. */
  waitingOn: readonly string[];
  /** Skips one player. Resolves with a friendly message when the server says no. */
  onSkip: (nickname: string) => Promise<{ ok: boolean; error: string | null }>;
}

export function HostSkipPanel({ waitingOn, onSkip }: HostSkipPanelProps) {
  const [confirming, setConfirming] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (waitingOn.length === 0) return null;

  const skip = async (nickname: string) => {
    setBusy(true);
    setError(null);
    const result = await onSkip(nickname);
    setBusy(false);
    setConfirming(null);
    if (!result.ok) setError(result.error);
  };

  // The player may finish on their own while the host is deciding.
  const target = confirming !== null && waitingOn.includes(confirming) ? confirming : null;

  return (
    <Stack spacing={1.5} alignItems="center" sx={{ width: '100%', px: 4, py: 3, borderRadius: '24px', bgcolor: 'card.main' }}>
      {target === null ? (
        <>
          <Typography sx={{ fontWeight: 700, fontSize: 16, color: 'text.secondary' }}>
            Someone wandered off? You can carry on without them.
          </Typography>
          {waitingOn.map((nickname) => (
            <Button
              key={nickname}
              variant="text"
              onClick={() => setConfirming(nickname)}
              startIcon={<FontAwesomeIcon icon="forward" style={{ width: 16, height: 16 }} />}
              sx={{ minHeight: 48, fontSize: 16 }}
            >
              Skip {nickname}
            </Button>
          ))}
        </>
      ) : (
        <>
          <Typography role="status" sx={{ fontWeight: 700, fontSize: 15 }}>
            Skip {target}? The stone will fill in their missing words.
          </Typography>
          <Stack direction="row" spacing={2} sx={{ width: '100%' }}>
            <Button variant="outlined" fullWidth disabled={busy} onClick={() => setConfirming(null)} sx={{ height: 48, fontSize: 16 }}>
              Wait
            </Button>
            <Button variant="contained" fullWidth disabled={busy} onClick={() => void skip(target)} sx={{ height: 48, fontSize: 16 }}>
              Skip
            </Button>
          </Stack>
        </>
      )}
      {error && (
        <Typography role="alert" sx={{ fontWeight: 700, fontSize: 14 }}>
          {error}
        </Typography>
      )}
    </Stack>
  );
}
