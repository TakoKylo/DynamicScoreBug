using System;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private void BuildGeneralTab(UITK.VisualElement container)
        {
            // ---- Scoreboard ----
            var scoreboard = AddCfgSection(container, "Scoreboard", "The broadcast scorebug that replaces the game's own.");

            scoreboard.Add(MakeToggleRow("ENABLE SCOREBOARD",
                "Show the broadcast scorebug and hide the game's scorebug", _config.enableCustomScoreboard, value =>
            {
                _config.enableCustomScoreboard = value;
                SaveScoreboardConfig(_config);
                if (_scoreboardReference == null) return;

                if (value)
                {
                    _scoreboardReference.RefreshScoreboardUI();
                    return;
                }

                _scoreboardReference.RemoveScoreboardUI();
                foreach (Scoreboard sb in UnityEngine.Object.FindObjectsByType<Scoreboard>(FindObjectsSortMode.None))
                    sb.gameObject.SetActive(true);
                try
                {
                    var uiGameState = MonoBehaviourSingleton<UIManager>.Instance?.GameState;
                    if (uiGameState != null) uiGameState.Show();
                }
                catch (Exception e) { Debug.LogError("[Scoreboard] Failed to show UIGameState: " + e); }
            }));

            scoreboard.Add(MakeToggleRow("ENABLE ANIMATIONS",
                "Goal, win, overtime and shootout animations on the scorebug", _config.enableAnimations, value =>
            {
                _config.enableAnimations = value;
                SaveScoreboardConfig(_config);
            }));

            scoreboard.Add(MakeToggleRow("ENABLE POPUPS",
                "Shot speed, save %, lineup and summary popups under the scorebug", _config.enablePopups, value =>
            {
                _config.enablePopups = value;
                SaveScoreboardConfig(_config);
            }));

            scoreboard.Add(MakeSliderRow("SCOREBOARD OPACITY",
                "Fill opacity of every section; text stays solid", _config.scoreboardOpacity, 0f, 1f, value =>
            {
                _config.scoreboardOpacity = value;
                SaveAndReopacity();
            }));

            // ---- ToasterReskinLoader ----
            bool trl = Integration.ToasterReskinLoaderColorSync.IsToasterLoaderAvailable;
            var trlCard = AddCfgSection(container, "ToasterReskinLoader",
                trl ? "Installed. While these are on, the scorebug OWNS these values inside ToasterReskinLoader: it overwrites them so jerseys, sticks and the minimap match the broadcast. Switching one off stops the scorebug pushing, but does not put ToasterReskinLoader's previous values back - its own menu is where you set those again."
                    : "ToasterReskinLoader is not installed. These settings do nothing until it is.");

            trlCard.Add(MakeToggleRow("SYNC TEAM COLORS AND NAMES",
                "Overwrite ToasterReskinLoader's blue and red team colours and team names with the scorebug's, and switch its custom team colours on. Off stops pushing; it does not restore",
                _config.syncTeamColorsToTRL, value =>
            {
                _config.syncTeamColorsToTRL = value;
                SaveScoreboardConfig(_config);
                // Re-apply so enabling it pushes to TRL immediately.
                if (_scoreboardReference != null) _scoreboardReference.ApplyConfigChanges(_config);
            }, enabled: trl));

            trlCard.Add(MakeToggleRow("SYNC MINIMAP NUMBER COLORS",
                "Overwrite ToasterReskinLoader's minimap player-number colours with the team text colours, or with the minimap number colours under Advanced. Off stops pushing; it does not restore",
                _config.enableMinimapColors, value =>
            {
                _config.enableMinimapColors = value;
                SaveScoreboardConfig(_config);
                if (_scoreboardReference != null) _scoreboardReference.ApplyConfigChanges(_config);
            }, enabled: trl));

            // ---- Production staff ----
            var staff = AddCfgSection(container, "Production staff", "Names shown on the lineup popup. Leave a field empty to hide it.");

            staff.Add(MakeTextRow("PLAY-BY-PLAY", null, _config.playByPlayName, value =>
            {
                _config.playByPlayName = value;
                SaveAndRebuildScoreboard();
            }));
            staff.Add(MakeTextRow("COLOR COMMENTATOR", null, _config.colorCommentatorName, value =>
            {
                _config.colorCommentatorName = value;
                SaveAndRebuildScoreboard();
            }));
            staff.Add(MakeTextRow("PRODUCER", null, _config.producerName, value =>
            {
                _config.producerName = value;
                SaveAndRebuildScoreboard();
            }));

            // ---- Debug ----
            var debug = AddCfgSection(container, "Debug");
            debug.Add(MakeToggleRow("ENABLE DEBUG LOGS",
                "Write the scorebug's verbose log lines to Player.log", _config.enableDebugLogs, value =>
            {
                _config.enableDebugLogs = value;
                SaveScoreboardConfig(_config);
            }));
        }
    }
}
