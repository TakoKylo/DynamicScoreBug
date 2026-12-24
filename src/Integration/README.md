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

One config toggle gates it (General tab), and it **defaults to off**. `syncTeamColorsToTRL` covers
team colours, team names **and** minimap player-number colours. All three sit inside the one gate
because they overwrite the same kind of persisted profile state — TRL reads an empty name as "use the
default", so a pushed name replaces whatever the user set in TRL's own menu — and splitting them
across two switches only ever produced a switch that looked like it governed the sync and did not.

`enableMinimapColors` is the second switch's leftover field. Nothing reads it past the v12 config
migration, which folds it in: the merged switch **follows `syncTeamColorsToTRL`**, because the
minimap flag was never a real choice: it defaulted on while being a no-op, and the v3 migration then
forced it off in every config that passed through. A config that pushed minimap numbers and nothing else is the one
case that loses its setting — one switch cannot honour it without also overwriting the colours and
names that config left alone — so it migrates off, with a log line saying so.

While the toggle is on, the scorebug **owns** those values in TRL. Switching it off stops the push
**and releases**: `ReleaseTeamColors` sets TRL's `blueTeamColorEnabled` / `redTeamColorEnabled` back
to false, the state TRL ships with, so it draws its own colours and minimap icons again. That is the
flags, not the values — the hexes the scorebug wrote stay in TRL's profile, inert, and minimap
player-number colours stay as pushed because TRL has no flag for those to go back to.

Restoring the *values* was built and then removed, because every version of it could hand back values
the user never chose:

- The snapshot only lives in memory, while TRL writes the pushed values to disk on its own schedule
  (`SaveProfile` / `Settings.Save`, from dozens of call sites — including a preset apply this mod
  itself triggers). From the second session on it would "restore" the scorebug's own colours as if
  they were TRL's.
- TRL replaces `currentProfile` and `Settings.Current` wholesale on load, on Reload and on
  Reset-to-defaults, so a snapshot can be written back into a different object — in the worst case
  stamping stale values over a reset the user just confirmed.
- A snapshot goes stale the moment the user edits those values in TRL's own menu while the sync is
  on, and TRL saves on every keystroke.

A restore that lies is worse than no restore. So off releases the flags, which TRL has a documented
default for, and leaves the values alone, which it does not — and the toggle defaults to off, so the
scorebug never touches a neighbouring mod's settings until it is asked to.

Only the **on → off transition** releases, tracked by `_trlSyncWasOn`. Releasing on every apply while
the sync is off would pin TRL's flags down from the outside, so the user could never switch its
custom colours on in TRL's own menu. A null `_trlSyncWasOn` does not count as "was on" either: a
config that *loads* with the sync off pushed nothing this session, and reaching into a neighbouring
mod on startup because of a flag in a file is the one thing this integration will not do. The stuck
case that leaves — sync already off, values already pushed, no transition to catch — is what the
**GIVE COLORS BACK TO TRL** button on the General tab is for.

Call sites: `CustomBroadcastScoreboard.SyncToToasterReskinLoader`, reached from
`CreateCustomScoreboard` (on build, which is also how RESET TO DEFAULTS arrives) and
`ApplyConfigChanges` (on edits). The release lives there rather than in the toggle's change handler
because RESET TO DEFAULTS swaps in a whole fresh config and never touches that handler. TRL has no separate "minimap player colour" — it tints minimap icons with the team
colour — so the scorebug's legacy `blueMinimapPlayerColorHex` / `redMinimapPlayerColorHex` fields
are kept for file compatibility but are not shown in the UI or pushed anywhere.

## ToasterReskinLoaderPresetSync.cs

Bridges Scorebug team presets to TRL's preset system (`ToasterReskinLoader.presets.*`,
TRL builds from 2026-05-31 on). A team preset can name a TRL preset; applying the team preset to
a side applies that TRL preset to the same side via `PresetApplier.Apply(Preset, PresetTeam)`.
When the preset API is absent the TRL picker on preset rows is hidden and apply is a no-op.

Keep field names in step with the TRL source at https://github.com/ckhawks/ToastersReskinLoader.
