// narrationScript.test.ts - sentence splitting that keeps speech and highlight in step.
import { describe, expect, it } from 'vitest';
import { seedLibrary } from '../../content/seedLibrary';
import { assemble } from '../../engine/assemble';
import { getBlanks } from '../../engine/template';
import { buildRevealParts, type RevealPart } from '../revealParts';
import { buildTaleSentences } from './narrationScript';

const text = (value: string): RevealPart => ({ kind: 'text', text: value });
const word = (value: string): RevealPart => ({ kind: 'word', word: value, blankId: 'b', playerSessionId: 'p' });
const spoken = (parts: RevealPart[]) => buildTaleSentences(parts).map((s) => s.spoken);

describe('buildTaleSentences', () => {
  it('keeps carved words inside the sentence they belong to', () => {
    expect(spoken([text('A '), word('soggy'), text(' cat sat. It ate a '), word('sock'), text('.')])).toEqual([
      'A soggy cat sat.',
      'It ate a sock.',
    ]);
  });

  it('does not stop at titles like Mr. or inside a player word', () => {
    expect(spoken([text('Then Mr. '), word('Dr. Who. '), text('ran! "Stop!" he said.')])).toEqual([
      'Then Mr. Dr. Who. ran!',
      '"Stop!"',
      'he said.',
    ]);
  });

  it('closes the gap a skipped blank leaves', () => {
    expect(spoken([text('We found a '), word(''), text(', then left.')])).toEqual(['We found a, then left.']);
  });

  it('never loses a character of any story in the library', () => {
    for (const template of seedLibrary) {
      const words = getBlanks(template).map((_, i) => ({ playerSessionId: 'p', word: `word${i}` }));
      const parts = buildRevealParts(template, assemble(template, words));
      const drawn = buildTaleSentences(parts).flatMap((s) => s.spans.map((span) => span.text)).join('');
      expect(drawn).toBe(parts.map((p) => (p.kind === 'text' ? p.text : p.word)).join(''));
    }
  });
});
