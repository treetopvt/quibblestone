# Paid story packs

One JSON file per pack. Each file is embedded in the API and loaded at startup by
`../StoryPackLibrary.cs`. Pack text must stay here and out of `web/`: the web bundle is
public, so anything in it is free to read.

## Adding a pack

1. Create `<packId>.json` with `packId`, `title`, `description` and `stories`. Each story has
   the same shape as a template in `web/src/engine/template.ts`. Copy `spooky.json`.
2. Start every story id with the pack id, for example `spooky-midnight-bus`.
3. Follow the writing guide in [`web/src/content/README.md`](../../../../web/src/content/README.md):
   three spark words per blank, 4 to 6 blanks for a quick tale or 8 to 12 for a full one, and
   the family-safe bar.
   Players answer blind, so avoid "a" or "an" right before a blank ("one", "the" and "my"
   work with any word), and do not open a sentence with a blank.
4. Give a few stories a `wordBank` with words for every blank type they use, so the pack also
   plays in Word Bank mode. Include some stories with 10 or more blanks for 10-player rooms.
5. Add the product `pack.<packId>` in `../../Billing/ProductCatalog.cs`, its price id in
   `.github/workflows/deploy-env.yml`, and the price in Stripe.
6. Run `dotnet test`. `StoryPackTests` checks the content rules, runs every suggested word
   through the game's safety filter, and fails if a pack is on sale without stories.

## Who can play it

`StoryPackAccess.MayPlay`: a session with `pack.<packId>` or `library.full` (the Family
Plan). In a room the host's session decides, and everyone in the room plays along.
