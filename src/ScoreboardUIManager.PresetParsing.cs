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
                        string dllDirectory = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                        string defaultPresetsPath = Path.Combine(dllDirectory ?? "", "ScoreboardPresets.json");
                        if (File.Exists(defaultPresetsPath))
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
                    var loaded = ParsePresetsJson(File.ReadAllText(configPath));
                    if (loaded.teamPresets.Count > 0 || loaded.sizePresets.Count > 0)
                    {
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

        private void InitializeDefaultPresets(PresetsConfig presets)
        {
            presets.formatVersion = PresetsConfig.CurrentFormatVersion;

            if (presets.teamPresets.Count == 0)
            {
                presets.teamPresets.Add(new TeamPreset
                {
                    presetName = "PPHL Away",
                    teamName = " Away",
                    teamColorHex = "#FFFFFF",
                    teamTextColorHex = "#00205b",
                    borderColorHex = "#00205b",
                    gradientLeftColorHex = "#FFFFFF",
                    gradientRightColorHex = "#000000",
                    logoFile = "leaguelogo.png",
                    logoWidth = 100f,
                    logoHeight = 100f,
                    logoOffsetX = 93f,
                    logoOffsetY = -37f
                });

                presets.teamPresets.Add(new TeamPreset
                {
                    presetName = "PPHL Home",
                    teamName = " Home",
                    teamColorHex = "#00205b",
                    teamTextColorHex = "#FFFFFF",
                    borderColorHex = "#FFFFFF",
                    gradientLeftColorHex = "#00205b",
                    gradientRightColorHex = "#000000",
                    logoFile = "leaguelogo.png",
                    logoWidth = 100f,
                    logoHeight = 100f,
                    logoOffsetX = 93f,
                    logoOffsetY = -37f
                });
            }

            if (presets.sizePresets.Count == 0)
            {
                presets.sizePresets.Add(new SizePreset
                {
                    presetName = "Normal PPHL",
                    scoreboardX = -350,
                    scoreboardY = 40,
                    scoreboardScale = 1.68f,
                    leagueLogoFile = "PPHL.png",
                    leagueLogoOffsetX = 0,
                    leagueLogoOffsetY = 0,
                    leagueLogoWidth = 50,
                    leagueLogoHeight = 55,
                    lineupPopupOffsetY = 80,
                    lineupPopupOffsetX = 276,
                    blueStatPopupOffsetX = 97,
                    redStatPopupOffsetX = 597,
                    statPopupOffsetY = 11,
                    scoringSummaryX = 276,
                    scoringSummaryY = 70,
                    scoringSummaryScale = 1,
                    periodSummaryX = 276,
                    periodSummaryY = 90,
                    periodSummaryScale = 1,
                    goalOverlayOffsetX = 355,
                    goalOverlayWidth = 741,
                    goalOverlayHeight = 42,
                    animationLogoWidth = 500,
                    animationLogoHeight = 500,
                    statPopupSlideDistance = 18,
                    lineupPopupSlideDistance = 66,
                    scoringSummarySlideDistance = 60,
                    periodSummarySlideDistance = 66,
                    statPopupWidth = 80,
                    statPopupHeight = 20,
                    lineupPopupWidth = 735,
                    lineupPopupHeight = 40,
                    scoringSummaryWidth = 740,
                    scoringSummaryHeight = 20,
                    periodSummaryWidth = 740,
                    periodSummaryHeight = 40,
                    gameSummaryOffsetX = 940,
                    gameSummaryOffsetY = 100,
                    gameSummarySlideDistance = 160,
                    gameSummaryWidth = 800,
                    gameSummaryHeight = 300
                });
            }
        }
    }
}
