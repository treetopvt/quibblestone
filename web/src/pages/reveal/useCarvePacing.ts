// ----------------------------------------------------------------------------
//  useCarvePacing - lands the players' words one at a time.
//
//  The story text shows at once with an empty carved slot where each word belongs.
//  After a short beat the words drop into their slots in reading order. That gap
//  between "what goes here?" and the answer is where the laugh is.
//
//  The pace is the ONLY thing that differs between modes (see modeSurfaces.ts), so
//  every mode shares this one timer. Reduced motion skips straight to the end.
// ----------------------------------------------------------------------------

import { useCallback, useEffect, useRef, useState } from 'react';

/** Default beat between words: quick enough for a ten-word tale to land in about five seconds. */
export const DEFAULT_PACE_MS = 450;
// A breath to read the title before the first word lands.
const OPENING_BEAT_MS = 800;
// Lets the last word settle before the finish.
const CLOSING_BEAT_MS = 450;

export interface CarvePacing {
  /** How many words are showing, counted in reading order. */
  landedCount: number;
  /** True once every word has landed. Never goes back to false. */
  done: boolean;
  /** Shows everything now. */
  finish: () => void;
}

/**
 * @param wordCount How many filled words the tale has.
 * @param paceMs Beat between words.
 * @param instant True to skip the pacing (reduced motion).
 * @param onLand Called as each word lands, with its position. Not called for words
 *   shown by `finish` or `instant`.
 */
export function useCarvePacing(
  wordCount: number,
  paceMs: number,
  instant: boolean,
  onLand: (wordIndex: number) => void,
): CarvePacing {
  const [step, setStep] = useState(0);
  const [done, setDone] = useState(instant || wordCount === 0);

  // Kept in a ref so a new callback identity never restarts the timer.
  const onLandRef = useRef(onLand);
  useEffect(() => {
    onLandRef.current = onLand;
  });

  const finish = useCallback(() => setDone(true), []);

  useEffect(() => {
    if (done) return;
    if (instant || step >= wordCount) {
      const timer = setTimeout(finish, instant ? 0 : CLOSING_BEAT_MS);
      return () => clearTimeout(timer);
    }
    const timer = setTimeout(
      () => {
        onLandRef.current(step);
        setStep(step + 1);
      },
      step === 0 ? OPENING_BEAT_MS : paceMs,
    );
    return () => clearTimeout(timer);
  }, [done, instant, step, wordCount, paceMs, finish]);

  return { landedCount: done ? wordCount : step, done, finish };
}
