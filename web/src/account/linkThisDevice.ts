// ----------------------------------------------------------------------------
//  linkThisDevice.ts - remembers the family's unlocks on the device in the adult's hand.
//
//  A sign-in lives in memory only and is gone after a reload, including the round trip to
//  Stripe. Without this, a parent would pay and come back to a phone that is still locked.
//  It uses the existing family-device link (the same thing a kid's tablet gets from a
//  code), just without typing the code: mint one, redeem it, store the token.
//
//  The new link shows up under Linked devices on the Account page and can be revoked
//  there. It carries play unlocks only: never the sign-in, and never teen-plus content.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { redeemDeviceLinkCode } from './deviceRedeemClient';
import { loadFamilyDeviceToken, saveFamilyDeviceToken } from './familyDeviceToken';
import { fetchLinkedDevices, mintDeviceLinkCode, type LinkedDeviceSummary } from './linkedDevicesClient';

/**
 * True when `token` is one of this account's live devices. The token reads
 * v1.{accountId}.{deviceTokenId}.{secret}, ids without dashes.
 */
export function isLinkedToAccount(token: string | null, devices: readonly LinkedDeviceSummary[]): boolean {
  const deviceId = token?.split('.')[2]?.toLowerCase();
  return devices.some(
    (device) => !device.revoked && device.deviceTokenId.replace(/-/g, '').toLowerCase() === deviceId,
  );
}

/**
 * Links this device to the signed-in family unless it already is. Resolves false when it
 * could not (the caller tells the adult to use Account later). Never throws.
 */
export async function linkThisDevice(credential: string): Promise<boolean> {
  const linked = await fetchLinkedDevices(credential);
  if (linked.status === 'ok' && isLinkedToAccount(loadFamilyDeviceToken(), linked.devices)) return true;

  const minted = await mintDeviceLinkCode(credential);
  if (minted.code === null) return false;
  const redeemed = await redeemDeviceLinkCode(minted.code);
  if (!redeemed.ok || !redeemed.token) return false;
  saveFamilyDeviceToken(redeemed.token);
  return true;
}
