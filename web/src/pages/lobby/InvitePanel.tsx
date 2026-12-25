// ----------------------------------------------------------------------------
//  InvitePanel - how the host gets other people into the room (session-engine/04,
//  06, 11, 12, 14 and 15).
//
//  Two ways in, matching the two ways families play:
//    - different houses: one big button sends the /join/:code link. It opens the
//      phone's share sheet, or copies the link where there is none.
//    - same room: let them scan a QR code (./ScanToJoin.tsx), or read the code out. The
//      line under the button says where the code goes, because a bare code means nothing to
//      a newcomer. The full typing steps sit under the QR code, to keep this card short.
//  The invite button is gold while the host is alone, since inviting is then the only
//  useful thing to do. Once someone is here it steps back and Start game is the gold one.
//
//  All copy/share behavior lives in useRoomInvite, shared with the roster's "+ invite"
//  slot, so there is exactly one invite code path. The centered stone card with the big
//  code is a product-owner preference; keep it.
// ----------------------------------------------------------------------------

import { useEffect, useRef, useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Button, Stack, TextField, Typography } from '@mui/material';
import type { EmailInviteSendResult } from '../emailInvite';
import { resolveOrigin, useRoomInvite } from '../useRoomInvite';
import { ScanToJoin } from './ScanToJoin';

/**
 * session-engine/12: the THIRD invite channel - email a friend the room's join link
 * directly. Rendered by InvitePanel ONLY when `emailAvailable` (the availability probe
 * in useRoomInvite) is true, so it never appears when no email provider is configured
 * (AC-06). One address at a time, a fixed templated email built server-side (AC-04: no
 * free-text note here), open to any player (AC-07). The send resolves a typed result and
 * never throws, so a failure shows a friendly line rather than breaking the widget -
 * mirroring Copy/Share's swallow-and-continue.
 */
function EmailInviteField({
  sendEmail,
}: {
  sendEmail: (toEmail: string) => Promise<EmailInviteSendResult>;
}) {
  const [email, setEmail] = useState('');
  const [status, setStatus] = useState<'idle' | 'sending' | 'sent' | 'error'>('idle');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  // Guard against a state update after unmount: this field can unmount mid-send (the
  // round starts, the player leaves the Lobby, or emailAvailable flips), and handleSend
  // sets state after an await. Mirrors useRoomInvite's `active` flag. (React 19 no longer
  // warns on a post-unmount setState, but this keeps the async tail a clean no-op.)
  const mounted = useRef(true);
  useEffect(() => {
    return () => {
      mounted.current = false;
    };
  }, []);

  const trimmed = email.trim();
  const canSend = trimmed.length > 0 && status !== 'sending';

  const handleSend = async () => {
    if (!canSend) return;
    setStatus('sending');
    setErrorMessage(null);
    const result = await sendEmail(trimmed);
    if (!mounted.current) return;
    if (result.ok) {
      setStatus('sent');
      setEmail('');
    } else {
      setStatus('error');
      setErrorMessage(result.message ?? 'We could not send that invite just now.');
    }
  };

  return (
    <Stack spacing={1} sx={{ mt: 2.5 }}>
      <Stack direction="row" spacing={1} alignItems="center">
        <TextField
          type="email"
          value={email}
          onChange={(event) => {
            setEmail(event.target.value);
            if (status !== 'idle') setStatus('idle');
          }}
          placeholder="friend@email.com"
          size="small"
          fullWidth
          inputProps={{ 'aria-label': "A friend's email address", inputMode: 'email' }}
          sx={{ flex: 1 }}
        />
        <Button
          variant="outlined"
          onClick={() => void handleSend()}
          disabled={!canSend}
          sx={{ height: 44, minWidth: 96, fontSize: 16, gap: 1, flexShrink: 0 }}
        >
          <FontAwesomeIcon icon="envelope" style={{ width: 15, height: 15 }} />
          {status === 'sending' ? 'Sending' : 'Email'}
        </Button>
      </Stack>
      {status === 'sent' && (
        <Typography
          sx={{ fontFamily: '"Nunito", sans-serif', fontWeight: 700, fontSize: 15, color: 'teal.dark' }}
        >
          Invite on its way! They'll get a link to join.
        </Typography>
      )}
      {status === 'error' && errorMessage && (
        <Typography
          role="alert"
          sx={{ fontFamily: '"Nunito", sans-serif', fontWeight: 700, fontSize: 15, color: 'text.primary' }}
        >
          {errorMessage}
        </Typography>
      )}
    </Stack>
  );
}

