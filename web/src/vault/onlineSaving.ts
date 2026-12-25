// ----------------------------------------------------------------------------
//  onlineSaving.ts - whether this device also saves finished stories online
//  (keepsake-vault/05). Off unless a signed-in adult turns it on here.
//
//  Turning it on does two things: the adult's family account claims this device's
//  vault, and the choice is remembered on the device. The server takes new stories
//  only into a claimed vault, so this flag alone cannot send one anywhere.
//
//  The choice outlives the sign-in on purpose: sign-in lasts one visit, and the players
//  who tap "Save image" are often not the adult who chose. Anyone may turn it off.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { claimVault, getVaultClaim } from './vaultClaimClient';
import { getVaultId } from './vaultId';

export const ONLINE_SAVING_STORAGE_KEY = 'quibblestone.saveOnline.v1';

/** True only when an adult has turned online saving on and the choice is readable. */
export function isOnlineSavingOn(): boolean {
  try {
    return localStorage.getItem(ONLINE_SAVING_STORAGE_KEY) === 'on';
  } catch {
    return false;
  }
}

/** New stories stay on this device from now on. Stories already online are not touched. */
export function turnOffOnlineSaving(): void {
  try {
    localStorage.removeItem(ONLINE_SAVING_STORAGE_KEY);
  } catch {
    // Storage is blocked, so the choice could not have been stored either.
  }
}

/** Why turning it on did or did not work. `other-family`: another account claimed this device's vault. */
export type TurnOnResult = 'on' | 'other-family' | 'failed';

/**
 * Turns online saving on for this device. Never re-claims a vault that is already
 * claimed: that would replace the family's recovery code, or move another family's stories.
 */
export async function turnOnOnlineSaving(credential: string): Promise<TurnOnResult> {
  const vaultId = await getVaultId();
  if (vaultId === null) return 'failed';

  const status = await getVaultClaim(vaultId, credential);
  if (status === null) return 'failed';
  if (status.claimed && !status.claimedByYou) return 'other-family';
  if (!status.claimed && (await claimVault(vaultId, credential)) === null) return 'failed';

  try {
    localStorage.setItem(ONLINE_SAVING_STORAGE_KEY, 'on');
  } catch {
    return 'failed';
  }
  return 'on';
}
