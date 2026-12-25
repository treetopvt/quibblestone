// ----------------------------------------------------------------------------
//  VaultClaimPanel - the Gallery screen's recovery-code section
//  (keepsake-vault/03, "Claim and recovery", issue #230, AC-02 + the story's
//  Web Technical Note). Factored out of Gallery.tsx to keep that file focused
//  on the tale list. Claiming itself happens in OnlineSavingPanel.tsx
//  (keepsake-vault/05): turning online saving on claims the vault.
//
//  Two affordances, gated per the story:
//    - CODE DISPLAY: shown to ANY device holding a CLAIMED vault id (signed in
//      or not) - the live grouped claim code, a plain-English expiry hint, and
//      a "Regenerate code" (explicit revoke, AC-07) button.
//    - RECOVER: shown to ANY device (signed in or not, vault id or not) - a
//      labeled code field + "Recover" button that redeems a typed code onto
//      THIS device (redeemClaimCode mints a device vault id if this device has
//      none yet). On success the caller's `onRecovered` reloads the merged
//      tale list so recovered tales appear immediately.
//
//  The device's own vault id is never rendered anywhere in this component
//  (AC-06's no-PII / bearer-secret posture extends to this UI - the vault id
//  stays inside vaultClaimClient's X-Vault-Id header).
//
//  Styling: MUI theme tokens only (no hex/raw-px), FontAwesome icons only, big
//  tap targets - matches Gallery.tsx's existing card language (teal-bordered
//  rounded cards on a parchment background).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { alpha, useTheme } from '@mui/material/styles';
import { Box, Button, Stack, TextField, Typography } from '@mui/material';
import { PanelCard } from './PanelCard';
import {
  getVaultClaim,
  redeemClaimCode,
  regenerateClaimCode,
  type VaultClaimCode,
  type VaultClaimStatus,
} from './vaultClaimClient';

export interface VaultClaimPanelProps {
  /** This device's stored vault id, or null when the device holds none (a read-only surface never mints one). */
  vaultId: string | null;
  /** Called after a successful code redemption, so the caller can reload the merged tale list. */
  onRecovered: () => void;
}

/** A short, friendly "works until ..." hint from an ISO expiry instant. Falls back to a plain phrase on an odd value. */
function formatExpiryHint(expiresUtc: string): string {
  try {
    const when = new Date(expiresUtc).toLocaleDateString(undefined, {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    });
    return `This code works until ${when}.`;
  } catch {
    return 'This code will refresh automatically after a while.';
  }
}

export function VaultClaimPanel({ vaultId, onRecovered }: VaultClaimPanelProps) {
  const theme = useTheme();
  const [status, setStatus] = useState<VaultClaimStatus | null>(null);
  const [regenerating, setRegenerating] = useState(false);
  const [codeError, setCodeError] = useState<string | null>(null);

  const [recoveryCode, setRecoveryCode] = useState('');
  const [redeeming, setRedeeming] = useState(false);
  const [redeemMessage, setRedeemMessage] = useState<string | null>(null);

  // Learn this device's claim state (claimed? live code?) whenever it holds a
  // vault id. A device with no vault id yet has nothing to be claimed, so we
  // skip the call entirely rather than minting one just to check.
  useEffect(() => {
    let cancelled = false;
    if (vaultId === null) {
      setStatus(null);
      return;
    }
    void getVaultClaim(vaultId).then((result) => {
      if (!cancelled) setStatus(result);
    });
    return () => {
      cancelled = true;
    };
  }, [vaultId]);

  const handleRegenerate = async () => {
    if (vaultId === null || regenerating) return;
    setRegenerating(true);
    setCodeError(null);
    try {
      const code = await regenerateClaimCode(vaultId);
      if (code === null) {
        setCodeError("That didn't work - please try again.");
        return;
      }
      setStatus((current) => ({ claimed: true, code, claimedByYou: current?.claimedByYou ?? false }));
    } finally {
      setRegenerating(false);
    }
  };

  const handleRecover = async () => {
    const code = recoveryCode.trim();
    if (code.length === 0 || redeeming) return;
    setRedeeming(true);
    setRedeemMessage(null);
    try {
      const redeemed = await redeemClaimCode(code);
      if (redeemed) {
        setRedeemMessage('Recovered! Your tales are in the list above.');
        setRecoveryCode('');
        onRecovered();
      } else {
        setRedeemMessage("That code didn't work - please check it and try again.");
      }
    } finally {
      setRedeeming(false);
    }
  };

  // Guard rather than assert (TS-strict convention): narrow through the claimed flag
  // so `code` is a real VaultClaimCode | null without a non-null `!` or a cast.
  const code: VaultClaimCode | null =
    vaultId !== null && status?.claimed === true ? status.code : null;
  const showCode = code !== null;

  return (
    <Stack spacing={2.5}>
      {showCode && code && (
        <PanelCard icon="key" title="Your recovery code">
          <Box
            sx={{
              px: 2.5,
              py: 2,
              borderRadius: 2,
              textAlign: 'center',
              bgcolor: alpha(theme.palette.primary.main, 0.08),
              fontFamily: '"Fredoka", sans-serif',
              fontWeight: 700,
              fontSize: 24,
              letterSpacing: 2,
              color: 'primary.main',
            }}
          >
            {code.claimCode}
          </Box>
          <Typography sx={{ fontSize: 12.5, fontWeight: 600, color: 'text.secondary', textAlign: 'center' }}>
            {formatExpiryHint(code.claimCodeExpiresUtc)} Enter it on a new device to bring these tales along - no
            account needed there.
          </Typography>
          <Button
            variant="outlined"
            fullWidth
            disabled={regenerating}
            aria-busy={regenerating}
            onClick={() => void handleRegenerate()}
            startIcon={<FontAwesomeIcon icon="arrow-rotate-right" style={{ width: 18, height: 18 }} />}
          >
            {regenerating ? 'Regenerating...' : 'Regenerate code'}
          </Button>
          {codeError && (
            <Typography role="status" sx={{ fontSize: 12.5, fontWeight: 700, color: 'error.main', textAlign: 'center' }}>
              {codeError}
            </Typography>
          )}
        </PanelCard>
      )}

      <PanelCard icon="unlock" title="Recover tales from another device">
        <Typography sx={{ fontSize: 13.5, fontWeight: 600, color: 'text.secondary' }}>
          Got a recovery code from another device? Enter it here to bring its tales to this one.
        </Typography>
        <TextField
          label="Enter a recovery code"
          value={recoveryCode}
          onChange={(event) => setRecoveryCode(event.target.value)}
          fullWidth
          placeholder="K5Q-2NX-8CP"
          inputProps={{ autoCapitalize: 'characters', autoCorrect: 'off', spellCheck: false }}
        />
        <Button
          variant="contained"
          fullWidth
          disabled={redeeming || recoveryCode.trim().length === 0}
          aria-busy={redeeming}
          onClick={() => void handleRecover()}
          startIcon={<FontAwesomeIcon icon="unlock" style={{ width: 18, height: 18 }} />}
        >
          {redeeming ? 'Recovering...' : 'Recover'}
        </Button>
        {redeemMessage && (
          <Typography role="status" sx={{ fontSize: 12.5, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
            {redeemMessage}
          </Typography>
        )}
      </PanelCard>
    </Stack>
  );
}