export interface InvitePanelProps {
  code: string;
  /** child-safety/03: an adults-only party room. */
  adultsOnly: boolean;
  /** True until someone else joins: inviting is then the host's one next step. */
  alone: boolean;
}

export function InvitePanel({ code, adultsOnly, alone }: InvitePanelProps) {
  const theme = useTheme();
  const { joinLink, canShare, copied, copyFailed, copy, share, emailAvailable, sendEmail } = useRoomInvite(code, adultsOnly);
  // "quibblestone.com", not "https://quibblestone.com": this is read out loud.
  const site = resolveOrigin().replace(/^https?:\/\//, '');

  const sendLabel = canShare ? 'Send an invite' : 'Copy invite link';

  return (
    <Box
      sx={{
        px: 5,
        py: 4,
        // A px string: a bare number would be multiplied by theme.shape.borderRadius.
        borderRadius: '26px',
        textAlign: 'center',
        background: theme.palette.tablet.gradient,
        boxShadow: `0 18px 36px -22px ${alpha(theme.palette.primary.main, 0.5)}, inset 0 2px 0 ${alpha(theme.palette.common.white, 0.5)}, inset 0 -4px 12px ${alpha(theme.palette.stoneEdge.main, 0.35)}`,
      }}
    >
      <Typography variant="overline" sx={{ display: 'block', fontSize: 14, lineHeight: 1.4, fontWeight: 800, color: 'text.primary' }}>
        Room code
      </Typography>
      <Typography
        sx={{
          fontFamily: '"Fredoka", sans-serif',
          fontWeight: 700,
          fontSize: 44,
          lineHeight: 1.1,
          // textIndent balances the trailing gap that letter-spacing adds.
          letterSpacing: '12px',
          textIndent: '12px',
          color: 'primary.main',
        }}
      >
        {code}
      </Typography>

      <Button
        variant={alone ? 'contained' : 'outlined'}
        fullWidth
        onClick={() => void (canShare ? share() : copy())}
        sx={{ mt: 2.5, height: 56 }}
      >
        <FontAwesomeIcon icon={copied ? 'check' : 'share-nodes'} style={{ width: 20, height: 20 }} />
        {copied && !canShare ? 'Link copied!' : sendLabel}
      </Button>
      {canShare && (
        <Button variant="text" onClick={() => void copy()} sx={{ mt: 1, minHeight: 44, fontSize: 16 }}>
          {copied ? 'Link copied!' : 'Or copy the link'}
        </Button>
      )}
      {/* Announced and shown after a copy: a copied link is useless until it is pasted. */}
      <Typography role="status" sx={{ fontSize: 15, fontWeight: 700, mt: copied || copyFailed ? 1 : 0 }}>
        {copied && 'Now paste it into a text message.'}
        {copyFailed && 'That did not copy. Read out the code instead.'}
      </Typography>

      {emailAvailable && <EmailInviteField sendEmail={sendEmail} />}

      <Box sx={{ mt: 2, pt: 3, borderTop: `1.5px dashed ${alpha(theme.palette.stoneEdge.main, 0.4)}` }}>
        <ScanToJoin code={code} joinLink={joinLink} site={site} adultsOnly={adultsOnly} />
        <Typography sx={{ mt: 1, fontSize: 15, fontWeight: 600, lineHeight: 1.4 }}>
          Or type the code at <strong>{site}</strong>
        </Typography>
      </Box>
    </Box>
  );
}
