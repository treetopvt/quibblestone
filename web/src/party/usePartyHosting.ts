// ----------------------------------------------------------------------------
//  usePartyHosting.ts - may this device open an adults-only party room? Starts and fails as
//  "unavailable", so the option only appears after a clear yes from the server.
//
//  Uses the signed-in adult's credential, else this device's family token. The token is
//  rotated once at launch, so the read waits for that first (as usePackShelf does).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';
import { deviceTokenSettled } from '../account/deviceTokenGate';
import { loadFamilyDeviceToken } from '../account/familyDeviceToken';
import { usePurchaserSession } from '../account/PurchaserSession';
import { fetchPartyHosting, type PartyHosting } from './partyClient';

export function usePartyHosting(): PartyHosting {
  const { credential } = usePurchaserSession();
  const [hosting, setHosting] = useState<PartyHosting>('unavailable');

  useEffect(() => {
    let active = true;
    void deviceTokenSettled()
      .then(() => fetchPartyHosting(credential ?? loadFamilyDeviceToken()))
      .then((answer) => {
        if (active) setHosting(answer);
      });
    return () => {
      active = false;
    };
  }, [credential]);

  return hosting;
}
