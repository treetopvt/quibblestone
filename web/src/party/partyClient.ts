// ----------------------------------------------------------------------------
//  partyClient.ts - asks the server whether this device may open an adults-only party room
//  (GET /api/party, child-safety/05).
//
//  Only decides what the host screen shows. The hub applies the same rule again when the
//  room is created. Any failure reads as "unavailable", which shows nothing.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

/** What the host screen may offer. Mirrors PartyView in api/src/Controllers/PartyController.cs. */
export type PartyHosting = 'unavailable' | 'needs-adult' | 'needs-plan' | 'allowed';

const KNOWN: readonly unknown[] = ['unavailable', 'needs-adult', 'needs-plan', 'allowed'];

/** Narrows the response, or "unavailable" when it is not one. */
export function asPartyHosting(body: unknown): PartyHosting {
  const hosting = typeof body === 'object' && body !== null ? (body as { hosting?: unknown }).hosting : undefined;
  return KNOWN.includes(hosting) ? (hosting as PartyHosting) : 'unavailable';
}

/**
 * Reads the offer for this device. Never throws.
 * @param credential the purchaser credential or family-device token, or null.
 */
export async function fetchPartyHosting(credential: string | null): Promise<PartyHosting> {
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}/api/party`, {
      headers: credential ? { Authorization: `Bearer ${credential}` } : {},
    });
    return response.ok ? asPartyHosting(await response.json()) : 'unavailable';
  } catch {
    return 'unavailable';
  }
}
