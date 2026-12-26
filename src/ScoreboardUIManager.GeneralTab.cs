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
                    _scoreboardReference.RefreshScoreboardUI(_config);
                    return;
                }

                // Takes our scorebug down and hands the top of the screen back to the game's own.
                _scoreboardReference.DisableCustomScoreboard();
            }));

            // These are read off the scorebug's OWN copy of the config, at the moment an
            // animation fires, a popup is shown, the clock is drawn or a log line is written. The
            // panel's copy is a separate object loaded from disk, so writing the file and stopping
            // there left all of these switches doing nothing until something else happened to
            // rebuild the scorebug - the light apply is what hands it the config the panel is
            // editing.
            scoreboard.Add(MakeToggleRow("ENABLE ANIMATIONS",
                "Goal, win, overtime and shootout animations on the scorebug", _config.enableAnimations, value =>
            {
                _config.enableAnimations = value;
                SaveAndApplyLight();
            }));

            scoreboard.Add(MakeToggleRow("ENABLE POPUPS",
                "Shot speed, save %, lineup and summary popups under the scorebug", _config.enablePopups, value =>
            {
                _config.enablePopups = value;
                SaveAndApplyLight();
            }));

            scoreboard.Add(MakeToggleRow("HUNDREDTHS IN FINAL MINUTE",
                "Switch the clock from minutes and seconds to seconds and hundredths when a period or the warm-up has under a minute left. Face-off, replay and intermission countdowns, and shootouts, stay in minutes and seconds",
                _config.hundredthsInFinalMinute, value =>
            {
                _config.hundredthsInFinalMinute = value;
                SaveAndApplyLight();
            }));

            scoreboard.Add(MakeToggleRow("UNCLIPPED LOGOS",
                "Let a team crest stand over the bar at any size, rather than sitting in the row it belongs to. Off, LOGO SIZE 50 fills that row exactly and anything smaller sits inside it with the chip around it; only past 50, where the crest is bigger than the row, is it lifted clear - so the slider works over its whole range either way. On, even a small crest is drawn over the bar instead of in a chip. The league logo is never held either way",
                _config.unclippedLogos, value =>
            {
                _config.unclippedLogos = value;
                SaveAndRebuildScoreboard();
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
                trl ? "Installed. While the sync is on, the scorebug OWNS these values inside ToasterReskinLoader: it overwrites them so the minimap, the team and position select screens and the announcements match the broadcast. Switching the sync off hands ToasterReskinLoader its own colours back, so it draws those again - but the values the scorebug wrote stay in its profile, and its own menu is where you set them."
                    : "ToasterReskinLoader is not installed. These settings do nothing until it is.");

            // One switch for everything the scorebug writes into ToasterReskinLoader. It used to be
            // two, split colours-and-names from minimap numbers, which only ever meant a switch
            // that looked like it governed the sync and did not. They are one decision - let the
            // scorebug own what TRL draws, or leave it alone - so they are one switch.
            trlCard.Add(MakeToggleRow("SYNC COLORS AND NAMES",
                "Overwrite ToasterReskinLoader's team colours, team names and minimap player-number colours with the scorebug's, and switch its custom team colours on. Minimap numbers use the colours under Advanced, or the team text colours if those are empty. Team colours are pushed as they are - a white team colour makes white minimap icons, because ToasterReskinLoader has no separate colour for those. The team TEXT colours are used on top of them: on the team select buttons, the position markers and any scoreboard rows ToasterReskinLoader fills with the team colour. Switching this off stops pushing AND switches ToasterReskinLoader's custom team colours off again, so it goes straight back to drawing its own, minimap icons included. The values the scorebug wrote stay in its profile, and minimap player-number colours stay as pushed - reset those in its own menu",
                _config.syncTeamColorsToTRL, value =>
            {
                _config.syncTeamColorsToTRL = value;
                SaveScoreboardConfig(_config);
                // Re-apply so enabling it pushes to TRL immediately.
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
                SaveAndApplyLight();
            }));
        }
    }
}
