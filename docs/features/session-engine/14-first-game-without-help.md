# Story: A newcomer gets into a first game without help

**Feature:** Session & Room Engine  ·  **Status:** Complete

## Context
Someone who is not at ease with apps should be able to tap an invite, type a name and
finish a round without anyone explaining it. A walk through the app on two small phones
found places where that person got stuck. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given the host is alone in the room and their phone sleeps or drops, when the
      invited person opens the link within 25 minutes, then the room is still there. (It
      used to be deleted after 3 minutes.)
- [x] AC-02: Given I joined as a guest, then I am told that I am in, who we are waiting for
      and how the game works.
- [x] AC-03: Given a round is running when I try to join, then I am seated by myself as soon
      as the words are in, and I play in the next round. I do not hold up the vote on the
      story I did not take part in.
- [x] AC-04: Given I type a character no code uses, then I am told so. Given I paste the
      whole invite link into the code box, then the code is read out of it.
- [x] AC-05: Given I tap the X in the waiting room or during a round, then I am asked before
      I leave.
- [x] AC-06: Given I am the host and alone, then the main button is the invite, and Start
      says what it is waiting for. A failed start always shows a reason.
- [x] AC-07: Given a small phone, then the Join button and any error are on screen without
      scrolling. The analytics question waits for the home screen, so it never covers them.
- [x] AC-08: Given I am asked for a word, then the word type is in everyday language
      ("Describing word", not "ADJECTIVE").

## Out of Scope
- A QR code to scan in the same room (now [story 15](./15-scan-to-join.md)).
- Tutorials or tooltips: each screen should explain itself.

## Technical Notes
- AC-01: `SeatGraceService.DefaultEmptyRoomWindow` applies only when nobody in the room is
  still connected. It stays under the 30-minute idle sweep.
- AC-03: `JoinRoom` accepts a newcomer during "reveal" and refuses during "prompting" with
  `RoundInProgress`. This changes story 13's AC-02, which refused both: a replay goes
  straight from reveal to the next round, so a latecomer was never let in.
- `Room.VotersLocked` and `web/src/pages/reveal/countReaders.ts` leave out players who were
  not dealt into the round.

## Tests

| AC | Test |
|---|---|
| AC-01 | `SeatGraceServiceTests` |
| AC-02 | `WaitingForHost.test.ts`, `tests/first-game.spec.ts` |
| AC-03 | `GameHubJoinTests`, `useJoinWhenReady.test.tsx`, `countReaders.test.ts`, `tests/first-game.spec.ts` |
| AC-04 | `roomCode.test.ts`, `tests/first-game.spec.ts` |
| AC-05, AC-06 | `tests/first-game.spec.ts` |
| AC-07 | `tests/first-game.spec.ts`, `ConsentBanner.test.tsx` |
| AC-08 | manual: every word type in a full round |
