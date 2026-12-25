# Story: Stories stay on the device unless an adult saves them online

**Feature:** Keepsake Vault  ·  **Status:** Complete

## Context
"Save image" keeps a finished story in "Tales we've carved". This story makes the device
the default home for it, and online saving a clear choice for a signed-in adult. It
replaces the automatic online copy from story 01. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: By default, "Save image" stores the story on the device and sends nothing to
      the server.
- [x] AC-02: The gallery and the note after saving say plainly that a story kept only on
      the device is lost with the device.
- [x] AC-03: Only a signed-in adult can turn online saving on. Turning it on claims the
      device's vault for the family account, and stays on for that device until someone
      turns it off. Anyone may turn it off.
- [x] AC-04: The server takes new stories only into a claimed vault, and answers 403
      otherwise.
- [x] AC-05: Stories already online stay readable, with the same limits as before: 90 days
      in an unclaimed vault, no age limit in a claimed one. Nothing is moved or deleted.
- [x] AC-06: A signed-in adult sees their account's online stories in the gallery on any
      device, as text where that device has no picture.
- [x] AC-07: If another family account claimed the vault, turning online saving on is
      refused with an explanation, and the claim is left alone.
- [x] AC-08: A story from an adults-only party room is kept in neither place
      (`child-safety/03`).
- [x] AC-09: Public story links work as before.

## Out of Scope
- Uploading older device-only stories. The Account page's cloud gallery already does it.
- Deleting single stories from the gallery.

## Technical Notes
- `web/src/gallery/keepTale.ts` is the one place that decides where a story goes.
- The choice is a flag in localStorage. A claimed vault is the server's own proof that an
  adult chose, so the flag alone cannot send a story anywhere.
- Turning it on never re-claims a claimed vault: that would replace the family's recovery
  code.
- The device limit is 100 stories (it was 30), because an evicted story now has no online
  copy to come back from. The browser is also asked not to clear the game's storage.
- `GET /api/vault/account/tales` finds an account's vaults with a table scan. Add an
  account index before many adults use it.

## Tests
| AC | Test |
|---|---|
| AC-01, AC-02, AC-03, AC-06 | `tests/saved-stories.spec.ts` |
| AC-01 to AC-03, AC-05, AC-07 | `web/src/vault/onlineSaving.test.tsx` |
| AC-04, AC-05 | `VaultControllerTests.cs` |
| AC-06, AC-07 | `ClaimControllerTests.cs`, `TableRetentionTests.cs` |
