// ----------------------------------------------------------------------------
//  useJoinWhenReady - joins a room, waiting out a round that is already running
//  (session-engine/14, AC-03).
//
//  The server cannot seat a newcomer while a story is being written, because its
//  blanks are already dealt. Asking the player to keep pressing Join is a dead end
//  for anyone who does not know that, so this hook retries for them: it tries once,
//  and if the server says a round is in progress it tries again every few seconds
//  until they are seated or a real problem comes back (room gone, name taken).
//  A brief loss of connection while waiting is not a real problem, so it keeps going.
// ----------------------------------------------------------------------------

import { useCallback, useEffect, useRef, useState } from 'react';
import type { JoinResult } from '../../signalr/useGameHub';

/** How often a waiting player's phone asks again. */
export const JOIN_RETRY_MS = 4000;

export interface JoinRequest {
  code: string;
  displayName: string;
  variant: string;
  /** child-safety/05: the person passed the age question an adults-only party room asks. */
  saysAdult?: boolean;
}

type Join = (code: string, displayName: string, variant: string, saysAdult?: boolean) => Promise<JoinResult>;

export interface JoinWhenReady {
  /** True while the crew finishes a story and we retry in the background. */
  waiting: boolean;
  /** A problem the player has to fix, in friendly words. Null when there is none. */
  error: string | null;
  join: (request: JoinRequest) => Promise<void>;
  /** True while the age question has to be answered before this room lets anyone in. */
  needsAgeCheck: boolean;
  /** The person passed the question: join again with their answer. */
  passAgeCheck: () => void;
  /** The person backed out or was refused. */
  closeAgeCheck: () => void;
  /** Give up waiting and go back to the form. */
  stopWaiting: () => void;
}

export function useJoinWhenReady(onJoin: Join): JoinWhenReady {
  const [pending, setPending] = useState<JoinRequest | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [ageCheck, setAgeCheck] = useState<JoinRequest | null>(null);

  // The latest onJoin, so a parent re-render never restarts the retry timer.
  const onJoinRef = useRef(onJoin);
  useEffect(() => {
    onJoinRef.current = onJoin;
  }, [onJoin]);

  const join = useCallback(async (request: JoinRequest) => {
    setError(null);
    const result = await onJoinRef.current(request.code, request.displayName, request.variant, request.saysAdult);
    if (result.ok) return;
    if (result.needsAgeCheck) setAgeCheck(request);
    else if (result.roundInProgress) setPending(request);
    else setError(result.error ?? 'That did not work. Please try again.');
  }, []);

  useEffect(() => {
    if (!pending) return;
    let stopped = false;
    let timer: ReturnType<typeof setTimeout>;

    const retry = async () => {
      const result = await onJoinRef.current(pending.code, pending.displayName, pending.variant, pending.saysAdult);
      if (stopped || result.ok) return;
      if (result.roundInProgress || result.offline) {
        timer = setTimeout(() => void retry(), JOIN_RETRY_MS);
        return;
      }
      setPending(null);
      setError(result.error ?? 'That did not work. Please try again.');
    };

    timer = setTimeout(() => void retry(), JOIN_RETRY_MS);
    return () => {
      stopped = true;
      clearTimeout(timer);
    };
  }, [pending]);

  const stopWaiting = useCallback(() => setPending(null), []);
  const closeAgeCheck = useCallback(() => setAgeCheck(null), []);
  const passAgeCheck = useCallback(() => {
    if (!ageCheck) return;
    setAgeCheck(null);
    void join({ ...ageCheck, saysAdult: true });
  }, [ageCheck, join]);

  return {
    waiting: pending !== null,
    error,
    join,
    stopWaiting,
    needsAgeCheck: ageCheck !== null,
    passAgeCheck,
    closeAgeCheck,
  };
}
