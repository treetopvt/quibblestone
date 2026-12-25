// ----------------------------------------------------------------------------
//  PlayChoices - the three ways into a game, on Home.
//
//  Playing solo is the gold button because it is the quickest way for a newcomer to get
//  the joke, and it is never disabled: it needs no room and no live connection.
//
//  Creating and joining a room both need the connection. When it is missing, a short
//  status line sits right above them, with a way to retry once we have given up.
// ----------------------------------------------------------------------------

import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Box, Button, Stack, Typography } from '@mui/material';
import type { ConnectionStatus } from '../../signalr/useGameHub';

export interface PlayChoicesProps {
  onPlaySolo: () => void;
  onCreateGame: () => void;
  onJoinGame: () => void;
  /** A room is being created: blocks a double tap. */
  creating: boolean;
  connectionStatus: ConnectionStatus;
  onRetryConnection: () => void;
}

function ConnectionNotice({ status, onRetry }: { status: ConnectionStatus; onRetry: () => void }) {
  const failed = status === 'disconnected';
  const color = failed ? 'error.main' : 'text.secondary';
  return (
    <Stack direction="row" spacing={1.5} alignItems="center" justifyContent="center">
      <Box sx={{ display: 'flex', fontSize: 14, color }}>
        <FontAwesomeIcon icon="plug" />
      </Box>
      <Typography role="status" sx={{ fontSize: 14, fontWeight: 700, color }}>
        {failed ? "Can't connect right now" : 'Connecting...'}
      </Typography>
      {failed && (
        <Button onClick={onRetry} sx={{ px: 2, py: 0.5, fontSize: 14, fontWeight: 700 }}>
          Try again
        </Button>
      )}
    </Stack>
  );
}

export function PlayChoices({
  onPlaySolo,
  onCreateGame,
  onJoinGame,
  creating,
  connectionStatus,
  onRetryConnection,
}: PlayChoicesProps) {
  const connected = connectionStatus === 'connected';
  // Side by side, wrapping onto two rows on the narrowest phones.
  const roomButton = { flex: '1 1 150px', px: 2, gap: 0, fontSize: 17, whiteSpace: 'nowrap' };

  return (
    <Stack spacing={2} sx={{ width: '100%' }}>
      <Button variant="contained" fullWidth onClick={onPlaySolo} startIcon={<FontAwesomeIcon icon="play" />}>
        Play solo right now
      </Button>

      {connected ? (
        <Typography sx={{ textAlign: 'center', fontSize: 14, fontWeight: 700, color: 'text.secondary' }}>
          Or play together, each on your own phone:
        </Typography>
      ) : (
        <ConnectionNotice status={connectionStatus} onRetry={onRetryConnection} />
      )}

      <Stack direction="row" flexWrap="wrap" gap={2.5}>
        <Button
          variant="outlined"
          onClick={onCreateGame}
          disabled={!connected || creating}
          startIcon={<FontAwesomeIcon icon="plus" size="xs" />}
          sx={roomButton}
        >
          {creating ? 'Creating...' : 'Create a game'}
        </Button>
        <Button
          variant="outlined"
          onClick={onJoinGame}
          disabled={!connected}
          startIcon={<FontAwesomeIcon icon="right-to-bracket" size="xs" />}
          sx={roomButton}
        >
          Join a game
        </Button>
      </Stack>

      <Stack direction="row" spacing={1.5} alignItems="center" justifyContent="center">
        <Box sx={{ color: 'teal.main', fontSize: 15, display: 'flex' }}>
          <FontAwesomeIcon icon="check" />
        </Box>
        <Typography sx={{ fontSize: 14, fontWeight: 700, color: 'text.secondary' }}>
          Free to play, no account needed
        </Typography>
      </Stack>
    </Stack>
  );
}
