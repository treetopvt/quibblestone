// ----------------------------------------------------------------------------
//  roomCode.test.ts - typed codes, pasted links and look-alike characters
//  (session-engine/14, AC-04).
// ----------------------------------------------------------------------------

import { describe, expect, it } from 'vitest';
import { hasLookalike, parseRoomCode } from './roomCode';

describe('parseRoomCode', () => {
  it.each([
    ['qzs6', 'QZS6'],
    [' q z-s 6 ', 'QZS6'],
    ['QZS6EXTRA', 'QZS6'],
    ['https://quibblestone.com/join/QZS6', 'QZS6'],
    ['Join my game! https://quibblestone.com/join/qzs6?x=1', 'QZS6'],
    ['', ''],
  ])('reads %j as %j', (raw, expected) => {
    expect(parseRoomCode(raw)).toBe(expected);
  });

  it('drops the characters no code contains', () => {
    expect(parseRoomCode('O0I1L')).toBe('');
  });
});

describe('hasLookalike', () => {
  it.each(['O', '0', 'i', '1', 'l', 'QZ0'])('flags %j', (raw) => {
    expect(hasLookalike(raw)).toBe(true);
  });

  it('accepts a real code, and ignores the rest of a pasted link', () => {
    expect(hasLookalike('QZS6')).toBe(false);
    expect(hasLookalike('https://quibblestone.com/join/QZS6')).toBe(false);
  });
});
