# DynamicScoreBug

A custom broadcast-style scoreboard mod for [Puck](https://store.steampowered.com/app/2660980/Puck/). Replaces the default in-game scorebug with a configurable scoreboard that supports team logos, custom colors, goal/win animations, period and game summaries, save-percentage popups, shootout tracking, three-stars, and integration with [ToasterReskinLoader](https://github.com/) for shared team-color theming.

## Features

- **Broadcast scorebug** — score, period, time, team logos, league logo, customizable colors and gradients.
- **Goal animations** — team-color goal overlay, hat-trick detection, OT win animation, shutout/regular-win banner.
- **Popups** — shot speed (per team), save % (per team or both), lineup, scoring summary, period summary, end-of-game summary with player stats.
- **Shootout support** — separate scoreboard mode with shooter order, hits/misses tracking, win banner.
- **Three stars** — listens for native and oomtm450_stats announcements.
- **Settings UI** — in-game config panel, opened from the **SCOREBUG** button in the pause or main menu. General, Presets, Advanced and Tests tabs with a search box; live hot-reload of colors/logos. Built from the game's own UI (window, tabs, settings rows, buttons, tables and tooltips), the same way PlayerQoL builds its panel, so it looks like the game's MATCH HISTORY and SETTINGS windows.
- **Preset system** — share JSON preset packs of team configs; export/import via the UI.
- **TRL sync** — when ToasterReskinLoader is installed, the scorebug can push its team colors, team names and minimap player-number colors through to TRL (sticks, helmets, jerseys, minimap icons, announcements). **Both switches default to off**, and upgrading from an older build switches them off once — they used to default on, which was never a deliberate choice, so the sync is always something you opt into. They are a one-way push: while one is on the scorebug overwrites those values inside TRL, and switching it off stops pushing rather than restoring what TRL had before. Use TRL's own menu to set those back. See [`src/Integration/README.md`](src/Integration/README.md) for why there is no restore.
- **External Stats mod integration** — when `oomtm450_stats` is installed, the advanced summary panel surfaces hits, passes, takeaways, plus/minus, time on ice, save details. Without it, shots on goal, saves and save % come from the game's own player stats.

## Building

This project references the game's compiled assemblies (Unity engine modules, `Puck.dll`, `Puck.Core.dll`, `Puck.UI.dll`, etc.) which are **not** redistributed in this repo. You need a local Puck installation to build, **on the Steam `beta` branch** — this branch of the mod is written against the beta's API and does not compile against the current public build.

1. Install [.NET SDK 9](https://dotnet.microsoft.com/download).
2. Clone this repo.
3. Copy the contents of your Puck Managed folder into `libs/`:
   ```
   "C:\Program Files (x86)\Steam\steamapps\common\Puck\Puck_Data\Managed\*"  →  libs\
   ```
   On Windows PowerShell:
   ```powershell
   New-Item -ItemType Directory libs -Force
   Copy-Item "C:\Program Files (x86)\Steam\steamapps\common\Puck\Puck_Data\Managed\*" libs\ -Force
   ```
4. Build:
   ```
   dotnet build
   ```
   The output DLL is written directly into `Plugins\ScoreBug\` inside your Puck install. If your install lives elsewhere, pass the folder (with a trailing slash):
   ```
   dotnet build -p:PuckPluginDir="D:\Games\Puck\Plugins\ScoreBug\\"
   ```
   To build into a game-version folder (see below), add `-p:GameVersion=<number>`, which writes to `Plugins\ScoreBug\B<number>\`.

### Game-version folders

The beta looks inside a mod's folder for sub-folders named `B<number>` and loads the DLL from the newest one that is not newer than the running game; with no such folder it loads the DLL from the mod folder itself. The number is the first part of the game's version (the part before the first dot).

A mod is only treated as built for the running game when a `B<number>` folder matches that version exactly. Otherwise the Mods menu refuses to enable it until you confirm the "enable anyway" prompt, once per game version. So either:

- put `Scoreboard.dll` (with `CustomScoreboard.json`, `ScoreboardPresets.json` and `scorebuglogos\`) in `Plugins\ScoreBug\B<game version>\`, or
- keep everything directly in `Plugins\ScoreBug\` and accept the prompt.

The mod finds its shipped files in either place. Keep only one `.dll` in the folder the game loads from — it loads the first one it finds.

## Installing for users (no build needed)

1. Grab `Scoreboard.dll` from a [Releases](../../releases) build (when published).
2. Drop it into `<Puck install>\Plugins\ScoreBug\` (or a `B<game version>` sub-folder of it, see [Game-version folders](#game-version-folders)), then enable it in the game's Mods menu.
3. Drop `CustomScoreboard.json` and `ScoreboardPresets.json` into `<Puck install>\config\ModHub\Scoreboard\` (or let the mod create them on first run).
4. Optional: copy `scorebuglogos\*.png` into `<Puck install>\config\ModHub\Scoreboard\scorebuglogos\` for default team logos.
5. Optional: install [ToasterReskinLoader](https://github.com/) for synced equipment colors.
6. Optional: install `oomtm450_stats` for advanced player-stat columns.

## Configuration

Two JSON files live in `<Puck install>\config\ModHub\Scoreboard\`:

- **`CustomScoreboard.json`** — main config (team names, colors, layout, animations, fonts, popups).
- **`ScoreboardPresets.json`** — saved team/size presets you can apply from the UI.

Both auto-migrate from older locations and reload at runtime. The in-game settings UI (the `SCOREBUG` button in the pause or main menu) provides a friendlier editor.

Notes on hand-editing `ScoreboardPresets.json` (or a workshop pack's copy):

- Numbers use a `.` decimal point regardless of your system locale. Files written by older builds on comma-decimal locales (`1,68`) still load.
- Any field you leave out falls back to its default, so a partial preset is fine.
- `leagueLogoOffsetX` / `leagueLogoOffsetY` nudge the league logo from the centre of its section (0,0 = centred). Files without `"formatVersion": 2` are treated as pre-anchoring and their league logo offsets are ignored, since they held an absolute position under the old layout. Export a pack from the UI to get a file in the current format.

## Chat commands

While in a game:

| Command | Effect |
|---|---|
| `/shotspeed` | Test shot-speed popup |
| `/shotspeedb` / `/shotspeedr` | Show last blue / red shot speed |
| `/save%` | Show goalie save % for both teams |
| `/save%b` / `/save%r` | Save % for one team |
| `/lineup` | Test lineup popup |
| `/summarys` | Test scoring summary |
| `/summaryp` | Test period summary |
| `/summaryg` | Test end-of-game summary |

These are intercepted client-side and never sent to chat.

## Project layout

```
src/
  Client.Entry*.cs              — IPuckMod entry, Harmony patches, chat command intercept
  CustomBroadcastScoreboard*.cs — main scoreboard MonoBehaviour (UI creation, events, animations,
                                  popups, summaries, shootout, stats integration)
  ScoreboardConfig.cs           — config schema and path resolution
  ScoreboardUIManager*.cs       — in-game settings UI (tabs, controls, presets, search, export)
  GameUI.cs                     — the game's own UI controls (Window, TabView, settings rows, UniversalButton,
                                  Table, InfoTip) for the config panel, ported from PlayerQoL's UI.GameKit.cs
  ScorebugMenuButton.cs         — the SCOREBUG button in the main and pause menus
  ScorebugInputView.cs          — registers the config panel with the game's UI so it gets the cursor and Esc
  GameAccess.cs                 — the one place the mod looks up the game's managers, players and state
  Integration/
    ToasterReskinLoaderColorSync.cs  — reflection-based bridge to TRL (colors, names, minimap numbers)
    ToasterReskinLoaderPresetSync.cs — links team presets to TRL presets
```

## Status

This branch targets the Puck **beta** Steam branch. The beta split the game into `Puck`, `Puck.Core` and `Puck.UI` assemblies, replaced the string-keyed events with typed ones, moved player lookups to `PlayerRegistry`, and rebuilt the UI on registered views; the mod was ported to all of that. It compiles against the beta assemblies but the port has not yet been played through in-game, so treat it as a first pass.

## License

See [LICENSE](LICENSE).
