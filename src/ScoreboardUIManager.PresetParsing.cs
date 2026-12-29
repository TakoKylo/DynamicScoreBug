// ScoreboardUIManager.PresetParsing.cs - ScoreboardPresets.json on disk.
//
// The file is read and written by hand rather than through JsonUtility (which cannot serialise
// nested lists in a way older files can read), so two rules apply to every field:
//
//   Numbers are written with the invariant culture. The old writer used the machine's own
//   culture, so on a comma-decimal locale "scoreboardScale": 1,68 was written and read back as
//   1 (the reader stopped at the comma), which is why scale never applied from a preset for
//   some players. The reader now also accepts that comma form so their existing files heal.
//
//   Every field has a default, taken from the class defaults, so a hand-edited or partial pack
//   fills in what it does not mention instead of silently reading 0 (a scale of 0 makes the
//   scorebug vanish). The reader is also indifferent to whitespace around the colon.
//
// Any new TeamPreset/SizePreset field must be added to BOTH the parser and the writer here, or
// it will not persist.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        // ========== LOADING ==========

        private PresetsConfig LoadPresetsConfig()
        {
            try
            {
                string configDir = ScoreboardPaths.ConfigDir;
                string configPath = ScoreboardPaths.PresetsPath;

                if (!File.Exists(configPath))
                {
                    // Pre-ModHub location first (config/ScoreboardPresets.json), then the defaults
                    // shipped next to the DLL.
                    string oldPresetsPath = Path.Combine(ScoreboardPaths.GameRoot, "config", "ScoreboardPresets.json");
                    if (File.Exists(oldPresetsPath))
                    {
                        Directory.CreateDirectory(configDir);
                        File.Copy(oldPresetsPath, configPath, true);
                        Debug.Log("[Scoreboard] Migrated presets from old location: " + oldPresetsPath);
                        try
                        {
                            string oldPresetsBackup = oldPresetsPath.Replace(".json", "_old.json");
                            if (File.Exists(oldPresetsBackup)) File.Delete(oldPresetsBackup);
                            File.Move(oldPresetsPath, oldPresetsBackup);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning("[Scoreboard] Could not rename old presets file: " + ex.Message);
                        }
                    }
                    else
                    {
                        string defaultPresetsPath = ScoreboardPaths.FindShipped("ScoreboardPresets.json");
                        if (defaultPresetsPath != null && File.Exists(defaultPresetsPath))
                        {
                            Directory.CreateDirectory(configDir);
                            try
                            {
                                File.Copy(defaultPresetsPath, configPath, true);
                                Debug.Log("[Scoreboard] Copied default presets from " + defaultPresetsPath);
                            }
                            catch (Exception ex)
                            {
                                Debug.LogWarning("[Scoreboard] Failed to copy default presets: " + ex.Message);
                            }
                        }
                    }
                }

                if (File.Exists(configPath))
                {
                    string json = File.ReadAllText(configPath);
                    var loaded = ParsePresetsJson(json);
                    if (loaded.teamPresets.Count > 0 || loaded.sizePresets.Count > 0)
                    {
                        // Once, and written straight back so the file says it has happened: a
                        // player who deletes one of the new presets must not get it again on the
                        // next start. Only for a file that read cleanly at both lists - writing
                        // back one that is broken halfway would lose whatever is past the break.
                        if (loaded.formatVersion < 9
                            && ExtractArray(json, "teamPresets") != null
                            && ExtractArray(json, "sizePresets") != null)
                        {
                            UpgradeShippedPresets(loaded);
                            SavePresetsConfig(loaded);
                        }
                        Debug.Log("[Scoreboard] Loaded presets - Team: " + loaded.teamPresets.Count + ", Size: " + loaded.sizePresets.Count);
                        return loaded;
                    }

                    // The file exists but yielded nothing - either the user removed every preset,
                    // or the file is malformed and we would rather they fixed it by hand. Either
                    // way it is THEIR file: return empty instead of falling through to the
                    // defaults below, which would write built-in presets over the top of it.
                    Debug.LogWarning("[Scoreboard] " + configPath + " parsed to zero presets; leaving the file untouched.");
                    return loaded;
                }

                var defaults = new PresetsConfig();
                InitializeDefaultPresets(defaults);
                SavePresetsConfig(defaults);
                return defaults;
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to load presets: " + e);
                var presets = new PresetsConfig();
                InitializeDefaultPresets(presets);
                return presets;
            }
        }

        /// <summary>
        /// Parses a whole ScoreboardPresets.json document (the user's own file or a workshop
        /// pack's). Files without a formatVersion predate the anchored league logo and stored
        /// its absolute position in the offsets, so those are zeroed to keep the logo where the
        /// anchored renderer has been drawing it.
        /// </summary>
        private static PresetsConfig ParsePresetsJson(string json)
        {
            var result = new PresetsConfig();
            if (string.IsNullOrEmpty(json)) return result;

            result.formatVersion = ParseIntValue(json, "formatVersion", 0);

            string teamArray = ExtractArray(json, "teamPresets");
            if (teamArray != null) ParseTeamPresets(teamArray, result.teamPresets);

            string sizeArray = ExtractArray(json, "sizePresets");
            if (sizeArray != null) ParseSizePresets(sizeArray, result.sizePresets);

            if (result.formatVersion < 2)
            {
                foreach (var preset in result.sizePresets)
                {
                    preset.leagueLogoOffsetX = 0f;
                    preset.leagueLogoOffsetY = 0f;
                }
            }

            if (result.formatVersion < 4)
            {
                // Size presets store scoreboardX, and before format 4 a centre anchor put the
                // scorebug's left edge on the centre line, so every stored X is about minus half
                // the bug's width. Applying such a preset after the anchor was fixed would throw
                // the scorebug off the right of the screen, which is the same correction
                // ScoreboardConfig.Migrate makes to the config itself - see the v5 block there.
                //
                // The width depends on the preset's own style and section widths, so each one is
                // measured through a config it has been applied to rather than from a constant.
                foreach (var preset in result.sizePresets)
                {
                    var probe = new ScoreboardConfig();
                    probe.ApplySizePresetForMeasurement(preset);

                    string anchor = ScorebugAnchorLayout.Normalize(probe.scorebugAnchor);
                    bool centredX = !ScorebugAnchorLayout.IsLeft(anchor) && !ScorebugAnchorLayout.IsRight(anchor);
                    bool centredY = !ScorebugAnchorLayout.IsTop(anchor) && !ScorebugAnchorLayout.IsBottom(anchor);
                    if (!centredX && !centredY) continue;

                    var metrics = ScorebugMetrics.For(probe);
                    if (centredX && metrics.Width > 0f) preset.scoreboardX += metrics.Width / 2f;
                    if (centredY && metrics.Height > 0f) preset.scoreboardY += metrics.Height / 2f;
                }
            }

            if (result.formatVersion < 6)
            {
                // Before format 6 a size preset's X and Y were an OFFSET from its anchor - panel
                // units below format 5, a percentage of the screen at format 5. They are the
                // position itself now. Nothing can be converted here: that needs the screen the
                // pack is being used on rather than the one it was authored on, and the
                // scorebug's own size. Each preset is labelled with the shape it holds, and the
                // config that adopts it inherits the label and is converted on its first
                // reposition.
                string wasUnits = result.formatVersion < 5
                    ? ScorebugAnchorLayout.Pixels
                    : ScorebugAnchorLayout.Percent;
                foreach (var preset in result.sizePresets)
                    preset.scorebugPositionUnits = wasUnits;
            }

            if (result.formatVersion < 7)
            {
                // gameSummaryHeight is the end-of-game panel's ceiling now rather than a figure
                // nothing read, and every pack written before format 7 carries the 300 that was
                // the default while it did nothing - too little for even the heading, the score
                // and the three stars, so a pack still carrying it would strip the roster out of
                // the panel. Only that exact value moves: a pack author who picked their own
                // number meant it.
                foreach (var preset in result.sizePresets)
                {
                    if (Mathf.Approximately(preset.gameSummaryHeight,
                            ScoreboardConfig.LegacyGameSummaryHeight))
                        preset.gameSummaryHeight = ScoreboardConfig.DefaultGameSummaryHeight;
                }
            }

            if (result.formatVersion < 8)
            {
                // A team preset's logo offsets are a nudge from the centre of the room the style
                // gives the logo. Before format 8 the classic bar read them as an absolute
                // position from its team section's top-left corner, so a pack written then puts
                // the crest half a section too far right and too far down if it is applied as
                // written - the same conversion ScoreboardConfig.Migrate makes at v10.
                //
                // A team preset carries no style, so this assumes the classic bar, which is what
                // every pack written before format 8 was authored against: it was the only style
                // there was until format 7.
                float classicLogoScale = ScorebugStyleRegistry.Classic
                    .Metrics(ScoreboardConfig.CreateDefault()).TeamLogoScale;
                if (classicLogoScale <= 0f) classicLogoScale = 1f;

                foreach (var preset in result.teamPresets)
                {
                    // Offsets first: they are worked out from the size the crest was drawn at,
                    // which is the size the pack holds, before the slider's new reading halves it.
                    preset.logoOffsetX -= (ScorebugMetrics.TeamSectionWidth - preset.logoWidth) / 2f;
                    preset.logoOffsetY -= (ScorebugMetrics.SectionHeight - preset.logoHeight) / 2f;
                    preset.logoWidth /= classicLogoScale;
                    preset.logoHeight /= classicLogoScale;
                }
            }

            return result;
        }

        private static void ParseTeamPresets(string arrayJson, List<TeamPreset> presetList)
        {
            var d = new TeamPreset();
            foreach (string objJson in EnumerateObjects(arrayJson))
            {
                var preset = new TeamPreset();
                preset.presetName = ParseStringValue(objJson, "presetName", "Preset");
                preset.teamName = ParseStringValue(objJson, "teamName", "TEAM");
                // Empty is valid, and is what a file from before there was one gives: the
                // scorebug makes one from the name.
                preset.teamAbbreviation = ParseStringValue(objJson, "teamAbbreviation", "");
                preset.teamColorHex = ParseStringValue(objJson, "teamColorHex", "#2E59C1");
                preset.teamTextColorHex = ParseStringValue(objJson, "teamTextColorHex", "#FFFFFF");
                preset.borderColorHex = ParseStringValue(objJson, "borderColorHex", "#1E3A8A");
                preset.gradientLeftColorHex = ParseStringValue(objJson, "gradientLeftColorHex", "#FFFFFF");
                preset.gradientRightColorHex = ParseStringValue(objJson, "gradientRightColorHex", "#000000");
                preset.logoFile = ParseStringValue(objJson, "logoFile", "blueteamlogo.png");
                preset.logoWidth = ParseFloatValue(objJson, "logoWidth", d.logoWidth);
                preset.logoHeight = ParseFloatValue(objJson, "logoHeight", d.logoHeight);
                preset.logoOffsetX = ParseFloatValue(objJson, "logoOffsetX", d.logoOffsetX);
                preset.logoOffsetY = ParseFloatValue(objJson, "logoOffsetY", d.logoOffsetY);
                // Empty strings are valid here - they mean "follow the team colour / text colour".
                preset.minimapPlayerColorHex = ParseStringValue(objJson, "minimapPlayerColorHex", "");
                preset.minimapNumberColorHex = ParseStringValue(objJson, "minimapNumberColorHex", "");
                // Empty string is valid - means no linked ToasterReskinLoader preset.
                preset.trlPresetName = ParseStringValue(objJson, "trlPresetName", "");
                presetList.Add(preset);
            }
        }

        private static void ParseSizePresets(string arrayJson, List<SizePreset> presetList)
        {
            var d = new SizePreset();
            foreach (string objJson in EnumerateObjects(arrayJson))
            {
                var p = new SizePreset();
                p.presetName = ParseStringValue(objJson, "presetName", "Size Preset");
                // A pack without these keys (every format-2 pack) was laid out for the classic bar
                // at the top centre, so those are the defaults rather than anything of the user's.
                p.styleId = ParseStringValue(objJson, "styleId", d.styleId);
                if (string.IsNullOrEmpty(p.styleId)) p.styleId = d.styleId;
                p.scorebugAnchor = ParseStringValue(objJson, "scorebugAnchor", d.scorebugAnchor);
                if (string.IsNullOrEmpty(p.scorebugAnchor)) p.scorebugAnchor = d.scorebugAnchor;
                p.flipLayout = ParseBoolValue(objJson, "flipLayout", d.flipLayout);
                p.scorebugPositionUnits = ParseStringValue(objJson, "scorebugPositionUnits", d.scorebugPositionUnits);
                if (string.IsNullOrEmpty(p.scorebugPositionUnits)) p.scorebugPositionUnits = d.scorebugPositionUnits;
                p.scoreboardX = ParseFloatValue(objJson, "scoreboardX", d.scoreboardX);
                p.scoreboardY = ParseFloatValue(objJson, "scoreboardY", d.scoreboardY);
                p.scoreboardScale = ParseFloatValue(objJson, "scoreboardScale", d.scoreboardScale);
                if (p.scoreboardScale <= 0f) p.scoreboardScale = d.scoreboardScale;
                p.leagueLogoFile = ParseStringValue(objJson, "leagueLogoFile", "nhl.png");
                p.leagueLogoOffsetX = ParseFloatValue(objJson, "leagueLogoOffsetX", d.leagueLogoOffsetX);
                p.leagueLogoOffsetY = ParseFloatValue(objJson, "leagueLogoOffsetY", d.leagueLogoOffsetY);
                p.leagueLogoWidth = ParseFloatValue(objJson, "leagueLogoWidth", d.leagueLogoWidth);
                p.leagueLogoHeight = ParseFloatValue(objJson, "leagueLogoHeight", d.leagueLogoHeight);
                p.lineupPopupOffsetY = ParseFloatValue(objJson, "lineupPopupOffsetY", d.lineupPopupOffsetY);
                p.lineupPopupOffsetX = ParseFloatValue(objJson, "lineupPopupOffsetX", d.lineupPopupOffsetX);
                p.blueStatPopupOffsetX = ParseFloatValue(objJson, "blueStatPopupOffsetX", d.blueStatPopupOffsetX);
                p.redStatPopupOffsetX = ParseFloatValue(objJson, "redStatPopupOffsetX", d.redStatPopupOffsetX);
                p.statPopupOffsetY = ParseFloatValue(objJson, "statPopupOffsetY", d.statPopupOffsetY);
                p.scoringSummaryX = ParseFloatValue(objJson, "scoringSummaryX", d.scoringSummaryX);
                p.scoringSummaryY = ParseFloatValue(objJson, "scoringSummaryY", d.scoringSummaryY);
                p.scoringSummaryScale = ParseFloatValue(objJson, "scoringSummaryScale", d.scoringSummaryScale);
                p.periodSummaryX = ParseFloatValue(objJson, "periodSummaryX", d.periodSummaryX);
                p.periodSummaryY = ParseFloatValue(objJson, "periodSummaryY", d.periodSummaryY);
                p.periodSummaryScale = ParseFloatValue(objJson, "periodSummaryScale", d.periodSummaryScale);
                p.goalOverlayOffsetX = ParseFloatValue(objJson, "goalOverlayOffsetX", d.goalOverlayOffsetX);
                p.goalOverlayWidth = ParseFloatValue(objJson, "goalOverlayWidth", d.goalOverlayWidth);
                p.goalOverlayHeight = ParseFloatValue(objJson, "goalOverlayHeight", d.goalOverlayHeight);
                p.animationLogoWidth = ParseFloatValue(objJson, "animationLogoWidth", d.animationLogoWidth);
                p.animationLogoHeight = ParseFloatValue(objJson, "animationLogoHeight", d.animationLogoHeight);

                // Section sizes and colours. A zero width is never valid, so it falls back too.
                p.leagueLogoSectionWidth = ParseFloatValue(objJson, "leagueLogoSectionWidth", d.leagueLogoSectionWidth);
                if (p.leagueLogoSectionWidth <= 0f) p.leagueLogoSectionWidth = d.leagueLogoSectionWidth;
                p.leagueLogoSectionColorHex = ParseStringValue(objJson, "leagueLogoSectionColorHex", d.leagueLogoSectionColorHex);
                p.leagueLogoSectionBorderColorHex = ParseStringValue(objJson, "leagueLogoSectionBorderColorHex", d.leagueLogoSectionBorderColorHex);
                p.periodBoxWidth = ParseFloatValue(objJson, "periodBoxWidth", d.periodBoxWidth);
                if (p.periodBoxWidth <= 0f) p.periodBoxWidth = d.periodBoxWidth;
                p.periodBoxColorHex = ParseStringValue(objJson, "periodBoxColorHex", d.periodBoxColorHex);
                p.periodBoxBorderColorHex = ParseStringValue(objJson, "periodBoxBorderColorHex", d.periodBoxBorderColorHex);
                p.periodTextColorHex = ParseStringValue(objJson, "periodTextColorHex", d.periodTextColorHex);
                p.timeBoxWidth = ParseFloatValue(objJson, "timeBoxWidth", d.timeBoxWidth);
                if (p.timeBoxWidth <= 0f) p.timeBoxWidth = d.timeBoxWidth;
                p.timeBoxColorHex = ParseStringValue(objJson, "timeBoxColorHex", d.timeBoxColorHex);
                p.timeBoxBorderColorHex = ParseStringValue(objJson, "timeBoxBorderColorHex", d.timeBoxBorderColorHex);
                p.timeTextColorHex = ParseStringValue(objJson, "timeTextColorHex", d.timeTextColorHex);

                p.statPopupSlideDistance = ParseFloatValue(objJson, "statPopupSlideDistance", d.statPopupSlideDistance);
                p.lineupPopupSlideDistance = ParseFloatValue(objJson, "lineupPopupSlideDistance", d.lineupPopupSlideDistance);
                p.scoringSummarySlideDistance = ParseFloatValue(objJson, "scoringSummarySlideDistance", d.scoringSummarySlideDistance);
                p.periodSummarySlideDistance = ParseFloatValue(objJson, "periodSummarySlideDistance", d.periodSummarySlideDistance);
                p.statPopupWidth = ParseFloatValue(objJson, "statPopupWidth", d.statPopupWidth);
                p.statPopupHeight = ParseFloatValue(objJson, "statPopupHeight", d.statPopupHeight);
                p.lineupPopupWidth = ParseFloatValue(objJson, "lineupPopupWidth", d.lineupPopupWidth);
                p.lineupPopupHeight = ParseFloatValue(objJson, "lineupPopupHeight", d.lineupPopupHeight);
                p.scoringSummaryWidth = ParseFloatValue(objJson, "scoringSummaryWidth", d.scoringSummaryWidth);
                p.scoringSummaryHeight = ParseFloatValue(objJson, "scoringSummaryHeight", d.scoringSummaryHeight);
                p.periodSummaryWidth = ParseFloatValue(objJson, "periodSummaryWidth", d.periodSummaryWidth);
                p.periodSummaryHeight = ParseFloatValue(objJson, "periodSummaryHeight", d.periodSummaryHeight);
                p.gameSummaryOffsetX = ParseFloatValue(objJson, "gameSummaryOffsetX", d.gameSummaryOffsetX);
                p.gameSummaryOffsetY = ParseFloatValue(objJson, "gameSummaryOffsetY", d.gameSummaryOffsetY);
                p.gameSummarySlideDistance = ParseFloatValue(objJson, "gameSummarySlideDistance", d.gameSummarySlideDistance);
                p.gameSummaryWidth = ParseFloatValue(objJson, "gameSummaryWidth", d.gameSummaryWidth);
                p.gameSummaryHeight = ParseFloatValue(objJson, "gameSummaryHeight", d.gameSummaryHeight);

                presetList.Add(p);
            }
        }

        // ---- tolerant JSON readers ----

        // Returns the text of the array under "key" (brackets included), or null if absent.
        private static string ExtractArray(string json, string key)
        {
            int valueStart = FindValueStart(json, key);
            if (valueStart < 0 || valueStart >= json.Length || json[valueStart] != '[') return null;
            int end = FindMatchingBracket(json, valueStart);
            if (end < 0) return null;
            return json.Substring(valueStart, end - valueStart + 1);
        }

        // Yields every top-level {...} object inside an array's text.
        private static IEnumerable<string> EnumerateObjects(string arrayJson)
        {
            int searchStart = 1; // skip the opening bracket
            while (searchStart < arrayJson.Length)
            {
                int objStart = arrayJson.IndexOf('{', searchStart);
                if (objStart < 0) yield break;
                int objEnd = FindMatchingBrace(arrayJson, objStart);
                if (objEnd < 0) yield break;
                yield return arrayJson.Substring(objStart, objEnd - objStart + 1);
                searchStart = objEnd + 1;
            }
        }

        private static int FindMatchingBrace(string json, int startPos)
        {
            int depth = 0;
            bool inString = false;
            for (int i = startPos; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        private static int FindMatchingBracket(string json, int startPos)
        {
            int depth = 0;
            bool inString = false;
            for (int i = startPos; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '[') depth++;
                else if (c == ']')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        // Index of the first character of the value for "key", or -1. The leading quote in the
        // pattern keeps "logoWidth" from matching inside "leagueLogoWidth"; the \s* on either
        // side of the colon is what makes hand-edited and minified files parse.
        private static int FindValueStart(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*");
            return m.Success ? m.Index + m.Length : -1;
        }

        private static bool TryParseStringValue(string json, string key, out string value)
        {
            value = null;
            int start = FindValueStart(json, key);
            if (start < 0 || start >= json.Length || json[start] != '"') return false;

            var sb = new StringBuilder();
            for (int i = start + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '\\' && i + 1 < json.Length)
                {
                    char n = json[++i];
                    switch (n)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        default: sb.Append(n); break; // \" \\ \/
                    }
                    continue;
                }
                if (c == '"')
                {
                    value = sb.ToString();
                    return true;
                }
                sb.Append(c);
            }
            return false;
        }

        private static string ParseStringValue(string json, string key, string fallback)
        {
            string value;
            return TryParseStringValue(json, key, out value) ? value : fallback;
        }

        private static float ParseFloatValue(string json, string key, float fallback)
        {
            int start = FindValueStart(json, key);
            if (start < 0 || start >= json.Length) return fallback;

            // A quoted number ("1.5") is accepted too.
            if (json[start] == '"')
            {
                string quoted;
                if (!TryParseStringValue(json, key, out quoted)) return fallback;
                return ParseFloatToken(quoted, fallback);
            }

            int end = start;
            while (end < json.Length)
            {
                char c = json[end];
                if (char.IsDigit(c) || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                {
                    end++;
                    continue;
                }
                // Legacy comma-decimal files ("scale": 1,68): a comma directly followed by a
                // digit is a decimal separator. A comma followed by whitespace, a quote or a
                // brace is the field separator and ends the number.
                if (c == ',' && end > start && end + 1 < json.Length && char.IsDigit(json[end + 1]))
                {
                    end++;
                    continue;
                }
                break;
            }
            if (end <= start) return fallback;
            return ParseFloatToken(json.Substring(start, end - start), fallback);
        }

        private static float ParseFloatToken(string token, float fallback)
        {
            if (string.IsNullOrEmpty(token)) return fallback;
            token = token.Trim().Replace(',', '.');
            float result;
            if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                && !float.IsNaN(result) && !float.IsInfinity(result))
                return result;
            return fallback;
        }

        // true or false, quoted or not, in any case. Anything else is the fallback.
        private static bool ParseBoolValue(string json, string key, bool fallback)
        {
            int start = FindValueStart(json, key);
            if (start < 0 || start >= json.Length) return fallback;
            if (json[start] == '"') start++;
            if (string.Compare(json, start, "true", 0, 4, StringComparison.OrdinalIgnoreCase) == 0) return true;
            if (string.Compare(json, start, "false", 0, 5, StringComparison.OrdinalIgnoreCase) == 0) return false;
            return fallback;
        }

        private static int ParseIntValue(string json, string key, int fallback)
        {
            float f = ParseFloatValue(json, key, fallback);
            return Mathf.RoundToInt(f);
        }

        // ========== SAVING ==========

        // Invariant-culture float, shortest round-trip form ("1.68", not "1,68" or "1.680000").
        private static string F(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string Q(string value)
        {
            return "\"" + EscapeJson(value ?? "") + "\"";
        }

        private void SavePresetsConfig(PresetsConfig presets, string customPath = null)
        {
            try
            {
                string configPath;
                if (customPath != null)
                {
                    configPath = customPath;
                }
                else
                {
                    Directory.CreateDirectory(ScoreboardPaths.ConfigDir);
                    configPath = ScoreboardPaths.PresetsPath;
                }

                // The user's own file never holds workshop presets: those are re-read from the
                // pack folders on every start. An export path writes exactly what it is given.
                var teamPresetsToSave = presets.teamPresets;
                var sizePresetsToSave = presets.sizePresets;
                if (customPath == null)
                {
                    teamPresetsToSave = presets.teamPresets.Where(p => string.IsNullOrEmpty(p.packName) || p.packName == "Built-in").ToList();
                    sizePresetsToSave = presets.sizePresets.Where(p => string.IsNullOrEmpty(p.packName) || p.packName == "Built-in").ToList();
                }

                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"formatVersion\": " + PresetsConfig.CurrentFormatVersion + ",");

                sb.AppendLine("  \"teamPresets\": [");
                for (int i = 0; i < teamPresetsToSave.Count; i++)
                {
                    var p = teamPresetsToSave[i];
                    sb.AppendLine("    {");
                    sb.AppendLine("      \"presetName\": " + Q(p.presetName ?? "Preset") + ",");
                    sb.AppendLine("      \"teamName\": " + Q(p.teamName ?? "TEAM") + ",");
                    sb.AppendLine("      \"teamAbbreviation\": " + Q(p.teamAbbreviation) + ",");
                    sb.AppendLine("      \"teamColorHex\": " + Q(p.teamColorHex ?? "#2E59C1") + ",");
                    sb.AppendLine("      \"teamTextColorHex\": " + Q(p.teamTextColorHex ?? "#FFFFFF") + ",");
                    sb.AppendLine("      \"borderColorHex\": " + Q(p.borderColorHex ?? "#1E3A8A") + ",");
                    sb.AppendLine("      \"gradientLeftColorHex\": " + Q(p.gradientLeftColorHex ?? "#FFFFFF") + ",");
                    sb.AppendLine("      \"gradientRightColorHex\": " + Q(p.gradientRightColorHex ?? "#000000") + ",");
                    sb.AppendLine("      \"logoFile\": " + Q(p.logoFile ?? "blueteamlogo.png") + ",");
                    sb.AppendLine("      \"logoWidth\": " + F(p.logoWidth) + ",");
                    sb.AppendLine("      \"logoHeight\": " + F(p.logoHeight) + ",");
                    sb.AppendLine("      \"logoOffsetX\": " + F(p.logoOffsetX) + ",");
                    sb.AppendLine("      \"logoOffsetY\": " + F(p.logoOffsetY) + ",");
                    sb.AppendLine("      \"minimapPlayerColorHex\": " + Q(p.minimapPlayerColorHex) + ",");
                    sb.AppendLine("      \"minimapNumberColorHex\": " + Q(p.minimapNumberColorHex) + ",");
                    sb.AppendLine("      \"trlPresetName\": " + Q(p.trlPresetName));
                    sb.Append("    }");
                    if (i < teamPresetsToSave.Count - 1) sb.Append(",");
                    sb.AppendLine();
                }
                sb.AppendLine("  ],");

                sb.AppendLine("  \"sizePresets\": [");
                for (int i = 0; i < sizePresetsToSave.Count; i++)
                {
                    var p = sizePresetsToSave[i];
                    sb.AppendLine("    {");
                    sb.AppendLine("      \"presetName\": " + Q(p.presetName ?? "Size Preset") + ",");
                    sb.AppendLine("      \"styleId\": " + Q(string.IsNullOrEmpty(p.styleId) ? "classic" : p.styleId) + ",");
                    sb.AppendLine("      \"scorebugAnchor\": " + Q(string.IsNullOrEmpty(p.scorebugAnchor) ? "TopCenter" : p.scorebugAnchor) + ",");
                    sb.AppendLine("      \"flipLayout\": " + (p.flipLayout ? "true" : "false") + ",");
                    sb.AppendLine("      \"scorebugPositionUnits\": " + Q(string.IsNullOrEmpty(p.scorebugPositionUnits) ? ScorebugAnchorLayout.Screen : p.scorebugPositionUnits) + ",");
                    sb.AppendLine("      \"scoreboardX\": " + F(p.scoreboardX) + ",");
                    sb.AppendLine("      \"scoreboardY\": " + F(p.scoreboardY) + ",");
                    sb.AppendLine("      \"scoreboardScale\": " + F(p.scoreboardScale) + ",");
                    sb.AppendLine("      \"leagueLogoFile\": " + Q(p.leagueLogoFile ?? "nhl.png") + ",");
                    sb.AppendLine("      \"leagueLogoOffsetX\": " + F(p.leagueLogoOffsetX) + ",");
                    sb.AppendLine("      \"leagueLogoOffsetY\": " + F(p.leagueLogoOffsetY) + ",");
                    sb.AppendLine("      \"leagueLogoWidth\": " + F(p.leagueLogoWidth) + ",");
                    sb.AppendLine("      \"leagueLogoHeight\": " + F(p.leagueLogoHeight) + ",");
                    sb.AppendLine("      \"leagueLogoSectionWidth\": " + F(p.leagueLogoSectionWidth) + ",");
                    sb.AppendLine("      \"leagueLogoSectionColorHex\": " + Q(p.leagueLogoSectionColorHex) + ",");
                    sb.AppendLine("      \"leagueLogoSectionBorderColorHex\": " + Q(p.leagueLogoSectionBorderColorHex) + ",");
                    sb.AppendLine("      \"periodBoxWidth\": " + F(p.periodBoxWidth) + ",");
                    sb.AppendLine("      \"periodBoxColorHex\": " + Q(p.periodBoxColorHex) + ",");
                    sb.AppendLine("      \"periodBoxBorderColorHex\": " + Q(p.periodBoxBorderColorHex) + ",");
                    sb.AppendLine("      \"periodTextColorHex\": " + Q(p.periodTextColorHex) + ",");
                    sb.AppendLine("      \"timeBoxWidth\": " + F(p.timeBoxWidth) + ",");
                    sb.AppendLine("      \"timeBoxColorHex\": " + Q(p.timeBoxColorHex) + ",");
                    sb.AppendLine("      \"timeBoxBorderColorHex\": " + Q(p.timeBoxBorderColorHex) + ",");
                    sb.AppendLine("      \"timeTextColorHex\": " + Q(p.timeTextColorHex) + ",");
                    sb.AppendLine("      \"lineupPopupOffsetY\": " + F(p.lineupPopupOffsetY) + ",");
                    sb.AppendLine("      \"lineupPopupOffsetX\": " + F(p.lineupPopupOffsetX) + ",");
                    sb.AppendLine("      \"blueStatPopupOffsetX\": " + F(p.blueStatPopupOffsetX) + ",");
                    sb.AppendLine("      \"redStatPopupOffsetX\": " + F(p.redStatPopupOffsetX) + ",");
                    sb.AppendLine("      \"statPopupOffsetY\": " + F(p.statPopupOffsetY) + ",");
                    sb.AppendLine("      \"scoringSummaryX\": " + F(p.scoringSummaryX) + ",");
                    sb.AppendLine("      \"scoringSummaryY\": " + F(p.scoringSummaryY) + ",");
                    sb.AppendLine("      \"scoringSummaryScale\": " + F(p.scoringSummaryScale) + ",");
                    sb.AppendLine("      \"periodSummaryX\": " + F(p.periodSummaryX) + ",");
                    sb.AppendLine("      \"periodSummaryY\": " + F(p.periodSummaryY) + ",");
                    sb.AppendLine("      \"periodSummaryScale\": " + F(p.periodSummaryScale) + ",");
                    sb.AppendLine("      \"goalOverlayOffsetX\": " + F(p.goalOverlayOffsetX) + ",");
                    sb.AppendLine("      \"goalOverlayWidth\": " + F(p.goalOverlayWidth) + ",");
                    sb.AppendLine("      \"goalOverlayHeight\": " + F(p.goalOverlayHeight) + ",");
                    sb.AppendLine("      \"animationLogoWidth\": " + F(p.animationLogoWidth) + ",");
                    sb.AppendLine("      \"animationLogoHeight\": " + F(p.animationLogoHeight) + ",");
                    sb.AppendLine("      \"statPopupSlideDistance\": " + F(p.statPopupSlideDistance) + ",");
                    sb.AppendLine("      \"lineupPopupSlideDistance\": " + F(p.lineupPopupSlideDistance) + ",");
                    sb.AppendLine("      \"scoringSummarySlideDistance\": " + F(p.scoringSummarySlideDistance) + ",");
                    sb.AppendLine("      \"periodSummarySlideDistance\": " + F(p.periodSummarySlideDistance) + ",");
                    sb.AppendLine("      \"statPopupWidth\": " + F(p.statPopupWidth) + ",");
                    sb.AppendLine("      \"statPopupHeight\": " + F(p.statPopupHeight) + ",");
                    sb.AppendLine("      \"lineupPopupWidth\": " + F(p.lineupPopupWidth) + ",");
                    sb.AppendLine("      \"lineupPopupHeight\": " + F(p.lineupPopupHeight) + ",");
                    sb.AppendLine("      \"scoringSummaryWidth\": " + F(p.scoringSummaryWidth) + ",");
                    sb.AppendLine("      \"scoringSummaryHeight\": " + F(p.scoringSummaryHeight) + ",");
                    sb.AppendLine("      \"periodSummaryWidth\": " + F(p.periodSummaryWidth) + ",");
                    sb.AppendLine("      \"periodSummaryHeight\": " + F(p.periodSummaryHeight) + ",");
                    sb.AppendLine("      \"gameSummaryOffsetX\": " + F(p.gameSummaryOffsetX) + ",");
                    sb.AppendLine("      \"gameSummaryOffsetY\": " + F(p.gameSummaryOffsetY) + ",");
                    sb.AppendLine("      \"gameSummarySlideDistance\": " + F(p.gameSummarySlideDistance) + ",");
                    sb.AppendLine("      \"gameSummaryWidth\": " + F(p.gameSummaryWidth) + ",");
                    sb.AppendLine("      \"gameSummaryHeight\": " + F(p.gameSummaryHeight));
                    sb.Append("    }");
                    if (i < sizePresetsToSave.Count - 1) sb.Append(",");
                    sb.AppendLine();
                }
                sb.AppendLine("  ]");
                sb.AppendLine("}");

                File.WriteAllText(configPath, sb.ToString());
                Debug.Log("[Scoreboard] Presets saved" + (customPath != null ? " to " + customPath : ""));
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to save presets: " + e);
            }
        }

        private static string EscapeJson(string str)
        {
            if (string.IsNullOrEmpty(str)) return str ?? "";
            return str.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");
        }

        // ========== DEFAULTS ==========

        /// <summary>
        /// What a player with no presets file starts with: the two sides of the bar and the
        /// layout the mod ships, each with a plain version that has no logo. Kept in step with the
        /// ScoreboardPresets.json beside the DLL, which is what most people actually get - this
        /// is the fallback for anyone whose copy is missing or unreadable.
        /// </summary>
        private void InitializeDefaultPresets(PresetsConfig presets)
        {
            presets.formatVersion = PresetsConfig.CurrentFormatVersion;

            if (presets.teamPresets.Count == 0)
            {
                presets.teamPresets.Add(ShippedBlue());
                presets.teamPresets.Add(ShippedRed());
                AddShippedPlainTeams(presets);
            }

            if (presets.sizePresets.Count == 0)
            {
                // A layout preset carries the style, where the scorebug sits and the league
                // logo, so that is all this sets; the rest of a SizePreset still round-trips to
                // disk but is no longer applied - see ScoreboardConfig.ApplySizePreset. Built in
                // code, so the field initialisers fill everything else in, including the
                // position, which they hold as a percentage of the screen.
                presets.sizePresets.Add(new SizePreset
                {
                    presetName = "Classic PPHL",
                    styleId = ScorebugStyleRegistry.Classic.Id,
                    scorebugAnchor = ScorebugAnchorLayout.Default,
                    leagueLogoFile = "PPHL.png"
                });
                AddShippedPlainLayout(presets);
            }
        }

        private static TeamPreset ShippedBlue()
        {
            return new TeamPreset
            {
                presetName = "BLU",
                teamName = "BLU",
                teamColorHex = "#00205b",
                teamTextColorHex = "#FFFFFF",
                borderColorHex = "#FFFFFF",
                gradientLeftColorHex = "#FFFFFF",
                gradientRightColorHex = "#000000",
                logoFile = "leaguelogo.png"
            };
        }

        private static TeamPreset ShippedRed()
        {
            return new TeamPreset
            {
                presetName = "RED",
                teamName = "RED",
                teamColorHex = "#ce1126",
                teamTextColorHex = "#FFFFFF",
                borderColorHex = "#FFFFFF",
                gradientLeftColorHex = "#FFFFFF",
                gradientRightColorHex = "#000000",
                logoFile = "leaguelogo.png"
            };
        }

        private const string PlainSuffix = " (NO LOGO)";
        private const string PlainLayoutName = "Classic (no logo)";

        private static void AddShippedPlainTeams(PresetsConfig presets)
        {
            foreach (var team in new[] { ShippedBlue(), ShippedRed() })
            {
                team.presetName += PlainSuffix;
                team.logoFile = "";
                if (!presets.teamPresets.Any(p => SameName(p.presetName, team.presetName)))
                    presets.teamPresets.Add(team);
            }
        }

        private static void AddShippedPlainLayout(PresetsConfig presets)
        {
            if (presets.sizePresets.Any(p => SameName(p.presetName, PlainLayoutName))) return;
            presets.sizePresets.Add(new SizePreset
            {
                presetName = PlainLayoutName,
                styleId = ScorebugStyleRegistry.Classic.Id,
                scorebugAnchor = ScorebugAnchorLayout.Default,
                leagueLogoFile = ""
            });
        }

        private static bool SameName(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Brings a player's own presets file up to what the mod ships now. The shipped file is
        /// only copied in when there is no file at all, so without this nobody who already has
        /// the mod would ever see a change to it.
        ///
        /// BLU is only recoloured while it is still exactly the preset that shipped - white with
        /// navy text - and the plain presets are only added under names that are free, so nothing
        /// a player made or edited is touched. Colours already on the scorebug are not either.
        /// </summary>
        private static void UpgradeShippedPresets(PresetsConfig presets)
        {
            foreach (var p in presets.teamPresets)
            {
                if (!SameName(p.presetName, "BLU") || !SameName(p.teamColorHex, "#FFFFFF")
                    || !SameName(p.teamTextColorHex, "#00205b") || !SameName(p.borderColorHex, "#00205b"))
                    continue;

                var now = ShippedBlue();
                p.teamColorHex = now.teamColorHex;
                p.teamTextColorHex = now.teamTextColorHex;
                p.borderColorHex = now.borderColorHex;
            }

            AddShippedPlainTeams(presets);
            AddShippedPlainLayout(presets);
            presets.formatVersion = PresetsConfig.CurrentFormatVersion;
        }
    }
}
