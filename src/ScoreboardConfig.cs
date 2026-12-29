using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CustomScoreboard
{
    /// <summary>
    /// Centralized config path helper for Scoreboard - handles ModHub migration
    /// </summary>
    public static class ScoreboardPaths
    {
        private static string _gameRoot;
        private static string _configDir;
        private static bool _initialized = false;

        public static string GameRoot
        {
            get
            {
                EnsureInitialized();
                return _gameRoot;
            }
        }

        /// <summary>
        /// Returns config/ModHub/Scoreboard path (new location)
        /// </summary>
        public static string ConfigDir
        {
            get
            {
                EnsureInitialized();
                return _configDir;
            }
        }

        public static string LogosDir => Path.Combine(ConfigDir, "scorebuglogos");
        public static string PresetPacksDir => Path.Combine(ConfigDir, "PresetPacks");
        public static string ConfigPath => Path.Combine(ConfigDir, "CustomScoreboard.json");
        public static string PresetsPath => Path.Combine(ConfigDir, "ScoreboardPresets.json");

        /// <summary>
        /// Where meme mode's keyed clips live. Filled on first run from the ones beside the DLL,
        /// if the build had any; tools/build-memeclips.ps1 is what makes them, turning a
        /// green-screen video into WebM files the mod can play. An empty folder is a perfectly good state: the
        /// bounce runs on its own and the clip half quietly does nothing. See MemeClipPlayer.
        /// </summary>
        public static string MemeClipsDir => Path.Combine(ConfigDir, "memeclips");

        // ---- where the mod is installed ----
        //
        // The game loads a mod's DLL either from the mod folder itself or from a per-game-version
        // sub-folder of it named B<number> (it picks the newest one that is not newer than the
        // game). The files that ship with the mod (default config, default presets, logos) can
        // therefore sit next to the DLL or one level up, and both are checked.

        private static string _dllDir;
        private static string _modRoot;

        /// <summary>The folder the mod's DLL was loaded from.</summary>
        public static string DllDir
        {
            get
            {
                if (_dllDir == null)
                {
                    try { _dllDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ""; }
                    catch { _dllDir = ""; }
                }
                return _dllDir;
            }
        }

        /// <summary>The mod's own folder: the DLL folder, or its parent when that is a B&lt;number&gt; version folder.</summary>
        public static string ModRoot
        {
            get
            {
                if (_modRoot == null)
                {
                    string dir = DllDir;
                    string root = dir;
                    try
                    {
                        if (dir.Length > 0 && IsVersionDir(dir)) root = Path.GetDirectoryName(dir) ?? dir;
                    }
                    catch { root = dir; }
                    _modRoot = root;
                }
                return _modRoot;
            }
        }

        /// <summary>True for a game-version content folder such as "B205".</summary>
        public static bool IsVersionDir(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (name.Length < 2 || (name[0] != 'B' && name[0] != 'b')) return false;
            return ushort.TryParse(name.Substring(1), out _);
        }

        /// <summary>
        /// Full path of a file or folder shipped with the mod, looked for next to the DLL first
        /// and then in the mod's own folder. Returns null when it is in neither.
        /// </summary>
        public static string FindShipped(string relativePath)
        {
            foreach (string dir in new[] { DllDir, ModRoot })
            {
                if (string.IsNullOrEmpty(dir)) continue;
                string candidate = Path.Combine(dir, relativePath);
                if (File.Exists(candidate) || Directory.Exists(candidate)) return candidate;
            }
            return null;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;

            // Set initialized FIRST to prevent re-entry from property getters
            _initialized = true;

            try
            {
                _gameRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string configRoot = Path.Combine(_gameRoot, "config");
                string modHubDir = Path.Combine(configRoot, "ModHub");
                _configDir = Path.Combine(modHubDir, "Scoreboard");

                // Migrate from old location (config/Scoreboard) if needed
                string legacyDir = Path.Combine(configRoot, "Scoreboard");
                string legacyMigratedDir = legacyDir + "_migrated";

                if (Directory.Exists(legacyDir) && !Directory.Exists(legacyMigratedDir))
                {
                    try
                    {
                        Directory.CreateDirectory(modHubDir);

                        // Copy all contents to new location (don't move, so we can mark as migrated)
                        CopyDirectory(legacyDir, _configDir);
                        Debug.Log($"[Scoreboard] Copied config folder from {legacyDir} to {_configDir}");

                        // Rename old folder to mark as migrated
                        try
                        {
                            Directory.Move(legacyDir, legacyMigratedDir);
                            Debug.Log($"[Scoreboard] Renamed old folder to {legacyMigratedDir}");
                        }
                        catch (Exception renameEx)
                        {
                            Debug.LogWarning($"[Scoreboard] Could not rename old folder: {renameEx.Message}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[Scoreboard] Failed to migrate config folder: {ex.Message}");
                    }
                }

                // Ensure directories exist - use local paths to avoid property re-entry
                Directory.CreateDirectory(_configDir);
                Directory.CreateDirectory(Path.Combine(_configDir, "scorebuglogos"));
                Directory.CreateDirectory(Path.Combine(_configDir, "Stats"));
                Directory.CreateDirectory(Path.Combine(_configDir, "PresetPacks"));
                Directory.CreateDirectory(Path.Combine(_configDir, "memeclips"));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Scoreboard] Failed to initialize paths: {ex.Message}");
                _initialized = false; // Allow retry on failure
            }
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);

            foreach (var file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                string destSubDir = Path.Combine(destDir, Path.GetFileName(dir));
                CopyDirectory(dir, destSubDir);
            }
        }

        /// <summary>
        /// Get old config locations for migration checking
        /// </summary>
        public static string[] GetLegacyLogosLocations()
        {
            EnsureInitialized();
            return new[]
            {
                Path.Combine(_gameRoot, "scorebuglogos"),
                Path.Combine(_gameRoot, "Plugins", "Scoreboard", "scorebuglogos"),
                Path.Combine(_gameRoot, "config", "scorebuglogos"),
                Path.Combine(_gameRoot, "config", "Scoreboard", "scorebuglogos")
            };
        }
    }

    [Serializable]
    public class TeamPreset
    {
        public string presetName = "BLU";
        public string packName = ""; // Workshop pack name, empty for built-in presets
        public string teamName = "BLU";
        public string teamAbbreviation = ""; // What the scorebug writes instead of the name. Empty = made from the name.
        public string teamColorHex = "#00205b";
        public string teamTextColorHex = "#FFFFFF";
        public string borderColorHex = "#FFFFFF";
        public string gradientLeftColorHex = "#FFFFFF";
        public string gradientRightColorHex = "#000000";
        public string logoFile = "leaguelogo.png";
        public float logoWidth = UI.ScorebugStyle.RecommendedTeamLogoSize;
        public float logoHeight = UI.ScorebugStyle.RecommendedTeamLogoSize;
        public float logoOffsetX = 0f;
        public float logoOffsetY = 0f;
        public string minimapPlayerColorHex = ""; // Legacy, no longer editable: ToasterReskinLoader tints minimap icons with the team colour itself.
        public string minimapNumberColorHex = ""; // If empty, uses teamTextColorHex
        public string trlPresetName = ""; // Optional: name of a ToasterReskinLoader preset to apply (to this side) when this team preset is applied. Empty = don't touch TRL.

        public TeamPreset Clone()
        {
            return (TeamPreset)MemberwiseClone();
        }
    }

    [Serializable]
    public class SizePreset
    {
        public string presetName = "Default";
        public string packName = ""; // Workshop pack name, empty for built-in presets

        // The scorebug layout and the screen corner this preset was laid out for. A size preset is
        // exactly the right place to carry "this is the Center Clock look, at this position and
        // scale". A pack from before these keys existed loads as the classic bar at the top
        // centre, which is what it was built for.
        public string styleId = "classic";
        public string scorebugAnchor = "TopCenter";
        // FLIP LAYOUT is part of what a layout is, so it travels with the style. Missing from a
        // pack written before format 9, which means not flipped.
        public bool flipLayout = false;

        // Scoreboard positioning. X and Y are WHERE the scorebug sits, as a percentage of the
        // screen - 0 against one edge, 50 centred, 100 against the other - not an offset from
        // scorebugAnchor, which is only the preset the position was picked from. A pack written
        // before format 6 did hold an offset, and is labelled with the shape it holds on load
        // ("pixels" below format 5, "percent" at it), so the first reposition on the player's own
        // display converts it without moving anything. See ScorebugAnchorLayout.
        public string scorebugPositionUnits = UI.ScorebugAnchorLayout.Screen;
        public float scoreboardX = 50f;
        public float scoreboardY = 0f;
        public float scoreboardScale = 1.5f;

        // League logo file, nudge and size. The logo is anchored to the centre of the league
        // logo section; the offsets move it from there (0,0 = centred).
        public string leagueLogoFile = "NHL.png";
        public float leagueLogoOffsetX = 0f;
        public float leagueLogoOffsetY = 0f;
        public float leagueLogoWidth = 50f;
        public float leagueLogoHeight = 50f;

        // Popup positioning
        public float lineupPopupOffsetY = 80f;
        public float lineupPopupOffsetX = 269f;
        public float blueStatPopupOffsetX = 45f;
        public float redStatPopupOffsetX = 650f;
        public float statPopupOffsetY = 70f;

        // Scoring summary popup positioning
        public float scoringSummaryX = 269f;
        public float scoringSummaryY = 70f;
        public float scoringSummaryScale = 1f;

        // Period summary popup positioning
        public float periodSummaryX = 269f;
        public float periodSummaryY = 90f;
        public float periodSummaryScale = 1f;

        // Goal overlay positioning and size
        public float goalOverlayOffsetX = 350f;
        public float goalOverlayWidth = 741f;
        public float goalOverlayHeight = 42f;

        // Animation logo overlay settings
        public float animationLogoWidth = 500f;
        public float animationLogoHeight = 500f;

        // Section sizes and colors
        public float leagueLogoSectionWidth = 20f;
        public string leagueLogoSectionColorHex = "#262626";
        public string leagueLogoSectionBorderColorHex = "#1A1A1A";
        public float periodBoxWidth = 80f;
        public string periodBoxColorHex = "#1A1A1A";
        public string periodBoxBorderColorHex = "#0D0D0D";
        public string periodTextColorHex = "#FFFFFF";
        public float timeBoxWidth = 120f;
        public string timeBoxColorHex = "#4D4D4D";
        public string timeBoxBorderColorHex = "#333333";
        public string timeTextColorHex = "#FFFFFF";

        // Popup animation settings - individual distances for each popup type
        public float statPopupSlideDistance = 18f;
        public float lineupPopupSlideDistance = 66f;
        public float scoringSummarySlideDistance = 60f;
        public float periodSummarySlideDistance = 66f;

        // Popup size settings - individual width/height for each popup type
        public float statPopupWidth = 80f;
        public float statPopupHeight = 20f;
        public float lineupPopupWidth = 740f;
        public float lineupPopupHeight = 40f;
        public float scoringSummaryWidth = 740f;
        public float scoringSummaryHeight = 20f;
        public float periodSummaryWidth = 740f;
        public float periodSummaryHeight = 40f;

        // Game summary popup positioning and size
        public float gameSummaryOffsetX = 940f;
        public float gameSummaryOffsetY = 100f;
        public float gameSummarySlideDistance = 160f;
        public float gameSummaryWidth = 800f;
        public float gameSummaryHeight = ScoreboardConfig.DefaultGameSummaryHeight;

        public SizePreset Clone()
        {
            return (SizePreset)MemberwiseClone();
        }
    }

    [Serializable]
    public class PresetsConfig
    {
        /// <summary>
        /// Bumped when the meaning of a stored field changes. 2 = league logo offsets are deltas
        /// from the anchored logo position (files without the key stored the old absolute
        /// position, which the parser zeroes so old packs keep rendering exactly as before).
        /// 3 = size presets carry a scorebug style and screen anchor; a version-2 pack has
        /// neither, and loads as the classic bar at the top centre, which is what it was made for.
        /// 5 = a size preset's X and Y are a percentage of the screen rather than panel units.
        /// 6 = they are the position itself rather than an offset from the anchor.
        /// 9 = size presets carry FLIP LAYOUT, an empty logo file means no logo, and the shipped
        /// presets changed - see ScoreboardUIManager.UpgradeShippedPresets.
        /// </summary>
        public const int CurrentFormatVersion = 9;

        public int formatVersion = CurrentFormatVersion;
        public List<TeamPreset> teamPresets = new List<TeamPreset>();
        public List<SizePreset> sizePresets = new List<SizePreset>();
    }

    [Serializable]
    public class ScoreboardConfig
    {
        /// <summary>
        /// Schema version of the on-disk file. Files written before the key existed load as 0 and
        /// run through <see cref="Migrate"/>. 2 = league logo offsets are deltas from the anchored
        /// logo position rather than the pre-anchoring absolute coordinates. 4 = the scorebug has
        /// a style and a screen anchor, and enableCompactLayout became the stacked style.
        /// 7 = scoreboardX/Y are a percentage of the screen rather than panel units. 8 = they are
        /// the position itself rather than an offset from scorebugAnchor, which is now only a
        /// set of preset positions the panel can write into them. 11 = meme mode exists; nothing
        /// to convert, the keys simply appear. 12 = the two ToasterReskinLoader pushes became one
        /// switch, so enableMinimapColors folds into syncTeamColorsToTRL.
        /// </summary>
        public const int CurrentVersion = 13;
        // Zero on purpose, and only correct for a PARSED file: JsonUtility runs field
        // initializers before it fills the object, so a config written before this key existed
        // comes out as 0 and gets migrated. Build a config in code and you want CurrentVersion
        // instead - see CreateDefault, which every "fresh config" path goes through.
        public int configVersion = 0;

        // Debug settings
        public bool enableDebugLogs = false; // Toggle debug logging on/off (default off)

        // Scoreboard settings
        public bool enableCustomScoreboard = true;
        public bool enableAnimations = true; // Controls all popups and animations (goal, win, stat popups, etc)
        public bool enablePopups = true; // Controls all popup overlays (goal, game summary, etc)
        public bool hundredthsInFinalMinute = true; // Clock reads ss.hh instead of mm:ss in its last minute
        // ToasterReskinLoader sync. ONE switch - syncTeamColorsToTRL - covering team colours, team
        // names AND minimap number colours, because they are one decision: either the scorebug owns
        // what ToasterReskinLoader draws, or it leaves it alone. Splitting them only ever produced
        // a switch that did not govern everything the scorebug writes. Defaults to OFF,
        // deliberately: switching it on lets the scorebug overwrite settings inside ANOTHER mod's
        // config, and there is no honest way to put the previous values back afterwards (see
        // ToasterReskinLoaderColorSync's remarks for why every attempted restore could hand back
        // values the user never chose). Overwriting a neighbouring mod's settings has to be asked
        // for, not assumed.
        public bool syncTeamColorsToTRL = false; // Overwrite TRL's team colours, names and minimap numbers
        // Legacy: the minimap push used to be a second switch. Nothing reads this past the v12
        // migration, which folds it into syncTeamColorsToTRL - but the field has to stay, because
        // JsonUtility can only hand that migration a value it has somewhere to park. Read
        // syncTeamColorsToTRL instead; this one does not decide anything any more.
        public bool enableMinimapColors = false;
        // Superseded by styleId = "stacked", which is the layout this flag described and never
        // implemented. Kept so older config files still load, and migrated in Migrate; nothing
        // reads it any more, and nothing should start to.
        public bool enableCompactLayout = false; // Compact layout: teams stacked vertically, period/time on right, league logo on left

        // ---- scorebug style and placement ----
        //
        // styleId picks the layout (see ScorebugStyleRegistry); an id this build does not know
        // falls back to classic rather than leaving the user with no scorebug. scorebugAnchor is
        // one of the nine screen positions in ScorebugAnchorLayout, and X/Y offset the bug from
        // whichever one is chosen.
        public string styleId = "classic";
        public string scorebugAnchor = "TopCenter";
        // Draws the layout the other way round: the clock, the league strip and the shots change
        // ends, and popups that leave by the side change sides with them. The teams, the score
        // and every piece of text stay as they are, so blue is still on the left - see
        // ScorebugStyle.Flipped. Nothing on a style that is the same both ways.
        public bool flipLayout = false;
        // Forces popups out of the top of the scorebug instead of the bottom. Bottom anchors do
        // this anyway (sliding down would take the popup off the screen); this is the override for
        // anyone who wants it at the other anchors too.
        public bool popupsSlideUp = false;

        // Sends popups out of the SIDE of the scorebug instead of the top or bottom, on the styles
        // tall enough to have a side worth using - Stacked and Hoops. Off everywhere else and off
        // by default, so nothing moves on upgrade; each style decides which of its popups it has
        // room for, through ScorebugStyle.ApplyPopupExits. Stacked sends everything out past its
        // clock; Hoops gives the two stat popups an end of the slab each and leaves its cards, which
        // are one card for both teams, going the way they always have.
        public bool popupsExitSide = false;

        // ---- the Ruleset mod ----
        //
        // oomtm450's Ruleset calls offsides, icings and penalties on the servers that run it.
        // These say what the scorebug shows of that; without the mod on the server none of them
        // does anything. See CustomBroadcastScoreboard.Notices.

        /// <summary>Show the calls in the strip under the scorebug.</summary>
        public bool showRulesetCalls = true;

        /// <summary>And the ones the referee has only an arm up for, until they are settled.</summary>
        public bool showDelayedCalls = true;

        /// <summary>Show who is serving a penalty and for how much longer.</summary>
        public bool showPenaltyClocks = true;

        /// <summary>
        /// Hide Ruleset's own list of the same penalties at the bottom of the screen. Off: it is
        /// another mod's, so it only goes when asked for.
        /// </summary>
        public bool hideRulesetPenaltyLabels = false;

        // ---- meme mode ----
        //
        // The scorebug stops sitting where scoreboardX/Y put it and drifts around the screen like
        // the DVD screensaver, bouncing off the edges. On a corner hit a keyed clip plays over the
        // HUD. Entirely client-side and entirely cosmetic: nothing here is sent anywhere, and the
        // scorebug keeps reading the same score it always did while it travels.
        //
        // The stored position is NOT overwritten while this runs - the driver holds its own X and
        // Y and positions the bug directly, so switching meme mode off puts it back on the pixel
        // it was parked on. See MemeMode.
        //
        // enableMemeMode is the switch for everything in this block. The bounce was once all there
        // was, so it is on underneath it by default; every other effect starts off.
        public bool enableMemeMode = false;

        /// <summary>
        /// The travelling itself. Off leaves the bug parked with whichever effects below are on,
        /// for LSD MODE on a scorebug that stays put.
        /// </summary>
        public bool memeBounce = true;

        /// <summary>How it travels: "dvd" or "ball" - see MemeMode.</summary>
        public string memeMovement = UI.MemeMode.MoveDvd;

        /// <summary>A little faster after every bounce, back to normal at a corner.</summary>
        public bool memeSpeedsUp = false;

        /// <summary>Turn the bug's colours round the colour wheel, for ever.</summary>
        public bool memeLsd = false;

        /// <summary>
        /// How quickly, in turns of the wheel a second. The panel stops at 1: the whole bug
        /// cycling faster than that is a flashing light.
        /// </summary>
        public float memeLsdSpeed = 0.25f;

        /// <summary>One of the still colour effects, by the value MemeLook knows it by.</summary>
        public string memeLook = UI.MemeLook.Off;

        /// <summary>A rainbow of ghosts behind the bug while it moves.</summary>
        public bool memeTrail = false;

        /// <summary>Squash against each wall and spring back.</summary>
        public bool memeJelly = false;

        /// <summary>A full turn on every bounce.</summary>
        public bool memeBarrelRoll = false;

        /// <summary>Sway and breathe.</summary>
        public bool memeWobble = false;

        /// <summary>A roll and a shake on every goal.</summary>
        public bool memeGoalParty = false;

        public bool memeUpsideDown = false;
        public bool memeMirror = false;

        /// <summary>
        /// A font to draw the whole scorebug in instead of scorebugFontName, or "ransom" for a
        /// different one on every label. Empty is off.
        /// </summary>
        public string memeFont = UI.MemeText.Off;

        /// <summary>The two scores in Roman numerals.</summary>
        public bool memeRomanNumerals = false;

        /// <summary>Something else in place of GOAL! on the goal banner.</summary>
        public bool memeSillyWords = false;

        /// <summary>
        /// How fast the bug travels, in panel units a second. Converted per axis into a share of
        /// the span it can travel along, so it moves at the same real speed horizontally and
        /// vertically instead of crossing the wider axis quicker - see MemeMode.Tick.
        /// </summary>
        public float memeSpeed = 120f;

        /// <summary>
        /// Re-tint the scorebug a new random colour on every bounce, the way the screensaver does.
        /// Off leaves it in the team colours it is configured with.
        /// </summary>
        public bool memeTintOnBounce = true;

        /// <summary>
        /// How close to a corner still counts as hitting one, in panel units. A true corner needs
        /// both axes to turn on the same frame, which at any honest speed happens roughly never -
        /// that is the whole joke, and it also means a strict reading would make the clips
        /// unreachable. The bug counts a corner when the second axis turns while the first is
        /// still within this much of its own end of the span. 0 is the purist setting: exact
        /// corners only, and good luck.
        /// </summary>
        public float memeCornerTolerance = 40f;

        /// <summary>
        /// Play a keyed clip over the HUD on a corner hit. Off leaves the bounce running on its
        /// own, which is the quiet version of the joke.
        /// </summary>
        public bool memeClipsOnCorner = true;

        /// <summary>
        /// Volume of the clip's own audio, 0 silent to 1 full. The clips are MLG airhorn material,
        /// so this starts well short of full.
        /// </summary>
        public float memeClipVolume = 0.5f;

        /// <summary>
        /// How much of the screen's height a clip fills, 0.1 to 1. The clip keeps its aspect ratio
        /// and is centred, so this is the whole of its size.
        /// </summary>
        public float memeClipScale = 1f;

        /// <summary>
        /// Seconds a clip is allowed to run before it is taken down, whatever its own length. The
        /// clips are cut short already; this is the guard against a hand-added one that is not.
        /// </summary>
        public float memeClipMaxSeconds = 15f;

        /// <summary>
        /// Play a clip on a goal as well as on a corner hit. Off by default: a corner is rare
        /// enough to stay funny, and a goal is not - this is the one that will wear out fastest,
        /// so it is opt-in. Governed by enableMemeMode like everything else in the section.
        /// </summary>
        public bool memeClipsOnGoal = false;

        /// <summary>
        /// Hold the clips off while the puck is live, so they only play at a whistle. Off by
        /// default: a clip covering the net at the wrong moment IS the joke, and anyone who wants
        /// to actually see the game can switch this on.
        /// </summary>
        public bool memeClipsOnlyAtWhistle = false;

        // Where the scorebug IS, as a percentage of the screen: X 0 flush left, 50 centred, 100
        // flush right, and Y the same top to bottom. Not an offset from scorebugAnchor, which is
        // now only a set of preset positions the panel writes into these two - see the header of
        // ScorebugAnchorLayout. A config written before version 8 holds an anchor-relative offset
        // and is marked as such until the first reposition on a laid-out panel can work out what
        // position it was actually drawing at.
        public string scorebugPositionUnits = UI.ScorebugAnchorLayout.Screen;
        public float scoreboardX = 50f;
        public float scoreboardY = 0f;
        public float scoreboardScale = 1.5f;
        public float scoreboardOpacity = 1.0f; // Global opacity for all scoreboard sections (0-1, excludes text)

        // Whether the scorebug is drawn over the chat and over the minimap. Off is under both, and
        // menus and windows are over it either way. Not in presets: it is about what is on this
        // player's screen, not about the look. See ScorebugLayer.
        public bool aboveChat = false;
        public bool aboveMinimap = false;

        // Currently selected size preset name
        public string selectedSizePreset = "Classic PPHL"; // the layout preset the config matches, by name

        // Team colors
        public string blueTeamColorHex = "#00205b";
        public string redTeamColorHex = "#ce1126";

        // Team text colors (for names, scores, shots on scoreboard and goal animation)
        public string blueTeamTextColorHex = "#FFFFFF";
        public string redTeamTextColorHex = "#FFFFFF";

        // A thin outline around every piece of scorebug text, in the opposite tone to the text
        // itself: light around dark glyphs, dark around light ones. It is there for the setups
        // where the text colour and the fill under it land on the same tone - a navy name on a
        // near-black card is unreadable without it - and it widens when it finds them close
        // together. See ScorebugTextOutline for the rule, why it reads the text rather than the
        // backdrop, and why an outline rather than the shadow this started as. On by default;
        // off draws the flat text the mod drew before.
        public bool textContrastOutline = true;

        // How heavy that outline is drawn, as a multiplier on the width the rule picked for each
        // label. 1 is the shipped weight and 0 draws no edge at all, which is the slider's own
        // way of saying off. It scales the three tiers together rather than setting a flat
        // pixel width, so a big score keeps a heavier edge than a small caption wherever the
        // slider is left - a flat width would close up the counters of 8px type long before it
        // was visible on a 32px number.
        public float textOutlineThickness = 1f;

        // Legacy minimap player colours. ToasterReskinLoader colours minimap icons with the team
        // colour itself and has no separate field for these, so they are no longer shown in the
        // UI; kept so older config files and presets still load.
        public string blueMinimapPlayerColorHex = "";
        public string redMinimapPlayerColorHex = "";

        // Minimap number colors (if empty, uses team text colors)
        public string blueMinimapNumberColorHex = "";
        public string redMinimapNumberColorHex = "";

        // Team names, for the banners, the cards and the summaries. Short enough to abbreviate to
        // themselves, so the bar reads the same on the classic layout, which writes them in full,
        // and on the styles that write three letters.
        public string blueTeamName = "BLU";
        public string redTeamName = "RED";

        // What the scorebug writes for each team, so one can be SJS there and Sharks on the
        // banners. Empty is made from the name - see UI.ScorebugStyle.Abbreviation.
        public string blueTeamAbbreviation = "";
        public string redTeamAbbreviation = "";

        // What the win banner says after the winner's name. WIN! goes with a plural one: Sharks WIN!
        public string winBannerWording = "WINS!";

        // The font every piece of scorebug text is drawn in, by the name the OS knows it by.
        // Empty is the game's own UI font, which is what the mod drew in before there was a
        // choice, so a config from an older build looks exactly as it did. A name this machine
        // has no font for falls back to the game font rather than to nothing - see
        // UI.ScorebugFont. The config panel is not affected: it stays in the game's font.
        public string scorebugFontName = "";

        // Logo settings. An empty file name is a side with no logo, which is what the plain
        // presets carry; the two switches turn logos off without forgetting the files, so they
        // hold through whatever preset is applied next. Both close the space up rather than
        // leaving a hole - see ScorebugStyle.ShowsLeagueLogo. The crest behind the goal and win
        // banners has its own switch, showAnimationLogo.
        public bool showTeamLogos = true;
        public bool showLeagueLogo = true;
        public string leagueLogoFile = "PPHL.png";
        public string blueTeamLogoFile = "leaguelogo.png";
        public string redTeamLogoFile = "leaguelogo.png";

        // Individual logo sizes. The panel drives width and height from one LOGO SIZE slider, so
        // they are kept square; both fields stay because a hand-written config or an old preset
        // pack can still set them apart, and a logo is drawn to fit its box either way.
        public float leagueLogoWidth = 50f;
        public float leagueLogoHeight = 50f;
        public float blueLogoWidth = UI.ScorebugStyle.RecommendedTeamLogoSize;
        public float blueLogoHeight = UI.ScorebugStyle.RecommendedTeamLogoSize;
        public float redLogoWidth = UI.ScorebugStyle.RecommendedTeamLogoSize;
        public float redLogoHeight = UI.ScorebugStyle.RecommendedTeamLogoSize;

        // Logo positions (X and Y offsets). Every logo is centred in the room its style gives it
        // and these nudge it from there, so 0,0 means centred. Team logos used to be absolute on
        // the classic bar, which is what the old 93, -37 default was: see the v10 block in
        // Migrate, which converts those once.
        public float leagueLogoOffsetX = 0f;
        public float leagueLogoOffsetY = 0f;
        public float blueLogoOffsetX = 0f;
        public float blueLogoOffsetY = 0f;
        public float redLogoOffsetX = 0f;
        public float redLogoOffsetY = 0f;

        // Off (the default, and how the mod has always drawn): a logo is clipped at the edge of
        // the block it sits in, and a style with a small crest shrinks it to fit that crest. On:
        // neither happens. The logo is drawn at exactly the size the sliders ask for and lifted
        // out to sit over the whole scorebug, so a crest bigger than its block hangs off the bar
        // instead of being cut square - see ScorebugStyle.PlaceTeamLogo, ScorebugMetrics.
        // CustomBroadcastScoreboard.UnclipLogos. It says nothing about the league logo, which is
        // an absolute overlay and so is neither clipped nor shrunk on any style.
        public bool unclippedLogos = false;

        // Border settings
        public float borderWidth = 2f;
        public string blueBorderColorHex = "#FFFFFF";
        public string redBorderColorHex = "#FFFFFF";

        // The gradient across each team's colour. enableGradients is the switch and gradientLook
        // what the colour runs into: "darker", "lighter" and "clear" are worked out from the team
        // colour, so they follow whatever preset is on, and "custom" uses the four colours below.
        // The numbers are percentages. See UI.ScorebugGradient for what each one does.
        public bool enableGradients = false;
        public string gradientLook = UI.GradientChoices.Darker;
        public string gradientDirection = UI.GradientChoices.Inwards;
        public float gradientStrength = 60f;
        public float gradientPosition = 50f;
        public float gradientSoftness = 100f;

        // Primetime's score block is this much darker than the team's colour, and the ends of Fade's
        // plate have this much of them faded away.
        public float scoreBlockShade = 40f;
        public float endFade = 100f;

        // "Left" is where the gradient starts and "right" where it ends, from when that was the only
        // way it ran. The names are in every preset pack, so they stay.
        public string blueGradientLeftColorHex = "#FFFFFF";
        public string blueGradientRightColorHex = "#000000";
        public string redGradientLeftColorHex = "#FFFFFF";
        public string redGradientRightColorHex = "#000000";

        // Section sizes and colors
        public float leagueLogoSectionWidth = 20f;
        public string leagueLogoSectionColorHex = "#262626";
        public string leagueLogoSectionBorderColorHex = "#1A1A1A";
        public float periodBoxWidth = 80f;
        public string periodBoxColorHex = "#1A1A1A";
        public string periodBoxBorderColorHex = "#0D0D0D";
        public string periodTextColorHex = "#FFFFFF";
        public float timeBoxWidth = 120f;
        public string timeBoxColorHex = "#4D4D4D";
        public string timeBoxBorderColorHex = "#333333";
        public string timeTextColorHex = "#FFFFFF";

        // Popup positioning
        public float lineupPopupOffsetY = 80f; // Distance below scoreboard
        public float lineupPopupOffsetX = 276f; // X offset from scoreboard center for lineup popup
        public float blueStatPopupOffsetX = 97f; // X offset from scoreboard center for blue popup
        public float redStatPopupOffsetX = 597f; // X offset from scoreboard center for red popup
        public float statPopupOffsetY = 11f; // Distance below scoreboard for stat popups

        // Scoring summary popup positioning (follows scoreboard with offsets)
        public float scoringSummaryX = 276f; // X offset from scoreboard center
        public float scoringSummaryY = 30f; // Distance below scoreboard
        public float scoringSummaryScale = 1f; // Scale multiplier

        // Period summary popup positioning (follows scoreboard with offsets)
        public float periodSummaryX = 276f; // X offset from scoreboard center
        public float periodSummaryY = 367f; // Distance below scoreboard
        public float periodSummaryScale = 1f; // Scale multiplier

        // Goal overlay positioning and size
        public float goalOverlayOffsetX = 355f; // X offset from center position
        public float goalOverlayWidth = 741f; // Goal animation width
        public float goalOverlayHeight = 42f; // Goal animation height

        // Animation logo overlay settings
        public float animationLogoOpacity = 0.8f; // Opacity of team logo behind goal/win animations (0-1)
        public float animationLogoWidth = 500f; // Width of team logo behind animations
        public float animationLogoHeight = 500f; // Height of team logo behind animations
        public bool showAnimationLogo = true; // Whether to show team logo behind animations

        // Popup animation settings - individual distances for each popup type
        public float statPopupSlideDistance = 50f; // How far down stat popups (shot speed, save %) slide
        public float lineupPopupSlideDistance = 66f; // How far down lineup popup slides
        public float scoringSummarySlideDistance = 30f; // How far down scoring summary slides
        public float periodSummarySlideDistance = 66f; // How far down period summary slides

        // Popup size settings - individual width/height for each popup type
        public float statPopupWidth = 80f;
        public float statPopupHeight = 20f;
        public float lineupPopupWidth = 735f;
        public float lineupPopupHeight = 40f;
        public float scoringSummaryWidth = 740f;
        public float scoringSummaryHeight = 20f;
        public float periodSummaryWidth = 740f;
        public float periodSummaryHeight = 40f;

        // Game summary popup positioning and size
        public float gameSummaryOffsetX = 940f; // X offset from scoreboard center
        public float gameSummaryOffsetY = 100f; // Distance below scoreboard
        public float gameSummarySlideDistance = 160f; // How far down game summary slides
        public float gameSummaryWidth = 800f; // Game summary width
        public float gameSummaryHeight = DefaultGameSummaryHeight; // Ceiling on the end-of-game panel

        // Production staff names for lineup display
        public string playByPlayName = "";
        public string colorCommentatorName = "";
        public string producerName = "Amikiir, Dog";

        // Default constructor with default values
        public ScoreboardConfig()
        {
            // All defaults are set above in field declarations
        }

        /// <summary>
        /// A config at the shipped defaults, stamped at the current version so the migrations
        /// leave it alone.
        ///
        /// Those migrations correct values written under older rules - v5 adds half the
        /// scorebug's width to a centred X, v6 adjusts Y for the TopCenter pivot - and a config
        /// built in code was never written under those rules, so applying them corrupts it.
        /// RESET TO DEFAULTS did exactly that and handed back X 390, Y 26.06 instead of X 0,
        /// Y 40. Any path that means "a brand new config" comes through here.
        /// </summary>
        public static ScoreboardConfig CreateDefault()
        {
            var c = new ScoreboardConfig();
            c.configVersion = CurrentVersion;
            return c;
        }

        /// <summary>
        /// Upgrades a config loaded from an older file in place. Returns true when something
        /// changed and the file should be written back.
        /// </summary>
        public static bool Migrate(ScoreboardConfig c)
        {
            if (c == null || c.configVersion >= CurrentVersion) return false;


            if (c.configVersion < 2)
            {
                // Before v2 these held the league logo's absolute position under the old free
                // placement (defaults -101/-4) and the anchored renderer ignored them entirely.
                // They are nudges from the anchor now, so the old numbers would shove the logo
                // a hundred pixels off the scorebug. Start from centred.
                c.leagueLogoOffsetX = 0f;
                c.leagueLogoOffsetY = 0f;
            }

            if (c.configVersion < 3)
            {
                // The two ToasterReskinLoader pushes used to default to ON, and the minimap one has
                // been on since the first commit while being a silent no-op. So the "true" sitting
                // in every existing config was never a decision anyone made. Both pushes work now,
                // and they overwrite a neighbouring mod's saved settings, so that unchosen default
                // must not be read as consent - otherwise the first launch after this upgrade would
                // overwrite the user's ToasterReskinLoader colours and names without being asked.
                // Switched off once, loudly, and one click on the General tab turns it back on.
                if (c.enableMinimapColors || c.syncTeamColorsToTRL)
                {
                    Debug.Log("[Scoreboard] ToasterReskinLoader sync switched OFF on upgrade. It overwrites "
                        + "ToasterReskinLoader's own team colours, names and minimap numbers, so it is opt-in now. "
                        + "Turn it back on under General, ToasterReskinLoader.");
                }
                c.enableMinimapColors = false;
                c.syncTeamColorsToTRL = false;
            }

            if (c.configVersion < 4)
            {
                // enableCompactLayout was declared with the comment "teams stacked vertically,
                // period/time on right, league logo on left" and then read nowhere - a half-started
                // version of the style system. Anyone who switched it on asked for exactly the
                // Stacked style, so hand them that rather than leaving a second, dead way to pick
                // a layout sitting in the file.
                //
                // No styleId check guards this: the key did not exist before version 4, so a file
                // reaching here cannot have carried one, and the value sitting in the field is the
                // class default rather than anything the user chose.
                if (c.enableCompactLayout)
                {
                    c.styleId = "stacked";
                    Debug.Log("[Scoreboard] enableCompactLayout was set, so the scorebug style is now "
                        + "Stacked. Pick another under the STYLES tab.");
                }

                // Belt and braces for a hand-edited file with the keys present but blank: both
                // have to come out as the layout and anchor the mod has always drawn.
                if (string.IsNullOrEmpty(c.styleId)) c.styleId = "classic";
                if (string.IsNullOrEmpty(c.scorebugAnchor)) c.scorebugAnchor = "TopCenter";
            }

            if (c.configVersion < 5)
            {
                // A centre anchor used to put the scorebug's LEFT EDGE on the centre line, so
                // every config carries an X that is roughly minus half the bug's width purely to
                // drag it back - the shipped default was -350 for a 780 wide bar, and anyone who
                // set X to 0 found their scorebug hanging off the right of the screen. The anchor
                // now centres the bug itself, so X means what it says.
                //
                // Half the bug's width is added back here, which leaves an existing scorebug on
                // exactly the pixel it was on before. The width has to come from the style the
                // config actually names, so this runs after the v4 block above has settled
                // styleId. Only the centred axes move: an edge anchor measured from its edge then
                // and measures from it now.
                string anchor = UI.ScorebugAnchorLayout.Normalize(c.scorebugAnchor);
                var metrics = UI.ScorebugMetrics.For(c);

                bool centredX = !UI.ScorebugAnchorLayout.IsLeft(anchor) && !UI.ScorebugAnchorLayout.IsRight(anchor);
                bool centredY = !UI.ScorebugAnchorLayout.IsTop(anchor) && !UI.ScorebugAnchorLayout.IsBottom(anchor);

                if (centredX && metrics.Width > 0f) c.scoreboardX += metrics.Width / 2f;
                if (centredY && metrics.Height > 0f) c.scoreboardY += metrics.Height / 2f;
            }

            if (c.configVersion < 6)
            {
                // Eight of the nine anchors scaled about the edge they are pinned to; TopCenter
                // alone kept UI Toolkit's default centre pivot, so Y = 0 there did not mean "top
                // edge against the top of the screen" the way X = 0 at Center means "dead
                // centre". Every anchor pivots on its own edge now, and this puts the difference
                // into Y so an existing TopCenter scorebug does not jump up the screen.
                //
                // Scaling about a pivot oy of the height leaves the visible top at
                // top + oy * h * (1 - scale). Going from oy = 0.5 to oy = 0 therefore costs
                // exactly half the height times (1 - scale), which is what is added back.
                if (UI.ScorebugAnchorLayout.Normalize(c.scorebugAnchor) == "TopCenter")
                {
                    var metrics = UI.ScorebugMetrics.For(c);
                    if (metrics.Height > 0f && c.scoreboardScale > 0f)
                        c.scoreboardY += 0.5f * metrics.Height * (1f - c.scoreboardScale);
                }
            }

            if (c.configVersion < 7)
            {
                // X and Y used to be panel units. The game's UI panel is the same height in units
                // on every display but as many units WIDE as the aspect ratio gives it, so a
                // stored X was a different share of the screen on a 16:9 display than on an
                // ultrawide, and no number worked on both. They are a percentage of the screen
                // now. The division needs the screen this player is actually on, which is unknown
                // here - the config file is read long before the game's UI exists - so all this
                // does is label the numbers; ScorebugAnchorLayout.TryConvertToAbsolute converts
                // them on the first reposition after the panel has a size, and saves.
                c.scorebugPositionUnits = UI.ScorebugAnchorLayout.Pixels;
            }
            else if (c.configVersion < 8)
            {
                // Version 7 held percentages, but they were still an OFFSET from scorebugAnchor
                // rather than a position: the same Y meant "down from the top" at one anchor and
                // "up from the bottom" at another. Naming the old shape explicitly rather than
                // trusting the file's own marker, because a v7 file written before the key
                // existed would have had the current value filled in by the field initializer.
                c.scorebugPositionUnits = UI.ScorebugAnchorLayout.Percent;
            }

            if (c.configVersion < 9)
            {
                // gameSummaryHeight used to be dead - the end-of-game panel was as tall as its
                // own content, which is how a full roster grew past the bottom of the screen and
                // why the panel appeared whole instead of sliding out of the bug: the figure it
                // travelled by had nothing to do with how tall it was. It is the panel's ceiling
                // now, and the old 300 does not cover even the heading, the score and the three
                // stars, so a file still carrying that default would have shed its whole roster.
                // Only the untouched default moves; anyone who set their own number keeps it.
                if (Mathf.Approximately(c.gameSummaryHeight, LegacyGameSummaryHeight))
                    c.gameSummaryHeight = DefaultGameSummaryHeight;
            }

            if (c.configVersion < 10)
            {
                // Team logo offsets are a nudge from the centre of the room the style gives the
                // logo, on every style. On the classic bar they used to be an absolute position
                // from the team section's top-left corner, so the same pair of numbers now means
                // somewhere else: the difference is exactly half the room left over around the
                // logo. Subtracting it leaves the bar drawn pixel for pixel as it was.
                //
                // The sizes move too: the LOGO SIZE slider reads the same on every style now, and
                // the classic bar doubles it, so the 100 this file holds becomes a 50 that still
                // draws 100. The offsets are worked out from the drawn size, which has not
                // changed, so the crest lands exactly where it did.
                //
                // Only a config that was actually on the classic bar is converted. Every other
                // style has always read these as a nudge and drawn the slider's number as it
                // stands, so its values are already right.
                if (ConvertsLegacyClassicLogoOffsets(c.styleId))
                {
                    float scale = UI.ScorebugStyleRegistry.Classic.Metrics(c).TeamLogoScale;
                    if (scale <= 0f) scale = 1f;

                    c.blueLogoOffsetX -= (UI.ScorebugMetrics.TeamSectionWidth - c.blueLogoWidth) / 2f;
                    c.blueLogoOffsetY -= (UI.ScorebugMetrics.SectionHeight - c.blueLogoHeight) / 2f;
                    c.redLogoOffsetX -= (UI.ScorebugMetrics.TeamSectionWidth - c.redLogoWidth) / 2f;
                    c.redLogoOffsetY -= (UI.ScorebugMetrics.SectionHeight - c.redLogoHeight) / 2f;

                    c.blueLogoWidth /= scale;
                    c.blueLogoHeight /= scale;
                    c.redLogoWidth /= scale;
                    c.redLogoHeight /= scale;
                }
            }

            if (c.configVersion < 12)
            {
                // The two ToasterReskinLoader pushes are one switch now, and the merged switch
                // follows syncTeamColorsToTRL - the one people actually chose. enableMinimapColors
                // cannot be read as a decision: it defaulted to ON while being a silent no-op (see
                // the v3 block above), and v3 then forced it OFF in every config that passed
                // through. So a false there is a migration artefact, not consent withheld, and
                // demanding a true before the merged switch may stay on would quietly stop the sync
                // for everyone who had deliberately turned the colour push on. Which is why this
                // block leaves syncTeamColorsToTRL exactly as it found it: it already IS the answer.
                //
                // The other direction does give something up. A config pushing minimap numbers and
                // nothing else made a real post-v3 choice, and one switch cannot honour it without
                // also overwriting the team colours and names that config deliberately left alone -
                // the one thing this file will not assume (see the field's own remarks). So it goes
                // off, loudly, and one click under General turns it back on.
                if (c.enableMinimapColors && !c.syncTeamColorsToTRL)
                {
                    Debug.Log("[Scoreboard] The two ToasterReskinLoader sync switches are one switch now. This "
                        + "config pushed minimap number colours only, and the single switch cannot do that "
                        + "without also overwriting ToasterReskinLoader's team colours and names, so it is OFF. "
                        + "Turn it back on under General, ToasterReskinLoader to push all three.");
                }
                // Kept in step so the file never says two different things, and so dropping back to
                // an older build reads the same answer out of either key. Nothing reads it here on.
                c.enableMinimapColors = c.syncTeamColorsToTRL;
            }

            // Gradients were four colours of the player's own, always from left to right. Whoever has
            // one on, or has picked colours for one, keeps exactly that. Nobody chose the white to
            // black it shipped with, so switching one on from there gets the new default.
            if (c.configVersion < 13 && (c.enableGradients
                || !SameHex(c.blueGradientLeftColorHex, "#FFFFFF") || !SameHex(c.blueGradientRightColorHex, "#000000")
                || !SameHex(c.redGradientLeftColorHex, "#FFFFFF") || !SameHex(c.redGradientRightColorHex, "#000000")))
            {
                c.gradientLook = UI.GradientChoices.Own;
                c.gradientDirection = UI.GradientChoices.Right;
                c.gradientStrength = 100f;
            }

            c.configVersion = CurrentVersion;
            return true;
        }

        private static bool SameHex(string a, string b)
        {
            return string.Equals((a ?? "").Trim().TrimStart('#'), b.TrimStart('#'), System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Whether a style id names the classic bar, for the v10 logo-offset conversion. An empty
        /// or unknown id counts: that is what the registry falls back to, so that is the bar the
        /// numbers were drawn against. Shared with the preset reader, which converts stored team
        /// presets the same way - see ScoreboardUIManager.PresetParsing.
        /// </summary>
        public static bool ConvertsLegacyClassicLogoOffsets(string styleId)
        {
            if (string.IsNullOrEmpty(styleId)) return true;
            return string.Equals(styleId.Trim(), UI.ScorebugStyleRegistry.Classic.Id,
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The height the panel shipped with while the field did nothing.</summary>
        public const float LegacyGameSummaryHeight = 300f;

        /// <summary>
        /// Room for the heading, the final score, the three stars and a full roster either side at
        /// classic's type sizes, with nothing trimmed. Lower it and the panel sheds roster lines
        /// from the bottom up rather than running off the screen.
        /// </summary>
        public const float DefaultGameSummaryHeight = 520f;

        public TeamPreset CreateBluePresetFromCurrent(string presetName)
        {
            return new TeamPreset
            {
                presetName = presetName,
                teamName = blueTeamName,
                teamAbbreviation = blueTeamAbbreviation,
                teamColorHex = blueTeamColorHex,
                teamTextColorHex = blueTeamTextColorHex,
                borderColorHex = blueBorderColorHex,
                gradientLeftColorHex = blueGradientLeftColorHex,
                gradientRightColorHex = blueGradientRightColorHex,
                logoFile = blueTeamLogoFile,
                logoWidth = blueLogoWidth,
                logoHeight = blueLogoHeight,
                logoOffsetX = blueLogoOffsetX,
                logoOffsetY = blueLogoOffsetY,
                minimapPlayerColorHex = blueMinimapPlayerColorHex,
                minimapNumberColorHex = blueMinimapNumberColorHex
            };
        }

        public TeamPreset CreateRedPresetFromCurrent(string presetName)
        {
            return new TeamPreset
            {
                presetName = presetName,
                teamName = redTeamName,
                teamAbbreviation = redTeamAbbreviation,
                teamColorHex = redTeamColorHex,
                teamTextColorHex = redTeamTextColorHex,
                borderColorHex = redBorderColorHex,
                gradientLeftColorHex = redGradientLeftColorHex,
                gradientRightColorHex = redGradientRightColorHex,
                logoFile = redTeamLogoFile,
                logoWidth = redLogoWidth,
                logoHeight = redLogoHeight,
                logoOffsetX = redLogoOffsetX,
                logoOffsetY = redLogoOffsetY,
                minimapPlayerColorHex = redMinimapPlayerColorHex,
                minimapNumberColorHex = redMinimapNumberColorHex
            };
        }

        /// <summary>Copies a team preset onto the blue (left) side.</summary>
        public void ApplyTeamPresetToBlue(TeamPreset preset)
        {
            if (preset == null) return;
            blueTeamName = preset.teamName;
            blueTeamAbbreviation = preset.teamAbbreviation;
            blueTeamColorHex = preset.teamColorHex;
            blueTeamTextColorHex = preset.teamTextColorHex;
            blueBorderColorHex = preset.borderColorHex;
            blueGradientLeftColorHex = preset.gradientLeftColorHex;
            blueGradientRightColorHex = preset.gradientRightColorHex;
            blueTeamLogoFile = preset.logoFile;
            blueLogoWidth = preset.logoWidth;
            blueLogoHeight = preset.logoHeight;
            blueLogoOffsetX = preset.logoOffsetX;
            blueLogoOffsetY = preset.logoOffsetY;
            blueMinimapPlayerColorHex = preset.minimapPlayerColorHex;
            blueMinimapNumberColorHex = preset.minimapNumberColorHex;
        }

        /// <summary>Copies a team preset onto the red (right) side.</summary>
        public void ApplyTeamPresetToRed(TeamPreset preset)
        {
            if (preset == null) return;
            redTeamName = preset.teamName;
            redTeamAbbreviation = preset.teamAbbreviation;
            redTeamColorHex = preset.teamColorHex;
            redTeamTextColorHex = preset.teamTextColorHex;
            redBorderColorHex = preset.borderColorHex;
            redGradientLeftColorHex = preset.gradientLeftColorHex;
            redGradientRightColorHex = preset.gradientRightColorHex;
            redTeamLogoFile = preset.logoFile;
            redLogoWidth = preset.logoWidth;
            redLogoHeight = preset.logoHeight;
            redLogoOffsetX = preset.logoOffsetX;
            redLogoOffsetY = preset.logoOffsetY;
            redMinimapPlayerColorHex = preset.minimapPlayerColorHex;
            redMinimapNumberColorHex = preset.minimapNumberColorHex;
        }

        public SizePreset CreateSizePresetFromCurrent(string presetName)
        {
            var preset = ToSizePreset();
            preset.presetName = presetName;
            return preset;
        }

        /// <summary>
        /// Adopts a layout preset: the style, where the scorebug sits and how big it is, and the
        /// league logo. Nothing else, though the file holds more.
        ///
        /// It used to write every one of a SizePreset's sixty-odd fields - every colour, section
        /// width, popup offset and card size - which made applying one an all-or-nothing swap of
        /// the whole look when all anyone wanted was "this layout, in this corner". The rest of
        /// the fields are still written by <see cref="ToSizePreset"/> and still read back, so no
        /// pack loses anything and a pack saved by an older build still loads; they simply are
        /// not pushed into the config any more. Colours and sizes belong to the tabs that own
        /// them, and to team presets.
        ///
        /// Applying one can change the layout, not just its numbers, so the caller has to take
        /// the full rebuild path (RefreshScoreboardUI) rather than the light apply.
        /// </summary>
        public void ApplySizePreset(SizePreset preset)
        {
            if (!string.IsNullOrEmpty(preset.styleId)) styleId = preset.styleId;
            if (!string.IsNullOrEmpty(preset.scorebugAnchor)) scorebugAnchor = preset.scorebugAnchor;
            flipLayout = preset.flipLayout;
            // The shape of the numbers travels with the numbers: a pack older than format 6 holds
            // an offset from its anchor, and adopting it has to leave the config saying so, or
            // the offset would be read as a position and the scorebug would land somewhere nobody
            // asked for. A pack with nothing to say is read as the current shape.
            scorebugPositionUnits = string.IsNullOrEmpty(preset.scorebugPositionUnits)
                ? UI.ScorebugAnchorLayout.Screen
                : preset.scorebugPositionUnits;
            scoreboardX = preset.scoreboardX;
            scoreboardY = preset.scoreboardY;
            scoreboardScale = preset.scoreboardScale;
            leagueLogoFile = preset.leagueLogoFile;
            leagueLogoOffsetX = preset.leagueLogoOffsetX;
            leagueLogoOffsetY = preset.leagueLogoOffsetY;
            leagueLogoWidth = preset.leagueLogoWidth;
            leagueLogoHeight = preset.leagueLogoHeight;
            selectedSizePreset = preset.presetName;
        }

        /// <summary>
        /// Takes the three section widths off a preset as well, for the two places that measure
        /// how wide a preset's scorebug would be: the pre-format-4 and pre-v8 position
        /// conversions, which divide by that width. They are not part of adopting a preset - see
        /// <see cref="ApplySizePreset"/> - but a probe that ignored them would measure the
        /// default bar rather than the preset's and convert by the wrong number.
        /// </summary>
        public void ApplySizePresetForMeasurement(SizePreset preset)
        {
            ApplySizePreset(preset);
            leagueLogoSectionWidth = preset.leagueLogoSectionWidth;
            periodBoxWidth = preset.periodBoxWidth;
            timeBoxWidth = preset.timeBoxWidth;
        }

        public SizePreset ToSizePreset()
        {
            return new SizePreset
            {
                presetName = "Current Settings",
                styleId = styleId,
                scorebugAnchor = scorebugAnchor,
                flipLayout = flipLayout,
                scorebugPositionUnits = scorebugPositionUnits,
                scoreboardX = scoreboardX,
                scoreboardY = scoreboardY,
                scoreboardScale = scoreboardScale,
                leagueLogoFile = leagueLogoFile,
                leagueLogoOffsetX = leagueLogoOffsetX,
                leagueLogoOffsetY = leagueLogoOffsetY,
                leagueLogoWidth = leagueLogoWidth,
                leagueLogoHeight = leagueLogoHeight,
                lineupPopupOffsetY = lineupPopupOffsetY,
                lineupPopupOffsetX = lineupPopupOffsetX,
                blueStatPopupOffsetX = blueStatPopupOffsetX,
                redStatPopupOffsetX = redStatPopupOffsetX,
                statPopupOffsetY = statPopupOffsetY,
                scoringSummaryX = scoringSummaryX,
                scoringSummaryY = scoringSummaryY,
                scoringSummaryScale = scoringSummaryScale,
                periodSummaryX = periodSummaryX,
                periodSummaryY = periodSummaryY,
                periodSummaryScale = periodSummaryScale,
                goalOverlayOffsetX = goalOverlayOffsetX,
                goalOverlayWidth = goalOverlayWidth,
                goalOverlayHeight = goalOverlayHeight,
                animationLogoWidth = animationLogoWidth,
                animationLogoHeight = animationLogoHeight,
                leagueLogoSectionWidth = leagueLogoSectionWidth,
                leagueLogoSectionColorHex = leagueLogoSectionColorHex,
                leagueLogoSectionBorderColorHex = leagueLogoSectionBorderColorHex,
                periodBoxWidth = periodBoxWidth,
                periodBoxColorHex = periodBoxColorHex,
                periodBoxBorderColorHex = periodBoxBorderColorHex,
                periodTextColorHex = periodTextColorHex,
                timeBoxWidth = timeBoxWidth,
                timeBoxColorHex = timeBoxColorHex,
                timeBoxBorderColorHex = timeBoxBorderColorHex,
                timeTextColorHex = timeTextColorHex,
                statPopupSlideDistance = statPopupSlideDistance,
                lineupPopupSlideDistance = lineupPopupSlideDistance,
                scoringSummarySlideDistance = scoringSummarySlideDistance,
                periodSummarySlideDistance = periodSummarySlideDistance,
                statPopupWidth = statPopupWidth,
                statPopupHeight = statPopupHeight,
                lineupPopupWidth = lineupPopupWidth,
                lineupPopupHeight = lineupPopupHeight,
                scoringSummaryWidth = scoringSummaryWidth,
                scoringSummaryHeight = scoringSummaryHeight,
                periodSummaryWidth = periodSummaryWidth,
                periodSummaryHeight = periodSummaryHeight,
                gameSummaryOffsetX = gameSummaryOffsetX,
                gameSummaryOffsetY = gameSummaryOffsetY,
                gameSummarySlideDistance = gameSummarySlideDistance,
                gameSummaryWidth = gameSummaryWidth,
                gameSummaryHeight = gameSummaryHeight
            };
        }
    }

    /// <summary>
    /// The one place CustomScoreboard.json is read and written. Both the scoreboard renderer and
    /// the config panel go through here so they can never disagree about the path, the legacy
    /// migration or the schema upgrade.
    /// </summary>
    public static class ScoreboardConfigIO
    {
        public static ScoreboardConfig Load()
        {
            ScoreboardConfig cfg = null;
            bool loadFailed = false;
            try
            {
                string configPath = ScoreboardPaths.ConfigPath;
                if (!File.Exists(configPath)) RestoreFromLegacyOrDefaults(configPath);

                if (File.Exists(configPath))
                {
                    string json = File.ReadAllText(configPath);
                    cfg = JsonUtility.FromJson<ScoreboardConfig>(json);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to load config: " + e);
                loadFailed = true;
            }

            bool isNew = cfg == null;
            if (cfg == null) cfg = ScoreboardConfig.CreateDefault();

            bool migrated = ScoreboardConfig.Migrate(cfg);

            // A file that exists but could not be parsed is left alone so the user can fix it;
            // a missing file or an upgraded one is written back.
            if (!loadFailed && (isNew || migrated)) Save(cfg);
            return cfg;
        }

        public static void Save(ScoreboardConfig config)
        {
            if (config == null) return;
            try
            {
                config.configVersion = ScoreboardConfig.CurrentVersion;
                Directory.CreateDirectory(ScoreboardPaths.ConfigDir);
                string json = JsonUtility.ToJson(config, true);
                File.WriteAllText(ScoreboardPaths.ConfigPath, json);
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to save config: " + e);
            }
        }

        // Seeds the config file from the pre-ModHub location or the defaults shipped next to the
        // DLL, so a first run (or an upgrade from a much older build) starts from something sane.
        private static void RestoreFromLegacyOrDefaults(string configPath)
        {
            string configDir = ScoreboardPaths.ConfigDir;

            string oldConfigPath = Path.Combine(ScoreboardPaths.GameRoot, "config", "CustomScoreboard.json");
            if (File.Exists(oldConfigPath))
            {
                Directory.CreateDirectory(configDir);
                File.Copy(oldConfigPath, configPath, true);
                Debug.Log("[Scoreboard] Migrated config from old location: " + oldConfigPath);
                try
                {
                    string oldConfigBackup = oldConfigPath.Replace(".json", "_old.json");
                    if (File.Exists(oldConfigBackup)) File.Delete(oldConfigBackup);
                    File.Move(oldConfigPath, oldConfigBackup);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Scoreboard] Could not rename old config file: " + ex.Message);
                }
                return;
            }

            string defaultConfigPath = ScoreboardPaths.FindShipped("CustomScoreboard.json");
            if (defaultConfigPath != null && File.Exists(defaultConfigPath))
            {
                Directory.CreateDirectory(configDir);
                File.Copy(defaultConfigPath, configPath, false);
                Debug.Log("[Scoreboard] Copied default config from " + defaultConfigPath);
            }
        }
    }
}
