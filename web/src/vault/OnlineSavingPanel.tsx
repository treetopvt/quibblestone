// ----------------------------------------------------------------------------
//  OnlineSavingPanel - tells people where their stories are kept, and lets a signed-in
//  adult choose to save new ones online too (keepsake-vault/05).
//
//  Three states:
//    - off, signed out: the plain warning, and a way for a grown-up to sign in.
//    - off, signed in:  the warning, what saving online means, and the button.
//    - on:              where new stories go, and a stop button anyone may use.
//
//  The choice itself lives in ./onlineSaving.ts. Theme tokens and FontAwesome only.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useState, type ReactNode } from 'react';
import { Button, Typography } from '@mui/material';
import { GALLERY_CAP } from '../gallery/localGallery';
import { isOnlineSavingOn, turnOffOnlineSaving, turnOnOnlineSaving, type TurnOnResult } from './onlineSaving';
import { PanelCard } from './PanelCard';

const PROBLEMS: Record<Exclude<TurnOnResult, 'on'>, string> = {
  'other-family': "This device's online stories belong to another family account. Sign in with that one instead.",
  failed: "That didn't work, so stories still stay on this device only. Please try again.",
};

function Note({ children }: { children: ReactNode }) {
  return <Typography sx={{ fontSize: 13.5, fontWeight: 600, color: 'text.secondary' }}>{children}</Typography>;
}

export interface OnlineSavingPanelProps {
  /** The signed-in family credential, or null when signed out. */
  credential: string | null;
  /** Opens the Account screen, where a grown-up signs in. */
  onSignIn: () => void;
  /** Called once online saving is on, so the screen can reload what the account holds. */
  onTurnedOn: () => void;
}

export function OnlineSavingPanel({ credential, onSignIn, onTurnedOn }: OnlineSavingPanelProps) {
  const [isOn, setIsOn] = useState(isOnlineSavingOn);
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);

  const handleTurnOn = async () => {
    if (credential === null || busy) return;
    setBusy(true);
    setProblem(null);
    const result = await turnOnOnlineSaving(credential);
    setBusy(false);
    if (result !== 'on') {
      setProblem(PROBLEMS[result]);
      return;
    }
    setIsOn(true);
    onTurnedOn();
  };

  if (isOn) {
    return (
      <PanelCard icon="link" title="New stories are saved online too">
        <Note>
          They are kept on this device and in the family account that turned this on. Sign in to that account on another
          device to see them there.
        </Note>
        <Button
          variant="outlined"
          fullWidth
          onClick={() => {
            turnOffOnlineSaving();
            setIsOn(false);
          }}
        >
          Stop saving online
        </Button>
        <Note>Stories already online stay there.</Note>
      </PanelCard>
    );
  }

  return (
    <PanelCard icon="images" title="New stories stay on this device">
      <Note>
        If this device is lost, or its browser data is cleared, they are gone for good. Some browsers also clear them
        when nobody has played for a while. We keep the newest {GALLERY_CAP} here, so save the picture of any story you
        love somewhere safe.
      </Note>
      {credential === null ? (
        <>
          <Note>A grown-up can sign in and save new stories online too.</Note>
          <Button variant="outlined" fullWidth onClick={onSignIn}>
            Sign in to save online
          </Button>
        </>
      ) : (
        <>
          <Note>
            You can also save new stories to your family account, with the words and nicknames in them. They stay until
            the account is deleted. Any stories already online from this device join the account too.
          </Note>
          <Button variant="contained" fullWidth disabled={busy} aria-busy={busy} onClick={() => void handleTurnOn()}>
            {busy ? 'Turning on...' : 'Save new stories online too'}
          </Button>
        </>
      )}
      {problem && (
        <Typography role="alert" sx={{ fontSize: 13, fontWeight: 700, color: 'error.main' }}>
          {problem}
        </Typography>
      )}
    </PanelCard>
  );
}
