# Implementation prompt — scorebug style system

Paste this whole file (or point Claude Code at it: *"read docs/scorebug-styles-prompt.md and implement it"*)
into a fresh session in this repo.

---

## The goal

Give the scorebug **multiple layout styles** — the popular broadcast shapes from hockey and
other sports — and let the user put it **anywhere on screen**, while:

1. **Losing nothing.** Every feature that exists today keeps working, unchanged, on the
   default style: goal/win/OT/shootout animations, stat popups, lineup popup, scoring and
   period summaries, end-of-game summary, three stars, shootout mode, TRL sync, preset packs,
   workshop packs, export/import, search, tests.
2. **Reusing the sliders that already exist.** A style is not allowed to invent a second
   parallel set of position/size/colour settings. The 23 sliders in the panel today keep
   driving every style, and the style recomputes its geometry from them.

This is a sizeable change to the most load-bearing part of the mod. Work in the staged order
below.

> **Stage 1 is already done** — the geometry refactor landed on the
> `feature/game-ui-config-panel` branch (see the Stage 1 section for exactly what changed and
> what is left to verify in game). Start at Stage 2.

---

## Ground truth — read these before writing anything

| What | Where |
| --- | --- |
| Resolved geometry | `src/ScorebugMetrics.cs` — the one place that knows where a section sits |
| Metrics field + recompute | `src/CustomBroadcastScoreboard.cs:39` — `_metrics`, `Metrics`, `RecomputeMetrics` |
| Scorebug construction | `src/CustomBroadcastScoreboard.UICreation.cs` |
| Live apply / hot-swap / position | `src/CustomBroadcastScoreboard.ConfigHotswap.cs` |
| Popups (stat, lineup) | `src/CustomBroadcastScoreboard.Popups.cs` |
| Summaries | `src/CustomBroadcastScoreboard.Summaries.cs`, `.GameSummary.cs` |
| Animations | `src/CustomBroadcastScoreboard.Animations.cs` |
| Config schema + migration | `src/ScoreboardConfig.cs` (`CurrentVersion = 3`, `Migrate` at :499) |
| Panel shell, tabs, save helpers | `src/ScoreboardUIManager.cs` |
| Slider/toggle/colour/picker rows | `src/ScoreboardUIManager.Controls.cs` |
| Presets file reader + writer | `src/ScoreboardUIManager.PresetParsing.cs` |

### The geometry everything depends on

`ScorebugAnchor` hardcodes one layout: **780 × 41**, laid out in scorebug-local pixels as

```text
blue 0–280 | league strip 280–300 | red 300–580 | period 580–660 | time 660–780
```

Every popup, overlay and summary is a child of `scoreboardContainer` positioned in those
coordinates, so they follow the bug's position and scale for free. That is a good design —
keep it. The problem is only that the numbers are `const`.

**Consumers of `ScorebugAnchor` that must all keep working:**
`Animations.cs:113, 247, 376` · `ConfigHotswap.cs:228` · `GameSummary.cs:38, 56, 59` ·
`Popups.cs:130, 181, 192, 194` · `Summaries.cs:86, 97, 99, 187, 191, 200` ·
`UICreation.cs:529, 554, 583, 588–589, 598–599, 635, 640–641, 650–651`

**The same numbers are also hardcoded outside `ScorebugAnchor`** — these are the ones that
will silently break a new style, because nothing throws, the elements just render in the
wrong place:

- `UICreation.cs:95` container width `780`, `:96` height `41`
- `UICreation.cs:162` blue section width `280`, `:282` red section width `280`
- `UICreation.cs:403` gradient `stripCount = 280` — **one VisualElement per pixel, 560 of
  them per rebuild.** Drive this from the real section width, and consider a coarser step.
- `UICreation.cs:450` time section width = `periodBoxWidth + timeBoxWidth`
- `ConfigHotswap.cs:224` league logo centre = `280f + leagueLogoSectionWidth / 2f`
- `Popups.cs:213, 235, 236, 258` lineup popup columns at `0 / 300 / 580`, widths `280 / 200`
- Section heights are `40` in five places with a container height of `41` (1px top border)

### Latent bug to fix while you are in there

