// sparkFill.test.ts - spark words used to fill a skipped player's blanks (group-play/06).
import { describe, expect, it } from 'vitest';
import { seedLibrary } from '../content/seedLibrary';
import { pickSparkWords } from './sparkFill';
import { blank, getBlanks, type Template } from './template';

const noun = (id: string) =>
  blank({ id, category: 'noun', categoryLabel: 'NOUN', prompt: 'p', subHint: 's', sparkWords: ['sock', 'hat', 'spoon'] });

const template: Template = {
  id: 't',
  title: 'T',
  tags: { familySafe: true, ageRating: 'all-ages', themes: [] },
  body: ['a', 'b', 'c', 'd'].map(noun),
};

describe('pickSparkWords', () => {
  it('does not repeat a word until the sparks run out', () => {
    expect(pickSparkWords(template, () => 0)).toEqual(['sock', 'hat', 'spoon', 'sock']);
  });

  it('gives every blank in the real library one of its own sparks', () => {
    for (const story of seedLibrary) {
      const words = pickSparkWords(story);
      getBlanks(story).forEach((b, i) => expect(b.sparkWords).toContain(words[i]));
    }
  });
});
