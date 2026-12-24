// ----------------------------------------------------------------------------
//  deviceTokenGate.ts - "has the launch-time token rotation finished?"
//
//  A linked family device swaps its token for a fresh one at every launch, and the old one
//  stops working the moment the server answers. Anything that presents the token during
//  that swap (the hub connection, the story-pack read) could send the dead one and be
//  treated as a stranger, so a paying family would silently play as free. They wait here.
//
//  The wait is CAPPED: a slow or offline server must never hold up free play.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

/** The longest anyone waits for a rotation. */
export const TOKEN_WAIT_MS = 3000;

let rotation: Promise<unknown> = Promise.resolve();

/** Records the in-flight rotation. Called by useGameHub when it starts one. */
export function trackTokenRotation(inFlight: Promise<unknown>): void {
  rotation = Promise.race([
    inFlight.catch(() => undefined),
    new Promise((resolve) => setTimeout(resolve, TOKEN_WAIT_MS)),
  ]);
}

/** Resolves once the token is safe to present (at once when nothing is rotating). */
export function deviceTokenSettled(): Promise<unknown> {
  return rotation;
}
