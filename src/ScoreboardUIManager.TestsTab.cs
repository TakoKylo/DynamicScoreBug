using System;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;
using PUI = global::UI;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private void BuildTestsTab(UITK.VisualElement container)
        {
            var intro = GameUI.Note(
                "Fires the real popups and animations on the scorebug, so they only show while you are in a game. The panel stays open.");
            intro.style.marginTop = 0;
            container.Add(intro);

            var sb = _scoreboardReference;

            // ---- Popups ----
            var popups = AddCfgSection(container, "Popups");
            var popupGrid = MakeButtonGrid();
            popupGrid.Add(MakeTestButton("SHOT SPEED", "Both teams", () => { if (sb != null) sb.TestShotSpeedPopup(); }));
            popupGrid.Add(MakeTestButton("SAVE %", "Both goalies", () => { if (sb != null) sb.TestSavePercentagePopup(); }));
            popupGrid.Add(MakeTestButton("LINEUP", "Production staff", () => { if (sb != null) sb.TestLineupPopup(); }));
            popupGrid.Add(MakeTestButton("SCORING SUMMARY", null, () => { if (sb != null) sb.TestScoringSummary(); }));
            popupGrid.Add(MakeTestButton("PERIOD SUMMARY", null, () => { if (sb != null) sb.TestPeriodSummary(); }));
            popupGrid.Add(MakeTestButton("GAME SUMMARY", "Stats and three stars", () => { if (sb != null) sb.TestEndOfGameSummary(); }));
            popups.Add(popupGrid);

            // ---- Goal animations ----
            var goals = AddCfgSection(container, "Goal animations");
            var goalGrid = MakeButtonGrid();
            goalGrid.Add(MakeTestButton("BLUE GOAL", null, () => { if (sb != null) sb.TestGoalAnimation(PlayerTeam.Blue); }));
            goalGrid.Add(MakeTestButton("RED GOAL", null, () => { if (sb != null) sb.TestGoalAnimation(PlayerTeam.Red); }));
            goals.Add(goalGrid);

            // ---- Win animations ----
            var wins = AddCfgSection(container, "Win animations");
            var winGrid = MakeButtonGrid();
            winGrid.Add(MakeTestButton("BLUE WIN", null, () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Blue, false); }));
            winGrid.Add(MakeTestButton("BLUE SHUTOUT", null, () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Blue, true); }));
            winGrid.Add(MakeTestButton("RED WIN", null, () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Red, false); }));
            winGrid.Add(MakeTestButton("RED SHUTOUT", null, () => { if (sb != null) sb.TestWinAnimation(PlayerTeam.Red, true); }));
            winGrid.Add(MakeTestButton("HIDE WIN BANNER", null, () => { if (sb != null) sb.TestHideWinAnimation(); }));
            wins.Add(winGrid);

            // ---- Overtime & shootout ----
            var ot = AddCfgSection(container, "Overtime & shootout");
            var otGrid = MakeButtonGrid();
            // The shootout scoreboard has its own mode, so it needs a way to be shown on its own
            // rather than only as the win banner that ends it.
            otGrid.Add(MakeTestButton("START SHOOTOUT", "Shootout scoreboard", () => { if (sb != null) sb.TestShootoutStart(); }));
            otGrid.Add(MakeTestButton("BLUE OT WIN", null, () => { if (sb != null) sb.TestOTWin(PlayerTeam.Blue); }));
            otGrid.Add(MakeTestButton("RED OT WIN", null, () => { if (sb != null) sb.TestOTWin(PlayerTeam.Red); }));
            otGrid.Add(MakeTestButton("BLUE SHOOTOUT WIN", null, () => { if (sb != null) sb.TestShootoutWin(PlayerTeam.Blue); }));
            otGrid.Add(MakeTestButton("RED SHOOTOUT WIN", null, () => { if (sb != null) sb.TestShootoutWin(PlayerTeam.Red); }));
            ot.Add(otGrid);

            // ---- Chat commands ----
            var commands = AddCfgSection(container, "Chat commands",
                "Typed in the game chat while in a game. They are intercepted on your side and never sent to the server.");
            var table = GameUI.Table(false,
                GameUI.Column("Command", "COMMAND", fit: true),
                GameUI.Column("Does", "DOES", grow: 1f));
            AddCommandRow(table, "/shotspeed", "Puck speed popup for both teams");
            AddCommandRow(table, "/shotspeedb", "Puck speed popup, blue team only");
            AddCommandRow(table, "/shotspeedr", "Puck speed popup, red team only");
            AddCommandRow(table, "/save%", "Save percentage popup for both goalies");
            AddCommandRow(table, "/save%b", "Save percentage, blue goalie only");
            AddCommandRow(table, "/save%r", "Save percentage, red goalie only");
            AddCommandRow(table, "/lineup", "Lineup popup with the production staff");
            AddCommandRow(table, "/summarys", "Scoring summary popup");
            AddCommandRow(table, "/summaryp", "Period summary popup");
            AddCommandRow(table, "/summaryg", "Game summary with stats and three stars");
            commands.Add(table);
        }

        private static void AddCommandRow(PUI.Table table, string command, string description)
        {
            var cmd = new UITK.Label(command);
            cmd.style.marginRight = 16;

            var desc = new UITK.Label(description);
            desc.style.whiteSpace = UITK.WhiteSpace.Normal;
            desc.style.flexShrink = 1;

            var row = GameUI.AddRow(table, cmd, desc);
            MarkSearchable(row, command, description);
        }
    }
}