`ScorebugAnchor.BlueStatPopupLeft = 200` / `RedStatPopupLeft = 500` assume
`config.statPopupWidth == 80` so the popup's right edge lands flush with the section edge.
`statPopupWidth` is a real config field that preset packs can change, and then the popup
overhangs. Computing it as `sectionRight − statPopupWidth` falls straight out of this
refactor. Do it.

### What is slider-driven today, and what is not

There are **23 sliders**: 1 in General (`SCOREBOARD OPACITY`) and 22 in Advanced
(`AdvancedTab.cs:72–152`) — border width; league-strip / period-box / time-box widths; six
logo offsets; six logo sizes; X / Y / scale; three animation-logo sliders.

**All popup and summary geometry** (`lineupPopupOffsetX/Y`, `statPopupOffsetY`,
`scoringSummaryX/Y/Scale`, `periodSummaryX/Y/Scale`, `goalOverlay*`, every `*SlideDistance`,
every `*Width`/`*Height`) exists in `ScoreboardConfig` and in `SizePreset` and round-trips
through the presets file, but **has no slider in the panel**. So a style cannot assume the
user will "just fix it with a slider" — popup placement must come out of the style's metrics
correctly on its own.

### Dead flag — use it, do not ignore it

`ScoreboardConfig.cs:355` declares `public bool enableCompactLayout` with the comment
*"teams stacked vertically, period/time on right, league logo on left"*. **It is read
nowhere in the codebase.** It is a half-started version of this feature. Migrate it
(`true` → the stacked style) rather than leaving a second, dead way to pick a layout.

---

## Hard constraints

1. **Classic is byte-identical.** The default style reproduces today's scorebug exactly:
   same widths, heights, offsets, fonts, colours, borders, popup positions, animation
   geometry. A user who upgrades and never opens the STYLES tab must not be able to tell
   the update happened.
2. **No config field is deleted or repurposed.** Add fields; never remove. Old
   `CustomScoreboard.json` and old preset packs must keep loading.
3. **Switching style never overwrites the user's tuned numbers.** Each style ships
   *recommended* defaults, applied only by an explicit **APPLY STYLE DEFAULTS** button.
   This mirrors how the TRL sync toggles are handled (`ScoreboardConfig.cs:348–354`,
   `src/Integration/README.md`): this codebase does not silently overwrite values the user
   chose, and that rule applies to the user's own settings too.
4. **One geometry source.** After Stage 1 there is exactly one place that knows where a
   section sits. No second copy of "280 + half the strip" anywhere — that duplicate was
   deliberately deleted once already (`UICreation.cs:604–607`); do not reintroduce the
   pattern.
5. **Styles are layout only.** Ship geometry, not other people's artwork: no broadcaster
   logos, wordmarks or copied trade dress in the repo. Users supply their own PNGs through
   `scorebuglogos/`, exactly as they do now. Name the styles by shape
   ("Center Clock", "Pill"), not by network or league.
6. **Every new persisted field goes into BOTH the preset parser and the preset writer**
   (`PresetParsing.cs`, see its header at lines 1–16) with an invariant-culture number and a
   sensible default, or it will not survive a round-trip.

---

## Stage 1 — turn the constants into computed metrics — **DONE**

Landed on `feature/game-ui-config-panel`. What exists now:

- **`src/ScorebugMetrics.cs`** — the resolved geometry: total width and height, the left edge
  and width of all five sections, `LeagueCenterX`, `ClockBlockLeft`/`ClockBlockWidth`, the two
  stat-popup lefts, the overlay rect, the centred-popup rect and `PopupSlideTo`. Built by one
  factory, `ScorebugMetrics.For(ScoreboardConfig)`, which accepts null and returns the shipped
  defaults, so it never returns null and the scorebug can always be laid out.
- **`ScorebugAnchor` is gone.** `CustomBroadcastScoreboard` now has a `_metrics` field, a
  `Metrics` property and `RecomputeMetrics(config)`, called from `CreateCustomScoreboard`,
  `ApplyConfigChanges`, `HotswapLogos` and `UpdatePositionAndScale` — every path that adopts
  or is handed a config.
- All ~30 consumer sites converted, and the literals with them: the container's 780 × 41, the
  two 280-wide team sections, the six section heights, the league-logo centring, the lineup
  popup's three columns, and the gradient strip count.
- **Two bugs fixed on the way.** The stat popups now sit flush with their section edge at any
  `statPopupWidth` instead of assuming 80. And the container's width is the sum of the section
  widths rather than a constant 780 — with the constant, widening the league strip or the
  clock boxes made the team sections shrink to fit (they carry the default flex-shrink), which
  pulled them out of line with the popups placed underneath.
