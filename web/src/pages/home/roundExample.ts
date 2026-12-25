// ----------------------------------------------------------------------------
//  roundExample.ts - the tiny worked example on Home that explains the game.
//
//  One list drives both halves of the example (the words we ask for, then the story they
//  land in), so the two can never disagree. It is not a playable story: those live in
//  content/seedLibrary.ts.
//
//  The joke has to work for a six-year-old and for adults at a party, so keep it
//  family-safe and short: it must fit a 375 x 667 phone above the first button.
// ----------------------------------------------------------------------------

/** A word a player supplies, with what the game asked them for. */
export interface ExampleWord {
  ask: string;
  word: string;
}

/** Plain strings are the story's own text. */
export type ExamplePart = string | ExampleWord;

export const ROUND_EXAMPLE: readonly ExamplePart[] = [
  'The bride rode in on a ',
  { ask: 'Describing word', word: 'wobbly' },
  ' ',
  { ask: 'Animal', word: 'llama' },
  ' and threw her ',
  { ask: 'Food', word: 'meatballs' },
  ' to the crowd.',
];

export function isExampleWord(part: ExamplePart): part is ExampleWord {
  return typeof part !== 'string';
}
