// ----------------------------------------------------------------------------
//  postAnonymous.ts - the one fire-and-forget POST behind the anonymous beacons
//  (errorBeacon, usageBeacon, inviteSteps).
//
//  Uses navigator.sendBeacon, which survives a page close, and falls back to a
//  keepalive fetch. Never awaited, never retried, and every failure is swallowed:
//  a beacon must never surface to a player or hold up a game. Callers own the
//  payload, and with it the promise that nothing personal is in there.
// ----------------------------------------------------------------------------

export function postAnonymous(path: string, payload: object): void {
  const url = `${import.meta.env.VITE_API_BASE_URL}${path}`;
  const body = JSON.stringify(payload);

  try {
    // Exists in browsers but not in every test environment, so guard it.
    if (typeof navigator !== 'undefined' && typeof navigator.sendBeacon === 'function') {
      navigator.sendBeacon(url, new Blob([body], { type: 'application/json' }));
      return;
    }
  } catch {
    // fall through to fetch below
  }

  try {
    void fetch(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body,
      keepalive: true,
    }).catch(() => {
      // Best effort: an unreachable endpoint is a no-op here.
    });
  } catch {
    // Swallowed, as above.
  }
}
