// ----------------------------------------------------------------------------
//  countReaders.test - the "M" in "N of M voted" (session-engine/14).
// ----------------------------------------------------------------------------

import { expect, it } from 'vitest';
import { countReaders } from './countReaders';

const player = (nickname: string) => ({ nickname, variant: 'teal', isHost: false, connected: true });
const progress = {
  doneCount: 2,
  playerCount: 2,
  players: ['Mossy', 'Maple'].map((nickname) => ({ nickname, variant: 'teal', done: true })),
};

it('leaves out someone who joined during the reveal', () => {
  expect(countReaders([player('Mossy'), player('Maple'), player('Fern')], progress)).toBe(2);
});

it('follows departures, and counts everyone when the progress is unknown', () => {
  expect(countReaders([player('Mossy')], progress)).toBe(1);
  expect(countReaders([player('Mossy'), player('Fern')], null)).toBe(2);
});
