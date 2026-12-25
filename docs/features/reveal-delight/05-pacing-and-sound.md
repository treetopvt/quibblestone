# Story: Reveal pacing and sound

**Feature:** Reveal Delight  ·  **Status:** Complete

## Context
The reveal showed everything at once: story, vote, reactions, seven buttons, and confetti
that never stopped. The words landed 140 ms apart in silence, so the joke was over before
anyone read it. This makes the words the event. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given the reveal opens, then the story shows with an empty carved slot for
      each word, and the words land one at a time in reading order.
- [x] AC-02: Given a word lands, then a chisel tap plays; a chime marks the finished tale
      and a fanfare marks the funniest word.
- [x] AC-03: Given words are still landing, then the vote, reactions and buttons wait, and
      "Show it all" skips ahead.
- [x] AC-04: Given the mute button, then it silences effects and read-aloud together and is
      remembered on that device.
- [x] AC-05: Given reduced motion, then the finished tale shows at once with no confetti
      and no looping animation.
- [x] AC-06: Given nobody has voted, then the counter reads "0 of [players in the room]",
      and it stays right when someone leaves.

## Technical Notes
- Sounds are synthesized (`web/src/audio/soundEffects.ts`): no audio files to license.
- A mode now sets only the reveal's tempo (`ModeSurfaces.revealPaceMs`). Progressive Reveal
  used to swap in its own story body, whose words could not be voted on; it now shares the
  one body, so voting works there too.

## Tests
- Vitest: `useCarvePacing.test.tsx`. xUnit: `GameHubSkipPlayerTests` (vote after a leave).
  Playwright: `tests/reveal.spec.ts`.
