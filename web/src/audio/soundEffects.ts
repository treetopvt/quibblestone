// ----------------------------------------------------------------------------
//  soundEffects.ts - the reveal's sound effects, synthesized in the browser.
//
//  Three short sounds: a chisel tap as each word lands, a chime when the tale is
//  finished, and a fanfare for the funniest word. They are built from Web Audio
//  oscillators and noise, so there are no audio files to download, license, or
//  cache, and they work offline.
//
//  Autoplay rules: browsers keep audio locked until the player touches the page.
//  `unlockSoundOnFirstTouch` (called once from main.tsx) opens it on the first tap
//  or key press, which always happens long before a reveal. If audio is still
//  locked, a sound is DROPPED rather than queued, so nothing plays late in a burst.
//
//  Every function here is safe to call anywhere: muted, hidden tab, or no Web
//  Audio support all mean "do nothing", never a throw.
// ----------------------------------------------------------------------------

import { isSoundMuted } from './soundPreference';

// Quiet on purpose: several phones in one car play these at almost the same time.
const MASTER_VOLUME = 0.22;

let context: AudioContext | null = null;
let output: GainNode | null = null;

/** Creates the shared audio context on first use, or returns null where unsupported. */
function getContext(): AudioContext | null {
  if (context) return context;
  if (typeof window === 'undefined' || typeof window.AudioContext !== 'function') return null;
  context = new AudioContext();
  output = context.createGain();
  output.gain.value = MASTER_VOLUME;
  output.connect(context.destination);
  return context;
}

/**
 * Opens audio on the player's touches. The listeners stay attached because iOS
 * suspends audio again after a phone call or an app switch, and only another
 * touch can bring it back.
 */
export function unlockSoundOnFirstTouch(): void {
  const unlock = () => {
    const ctx = getContext();
    if (ctx && ctx.state !== 'running') void ctx.resume().catch(() => {});
  };
  window.addEventListener('pointerup', unlock, { passive: true });
  window.addEventListener('keydown', unlock, { passive: true });
}

/** Runs `play` only when a sound would actually be heard right now. */
function whenAudible(play: (ctx: AudioContext, out: GainNode) => void): void {
  if (isSoundMuted() || (typeof document !== 'undefined' && document.hidden)) return;
  const ctx = getContext();
  if (!ctx || !output || ctx.state !== 'running') return;
  play(ctx, output);
}

/** One soft bell-like note that starts `delay` seconds from now and fades out. */
function playNote(ctx: AudioContext, out: GainNode, frequency: number, delay: number, length: number): void {
  const start = ctx.currentTime + delay;
  const oscillator = ctx.createOscillator();
  const envelope = ctx.createGain();
  oscillator.type = 'triangle';
  oscillator.frequency.value = frequency;
  envelope.gain.setValueAtTime(0.0001, start);
  envelope.gain.exponentialRampToValueAtTime(0.9, start + 0.015);
  envelope.gain.exponentialRampToValueAtTime(0.0001, start + length);
  oscillator.connect(envelope).connect(out);
  oscillator.start(start);
  oscillator.stop(start + length);
}

/**
 * A chisel striking stone, for one word landing. The pitch climbs a little with
 * each word so the taps build toward the finish instead of sounding mechanical.
 */
export function playChiselTap(wordIndex: number): void {
  whenAudible((ctx, out) => {
    const length = 0.09;
    const buffer = ctx.createBuffer(1, Math.ceil(ctx.sampleRate * length), ctx.sampleRate);
    const samples = buffer.getChannelData(0);
    for (let i = 0; i < samples.length; i += 1) {
      samples[i] = (Math.random() * 2 - 1) * (1 - i / samples.length) ** 4;
    }
    const strike = ctx.createBufferSource();
    strike.buffer = buffer;
    const stone = ctx.createBiquadFilter();
    stone.type = 'bandpass';
    stone.frequency.value = 1500 + Math.min(wordIndex, 12) * 110;
    stone.Q.value = 2.5;
    strike.connect(stone).connect(out);
    strike.start();
    playNote(ctx, out, 330 + Math.min(wordIndex, 12) * 28, 0, 0.14);
  });
}

/** A rising chime: the whole tale is carved. */
export function playTaleCarved(): void {
  whenAudible((ctx, out) => {
    [523.25, 659.25, 783.99, 1046.5].forEach((note, i) => playNote(ctx, out, note, i * 0.09, 0.7));
  });
}

/** A short fanfare: the funniest word has been crowned. */
export function playCrowned(): void {
  whenAudible((ctx, out) => {
    [392, 392, 523.25, 659.25, 783.99].forEach((note, i) => playNote(ctx, out, note, i * 0.12, 0.55));
  });
}
