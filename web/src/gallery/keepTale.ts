// ----------------------------------------------------------------------------
//  keepTale.ts - keeps a finished story after "Save image", and says where it went
//  (keepsake-vault/05).
//
//  Every story goes into this device's gallery. A copy goes online only when an adult
//  has turned that on for this device (../vault/onlineSaving.ts). Neither step throws,
//  so keeping a story can never break the picture download it follows.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { isOnlineSavingOn, turnOffOnlineSaving } from '../vault/onlineSaving';
import { saveTaleOnline, type OnlineSaveResult } from '../vault/vaultClient';
import { saveTale, type SaveTaleInput } from './localGallery';

export interface KeptTale {
  onDevice: boolean;
  /** `off` when no adult has chosen online saving, so nothing was sent. */
  online: OnlineSaveResult | 'off';
}

/** Browsers may clear a site's storage when space runs low; this asks them not to. */
function askBrowserToKeepStorage(): void {
  if (typeof navigator === 'undefined' || typeof navigator.storage?.persist !== 'function') return;
  navigator.storage.persist().catch(() => undefined);
}

/** Keeps a story on this device, and online when an adult has chosen that. Never rejects. */
export async function keepTale(tale: SaveTaleInput & { parts: NonNullable<SaveTaleInput['parts']> }): Promise<KeptTale> {
  askBrowserToKeepStorage();
  const [onDevice, online] = await Promise.all([
    saveTale(tale),
    isOnlineSavingOn()
      ? saveTaleOnline({ title: tale.title, parts: tale.parts, bylineNames: tale.bylineNames })
      : ('off' as const),
  ]);
  // The family account behind the choice is gone, so an adult has to choose again.
  if (online === 'refused') turnOffOnlineSaving();
  return { onDevice, online };
}

/** The plain sentence a player sees after saving. */
export function describeKeptTale({ onDevice, online }: KeptTale): string {
  if (online === 'saved') {
    return onDevice ? 'Story saved on this device and online.' : 'Story saved online, but not on this device.';
  }
  if (!onDevice) return "This story couldn't be kept in the game. Keep the picture somewhere safe.";
  if (online === 'off') return 'Story saved on this device only. If the device is lost, the story is too.';
  return "Story saved on this device only. It couldn't be saved online.";
}
