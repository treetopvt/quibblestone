# Party rooms (adults only)

The web side of adults-only party rooms: who may open one, the age question, and the look.
The rules and their reasons are in
[`docs/features/child-safety/05-adults-only-party-room.md`](../../../docs/features/child-safety/05-adults-only-party-room.md).

| File | What it does |
|---|---|
| `partyClient.ts`, `usePartyHosting.ts` | Ask the server whether this device may host one |
| `PartyRoomOption.tsx` | The switch on "Create a game" |
| `ageCheck.ts` | The 18+ rule and the one-day lock after a "too young" answer |
| `AgeCheckDialog.tsx` | The question, the refusal and the warning, for hosts and guests |
| `../partyTheme.ts` | The after-dark theme for every screen of a party room |

The stories are not here. They live in `api/src/Content/Party/` and reach a browser only with
a party round, because anything in the web bundle can be read by anyone.
