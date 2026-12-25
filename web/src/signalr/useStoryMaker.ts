// ----------------------------------------------------------------------------
//  useStoryMaker - the "Make us a story" slice of the hub connection
//  (ai-on-demand-generation/01). Used by useGameHub, which owns the one connection and
//  forwards the "StoryMakerChanged" message to `receive`.
//
//  THE SERVER DECIDES EVERYTHING: whether the feature is on, whether this phone belongs
//  to a signed-in adult, how many stories are left, and whether an idea is all right.
//  This hook only carries its answers.
//
//  IT ASKS AGAIN each time the host reaches the lobby, which also recovers a story that
//  finished while the phone was asleep or reconnecting.
//
//  The types mirror StoryMakerDto and MadeStoryDto (api/src/Ai/OnDemand/
//  StoryMakerService.cs). Keep them in sync by hand.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

import { useCallback, useEffect, useMemo, useRef, useState, type RefObject } from 'react';
import { HubConnectionState, type HubConnection } from '@microsoft/signalr';

/** A story waiting for the host to read, play or throw away. */
export interface MadeStory {
  id: string;
  title: string;
  /** The story filled in with example words. */
  preview: { isWord: boolean; text: string }[];
}

/** Everything the host's "Make us a story" screen shows. */
export interface StoryMakerInfo {
  /** "off" shows nothing; "needs-grown-up" explains who can ask. */
  state: 'off' | 'needs-grown-up' | 'open' | 'making';
  /** How many more stories this family can have today. */
  left: number;
  story: MadeStory | null;
  /** A friendly note about the last request. */
  message: string | null;
}

export interface StoryMaker {
  info: StoryMakerInfo;
  /** Starts a story from what the host typed. */
  make: (idea: string) => Promise<void>;
  /** Drops the waiting story so another can be made. */
  throwAway: () => Promise<void>;
  /** Takes a story away from the whole room and saves it for review. Any player may. False when it did not reach the server. */
  report: (storyId: string) => Promise<boolean>;
}

const OFF: StoryMakerInfo = { state: 'off', left: 0, story: null, message: null };

const OFFLINE_MESSAGE = "We're not connected right now. Give it a moment and try again.";

/**
 * @param connectionRef The one shared connection.
 * @param roomCodeRef The current room's code.
 * @param hostInLobby Whether this phone is the connected host of a room between rounds.
 * @param getCredential Reads this phone's sign-in or family-device token. It is sent with each
 *   call because signing in does not reconnect. Give it a new identity when the sign-in
 *   changes, and the hook asks the server again.
 */
export function useStoryMaker(
  connectionRef: RefObject<HubConnection | null>,
  roomCodeRef: RefObject<string | null>,
  hostInLobby: boolean,
  getCredential: () => string | null,
): StoryMaker & { receive: (info: StoryMakerInfo) => void } {
  const [info, setInfo] = useState<StoryMakerInfo>(OFF);
  // A quick refusal can arrive before the reply to the call that started it. Counting the
  // announcements lets that older reply be dropped, so it never hides the newer message.
  const announced = useRef(0);

  const receive = useCallback((next: StoryMakerInfo) => {
    announced.current += 1;
    setInfo(next);
  }, []);

  /** Calls one hub method with the room code first, or returns null when it cannot be reached. */
  const call = useCallback(
    async <T,>(method: string, ...args: (string | null)[]): Promise<T | null> => {
      const connection = connectionRef.current;
      const code = roomCodeRef.current;
      if (!connection || connection.state !== HubConnectionState.Connected || !code) return null;
      try {
        return await connection.invoke<T>(method, code, ...args);
      } catch {
        return null;
      }
    },
    [connectionRef, roomCodeRef],
  );

  const refresh = useCallback(async () => {
    setInfo((await call<StoryMakerInfo>('GetStoryMaker', getCredential())) ?? OFF);
  }, [call, getCredential]);

  useEffect(() => {
    if (hostInLobby) void refresh();
    else setInfo(OFF);
  }, [hostInLobby, refresh]);

  /** Applies the server's new state, or keeps the screen as it is and says we are offline. */
  const update = useCallback(
    async (method: string, ...args: (string | null)[]) => {
      const before = announced.current;
      const next = await call<StoryMakerInfo>(method, ...args);
      if (announced.current !== before) return;
      setInfo((current) => next ?? { ...current, message: OFFLINE_MESSAGE });
    },
    [call],
  );

  const make = useCallback((idea: string) => update('MakeStory', idea, getCredential()), [getCredential, update]);
  const throwAway = useCallback(() => update('ThrowAwayStory', getCredential()), [getCredential, update]);

  const report = useCallback(
    async (storyId: string) => {
      const reported = (await call<boolean>('ReportStory', storyId)) !== null;
      if (reported && hostInLobby) await refresh();
      return reported;
    },
    [call, hostInLobby, refresh],
  );

  return useMemo(
    () => ({ info, make, throwAway, report, receive }),
    [info, make, throwAway, report, receive],
  );
}
