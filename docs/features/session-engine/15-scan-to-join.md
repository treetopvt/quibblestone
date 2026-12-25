# Story: Join by scanning the host's screen

**Feature:** Session & Room Engine  ·  **Status:** Complete

## Context
Someone in the same room as the host still had to open the site, find Join and type a code.
Pointing a phone camera at the host's screen skips all three. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given I am the host in the waiting room, when I tap "Show QR code to scan", then
      a QR code of the room's existing `/join/:code` link opens over the page, nearly as wide
      as the phone.
- [x] AC-02: Given a guest scans it, then they land on the Join screen with the code filled in.
- [x] AC-03: Given the room is adults-only, then a guest who scans still meets the age step.
- [x] AC-04: Given a small phone, held either way, then the whole code fits on screen, and the
      waiting room keeps Game settings in view.
- [x] AC-05: Given a camera will not scan, then the view says how to type the code instead. The
      invite button, copied link and room code are unchanged.
- [x] AC-06: The code is drawn in the browser. The link is not sent to any outside service.

## Out of Scope
- A scanner inside the app: phone cameras already open links.
- Showing the code on a guest's screen.

## Technical Notes
- `web/src/pages/lobby/ScanToJoin.tsx`, drawn by `qrcode.react` (no dependencies of its own).
- Always black on white, including in the dark party look: many cameras cannot read an
  inverted code.
- `tests/support/readQrCode.ts` reads the code from a picture of the screen with `jsqr`
  (development only).

## Tests

| AC | Test |
|---|---|
| AC-01, AC-02 | `tests/scan-to-join.spec.ts` |
| AC-03 | `tests/party-room.spec.ts` |
| AC-04 | `tests/scan-to-join.spec.ts` for the code; [screenshots](./screenshots/scan-to-join.jpg) for the waiting room |
| AC-05, AC-06 | review |

Scanning with a physical phone camera has not been tried yet.
