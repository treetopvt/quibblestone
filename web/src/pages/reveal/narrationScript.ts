// ----------------------------------------------------------------------------
//  narrationScript.ts - splits the finished tale into sentences (pure).
//
//  One list drives two things, which is what keeps them in step:
//    - useNarration speaks it one sentence at a time.
//    - StoryBody renders it, so the sentence being spoken can be highlighted.
//
//  Why sentences and not one long utterance: many phones never report word
//  positions while speaking, so "highlight the current word" would silently fail on
//  them. Sentence starts are reported everywhere, and pausing can simply stop and
//  later repeat the current sentence (a real pause is unreliable on Android).
//
//  Child safety: this only re-slices parts from buildRevealParts, whose words have
//  already passed the safety filter. It adds no text of its own.
// ----------------------------------------------------------------------------

import type { RevealPart } from '../revealParts';

/** A run of story text inside one sentence, tied back to the RevealPart it came from. */
export interface SentenceSpan {
  /** Index into the RevealPart list; tells the renderer if this is a carved word. */
  partIndex: number;
  text: string;
}

/** One sentence: what to draw and what to say. */
export interface TaleSentence {
  spans: SentenceSpan[];
  /** Plain text for the narrator, with whitespace tidied around skipped blanks. */
  spoken: string;
}

// End punctuation, any closing quotes or brackets, then a space.
const SENTENCE_END = /[.!?]+["'\u2019\u201D)\]]*\s+/g;
// "Mr. Pickle" is not the end of a sentence.
const ABBREVIATION = /\b(?:Mr|Mrs|Ms|Dr|St|Jr|Sr|vs)\.\s+$/;

/** Tidies text for speech: collapses gaps and pulls punctuation back to its word. */
function toSpoken(spans: readonly SentenceSpan[]): string {
  return spans
    .map((span) => span.text)
    .join('')
    .replace(/\s+/g, ' ')
    .replace(/ ([.,!?;:])/g, '$1')
    .trim();
}

/** Cuts one literal text run into pieces, each ending where a sentence ends. */
function splitAtSentenceEnds(text: string): { text: string; endsSentence: boolean }[] {
  const pieces: { text: string; endsSentence: boolean }[] = [];
  let start = 0;
  for (const match of text.matchAll(SENTENCE_END)) {
    const end = match.index + match[0].length;
    const piece = text.slice(start, end);
    if (ABBREVIATION.test(piece)) continue;
    pieces.push({ text: piece, endsSentence: true });
    start = end;
  }
  if (start < text.length) pieces.push({ text: text.slice(start), endsSentence: false });
  return pieces;
}

/**
 * Groups the reveal's parts into sentences. Only the template's own punctuation can
 * end a sentence, never a player's word. Joining every span's text gives back the
 * original story exactly, so nothing is lost on screen.
 */
export function buildTaleSentences(parts: readonly RevealPart[]): TaleSentence[] {
  const sentences: TaleSentence[] = [];
  let spans: SentenceSpan[] = [];

  const closeSentence = () => {
    if (spans.length > 0) sentences.push({ spans, spoken: toSpoken(spans) });
    spans = [];
  };

  parts.forEach((part, partIndex) => {
    if (part.kind === 'word') {
      spans.push({ partIndex, text: part.word });
      return;
    }
    for (const piece of splitAtSentenceEnds(part.text)) {
      spans.push({ partIndex, text: piece.text });
      if (piece.endsSentence) closeSentence();
    }
  });
  closeSentence();

  return sentences;
}
