// ----------------------------------------------------------------------------
//  useExtraStories.ts - adds the free stories the server holds (approved AI stories,
//  ai-content-factory/03) to solo play. Called ONCE, by App.
//
//  The server decides which stories this device may have, including the age gate, so the
//  same credential rule as usePackShelf applies and a change of credential asks again.
//
//  Never throws and never blocks: with no answer, solo play simply uses the bundled library.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useEffect } from 'react';
import { loadFamilyDeviceToken } from '../account/familyDeviceToken';
import { deviceTokenSettled } from '../account/deviceTokenGate';
import type { Template } from '../engine/template';
import { asTemplate, setExtraStories } from './storyRegistry';

/**
 * Reads GET /api/stories, or null when the server could not be reached.
 * @param credential the purchaser credential or family-device token, or null.
 */
export async function fetchExtraStories(credential: string | null): Promise<Template[] | null> {
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}/api/stories`, {
      headers: credential ? { Authorization: `Bearer ${credential}` } : {},
    });
    if (!response.ok) return null;
    const body: unknown = await response.json();
    if (!Array.isArray(body)) return null;
    return body.map(asTemplate).filter((story): story is Template => story !== null);
  } catch {
    return null;
  }
}

/** Keeps the solo pool in step with the server's extra free stories. */
export function useExtraStories(purchaserCredential: string | null): void {
  useEffect(() => {
    let active = true;
    void deviceTokenSettled()
      .then(() => fetchExtraStories(purchaserCredential ?? loadFamilyDeviceToken()))
      .then((stories) => {
        if (active && stories !== null) setExtraStories(stories);
      });
    return () => {
      active = false;
    };
  }, [purchaserCredential]);
}
