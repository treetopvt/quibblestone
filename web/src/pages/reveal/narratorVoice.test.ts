// narratorVoice.test.ts - on-device voice choice, including the privacy rule.
import { describe, expect, it } from 'vitest';
import { pickNarratorVoice, type VoiceInfo } from './narratorVoice';

const voice = (name: string, lang = 'en-US', localService = true, isDefault = false): VoiceInfo => ({
  name,
  lang,
  localService,
  default: isDefault,
});

describe('pickNarratorVoice', () => {
  it('never picks an online voice, even when it is the only English one', () => {
    expect(pickNarratorVoice([voice('Google US English', 'en-US', false), voice('Anna', 'de-DE')], 'en-US')).toBeUndefined();
  });

  it('prefers an ordinary speaker over a joke voice listed first', () => {
    expect(pickNarratorVoice([voice('Bad News'), voice('Samantha'), voice('Zarvox')], 'en-US')?.name).toBe('Samantha');
  });

  it('prefers a high-quality voice, then the player region', () => {
    const voices = [voice('Samantha'), voice('Daniel (Enhanced)', 'en-GB')];
    expect(pickNarratorVoice(voices, 'en-US')?.name).toBe('Daniel (Enhanced)');
    expect(pickNarratorVoice([voice('Samantha'), voice('Karen', 'en_AU')], 'en-AU')?.name).toBe('Karen');
  });
});
