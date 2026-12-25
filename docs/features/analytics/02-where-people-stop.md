# Story: See where people stop

**Feature:** Product Analytics  ·  **Status:** Complete

## Context
Website analytics stay off unless someone allows them, and the server only counted rounds.
Neither shows where a newcomer gives up before a first round. This story counts how many
invites and games reach each step, and stores nothing except those totals. See
[feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Each game is counted at most once per step: room created, someone joined, first
      round started, first round finished, played another round.
- [x] AC-02: Each invite link is counted when it is opened, when Join is first pressed, and
      when the person gets in.
- [x] AC-03: Every join turned away is counted by reason. A phone waiting for a round to end
      counts once, not once per retry.
- [x] AC-04: Only a day, a step name and a number are stored or sent. No names, words, room
      codes, device ids, or anything that links two steps to one person or game. Nothing
      goes to Google Analytics, Clarity or Application Insights events.
- [x] AC-05: An operator can read the totals in the console (Operations, "Where people stop")
      for today, yesterday, 7 days, 30 days or 12 months.
- [x] AC-06: Counting never slows, blocks or breaks a game, even when storage is down.
- [x] AC-07: The draft privacy page describes the totals.

## Out of Scope
- Solo rounds, and time spent on the home page.
- Telling new players from returning ones, or counting distinct people. Either would mean
  following a person.
- Charts over time.

## Technical Notes
- `StepCounter` adds in memory; `StepFlushService` saves every 15 seconds and on a clean
  shutdown. A crash can lose up to 15 seconds of counts.
- "Round abandoned" is not its own count. It is the gap between "first round started" and
  "first round finished".
- A game's steps all count on the day its room was created, so a day's numbers always make
  sense against each other. A day is US Eastern, so an evening game is not split in two.
- Table `StepTotals` in the telemetry storage account: PartitionKey is the day, RowKey the
  step name, one `Total` column. No time limit, because the rows describe no one.
- `POST /api/steps` is open to anyone, so invite totals are a guide, not an audit.

## Tests

| AC | Test |
|---|---|
| AC-01, AC-03 | `StepCounts/GameHubStepCountTests.cs` |
| AC-02 | `inviteSteps.test.tsx`, `tests/step-counts.spec.ts` |
| AC-04 | `StepCounts/StepTotalsStoreTests.cs`, `StepCounts/StepEndpointTests.cs`, `inviteSteps.test.tsx` |
| AC-05 | `StepCounts/StepEndpointTests.cs`, `StepTotalsPanel.test.tsx` |
| AC-06 | `StepCounts/StepCounterTests.cs`, `inviteSteps.test.tsx` |
| AC-07 | manual: read the Privacy page |
