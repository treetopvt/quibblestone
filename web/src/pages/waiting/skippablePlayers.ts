// ----------------------------------------------------------------------------
//  skippablePlayers - who this player may skip right now (group-play/06, 07).
//
//  The host may skip anyone still writing. Everyone else may skip only the host, and
//  only once the room has gone quiet, so an idle host cannot strand the round. The
//  server enforces the same rule (Room.CanSkip); this only decides what to show.
// ----------------------------------------------------------------------------

import type { CollectProgress } from '../../signalr/useGameHub';

export function skippablePlayers(
  players: CollectProgress['players'],
  { isHost, hostNickname, roomIsQuiet }: { isHost: boolean; hostNickname?: string; roomIsQuiet: boolean },
): string[] {
  const writing = players.filter((player) => !player.done).map((player) => player.nickname);
  if (isHost) return writing;
  return roomIsQuiet ? writing.filter((nickname) => nickname === hostNickname) : [];
}
