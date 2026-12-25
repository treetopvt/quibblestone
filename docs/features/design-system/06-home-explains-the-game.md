# Story: Home explains the game

**Feature:** Design System & UI Foundation  ·  **Status:** Complete  ·  **Issue:** none

## Context
Home gave a newcomer one line: "Fill in the blanks together and watch a wild tale get carved
into stone." Someone who had never played could not tell what they would be doing, or which
button to press first. This story supersedes the Home part of
[05 - Fit-to-viewport screen de-clutter](./05-fit-to-viewport-declutter.md) (AC-02).

## Acceptance Criteria
- [x] AC-01: Given a first visit, then Home says what the game is in one plain sentence and shows
      a worked example of a round: the words asked for, then the story they land in.
- [x] AC-02: Given a 375 x 667 phone, then the explanation and all three play buttons are visible
      without scrolling. With the analytics notice open, "Play solo right now" still is.
- [x] AC-03: Given no live connection, then "Play solo right now" (the gold button) still works.
      Creating and joining wait for the connection and say so.
- [x] AC-04: Given a desktop or a phone on its side, then the explanation and the buttons sit next
      to each other.
- [x] AC-05: Given the bottom row, then its labels are at least 13 px (they were 10.5 px).
- [x] AC-06: Given any page, then no request goes to Google for fonts: they are bundled by
      `web/src/fonts.ts`.

## Out of Scope
- The solo setup screen.
- Mentioning any feature that has not shipped.

## Technical Notes
- `web/src/pages/Home.tsx` is now only layout. The pieces are in `web/src/pages/home/`.
- `roundExample.ts` drives both halves of the example. Keep it family-safe.

## Tests
| AC | Test |
|---|---|
| AC-01, AC-03 | `web/src/pages/Home.test.tsx` |
| AC-01, AC-02, AC-04, AC-05, AC-06 | `tests/home.spec.ts` |
| AC-02 (analytics notice) | manual: the dev server with `VITE_GA4_MEASUREMENT_ID` set, at 375 x 667 |

## Before and after
![Home before and after](./screenshots/home-before-after.jpg)
