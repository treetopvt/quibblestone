// ----------------------------------------------------------------------------
//  soundPreference.ts - the ONE on/off switch for everything QuibbleStone plays.
//
//  Sound effects (./soundEffects.ts) and the read-aloud narration
//  (../pages/reveal/useNarration.ts) both obey this single flag, so one mute
//  button silences the whole app. Sound is ON until the player turns it off, and
//  the choice is remembered on this device only (no PII, never sent anywhere).
//
//  It is a tiny external store rather than React state because the sound effects
//  are plain functions with no component to read context from. Components use the
//  `useSoundMuted` hook and re-render when it flips.
// ----------------------------------------------------------------------------

import { useSyncExternalStore } from 'react';

const STORAGE_KEY = 'qs.soundMuted.v1';
const listeners = new Set<() => void>();

/** Reads the saved choice. Blocked storage (private browsing) simply means "not muted". */
function readSavedChoice(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
}

let muted = readSavedChoice();

/** True when the player has turned sound off on this device. */
export function isSoundMuted(): boolean {
  return muted;
}

/** Turns sound off or on, remembers it on this device, and updates every listener. */
export function setSoundMuted(next: boolean): void {
  muted = next;
  try {
    localStorage.setItem(STORAGE_KEY, String(next));
  } catch {
    // Storage unavailable - the choice still holds until the page closes.
  }
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** React view of the mute flag. */
export function useSoundMuted(): boolean {
  return useSyncExternalStore(subscribe, isSoundMuted, () => false);
}
