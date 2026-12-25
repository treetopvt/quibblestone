# Story: Daily deletion of expired data

**Feature:** Platform & DevOps  ·  **Status:** Complete  ·  **Issue:** #150

## Context
Stored stories and usage records have a time limit. This story gives every limit one
daily job that deletes what has passed it, so stored data matches the retention list in
the privacy policy (`web/src/legal/legalContent.ts`). See [feature.md](./feature.md).

## Acceptance Criteria
- [x] AC-01: Once a day, the API deletes public story links past their expiry or their
      takedown restore window, and report counters whose story is gone.
- [x] AC-02: It deletes stories in an **unclaimed** vault 90 days after they were saved,
      and deleted stories past their 30-day restore window. A story in a **claimed**
      vault is never deleted for its age.
- [x] AC-02a: A deleted story in a claimed vault stays restorable for 30 days, however old
      the story is.
- [x] AC-03: It deletes play and thumbs records after 12 months.
- [x] AC-04: It never touches purchases, accounts, claims, or the cloud gallery.
- [x] AC-05: Running it twice, or on two servers at once, is harmless. A row restored
      or extended while the job runs is kept.
- [x] AC-06: Logs carry counts and error types only.
- [x] AC-07: It works in memory with no setup, and on Azure Table Storage.

## Out of Scope
- Changing the existing 90-day and 30-day limits.
- The operator action log, which has its own minimum retention rule
  (`OperatorActionLogPolicy`).

## Technical Notes
- `RetentionSweepService` is a hosted service in the one app, not an Azure Function
  (README section 4). It runs one minute after startup, then every 24 hours, because an
  app on a plan without Always On may never stay up for a whole day.
- Each store owns its own rule (`IExpiringStore.DeleteExpiredAsync`). To give another
  store a limit, implement that interface and pass the store to the service.
- Reads still hide expired rows themselves. The job is storage hygiene, not the check
  that keeps an expired story from being shown.
- A sweep reads each table once with a filter. That is a table scan: fine at this size,
  worth revisiting past a few hundred thousand rows.

## Tests
| AC | Test |
|---|---|
| AC-01 to AC-05, AC-07 (tables) | `Retention/TableRetentionTests.cs`, against Azurite |
| AC-02, AC-05, AC-07 (memory) | `Retention/InMemoryRetentionTests.cs` |
| AC-04, AC-06, schedule | `Retention/RetentionSweepServiceTests.cs` |

The Azurite specs skip unless `QUIBBLESTONE_TEST_AZURITE=1` is set. CI sets it. Locally:

```bash
npx azurite-table --silent --location /tmp/azurite &
QUIBBLESTONE_TEST_AZURITE=1 dotnet test QuibbleStone.slnx
```
