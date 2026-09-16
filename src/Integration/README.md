# ToasterReskinLoader integration

The scorebug talks to ToasterReskinLoader (TRL) entirely through reflection. There is no
compile-time reference, so the mod builds and runs with TRL absent, and a TRL build that has
moved or renamed a field degrades to a logged no-op instead of an exception.

## ToasterReskinLoaderColorSync.cs

| Method | Writes | Where in TRL |
|---|---|---|
| `SyncTeamColors(blueHex, redHex)` | `blueTeamColor`, `redTeamColor`, and switches `blueTeamColorEnabled` / `redTeamColorEnabled` on | `ReskinProfileManager.currentProfile` |
| `SyncTeamNames(blue, red)` | `blueTeamName`, `redTeamName` (goal announcements, team select) | `ReskinProfileManager.currentProfile` |
| `SyncMinimapNumberColors(blue, red, blueFallback, redFallback)` | `blueMinimapNumberColor`, `redMinimapNumberColor` | `ToasterReskinLoader.core.Settings.Current` (TRL 2.4+), and the profile on older builds |

The enable flags are not optional. TRL gates team colours behind per-team flags that default to
`false` (`swappers/TeamColorSwapper.IsEnabled`), so without setting them the pushed colours would be
invisible and the feature would look broken.

After each write TRL is asked to repaint through the `internal static`
`ToasterReskinLoaderAPI.NotifyTeamColorsChanged()` / `NotifyMinimapSettingsChanged()`, falling
back to `TeamColorSwapper.RefreshAll()` / `MinimapSwapper.RefreshAll()`.

## This is a one-way push, on purpose

Two config toggles gate it (General tab), and **both default to off**:

- `syncTeamColorsToTRL` — colours **and** names. Names are inside this gate because they overwrite
  the same kind of persisted profile state; TRL reads an empty name as "use the default", so a
  pushed name replaces whatever the user set in TRL's own menu.
- `enableMinimapColors` — minimap player-number colours.

While a toggle is on, the scorebug **owns** those values in TRL. Switching it off stops the push; it
does **not** restore what TRL had before. That is deliberate. A snapshot-and-restore was built and
then removed, because every version of it could hand back values the user never chose:

- The snapshot only lives in memory, while TRL writes the pushed values to disk on its own schedule
  (`SaveProfile` / `Settings.Save`, from dozens of call sites — including a preset apply this mod
  itself triggers). From the second session on it would "restore" the scorebug's own colours as if
  they were TRL's.
- TRL replaces `currentProfile` and `Settings.Current` wholesale on load, on Reload and on
  Reset-to-defaults, so a snapshot can be written back into a different object — in the worst case
  stamping stale values over a reset the user just confirmed.
- A snapshot goes stale the moment the user edits those values in TRL's own menu while the sync is
  on, and TRL saves on every keystroke.

A restore that lies is worse than no restore. Instead the toggles default to off, so the scorebug
never touches a neighbouring mod's settings until it is asked to, and the UI says plainly that off
means "stop pushing", not "put it back".

Call sites: `CustomBroadcastScoreboard.CreateCustomScoreboard` (on build) and `ApplyConfigChanges`
(on edits). TRL has no separate "minimap player colour" — it tints minimap icons with the team
colour — so the scorebug's legacy `blueMinimapPlayerColorHex` / `redMinimapPlayerColorHex` fields
are kept for file compatibility but are not shown in the UI or pushed anywhere.

## ToasterReskinLoaderPresetSync.cs

Bridges Scorebug team presets to TRL's preset system (`ToasterReskinLoader.presets.*`,
TRL builds from 2026-05-31 on). A team preset can name a TRL preset; applying the team preset to
a side applies that TRL preset to the same side via `PresetApplier.Apply(Preset, PresetTeam)`.
When the preset API is absent the TRL picker on preset rows is hidden and apply is a no-op.

Keep field names in step with the TRL source at https://github.com/ckhawks/ToastersReskinLoader.
