// ----------------------------------------------------------------------------
//  roomCode.ts - turns whatever a player types or pastes into a room code
//  (session-engine/02, session-engine/14).
//
//  People reach Join in three ways: they type a code someone reads out, they paste
//  the code, or they paste the whole invite link into the code box. All three go
//  through parseRoomCode. The alphabet mirrors RoomRegistry on the server, which
//  leaves out the characters that look or sound alike (O, 0, I, 1 and L). Those can
//  never be part of a code, so typing one is always a mishearing or a misreading,
//  and hasLookalike lets the screen say so instead of silently ignoring the key.
//
//  Pure: no React, no DOM.
// ----------------------------------------------------------------------------

/** Codes minted by the server are always this long. */
export const CODE_LENGTH = 4;

const CODE_ALPHABET = 'ABCDEFGHJKMNPQRSTUVWXYZ23456789';
const LOOKALIKES = /[O0I1L]/i;
const INVITE_LINK = /\/join\/([a-z0-9]+)/i;

/** The code inside an invite link, or the text unchanged when it is not a link. */
function withoutLink(raw: string): string {
  return INVITE_LINK.exec(raw)?.[1] ?? raw;
}

/** Uppercases, keeps only characters a code can contain, and caps the length. */
export function parseRoomCode(raw: string): string {
  return [...withoutLink(raw).toUpperCase()]
    .filter((char) => CODE_ALPHABET.includes(char))
    .join('')
    .slice(0, CODE_LENGTH);
}

/** True when the text holds a character that no code ever uses (O, 0, I, 1 or L). */
export function hasLookalike(raw: string): boolean {
  return LOOKALIKES.test(withoutLink(raw));
}
