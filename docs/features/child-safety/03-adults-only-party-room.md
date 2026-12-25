# Story: Adults-only party room

**Feature:** Child Safety & Moderation  ·  **Status:** In Progress

## Context
Adults play QuibbleStone at parties too, and want it cheekier: innuendo and mild swearing,
never explicit. That must not loosen anything for family games, and a child must not wander
in by link or code. So it is a separate kind of room, fixed when the room is created. See
[feature.md](./feature.md).

## Acceptance Criteria

Opening one
- [x] AC-01: Given a host the server recognizes as an adult (a signed-in account holder, or a
      linked device its owner marked as an adult's), then "Create a game" offers a Party room
      switch. It is off by default.
- [x] AC-02: Given nobody signed in, then a line says where to sign in and there is no switch.
      Given a linked family device not marked as an adult's, then nothing about it is shown.
- [x] AC-03: Given a request that skips the screens, then the server applies the same rule.
- [x] AC-04: A room never changes kind, including when the host changes.

Joining one
- [x] AC-05: Given a guest with a party room's link or code, then the server seats nobody and
      reveals nothing about the room until the guest has answered an age question and accepted
      an adults-only notice. No account is needed.
- [x] AC-06: The question asks for a birth month and year and does not hint at the answer that
      gets in. The date never leaves the device and is not stored.
- [x] AC-07: Given an answer under 18, then the device is refused, and stays refused for a day.
- [x] AC-08: Given a linked family device not marked as an adult's, then it is refused whatever
      it answers.

Playing
- [x] AC-09: Party rooms deal only party stories, and no other room, solo game, shop page or
      web bundle contains them.
- [x] AC-10: Typed words pass a looser filter: mild swearing and innuendo are allowed. Slurs,
      hate, strong swearing, explicit terms, sexual violence, threats, self-harm, hard drugs,
      contact details, and anything sexual about minors stay blocked.
- [x] AC-11: Nicknames use the everyone filter, because they can be seen outside the room.
- [x] AC-12: Every screen wears the after-dark theme, so nobody mistakes it for a family game.
- [x] AC-13: Party tales are not kept in the gallery or favorites and get no public link.
- [x] AC-14: Words typed in a party room are never sent to an AI model. Awards still appear,
      judged by the built-in rules.

Free or paid
- [x] AC-15: One setting decides whether hosting needs a plan. Guests never pay.

## Out of Scope
- Verifying anyone's age with documents or a payment card.
- Explicit content, at any price.
- Party stories in solo play, or written by AI.

## Technical Notes
- `PartyRoomPolicy` answers "may this person host?" for both the REST probe (`GET /api/party`)
  and the hub (`CreatePartyRoom`). `JoinRoom` answers `needsAgeCheck`; the client then calls
  `JoinPartyRoom`.
- Runtime settings: `party.enabled` (default on) and `party.requiresPlan` (default off). When a
  plan is required, the `play.party` or `library.full` entitlement satisfies it.
- `SafetyAudience.AdultParty` selects the looser rules. A `~` in `blocklist.txt` marks a term
  that party rooms allow. `MinorReferenceDetector` blocks clear references to children in every
  party answer, and ambiguous ones ("girl", "student") beside a suggestive word.
- Stories: `api/src/Content/Party/party.json`. They stay on the server because anything in the
  web bundle can be read by anyone.

## Tests
- xUnit: `PartyRoomTests`, `PartySafetyFilterTests`, `PartyStoryTests`.
- Vitest: `web/src/party/*.test.*`, `web/src/pages/join/ageCheckJoin.test.tsx`.
- Playwright: `tests/party-room.spec.ts`.

## Screens
![Opening and joining a party room](./screenshots/party-room-door.jpg)
![Playing in a party room](./screenshots/party-room-play.jpg)

## Dependencies
- child-safety/01 (the filter) and child-safety/02 (story tags)
- accounts-identity/07 and 09 (the adult signal)
