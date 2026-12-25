// ----------------------------------------------------------------------------
//  narratorVoice.ts - chooses which of the device's voices reads the tale (pure).
//
//  PRIVACY RULE: only voices that run ON the device are used. Browsers also list
//  online voices that send the text to the browser vendor's servers, and this text
//  contains words typed by children. If a device has no on-device English voice, the
//  reveal says so instead of quietly sending the tale away.
//
//  The seed stories are English, so only English voices qualify.
// ----------------------------------------------------------------------------

/** The parts of SpeechSynthesisVoice this choice depends on. */
export type VoiceInfo = Pick<SpeechSynthesisVoice, 'name' | 'lang' | 'localService' | 'default'>;

// Higher-quality downloads advertise themselves in the name.
const HIGH_QUALITY = /natural|neural|premium|enhanced/i;
// Ordinary system voices. Apple lists joke voices ("Bad News", "Zarvox") alongside these.
const PLAIN_SPEAKER = /samantha|daniel|karen|moira|alex\b|google|microsoft|english/i;

/** Android reports "en_US" where other platforms report "en-US". */
const normalizeLang = (lang: string) => lang.replace('_', '-').toLowerCase();

function score(voice: VoiceInfo, preferredLang: string): number {
  return (
    (HIGH_QUALITY.test(voice.name) ? 8 : 0) +
    (PLAIN_SPEAKER.test(voice.name) ? 4 : 0) +
    (normalizeLang(voice.lang) === normalizeLang(preferredLang) ? 2 : 0) +
    (voice.default ? 1 : 0)
  );
}

/** Returns the best on-device English voice, or undefined when there is none. */
export function pickNarratorVoice<T extends VoiceInfo>(voices: readonly T[], preferredLang: string): T | undefined {
  return voices
    .filter((voice) => voice.localService && normalizeLang(voice.lang).startsWith('en'))
    .reduce<T | undefined>(
      (best, voice) => (best && score(best, preferredLang) >= score(voice, preferredLang) ? best : voice),
      undefined,
    );
}
