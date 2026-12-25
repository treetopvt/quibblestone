// ----------------------------------------------------------------------------
//  skippablePlayers.test - who sees a Skip button for whom (group-play/06, 07).
// ----------------------------------------------------------------------------

import { expect, it } from 'vitest';
import { skippablePlayers } from './skippablePlayers';

const players = [
  { nickname: 'Mossy', variant: 'teal', done: false },
  { nickname: 'Maple', variant: 'gold', done: true },
  { nickname: 'Fern', variant: 'plum', done: false },
];

it('lets the host skip anyone still writing', () => {
  expect(skippablePlayers(players, { isHost: true, hostNickname: 'Mossy', roomIsQuiet: false })).toEqual(['Mossy', 'Fern']);
});

it('offers other players only the host, and only once the room is quiet', () => {
  const guest = { isHost: false, hostNickname: 'Mossy' };
  expect(skippablePlayers(players, { ...guest, roomIsQuiet: false })).toEqual([]);
  expect(skippablePlayers(players, { ...guest, roomIsQuiet: true })).toEqual(['Mossy']);
});
