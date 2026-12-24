# Story: Playful end-of-round awards

**Feature:** Reveal Delight  ·  **Status:** Complete (off by default)  ·  **Issue:** TBD

## Context
After a group round, every player gets one playful award for a word they wrote, such as
"The Golden Giggle". An AI judge matches words to awards so they feel earned. This is
celebration, not competition: see [feature.md](./feature.md) on why there is no scoring.

## Acceptance Criteria
- [x] AC-01: Given a finished group round, when a player opens the recap, then every player
      who owned a blank has exactly one award, including anyone who skipped every blank.
- [x] AC-02: Given two players in one room, then both see the same awards, and the round
      costs at most one AI call (one more if a word is remixed).
- [x] AC-03: Given any award, then its title and line come from the hand-written
      `AwardCatalog`. The AI returns only a word number and an award id, and an unknown
      value is ignored.
- [x] AC-04: Given AI is unavailable, out of quota, over the spend cap, or not in the
      session's entitlements, then hand-written fallback awards appear instead.
- [x] AC-05: Given a call to the AI, then it contains the round's filtered words and never a
      nickname.
- [x] AC-06: Given the awards on screen, then nothing shows points, ranks, or a running total.
- [x] AC-07: Given `ai.awards.enabled` is false (the default) or the safety filter fails its
      self-check, then no awards appear and no AI call is made.
- [x] AC-08: Given a caller who is not seated in the room, then the hub sends them nothing.

## Out of Scope
- Solo play (its words never leave the device today).
- Showing the judge the story: the server does not hold the hand-written stories' text.
- Saving awards to a keepsake.

## Technical Notes
- Server: `api/src/Ai/Awards/`. Hub: `GameHub.RequestRoundAwards` returns at once and sends
  "RoundAwards" later, because SignalR runs one call at a time per connection.
- Web: `RoundAwards.tsx` on `RoundComplete`, state in `useGameHub`.
- Estimated cost: about $0.0005 a round. An estimate: no live call has been measured.

## Tests
| AC | Test |
|---|---|
| AC-01, 03, 04, 05 | `tests/QuibbleStone.Api.Tests/Ai/AwardJudgeTests.cs` |
| AC-02, 04, 07 | `tests/QuibbleStone.Api.Tests/Ai/RoundAwardsServiceTests.cs`, `AiFeatureSwitchTests.cs` |
| AC-06 | manual: read `AwardCatalog` and the recap |
| AC-08 | `tests/QuibbleStone.Api.Tests/GameHubAwardsTests.cs` |

## Dependencies
- ai-cost-gate, child-safety/01, control-plane/01
