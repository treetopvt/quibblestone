// ----------------------------------------------------------------------------
//  useNarration - reads the tale aloud with the device's own voice.
//
//  Uses the browser's built-in speech (Web Speech API): free, works offline, and
//  the text never leaves the device (see ./narratorVoice.ts for that rule).
//
//  Speech only ever starts from a tap. Phones require it, and it also means one
//  person's phone narrates to the car instead of six phones talking over each other.
//
//  How it plays: one utterance per sentence. Each finished sentence starts the next.
//  "Pause" stops speech and remembers the sentence; "resume" says that sentence
//  again from its start. The browser's own pause() is avoided because Android treats
//  it as a stop.
//
//  Every utterance is stamped with a run number. Stopping bumps the number, so late
//  events from a cancelled utterance are ignored instead of moving the story along.
// ----------------------------------------------------------------------------

import { useCallback, useEffect, useRef, useState } from 'react';
import { setSoundMuted, useSoundMuted } from '../../audio/soundPreference';
import { pickNarratorVoice } from './narratorVoice';

export type NarrationStatus =
  /** No on-device English voice, or no speech support. */
  | 'unavailable'
  | 'idle'
  | 'playing'
  | 'paused'
  /** The device accepted the text but never spoke, or reported an error. */
  | 'failed';

export interface Narration {
  status: NarrationStatus;
  /** Index into `lines` being read (or paused on), or null when not started. */
  lineIndex: number | null;
  /** Play, pause, or resume. Must be called from a tap. */
  toggle: () => void;
}

// A little slow and low, for a warm old stone.
const GUARDIAN_RATE = 0.95;
const GUARDIAN_PITCH = 0.85;
// If speech has not begun by now the device is not going to speak.
const START_TIMEOUT_MS = 5000;

const getSpeech = (): SpeechSynthesis | null =>
  typeof window !== 'undefined' && 'speechSynthesis' in window ? window.speechSynthesis : null;

/** Tracks the chosen voice. Browsers load the list late, so it listens for changes. */
function useNarratorVoice(): SpeechSynthesisVoice | undefined {
  const [voice, setVoice] = useState<SpeechSynthesisVoice | undefined>();
  useEffect(() => {
    const speech = getSpeech();
    if (!speech) return;
    const refresh = () => setVoice(pickNarratorVoice(speech.getVoices(), navigator.language));
    refresh();
    // Older Safari has no addEventListener on speechSynthesis.
    speech.addEventListener?.('voiceschanged', refresh);
    return () => speech.removeEventListener?.('voiceschanged', refresh);
  }, []);
  return voice;
}

/**
 * Narrates `lines` in order.
 *
 * @param lines What to say, one entry per sentence. A change (a remixed word) stops
 *   the current reading, since it would no longer match the screen.
 */
export function useNarration(lines: readonly string[]): Narration {
  const voice = useNarratorVoice();
  const muted = useSoundMuted();
  const [state, setState] = useState<Exclude<NarrationStatus, 'unavailable'>>('idle');
  const [lineIndex, setLineIndex] = useState<number | null>(null);

  const runRef = useRef(0);
  const timeoutRef = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  // Chrome can garbage-collect a speaking utterance and lose its events, so hold it.
  const utteranceRef = useRef<SpeechSynthesisUtterance | null>(null);

  const silence = useCallback(() => {
    runRef.current += 1;
    clearTimeout(timeoutRef.current);
    if (utteranceRef.current) getSpeech()?.cancel();
    utteranceRef.current = null;
  }, []);

  const speakFrom = (index: number) => {
    const speech = getSpeech();
    if (!speech || !voice) return;
    silence();
    const line = lines[index];
    if (line === undefined) {
      setState('idle');
      setLineIndex(null);
      return;
    }

    const run = runRef.current;
    const fail = () => {
      if (run !== runRef.current) return;
      silence();
      setState('failed');
      setLineIndex(null);
    };
    const utterance = new SpeechSynthesisUtterance(line);
    utterance.voice = voice;
    utterance.lang = voice.lang;
    utterance.rate = GUARDIAN_RATE;
    utterance.pitch = GUARDIAN_PITCH;
    utterance.onstart = () => {
      if (run === runRef.current) clearTimeout(timeoutRef.current);
    };
    utterance.onend = () => {
      if (run !== runRef.current) return;
      // Already finished, so there is nothing for the next silence() to cancel.
      utteranceRef.current = null;
      speakFrom(index + 1);
    };
    utterance.onerror = fail;

    utteranceRef.current = utterance;
    timeoutRef.current = setTimeout(fail, START_TIMEOUT_MS);
    setState('playing');
    setLineIndex(index);
    speech.speak(utterance);
  };

  const pause = useCallback(() => {
    silence();
    setState((current) => (current === 'playing' ? 'paused' : current));
  }, [silence]);

  // Muting silences the narrator too.
  useEffect(() => {
    if (muted) pause();
  }, [muted, pause]);

  // Stop when the words change or the screen closes.
  const script = lines.join('\n');
  useEffect(
    () => () => {
      silence();
      setState('idle');
      setLineIndex(null);
    },
    [script, silence],
  );

  const toggle = () => {
    if (state === 'playing') {
      pause();
      return;
    }
    // Pressing play is a clear request to hear it, so it also turns sound back on.
    setSoundMuted(false);
    speakFrom(state === 'paused' ? (lineIndex ?? 0) : 0);
  };

  return { status: voice ? state : 'unavailable', lineIndex, toggle };
}