- **Five slide-to constants became one.** `StatPopupSlideTo`, `LineupSlideTo`,
  `ScoringSummarySlideTo`, `PeriodSummarySlideTo` and `GameSummarySlideTo` were all 40; they
  are now `PopupSlideTo`. Give a popup its own target again only when a style actually needs
  a different one.

**Why this is believed to be a no-op:** the shipped `CustomScoreboard.json` does not set the
three section widths at all (so they come from the class defaults, 20 / 80 / 120) and all six
bundled size presets set exactly 20 / 80 / 120 with `statPopupWidth` 80. Those resolve to
blue 0–280, strip 280–300, red 300–580, period 580–660, time 660–780, total 780 × 41, stat
popups at 200 and 500 — the old constants exactly. The only configs that now render
differently are ones where someone moved a section-width slider off its default, and those
were previously being squeezed and misaligned.

**Still to verify in game** (`dotnet build` passes with no new warnings, but none of this has
been run): scorebug position and size unchanged, stat popups flush under SHOTS, lineup popup
columns aligned with the sections, scoring / period / game summaries centred, goal and win
wipes covering the full bug, and the league logo centred on its strip at a non-default strip
width.

---

## Stage 2 — the style registry

- `string styleId` on `ScoreboardConfig`, default `"classic"`.
- `IScorebugStyle` (or a `ScorebugStyle` record — the codebase is plain C#, nothing fancy):
  - `Id`, `DisplayName`, `Description`
  - `Build(...)` — creates the sections into `scoreboardContainer`
  - `Metrics(ScoreboardConfig)` — its geometry, from the shared sliders
  - `Supports(ScorebugFeature)` — see Stage 5
  - `RecommendedDefaults` — X, Y, scale, section widths, border width
- A static registry keyed by id. An unknown id in a config file falls back to `classic`
  and logs once — never throws, never leaves the user with no scorebug.
- `ScorebugMetrics.For(config)` currently hardcodes the classic left-to-right layout. Give it
  the style — `For(style, config)`, or move the body into the style's own `Metrics` and leave
  `For` as the dispatcher. Keep its null tolerance: an absent style or config still has to
  return the classic defaults rather than null.
- `CreateBlueSection` / `CreateRedSection` / `CreateLeagueLogoSection` / `CreateTimeSection`
  move behind the classic style, unchanged.
- **Changing `styleId` goes through `RefreshScoreboardUI()`** (the full-rebuild path), not
  `ApplyConfigChanges()`. Changing anchor/X/Y/scale stays on the cheap
  `UpdatePositionAndScale()` path.
- Bump `ScoreboardConfig.CurrentVersion` to `4`; in `Migrate`, map
  `enableCompactLayout == true` → `styleId = "stacked"`, and leave the field in place.

---

## Stage 3 — put it anywhere on screen

Today: `UICreation.cs:92–97` sets `top = scoreboardY`, `left = 50%`,
`translate(scoreboardX, 0)`, `scale`. That is a top-centre anchor with a pixel offset.

Add `string scorebugAnchor` (default `"TopCenter"`) with nine values: `TopLeft`,
`TopCenter`, `TopRight`, `MiddleLeft`, `Center`, `MiddleRight`, `BottomLeft`,
`BottomCenter`, `BottomRight`.

- **X and Y keep their meaning** — they are offsets *from the chosen anchor*. For
  `TopCenter` the arithmetic must come out identical to today's, so existing configs do not
  shift.
- For right anchors use `right` and leave `left` auto; for bottom anchors use `bottom` and
  leave `top` auto. Do not try to emulate them with negative offsets.
- **`transform-origin`.** UI Toolkit scales about the element's centre by default, so a
  bottom-right bug at scale 2.5 grows off the screen edge. Set the origin to match the
  anchor (top-left anchor → top-left origin, and so on).
- **Popup direction.** Every popup starts at `top: 0` hidden behind the bug and slides *down*
  to `+40`. Anchored at the bottom of the screen they would slide off it. Derive a direction
  from the anchor (bottom third → up, final top `−popupHeight`), with an explicit
  `POPUPS SLIDE UP` toggle to override. This touches all five slide-to values and the
  tween code in `Popups.cs`, `Summaries.cs`, `GameSummary.cs`.
- **Range.** The X slider is `−2000…1000` (`AdvancedTab.cs:139`), asymmetric because it was
  only ever a nudge from centre. Make the ranges symmetric and anchor-appropriate, and clamp
  so the bug cannot be parked entirely off-screen.

---

## Stage 4 — the styles

> Added since: a ninth style, `vertical` (2026-12-24), and `flipLayout`, which every style with a
> one-sided shape honours. A style mirrors its blocks, never its text or the order of the teams.
> After those, seven more: `shield`, `gridiron`, `ballpark`, `glass`, `primetime`, `network` and
> `fade`, sixteen in all. The list that counts is `ScorebugStyleRegistry`.

Implement these eight. Dimensions are the unscaled scorebug-local size at the style's
recommended defaults; treat them as a starting point and adjust to taste, but keep each
style's *shape* distinct — the point is that they read as different scorebugs, not as the
same bar with different padding.

| id | Name | Shape |
| --- | --- | --- |
| `classic` | **Classic Bar** | Today's layout, untouched. 780 × 41. Default. |
| `center-clock` | **Center Clock** | The modern hockey-broadcast shape: `[away logo chip][away score]` · dark centre column with period above clock · `[home score][home logo chip]`. Team colours fill the outer chips, 8px rounded corners, optional thin shots strip beneath. ≈ 520 × 56. |
| `stacked` | **Stacked** | Two rows, one per team — `[logo][abbr][score]` — with period and clock in a block on the right. Built for a screen edge. ≈ 300 × 84. Target of the `enableCompactLayout` migration. |
| `compact` | **Compact Bar** | Classic minus the SHOTS columns, abbreviations instead of full names. ≈ 480 × 36. |
| `pill` | **Pill** | One capsule, fully rounded (radius = height / 2): `[away chip] 2 – 1 [home chip]` then the clock. Drop shadow. ≈ 440 × 44. |
| `minimal` | **Minimal Line** | Text on a translucent plate: `AWY 2 — 1 HME · 3RD 05:00`. For streamers who want almost nothing on screen. ≈ 300 × 26. |
| `touchline` | **Touchline Tab** | The football/soccer corner tab: colour bar, abbreviation, score, abbreviation, colour bar, with a separate clock block below-left. Square corners. ≈ 300 × 34 plus a 90 × 22 clock. |
| `hoops` | **Hoops Slab** | Basketball: large centre scores with abbreviations outside them, clock and period on a strip spanning the full width underneath. ≈ 560 × 70. |

Rules that apply to every style:

- Reads the **same** config fields. Team colours, text colours, border colour and width,
  gradients, opacity, logo files, logo sizes and offsets, team names all behave as they do
  now.
- Honours `scoreboardOpacity` on fills and leaves text solid (as
  `UpdateOpacity` does today).
- Honours the section-width sliders where it has a matching section, and recomputes its
  total width from them — that is what makes the sliders genuinely reusable rather than
  decorative.
- Has correct metrics for all four popups, both overlays and both summaries. A style whose
  centred popups would be wider than the bug itself (`minimal`, `touchline`) should widen the
  popup to a readable minimum rather than squeezing the content.
- Abbreviations: derive from the team name (first 3 letters, uppercase) unless the name is
  already short. Do **not** add a new "abbreviation" config field for this round.

---

## Stage 5 — the STYLES tab

A fifth tab, between GENERAL and PRESETS. Touch every one of these or the tab will
half-work:

- `enum ScoreboardTab` (`ScoreboardUIManager.cs:61`)
- the content element + `AddPanelTab` call (`:627–634`)
- the tab-header padding loop (`:639`) — it is sized for four tabs; five labels need less
  padding or shorter names
- `RebuildTabs` (`:752–755`), `EnsureTabBuilt` (`:768–774`), `ContainerFor` (`:780–787`),
  `TabFor` (`:792–799`), `OnTabViewChanged` (`:824–827`)

Contents:

- **STYLE** picker — `MakePickerRow`, one entry per registered style, with its description in
  the info tip. On change: save, then `RefreshScoreboardUI()`.
- **SCREEN ANCHOR** picker — the nine anchors. On change: `SaveAndReposition()`.
- **X / Y / SCALE** — the *same* three sliders as Advanced, mirrored here so positioning is
  one tab rather than two. They write the same fields. If mirroring turns out to fight the
  search filter, move them here and leave Advanced pointing at this tab; do not duplicate
  the config fields.
- **POPUPS SLIDE UP** toggle.
- **APPLY STYLE DEFAULTS** button — two-click confirm, the same pattern as
  `OnResetClicked` (`:834`), because it overwrites the user's numbers.
- **Feature support.** Each style declares what it has. Rows in Advanced for a section the
  active style does not have (e.g. the league strip under `minimal`) call
  `row.SetEnabled(false)` and say which styles use them. **Disable, never hide, and never
  clear the stored value** — switching back restores it. `MakeToggleRow` already takes an
  `enabled` parameter; the other row helpers need the same treatment.

The row helpers (`MakeToggleRow`, `MakeSliderRow`, `MakeTextRow`, `MakePickerRow`,
`MakeColorRow`) all call `MarkSearchable` internally, so a tab built from them gets the
SEARCH box for free. Use them; do not hand-roll rows. Finish with
`GameUI.SpaceSectionRows(container)`, as `EnsureTabBuilt` does.

---

## Stage 6 — persistence and presets

- `styleId`, `scorebugAnchor` and the popup-direction toggle go on `ScoreboardConfig` with
  `classic` / `TopCenter` / false defaults.
- Add `styleId` and `scorebugAnchor` to **`SizePreset`** too — a size preset is exactly the
  right place to carry "this is the Center Clock look at this position and scale" — then
  wire them into `ApplySizePreset` (`ScoreboardConfig.cs:623`) and `ToSizePreset` (`:680`).
- Add them to the preset **parser** (`ParseSizePresets`, `PresetParsing.cs:169`) **and** the
  **writer** (`:483–542`). A pack without the keys must load as `classic` / `TopCenter`.
- Bump `PresetsConfig.CurrentFormatVersion` to `3` and handle version-2 packs by defaulting
  both.
- Because applying a size preset can now change the style, that path must take the full
  rebuild, not the light apply.
- Check the preset-pack export (`ScoreboardUIManager.Export.cs`) carries the new fields.
- Presets are one flat list rendered grouped by pack — any list work here steps within a
  group, never `index ± 1`. (See the `preset-list-indices` note.)

---

## Stage 7 — docs

Update `README.md`: a **Styles** bullet in Features listing the eight with one line each,
and a note that the scorebug can be anchored to any of nine screen positions. Mention that
`classic` is the default and that upgrading changes nothing.

---

## Verification checklist

Build with `dotnet build` (needs `libs/` populated from a Puck **beta** install — see
README). Then, in game:

- [ ] Fresh config → classic style, identical to the current release.
- [ ] An existing `CustomScoreboard.json` from before the change loads and renders identically.
- [ ] An old preset pack (format 2) imports and applies.
- [ ] A pack exported after the change re-imports with style and anchor intact.
- [ ] `enableCompactLayout: true` in an old config comes back as the stacked style.
- [ ] Each style in the registry: goal animation, win animation, OT, shootout mode, stat popup,
      lineup popup, scoring summary, period summary, end-of-game summary — all land on the bug,
      none overhang, none render off-screen.
- [ ] All nine anchors at scale 0.3 and at scale 3.0 — the bug stays on screen and grows away
      from its anchored edge.
- [ ] Bottom anchors: popups slide up, not off the bottom.
- [ ] Every slider still moves what its label says, on every style; rows a style cannot use
      are visibly disabled rather than silently inert.
- [ ] SEARCH finds rows on the new tab.
- [ ] RESET TO DEFAULTS returns to classic / TopCenter.
- [ ] TRL sync still pushes colours, names and minimap numbers, and still only when its
      one toggle is on.
- [ ] Debug logs off by default; no per-frame logging added.

## Do not

- Do not add a hotkey for anything. The scorebug deliberately has no panel hotkey — its
  siblings claim the function keys. (See the `ponce-mod-hotkeys` note.)
- Do not restyle the config panel. It is built from the game's own UI components via
  `src/GameUI.cs`, the way PlayerQoL does it, so it matches the game's SETTINGS window.
  No custom theme, no design system.
- Do not touch the TRL integration's opt-in behaviour.
- Do not rename or delete existing config keys.
- Do not ship anyone else's logos or broadcast artwork.
