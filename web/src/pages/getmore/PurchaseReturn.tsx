// ----------------------------------------------------------------------------
//  PurchaseReturn.tsx - the shop as Stripe sends the buyer back to it.
//
//  Stripe tells our server about a payment separately from sending the buyer back, usually
//  within seconds. So this waits for the unlock to really be there (asking the server
//  what this device may use) before promising it, then starts the app fresh so the
//  live connection picks the unlock up.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';
import { FontAwesomeIcon, type FontAwesomeIconProps } from '@fortawesome/react-fontawesome';
import { alpha } from '@mui/material/styles';
import { Box, Button, CircularProgress, Stack, Typography } from '@mui/material';
import { loadFamilyDeviceToken } from '../../account/familyDeviceToken';
import { deviceTokenSettled } from '../../account/deviceTokenGate';
import { fetchUnlocks, unlockKeyFor } from '../../billing/unlocksClient';

const CHECK_EVERY_MS = 2500;
const GIVE_UP_AFTER = 16; // about 40 seconds

/** Props for {@link PurchaseReturn}. */
export interface PurchaseReturnProps {
  /** Stripe's ?purchase value. */
  outcome: 'success' | 'cancel';
  /** The product id that was bought (Stripe's ?item value), or null. */
  item: string | null;
}

/** The banner at the top of the shop after a trip to Stripe. */
export function PurchaseReturn({ outcome, item }: PurchaseReturnProps) {
  const unlock = useUnlockArrival(outcome === 'success', item);

  if (outcome === 'cancel') {
    return <Banner icon="circle-info" color="gold" text="No worries, nothing was purchased. Free play is always on." />;
  }
  if (unlock === 'waiting') {
    return <Banner color="teal" text="Thank you! Getting your unlock ready..." />;
  }
  if (unlock === 'late') {
    return (
      <Banner
        icon="circle-info"
        color="gold"
        text="Thank you! Your unlock is taking a little longer than usual. If you paid, it is safe: open Account in a few minutes, sign in, and choose Play with these on this device."
      />
    );
  }
  return (
    <Banner icon="circle-check" color="teal" text="Thank you! It is unlocked and ready to play on this device.">
      <Button variant="contained" fullWidth onClick={() => window.location.assign('/')}>
        Start playing
      </Button>
    </Banner>
  );
}

/** Polls until this device holds what was just bought. */
function useUnlockArrival(enabled: boolean, item: string | null): 'waiting' | 'ready' | 'late' {
  const [state, setState] = useState<'waiting' | 'ready' | 'late'>('waiting');

  useEffect(() => {
    if (!enabled) return;
    let timer: ReturnType<typeof setTimeout> | undefined;
    let active = true;

    const check = async (attempt: number): Promise<void> => {
      await deviceTokenSettled();
      const unlocks = await fetchUnlocks(loadFamilyDeviceToken());
      if (!active) return;
      if (unlocks.has(unlockKeyFor(item))) {
        setState('ready');
      } else if (attempt >= GIVE_UP_AFTER) {
        setState('late');
      } else {
        timer = setTimeout(() => void check(attempt + 1), CHECK_EVERY_MS);
      }
    };
    void check(1);

    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [enabled, item]);

  return state;
}

/** One tinted line, with a spinner when it has no icon and room for a button. */
function Banner({
  icon,
  color,
  text,
  children,
}: {
  icon?: FontAwesomeIconProps['icon'];
  color: 'teal' | 'gold';
  text: string;
  children?: React.ReactNode;
}) {
  return (
    <Stack
      role="status"
      spacing={2}
      sx={{ p: 2.5, borderRadius: '18px', bgcolor: (theme) => alpha(theme.palette[color].main, 0.12) }}
    >
      <Stack direction="row" spacing={1.5} alignItems="center">
        <Box sx={{ color: `${color}.main`, fontSize: 20, display: 'flex' }}>
          {icon ? <FontAwesomeIcon icon={icon} /> : <CircularProgress size={20} color="inherit" />}
        </Box>
        <Typography sx={{ fontWeight: 700, fontSize: 13.5, color: 'text.primary' }}>{text}</Typography>
      </Stack>
      {children}
    </Stack>
  );
}
