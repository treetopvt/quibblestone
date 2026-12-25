# Story: Skip an idle player

**Feature:** Group Play Experience  ·  **Status:** Complete

## Context
A round only revealed once every player had filled every blank. One person who put
their phone down stalled the whole room, and leaving was the only way out. This picks up
the host skip that story 03 parked. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given the host's own words are in, when others are still writing, then the
      Waiting screen offers the host a quiet "Skip [name]" for each of them. Nobody else
      sees it.
- [x] AC-02: Given the host taps Skip, then a confirmation explains what will happen
      before anything changes.
- [x] AC-03: Given a confirmed skip, then only the blanks that player still owes are
      filled. Words they already submitted stay, credited to them.
- [x] AC-04: Given filled blanks, then they use the template's own spark words, pass the
      server's safety filter, and are credited to nobody.
- [x] AC-05: Given the skipped player was the last hold-up, then everyone moves to the
      shared reveal as usual.
- [x] AC-06: Given a non-host calls the hub method directly, then the server refuses.

## Out of Scope
- An automatic timeout or countdown. "The stone waits for everyone" is still the default.
- Skipping an idle HOST. Host migration already covers a host who disconnects; one who is
  connected but away still holds the round.

## Technical Notes
- `GameHub.SkipPlayer` -> `Room.SkipPlayer`. Both it and `SubmitWord` finish through
  `BroadcastCollectionAsync`, so there is one completion path.
- The server holds no template prose, so the host's client sends the spark words
  (`web/src/engine/sparkFill.ts`) and the server treats them as untrusted text.
- A skipped player who returns before the reveal can still submit; their word replaces
  the filler.

## Tests
- xUnit: `GameHubSkipPlayerTests`. Vitest: `sparkFill.test.ts`. Playwright:
  `tests/reveal.spec.ts`.
