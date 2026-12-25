# Story: Read the tale aloud with the device's voice

**Feature:** AI Voice Narration  ·  **Status:** Complete

## Context
The narration bar has said "coming soon" since the first reveal. Every phone already has a
speech voice, so the tale can be read aloud today at no cost and with no new service. The
character voices in story 02 remain a separate, later upgrade. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given a finished tale, when a player taps play, then their device reads the
      title and story, highlighting and following the sentence being read.
- [x] AC-02: Given the tale is being read, then it can be paused, and resuming repeats the
      current sentence.
- [x] AC-03: Given a group, then only the device that was tapped speaks.
- [x] AC-04 (privacy): Given the browser offers online voices, then they are never used,
      because the tale contains words typed by children. Only on-device voices qualify.
- [x] AC-05: Given a device with no on-device English voice, then the bar says so.

## Technical Notes
- Web Speech API, one utterance per sentence (`web/src/pages/reveal/useNarration.ts`).
- Not gated by `ai.voice`: it costs nothing to run. That key stays reserved for paid voices.
- How it sounds depends on the device. Listen on a real iPhone and Android before launch.

## Tests
- Vitest: `narrationScript.test.ts`, `narratorVoice.test.ts`. Playwright:
  `tests/reveal.spec.ts` (with a stand-in voice, since test browsers have none).
