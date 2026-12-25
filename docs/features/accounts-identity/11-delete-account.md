# Story: Delete my account

**Feature:** Accounts & Identity  ·  **Status:** In Progress

## Context
A family account holds an email, saved players (often children's nicknames), linked
devices, and keepsake stories. Until this story there was no way to delete it. Privacy
rules for a game children play expect one. See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Given a signed-in account holder, when they type their account email and
      confirm, then the account and everything keyed to it is permanently deleted: cloud
      gallery, claimed vaults (tales, claim, recovery code, recovered-device links), seat
      presets, linked devices, and entitlement grants.
- [x] AC-02: Given the account has a live subscription, then it is ended before anything
      is deleted. If it cannot be ended, nothing is deleted.
- [x] AC-03: Given no valid sign-in, or a typed email that does not match, then nothing
      is deleted. No request field can name another account.
- [x] AC-04: Given a deletion is interrupted, then asking again finishes it, and the
      person is never told it succeeded while data remains.
- [x] AC-05: Given the dialog, then it says plainly what is deleted, what is not, that a
      subscription ends without a refund, and that it cannot be undone.
- [ ] AC-06: Given Stripe reports the canceled subscription afterwards, then the webhook
      does not bring the account back. (Built with the paid-plan work, which owns
      `StripeWebhookHandler`. Do not turn on live billing without it.)

## Out of Scope
- Tales stored on a device itself, and unclaimed vaults (they expire on their own).
- Public tale links: anonymous by design, so there is no record of who made one.
- Payment records at Stripe, and refunds.
- A self-serve data export.

## Technical Notes
- `AccountDeletionService` owns the order; `AccountDeletionController` owns the checks.
- The Table Storage code paths are not covered by automated tests (the repo has no
  storage emulator). Try one real deletion on qa before launch.
- A sign-in credential is stateless and lasts up to 12 hours. After deletion it matches
  no account, so account endpoints refuse it.

## Tests
- `tests/QuibbleStone.Api.Tests/Accounts/AccountDeletionTests.cs`
- `web/src/account/deleteAccountClient.test.ts`
