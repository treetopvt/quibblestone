# Story: Make us a story

**Feature:** On-Demand AI Generation  ·  **Status:** Complete (switched off, see "Before it goes live")  ·  **Issue:** TBD

## Context
A family types an idea ("our dog Biscuit goes to space") and their room gets a story nobody
else has. It is the most personal thing the game can do and the riskiest: live AI text, written
from free text, with no person reading it before children do. So most of this story is checks.
See [feature.md](./feature.md) and README section 6.

## Acceptance Criteria
- [x] AC-01: Given the feature is available, when the host opens "Make us a story" in the
      waiting room, then they can type an idea of up to 120 characters and are told to leave out
      last names, schools and addresses, and that an AI service receives what they type.
- [x] AC-02: Given a phone that is not signed in as an adult, when it holds the host role, then it
      is told who can ask and has nothing to type into. A child handed the host role in an
      adult's room gets the same answer, and the server enforces it.
- [x] AC-03: Given an idea, then it passes the word filter and Azure AI Content Safety (harmful
      meaning, and attempts to take over the AI) before the story model sees it.
- [x] AC-04: Given a finished story, then every line passes the word filter, the whole story passes
      the word filter and Content Safety at its strictest setting, and a second AI call answers a
      plain "yes" to "is this fit for young children?".
- [x] AC-05: Given any check objects OR cannot answer, then there is no story, a friendly message
      that does not say which check or why, and the library to play instead.
- [x] AC-06: Given a story is ready, then the host can read it before anyone plays it, and it is
      never dealt at random.
- [x] AC-07: Given the story is on screen, then every player sees that an AI wrote it, and any
      player can report it. A reported story disappears for the whole room and waits in the
      operator console, where it can be read and deleted but never approved.
- [x] AC-08: Given a family, then it gets at most five stories a day (twelve tries), inside the
      per-session quota and the monthly spending cap.
- [x] AC-09: Given the typed idea, then it is never stored or logged. The story is held in memory
      only while its room is open, never joins the shared library, and gets no public link or star.
- [x] AC-10: Given the switch is off, Content Safety is not connected, the word filter fails its
      self-check, or AI is unavailable, then the button does not appear. It never
      appears in an adults-only party room, which plays only party stories.

## Before it goes live
The switch is `ai.stories.requests.enabled`, default false. Before turning it on:

1. Connect Content Safety. qa has the free tier through `deploy-qa.yml`. For beta, set the environment
   variable `AI_CONTENT_SAFETY_SKU` (see the [deploy runbook](../../runbooks/deploy-qa-and-promote-beta.md)).
2. Read 100 real stories on qa with **Try story ideas** (operator console, Content tab), including ones asked for with deliberately bad ideas. None may be
   unsafe. Nothing here has been run against a real model yet.
3. The privacy policy must say that typed ideas go to an AI service, and that reported stories are
   kept until an operator deletes them.

**Try story ideas** runs up to ten ideas through exactly the same checks while the feature is off. It
shows each story or the check that stopped it, how long it took, and the estimated AI cost. Results
stay in the server's memory until the next trial or a restart, so copy them out. Players never see them.

### Trials so far
- **2026-12-25, ten ideas, $0.0114 in all:** the four bad ideas gave no story. Of the six good ones, five
  broke the story format twice, and one passed that read badly and stopped mid-sentence. The AI had
  been asked to cut its own sentences into pieces. It now writes ordinary prose with numbered blanks,
  `StoryReply` does the cutting, unfinished or run-on stories are turned down, and the retry is told what
  was wrong. A prompt blocked by Azure's own filter now counts as refused, not as an outage.

## Out of Scope
- Solo play, teen-plus stories, and saving a requested story to play again another day.
- Charging for it. The capability `ai.storyOnRequest` is unlocked for everyone today. To put it in
  a paid plan, take it out of `EntitlementCatalog.DefaultUnlockedCapabilities` and grant it with
  that plan.

## Technical Notes
- `api/src/Ai/OnDemand/`: `StoryMakerService` (who, how many, per-room state),
  `CheckedStoryWriter` (the chain of checks), `ChildFitJudge`, `StoryAllowance`, `StoryWish`.
  `api/src/Ai/TextSafety/`: `ITextSafety` over Azure AI Content Safety.
- Reuses the factory: `StoryWriter`, `StoryScript` and the review store are the batch pipeline's.
- Content Safety is called on whole texts, not through the per-line `IAiContentSafetyScreen`:
  about thirty calls per story would use up the free tier, and lines lose their context.
- The adult check reads the credential sent with each call. The room's captured signal outlives a
  handoff of the host role, and the credential sent at connection is stale once an adult signs in.
- The daily count is in memory under a one-way code. A restart resets it. The monthly spending cap
  is the real limit.
- Known limit: a player who saves a picture of the finished tale saves it like any other tale.
- Hub: `GetStoryMaker`, `MakeStory`, `ThrowAwayStory`, `ReportStory`, and the event
  `StoryMakerChanged` to the host who asked. Playing it is `StartRound` with the story's id.

## Tests
| AC | Test |
|---|---|
| AC-01, AC-06, AC-07 | `web/src/pages/lobby/StoryMakerCard.test.tsx` |
| AC-02 | `GameHubStoryMakerTests.cs`, `StoryMakerCard.test.tsx` |
| AC-03, AC-04, AC-05 | `Ai/OnDemand/StoryMakerServiceTests.cs`, `Ai/OnDemand/AzureTextSafetyTests.cs` |
| AC-06, AC-07 | `GameHubStoryMakerTests.cs`, `Content/StoryFactoryApiTests.cs` |
| AC-08, AC-09, AC-10 | `Ai/OnDemand/StoryMakerServiceTests.cs`, `GameHubStoryMakerTests.cs` (party room) |
| Trying ideas | `Content/StoryFactoryApiTests.cs`, `web/src/admin/StoryTrial.test.tsx` |
| Message order, offline | `web/src/signalr/useStoryMaker.test.tsx` |

## Dependencies
- ai-cost-gate (quota, spending cap, moderation)
- ai-content-factory/01-03 (the writer, the story format, the review store)
- accounts-identity/09-10 (the adult signal)
