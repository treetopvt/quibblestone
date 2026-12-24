// ----------------------------------------------------------------------------
//  PlanActions.tsx - what a signed-in adult can DO about their purchases, shown under the
//  "What you have unlocked" list on the Account page:
//    - Use it here   : link this device, so the unlocks work in the games it starts.
//    - Manage or cancel : Stripe's own page. As easy to find as buying was.
//    - See the shop  : when there is nothing unlocked yet.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Button, Stack, Typography } from '@mui/material';
import { openBillingPortal } from '../billing/billingClient';
import type { OwnedEntitlement } from './entitlementsClient';
import { linkThisDevice } from './linkThisDevice';

/** Props for {@link PlanActions}. */
export interface PlanActionsProps {
  /** The signed-in purchaser's credential. */
  credential: string;
  /** Everything active on the account. */
  entitlements: readonly OwnedEntitlement[];
}

/** The purchase actions on the Account page. */
export function PlanActions({ credential, entitlements }: PlanActionsProps) {
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState<string | null>(null);

  const hasSubscription = entitlements.some((entitlement) => entitlement.source === 'Subscription');

  const handleManage = async () => {
    setBusy(true);
    setNote(null);
    const result = await openBillingPortal(credential);
    if (result.url) {
      window.location.assign(result.url);
      return;
    }
    setNote(result.message ?? 'We could not open your plan just now. Please try again in a minute.');
    setBusy(false);
  };

  const handleUseHere = async () => {
    setBusy(true);
    setNote(null);
    if (await linkThisDevice(credential)) {
      // A full load, not a route change: the live connection reads the unlock as it opens.
      window.location.assign('/');
      return;
    }
    setNote('We could not set up this device just now. Please try again in a minute.');
    setBusy(false);
  };

  return (
    <Stack spacing={1.5} sx={{ width: '100%' }}>
      {entitlements.length > 0 && (
        <Button
          variant="contained"
          fullWidth
          disabled={busy}
          onClick={() => void handleUseHere()}
          startIcon={<FontAwesomeIcon icon="play" style={{ width: 16, height: 16 }} />}
        >
          Play with these on this device
        </Button>
      )}
      {hasSubscription && (
        <Button variant="outlined" fullWidth disabled={busy} onClick={() => void handleManage()}>
          Manage or cancel plan
        </Button>
      )}
      {!hasSubscription && (
        <Button
          variant="outlined"
          fullWidth
          onClick={() => navigate('/get-more')}
          startIcon={<FontAwesomeIcon icon="gift" style={{ width: 16, height: 16 }} />}
        >
          See the Family Plan and packs
        </Button>
      )}
      {note && (
        <Typography role="status" sx={{ fontSize: 13, fontWeight: 700, color: 'text.secondary', textAlign: 'center' }}>
          {note}
        </Typography>
      )}
    </Stack>
  );
}
