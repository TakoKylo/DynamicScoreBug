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
            // Reached as the last stretch of the ADVANCED tab rather than as a tab of its own, so
            // it introduces itself with a heading instead of sitting flush against the tab strip.
            container.Add(GameUI.Heading("TESTS"));
            container.Add(GameUI.Note(
                "Fires the real popups and animations on the real scorebug. Open the PREVIEW window and the scorebug moves into it, so they "
                + "play there where you can watch them; with it closed they play on the bug on screen, which means in a game. Every one of "
                + "them works with no game running: LINEUP and SCORING SUMMARY fall back to made-up names when there is nobody on the teams "
                + "and nothing has been scored. The panel stays open."));

            // Read at click time, not here: these grids outlive a rebuild, and the preview builds
            // its own copy of them.
            Func<CustomBroadcastScoreboard> sbRef = () => _scoreboardReference;

            // ---- Popups ----
            var popups = AddCfgSection(container, "Popups");
            var popupGrid = MakeButtonGrid();
            popupGrid.Add(MakeTestButton("SHOT SPEED", "Both teams", () => { var sb = sbRef(); if (sb != null) sb.TestShotSpeedPopup(); }));
            popupGrid.Add(MakeTestButton("SAVE %", "Both goalies", () => { var sb = sbRef(); if (sb != null) sb.TestSavePercentagePopup(); }));
            popupGrid.Add(MakeTestButton("LINEUP", "Production staff", () => { var sb = sbRef(); if (sb != null) sb.TestLineupPopup(); }));
            popupGrid.Add(MakeTestButton("SCORING SUMMARY", null, () => { var sb = sbRef(); if (sb != null) sb.TestScoringSummary(); }));
            popupGrid.Add(MakeTestButton("PERIOD SUMMARY", null, () => { var sb = sbRef(); if (sb != null) sb.TestPeriodSummary(); }));
            popupGrid.Add(MakeTestButton("GAME SUMMARY", "Stats and three stars", () => { var sb = sbRef(); if (sb != null) sb.TestEndOfGameSummary(); }));
            popups.Add(popupGrid);

            // ---- Ruleset ----
            var ruleset = AddCfgSection(container, "Ruleset calls & penalties");
            var rulesetGrid = MakeButtonGrid();
            rulesetGrid.Add(MakeTestButton("RULESET CALL", "A different one each time", () => { var sb = sbRef(); if (sb != null) sb.TestRulesetCall(); }));
            rulesetGrid.Add(MakeTestButton("PENALTY CLOCKS", "On for 20 seconds, or off", () => { var sb = sbRef(); if (sb != null) sb.TestPenaltyClocks(); }));
            ruleset.Add(rulesetGrid);

            // ---- Goal animations ----
            var goals = AddCfgSection(container, "Goal animations");
            var goalGrid = MakeButtonGrid();
            goalGrid.Add(MakeTestButton("BLUE GOAL", null, () => { var sb = sbRef(); if (sb != null) sb.TestGoalAnimation(PlayerTeam.Blue); }));
            goalGrid.Add(MakeTestButton("RED GOAL", null, () => { var sb = sbRef(); if (sb != null) sb.TestGoalAnimation(PlayerTeam.Red); }));
            goals.Add(goalGrid);

            // ---- Win animations ----
            var wins = AddCfgSection(container, "Win animations");
            var winGrid = MakeButtonGrid();
            winGrid.Add(MakeTestButton("BLUE WIN", null, () => { var sb = sbRef(); if (sb != null) sb.TestWinAnimation(PlayerTeam.Blue, false); }));
            winGrid.Add(MakeTestButton("BLUE SHUTOUT", null, () => { var sb = sbRef(); if (sb != null) sb.TestWinAnimation(PlayerTeam.Blue, true); }));
            winGrid.Add(MakeTestButton("RED WIN", null, () => { var sb = sbRef(); if (sb != null) sb.TestWinAnimation(PlayerTeam.Red, false); }));
            winGrid.Add(MakeTestButton("RED SHUTOUT", null, () => { var sb = sbRef(); if (sb != null) sb.TestWinAnimation(PlayerTeam.Red, true); }));
            winGrid.Add(MakeTestButton("HIDE WIN BANNER", null, () => { var sb = sbRef(); if (sb != null) sb.TestHideWinAnimation(); }));
            wins.Add(winGrid);

            // ---- Overtime & shootout ----
            var ot = AddCfgSection(container, "Overtime & shootout");
            var otGrid = MakeButtonGrid();
            // The shootout scoreboard has its own mode, so it needs a way to be shown on its own
            // rather than only as the win banner that ends it.
            otGrid.Add(MakeTestButton("BLUE OT WIN", null, () => { var sb = sbRef(); if (sb != null) sb.TestOTWin(PlayerTeam.Blue); }));
            otGrid.Add(MakeTestButton("RED OT WIN", null, () => { var sb = sbRef(); if (sb != null) sb.TestOTWin(PlayerTeam.Red); }));
            otGrid.Add(MakeTestButton("BLUE SHOOTOUT WIN", null, () => { var sb = sbRef(); if (sb != null) sb.TestShootoutWin(PlayerTeam.Blue); }));
            otGrid.Add(MakeTestButton("RED SHOOTOUT WIN", null, () => { var sb = sbRef(); if (sb != null) sb.TestShootoutWin(PlayerTeam.Red); }));
            ot.Add(otGrid);

            // ---- Meme mode ----
            //
            // A corner hit is the one event in the mod nobody can produce on demand - waiting for
            // one is the joke - so the only way to check the clip half is to fire it by hand.
            var memeTests = AddCfgSection(container, "Meme mode");
            var memeGrid = MakeButtonGrid();
            memeGrid.Add(MakeTestButton("CORNER HIT", "Plays a random clip",
                () => { var sb = sbRef(); if (sb != null) sb.TestMemeCorner(); }));
            memeTests.Add(memeGrid);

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
