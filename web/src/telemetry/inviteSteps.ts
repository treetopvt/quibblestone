// ----------------------------------------------------------------------------
//  inviteSteps.ts - counts how far an invited person gets (analytics/02).
//
//  The server cannot see someone who opens an invite and never presses Join, so the
//  browser reports three moments: opened, tried to join, joined. The request body is
//  that one word. No room code, no name, no id of any kind leaves the device.
//
//  Each moment is reported once per link until the page is reloaded. The code is used
//  only here, in memory, to tell one invite from another.
// ----------------------------------------------------------------------------

import { useCallback, useEffect } from 'react';
import type { JoinResult } from '../signalr/useGameHub';
import { postAnonymous } from './postAnonymous';

export type InviteStep = 'invite-opened' | 'invite-tried' | 'invite-joined';

type JoinRoom = (code: string, displayName: string, variant: string, saysAdult?: boolean) => Promise<JoinResult>;

const reported = new Set<string>();

function reportOnce(step: InviteStep, code: string): void {
  const key = `${step} ${code}`;
  if (reported.has(key)) return;
  reported.add(key);
  postAnonymous('/api/steps', { step });
}

/**
 * Reports the invite as opened, and returns the join function with the other two
 * moments added. Does nothing extra when there is no invite, or when the player
 * switches to a different code.
 *
 * @param invitedCode - The complete code from the invite link, or null.
 * @param onJoin - The real join.
 */
export function useInviteSteps(invitedCode: string | null, onJoin: JoinRoom): JoinRoom {
  useEffect(() => {
    if (invitedCode) reportOnce('invite-opened', invitedCode);
  }, [invitedCode]);

  return useCallback(
    async (code, displayName, variant, saysAdult) => {
      const isInvite = code === invitedCode;
      if (isInvite) reportOnce('invite-tried', code);
      const result = await onJoin(code, displayName, variant, saysAdult);
      if (isInvite && result.ok) reportOnce('invite-joined', code);
      return result;
    },
    [invitedCode, onJoin],
  );
}
