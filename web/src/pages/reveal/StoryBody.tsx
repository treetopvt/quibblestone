// ----------------------------------------------------------------------------
//  StoryBody - the revealed story text with the players' words in place.
//
//  Draws the sentences from ./narrationScript.ts, so the sentence the Guardian is
//  reading can be highlighted and kept in view. While words are landing it follows
//  them instead, so on a phone the reader never has to chase the story.
//
//  Vote tokens: a word's token is its blank's position among ALL blanks, skipped ones
//  included. That matches the server's blank indices, so a vote always reaches the
//  right word.
// ----------------------------------------------------------------------------

import { useEffect, useMemo, useRef } from 'react';
import { alpha } from '@mui/material/styles';
import { Box, Typography } from '@mui/material';
import type { GoldenGuardianVote, WordAttribution } from '../Reveal';
import type { RevealPart } from '../revealParts';
import { CarvedWord } from './CarvedWord';
import type { TaleSentence } from './narrationScript';

export interface StoryBodyProps {
  parts: readonly RevealPart[];
  sentences: readonly TaleSentence[];
  /** How many filled words are showing, in reading order. */
  landedCount: number;
  /** True once every word has landed. Voting and "carved by" taps wait for this. */
  carved: boolean;
  /** Sentence being read aloud. Null when silent, -1 while the title is read. */
  spokenSentence: number | null;
  goldenGuardian?: GoldenGuardianVote;
  wordAttribution?: WordAttribution;
}

/** Where each word sits: its order among filled words, and its vote token. */
function indexWords(parts: readonly RevealPart[]): Map<number, { order: number; token: string }> {
  const words = new Map<number, { order: number; token: string }>();
  let blankPosition = 0;
  parts.forEach((part, partIndex) => {
    if (part.kind !== 'word') return;
    if (part.word !== '') words.set(partIndex, { order: words.size, token: String(blankPosition) });
    blankPosition += 1;
  });
  return words;
}

/** Scrolls only as far as needed, and without motion when the player prefers that. */
function keepInView(element: Element | null | undefined): void {
  const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  element?.scrollIntoView({ block: 'nearest', behavior: still ? 'auto' : 'smooth' });
}

export function StoryBody({
  parts,
  sentences,
  landedCount,
  carved,
  spokenSentence,
  goldenGuardian,
  wordAttribution,
}: StoryBodyProps) {
  const rootRef = useRef<HTMLParagraphElement>(null);
  const words = useMemo(() => indexWords(parts), [parts]);

  useEffect(() => {
    if (carved || landedCount === 0) return;
    keepInView(rootRef.current?.querySelector(`[data-word="${landedCount - 1}"]`));
  }, [landedCount, carved]);

  useEffect(() => {
    if (spokenSentence === null) return;
    // The title sits just above the first sentence, so -1 scrolls back to the top.
    keepInView(rootRef.current?.querySelector(`[data-sentence="${Math.max(spokenSentence, 0)}"]`));
  }, [spokenSentence]);

  const voting = carved && goldenGuardian?.phase === 'voting';

  return (
    <Typography
      ref={rootRef}
      component="p"
      sx={{
        fontWeight: 600,
        fontSize: 17.5,
        lineHeight: 1.72,
        color: 'text.primary',
        // Room for the next line, and clear of the fade at the bottom of the panel.
        '& [data-word], & [data-sentence]': { scrollMarginBlock: '64px' },
        // The first sentence brings the title into view with it.
        '& [data-sentence="0"]': { scrollMarginTop: '120px' },
      }}
    >
      {sentences.map((sentence, sentenceIndex) => (
        <Box
          key={sentenceIndex}
          component="span"
          data-sentence={sentenceIndex}
          sx={{
            borderRadius: '6px',
            boxDecorationBreak: 'clone',
            WebkitBoxDecorationBreak: 'clone',
            bgcolor: (theme) => (sentenceIndex === spokenSentence ? alpha(theme.palette.gold.main, 0.3) : 'transparent'),
          }}
        >
          {sentence.spans.map((span, spanIndex) => {
            const part = parts[span.partIndex];
            const word = words.get(span.partIndex);
            // Literal text, or a skipped blank (which draws nothing).
            if (part?.kind !== 'word' || !word) return <span key={spanIndex}>{span.text}</span>;
            return (
              <span key={spanIndex} data-word={word.order}>
                <CarvedWord
                  word={part.word}
                  landed={word.order < landedCount}
                  onVote={voting ? () => goldenGuardian?.onVote(word.token) : undefined}
                  isMyVote={goldenGuardian?.myVote === word.token}
                  isWinner={goldenGuardian?.phase === 'resolved' && goldenGuardian.winningBlankId === word.token}
                  contributor={
                    carved && part.playerSessionId ? wordAttribution?.contributorFor(part.playerSessionId) : undefined
                  }
                />
              </span>
            );
          })}
        </Box>
      ))}
    </Typography>
  );
}
