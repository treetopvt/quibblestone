// ----------------------------------------------------------------------------
//  unlocksClient.ts - "what does this device have unlocked?" (GET /api/unlocks).
//  Never throws: no answer reads as nothing unlocked.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

/** The capability that proves the Family Plan. A pack alone never grants it. */
export const FAMILY_PLAN_KEY = 'library.full';

/** The capability a purchase of `productId` unlocks. Packs use their own id as the key. */
export function unlockKeyFor(productId: string | null): string {
  return productId?.startsWith('pack.') ? productId : FAMILY_PLAN_KEY;
}

/** The capability keys a game started with `credential` would hold. */
export async function fetchUnlocks(credential: string | null): Promise<ReadonlySet<string>> {
  try {
    const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}/api/unlocks`, {
      headers: credential ? { Authorization: `Bearer ${credential}` } : {},
    });
    if (!response.ok) return new Set();
    const body: unknown = await response.json();
    const unlocked = typeof body === 'object' && body !== null ? (body as Record<string, unknown>).unlocked : null;
    return new Set(Array.isArray(unlocked) ? unlocked.filter((key): key is string => typeof key === 'string') : []);
  } catch {
    return new Set();
  }
}
