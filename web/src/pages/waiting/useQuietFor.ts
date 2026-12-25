// ----------------------------------------------------------------------------
//  useQuietFor - true once a value has gone unchanged for a while (group-play/07).
//
//  The Waiting screen watches the room's progress with this: every word anyone adds
//  arrives as a new progress object and restarts the clock, so a slow typist never
//  looks idle.
// ----------------------------------------------------------------------------

import { useEffect, useState } from 'react';

export function useQuietFor(value: unknown, ms: number): boolean {
  const [quiet, setQuiet] = useState(false);

  useEffect(() => {
    setQuiet(false);
    const timer = setTimeout(() => setQuiet(true), ms);
    return () => clearTimeout(timer);
  }, [value, ms]);

  return quiet;
}
