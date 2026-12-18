using System;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private void BuildTestsTab(UITK.VisualElement container)
        {
            container.Add(ScorebugTheme.MakeNote(
                "Fires the real popups and animations on the scorebug, so they only show while you are in a game. The panel stays open.",
                ScorebugTheme.TextMuted));

            var sb = _scoreboardReference;

            // ---- Popups ----
            var popups = AddCfgSection(container, "Popups");
            var popupGrid = MakeTileGrid();
            popupGrid.Add(MakeTile("Shot speed", "Both teams", () => { if (sb != null) sb.TestShotSpeedPopup(); }));
            popupGrid.Add(MakeTile("Save %", "Both goalies", () => { if (sb != null) sb.TestSavePercentagePopup(); }));
            popupGrid.Add(MakeTile("Lineup", "Production staff", () => { if (sb != null) sb.TestLineupPopup(); }));
            popupGrid.Add(MakeTile("Scoring summary", null, () => { if (sb != null) sb.TestScoringSummary(); }));
            popupGrid.Add(MakeTile("Period summary", null, () => { if (sb != null) sb.TestPeriodSummary(); }));
            popupGrid.Add(MakeTile("Game summary", "Stats and three stars", () => { if (sb != null) sb.TestEndOfGameSummary(); }));
            popups.Add(popupGrid);

            // ---- Goal animations ----
            var goals = AddCfgSection(container, "Goal animations");
            var goalGrid = MakeTileGrid();
            goalGrid.Add(MakeTile("Goal", "Blue", () => { if (sb != null) sb.TestGoalAnimation(PlayerTeam.Blue); }));
            goalGrid.Add(MakeTile("Goal", "Red", () => { if (sb != null) sb.TestGoalAnimation(PlayerTeam.Red); }));
            goals.Add(goalGrid);

            // ---- Win animations ----
            var wins = AddCfgSection(container, "Win animations");
            var winGrid = MakeTileGrid();
            winGrid.Add(MakeTile("Win", "Blue", () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Blue, false); }));
            winGrid.Add(MakeTile("Shutout", "Blue", () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Blue, true); }));
            winGrid.Add(MakeTile("Win", "Red", () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Red, false); }));
            winGrid.Add(MakeTile("Shutout", "Red", () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Red, true); }));
            winGrid.Add(MakeTile("Hide win banner", null, () => { if (sb != null) sb.TestHideWinAnimation(); }));
            wins.Add(winGrid);

            // ---- Overtime & shootout ----
            var ot = AddCfgSection(container, "Overtime & shootout");
            var otGrid = MakeTileGrid();
            // The shootout scoreboard has its own mode, so it needs a way to be shown on its own
            // rather than only as the win banner that ends it.
            otGrid.Add(MakeTile("Start shootout", "Shootout scoreboard", () => { if (sb != null) sb.TestShootoutStart(); }));
            otGrid.Add(MakeTile("OT win", "Blue", () => { if (sb != null) sb.TestOTWin(PlayerTeam.Blue); }));
            otGrid.Add(MakeTile("OT win", "Red", () => { if (sb != null) sb.TestOTWin(PlayerTeam.Red); }));
            otGrid.Add(MakeTile("Shootout win", "Blue", () => { if (sb != null) sb.TestShootoutWin(PlayerTeam.Blue); }));
            otGrid.Add(MakeTile("Shootout win", "Red", () => { if (sb != null) sb.TestShootoutWin(PlayerTeam.Red); }));
            ot.Add(otGrid);

            // ---- Chat commands ----
            var commands = AddCfgSection(container, "Chat commands",
                "Typed in the game chat while in a game. They are intercepted on your side and never sent to the server.");
            AddCommandRow(commands, "/shotspeed", "Puck speed popup for both teams");
            AddCommandRow(commands, "/shotspeedb", "Puck speed popup, blue team only");
            AddCommandRow(commands, "/shotspeedr", "Puck speed popup, red team only");
            AddCommandRow(commands, "/save%", "Save percentage popup for both goalies");
            AddCommandRow(commands, "/save%b", "Save percentage, blue goalie only");
            AddCommandRow(commands, "/save%r", "Save percentage, red goalie only");
            AddCommandRow(commands, "/lineup", "Lineup popup with the production staff");
            AddCommandRow(commands, "/summarys", "Scoring summary popup");
            AddCommandRow(commands, "/summaryp", "Period summary popup");
            AddCommandRow(commands, "/summaryg", "Game summary with stats and three stars");
        }

        private void AddCommandRow(UITK.VisualElement card, string command, string description)
        {
            var row = ScorebugTheme.MakeRow();
            MarkSearchable(row, command, description);

            var cmd = ScorebugTheme.MakeLabel(command, 13, ScorebugTheme.Accent);
            cmd.style.unityFontStyleAndWeight = FontStyle.Bold;
            cmd.style.letterSpacing = 1;
            cmd.style.minWidth = 140;
            cmd.style.flexShrink = 0;
            row.Add(cmd);

            var desc = ScorebugTheme.MakeRowDescription(description);
            desc.style.marginTop = 0;
            desc.style.fontSize = 12;
            desc.style.flexGrow = 1;
            desc.style.flexShrink = 1;
            desc.style.minWidth = 0;
            row.Add(desc);

            card.Add(row);
        }
    }
}
