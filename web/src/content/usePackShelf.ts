// ----------------------------------------------------------------------------
//  usePackShelf.ts - loads the story packs for this device and keeps solo play's pool in
//  step with what the family owns. Called ONCE, by App; the result is passed down.
//
//  WHICH CREDENTIAL: a signed-in adult's, else this device's linked family token. The
//  token is rotated once at launch, so the read waits for that to settle first (an old
//  token would read as "nothing owned").
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';
import { loadFamilyDeviceToken } from '../account/familyDeviceToken';
import { deviceTokenSettled } from '../account/deviceTokenGate';
import { fetchPacks, type StoryPack } from './packsClient';
import { setOwnedStories } from './storyRegistry';

/** The packs on the shelf (empty until loaded, or when the server cannot be reached). */
export function usePackShelf(purchaserCredential: string | null): readonly StoryPack[] {
  const [packs, setPacks] = useState<readonly StoryPack[]>([]);

  useEffect(() => {
    let active = true;
    void deviceTokenSettled()
      .then(() => fetchPacks(purchaserCredential ?? loadFamilyDeviceToken()))
      .then((result) => {
        if (!active || result === null) return;
        setPacks(result);
        setOwnedStories(result.flatMap((pack) => pack.stories));
      });
    return () => {
      active = false;
    };
  }, [purchaserCredential]);

  return packs;
}
