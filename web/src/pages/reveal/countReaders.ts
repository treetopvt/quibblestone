// ----------------------------------------------------------------------------
//  countReaders - how many people in the room are reading the current reveal
//  (session-engine/14).
//
//  Someone who joins DURING a reveal is seated for the next round and waits in the
//  lobby, so they must not count toward "N of M voted". The round's progress lists who
//  was dealt in; without it (a phone that resumed straight into the reveal) everyone
//  present is the best answer. Mirrors Room.VotersLocked on the server.
// ----------------------------------------------------------------------------

import type { CollectProgress, Player } from '../../signalr/useGameHub';

export function countReaders(present: readonly Player[], progress: CollectProgress | null): number {
  if (!progress) return present.length;
  const dealtIn = new Set(progress.players.map((player) => player.nickname));
  return present.filter((player) => dealtIn.has(player.nickname)).length;
}
