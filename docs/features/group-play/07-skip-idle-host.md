# Story: Skip an idle host

**Feature:** Group Play Experience  ·  **Status:** Complete

## Context
Story 06 lets the host skip a player who wandered off, but nobody could skip the host. A
host who stayed connected and put the phone down stranded everyone. See
[feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given my own words are in and the host still owes some, when nobody has added
      a word for 60 seconds, then my Waiting screen offers "Skip [host]".
- [x] AC-02: Given anyone adds a word, then the 60 seconds start again, so a slow typist is
      not treated as idle.
- [x] AC-03: Given I am not the host, then I can never skip anyone else, and never while I
      still owe words. The server enforces this.
- [x] AC-04: Given a confirmed skip, then it behaves exactly like story 06: only owed blanks
      are filled, through the same safety filter and the same reveal.

## Out of Scope
- Moving the host role. The host keeps it and can start the next round.
- An automatic timeout. A person always decides.

## Technical Notes
- `Room.CanSkip` is the one rule. `GameHub.HostIdleBeforeSkip` and `HOST_IDLE_MS` in
  `web/src/pages/Waiting.tsx` hold the same 60 seconds; keep them in step.

## Tests
- xUnit: `GameHubSkipPlayerTests`. Vitest: `skippablePlayers.test.ts`. Playwright:
  `tests/first-game.spec.ts`.
