# Feature: Design System & UI Foundation

## Summary
The MUI theme built from the design-pack brand tokens, the shared AppBar and
Button contracts used on every screen, the reusable `Guardian` mascot component
(6 variants), and the hero mascot asset. Without this, no screen can be built
faithfully; it is the Slice-1 prerequisite for all web UI work.

## README reference
README section 10 (Design Brief: "Land the look-and-feel as an MUI theme -
palette, typography, shape/radius, component overrides - so the gap between
design and code stays small"). CLAUDE.md section 4: "Web styling lives in the
MUI theme. No hardcoded colors or pixel spacing in components."

## Stories
- [x] 01 - MUI theme, AppBar, and Button shell
- [x] 02 - Guardian avatar component (6 variants)
- [x] 03 - Orientation: prefer portrait, stay readable in landscape
- [x] 04 - Client routing (react-router) - real URLs + `/join/:code` deep link
- [x] 05 - Fit-to-viewport screen de-clutter
- [x] 06 - Home explains the game

## Dependencies
None (this is the UI foundation everything else renders on top of).

## Design notes
- All token values come from `docs/design/README.md` (Global System) and
  `docs/design/DESIGN_RULES.md`. Those documents are authoritative; do not
  invent values.
- The MUI theme is the single place colors, typography, radii, and shadows live.
  Every screen imports components, not inline styles. This is the contract
  enforced by CLAUDE.md section 4.
- The AppBar and primary/secondary Button are **fixed contracts** (design pack
  Gotchas: "reuse a single Button and AppBar component; don't re-spec per
  screen"). They must be implemented once and used everywhere.
- The `Guardian` component (story 02) is a shared avatar consumed by Join,
  Lobby, Waiting, and Round Complete screens. It must be built before those
  screens can be built.
- The hero mascot (Home, Waiting) is a larger illustrated variant of the same
  character. It can ship as an optimized SVG asset or illustrated component;
  it is in scope for story 01 as an asset, not a parameterised component.

## Delivered
- **Client routing with react-router** (#59, story 04): the single-`view`-state
  navigation in `web/src/App.tsx` is now real routes (`/`, `/host`, `/join`,
  `/join/:code`, `/solo`, `/lobby`, `/round`, `/reveal`, `/recap`) with a deep-link
  join URL. `useGameHub` is mounted once ABOVE `<Routes>` (one connection, never
  remounted); real-time state stays the navigation authority so the live flow is
  unchanged. Unblocks `session-engine/06` (the share payload for `/join/:code`) and
  pairs with the parked reconnect hardening (session-engine). See
  `04-client-routing.md`.
- **Fit-to-viewport screen de-clutter** (story 05, 2026-07): Landing, Waiting
  room, Gameplay, and the Reveal were rebuilt to fit ONE phone viewport
  (~390x844) with no page scroll, via a shared fixed-height-flex-column +
  single-internal-scroll recipe, plus per-screen clarity cuts (Landing's
  utility icon bar, Lobby's collapsed `GameSettingsSheet`, Gameplay's
  tale-title pill + "Blind" chip, the Reveal's scrolling story card). No
  screen's public props changed. The reaction-row narrowing that shipped in
  the same pass is recorded separately in
  `reveal-delight/01-reaction-row.md`. See `05-fit-to-viewport-declutter.md`.
- **Orientation: prefer portrait, stay readable in landscape** (story 03, 2026-07,
  commit `ead9ae4`): a PWA `manifest.webmanifest` (linked from `index.html`) prefers
  portrait for an installed instance, and the Reveal screen reflows in landscape (the
  hard `48vh` story-panel cap replaced with orientation-aware heights) so a phone
  handed around in landscape stays readable. Portrait rendering is unchanged. Status
  trued up 2026-07-08 (the story had lagged the shipped code). See
  `03-orientation-and-landscape-readability.md`.

## Parked - Phase 4
- Dyslexia-friendly font option and reduced-motion variants of all animations
  (design pack Expansion Area 7). Record here; do not pull into Slice 1.
