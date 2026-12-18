using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        // Colour rows all follow one shape: read the field, write it back, then run one of the
        // save helpers. These wrappers keep the tab readable.
        private void AddColorRow(UITK.VisualElement card, string title, string description,
            string current, Action<string> set, Action after, bool allowEmpty = false)
        {
            card.Add(MakeColorRow(title, description, current, hex =>
            {
                set(hex);
                after();
            }, allowEmpty));
        }

        private void AddSliderRow(UITK.VisualElement card, string title, string description,
            float current, float min, float max, Action<float> set, Action after, string format = "0.##")
        {
            card.Add(MakeSliderRow(title, description, current, min, max, v =>
            {
                set(v);
                after();
            }, format));
        }

        private void BuildAdvancedTab(UITK.VisualElement container)
        {
            var c = _config;

            // ---- Team names ----
            var names = AddCfgSection(container, "Team names",
                "Shown on the scorebug. Also pushed into ToasterReskinLoader for goal announcements, but only while SYNC TEAM COLORS AND NAMES is on under General.");

            // Neither row calls SyncTeamNames directly any more. SaveAndRebuildScoreboard runs
            // CreateCustomScoreboard, which pushes names to TRL from INSIDE the syncTeamColorsToTRL
            // gate. Calling it straight from the row was both redundant and a bypass: editing a
            // team name overwrote ToasterReskinLoader's names even with that toggle switched off,
            // which is the one thing the toggle is supposed to prevent.
            names.Add(MakeTextRow("BLUE TEAM NAME", "Left side", c.blueTeamName, value =>
            {
                c.blueTeamName = value;
                SaveAndRebuildScoreboard();
            }));
            names.Add(MakeTextRow("RED TEAM NAME", "Right side", c.redTeamName, value =>
            {
                c.redTeamName = value;
                SaveAndRebuildScoreboard();
            }));

            // ---- Team colours ----
            var colors = AddCfgSection(container, "Team colours", "Section fills and the text on them. Type a hex or PICK to open the picker.");
            AddColorRow(colors, "BLUE TEAM COLOR", "Fill of the blue section (and, when synced, the blue team in TRL)", c.blueTeamColorHex, v => c.blueTeamColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(colors, "RED TEAM COLOR", "Fill of the red section (and, when synced, the red team in TRL)", c.redTeamColorHex, v => c.redTeamColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(colors, "BLUE TEXT COLOR", "Name, score and shots on the blue section", c.blueTeamTextColorHex, v => c.blueTeamTextColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(colors, "RED TEXT COLOR", "Name, score and shots on the red section", c.redTeamTextColorHex, v => c.redTeamTextColorHex = v, SaveAndRebuildScoreboard);

            // ---- Minimap numbers ----
            var minimap = AddCfgSection(container, "Minimap numbers",
                "Player numbers on the minimap, through ToasterReskinLoader. Leave empty to follow the team text colour. These only reach the minimap while SYNC MINIMAP NUMBER COLORS is on under General.");
            AddColorRow(minimap, "BLUE MINIMAP NUMBER COLOR", "Empty = blue text colour", c.blueMinimapNumberColorHex, v => c.blueMinimapNumberColorHex = v, SaveAndApplyLight, true);
            AddColorRow(minimap, "RED MINIMAP NUMBER COLOR", "Empty = red text colour", c.redMinimapNumberColorHex, v => c.redMinimapNumberColorHex = v, SaveAndApplyLight, true);

            // ---- Borders & gradients ----
            var borders = AddCfgSection(container, "Borders & gradients");
            AddSliderRow(borders, "BORDER WIDTH", "Outline around every section, in pixels", c.borderWidth, 0f, 10f, v => c.borderWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "BLUE BORDER COLOR", null, c.blueBorderColorHex, v => c.blueBorderColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "RED BORDER COLOR", null, c.redBorderColorHex, v => c.redBorderColorHex = v, SaveAndRebuildScoreboard);
            borders.Add(MakeToggleRow("ENABLE GRADIENTS", "Fade each team section between its left and right colours", c.enableGradients, value =>
            {
                c.enableGradients = value;
                SaveAndRebuildScoreboard();
            }));
            AddColorRow(borders, "BLUE GRADIENT LEFT", null, c.blueGradientLeftColorHex, v => c.blueGradientLeftColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "BLUE GRADIENT RIGHT", null, c.blueGradientRightColorHex, v => c.blueGradientRightColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "RED GRADIENT LEFT", null, c.redGradientLeftColorHex, v => c.redGradientLeftColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "RED GRADIENT RIGHT", null, c.redGradientRightColorHex, v => c.redGradientRightColorHex = v, SaveAndRebuildScoreboard);

            // ---- Section styling ----
            var sections = AddCfgSection(container, "Section styling", "The league logo strip between the teams, and the period and time boxes.");
            AddSliderRow(sections, "LEAGUE LOGO SECTION WIDTH", "Width of the strip the league logo sits on", c.leagueLogoSectionWidth, 10f, 100f, v => c.leagueLogoSectionWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "LEAGUE SECTION COLOR", null, c.leagueLogoSectionColorHex, v => c.leagueLogoSectionColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "LEAGUE SECTION BORDER", null, c.leagueLogoSectionBorderColorHex, v => c.leagueLogoSectionBorderColorHex = v, SaveAndRebuildScoreboard);
            AddSliderRow(sections, "PERIOD BOX WIDTH", null, c.periodBoxWidth, 40f, 200f, v => c.periodBoxWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "PERIOD BOX COLOR", null, c.periodBoxColorHex, v => c.periodBoxColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "PERIOD BOX BORDER", null, c.periodBoxBorderColorHex, v => c.periodBoxBorderColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "PERIOD TEXT COLOR", null, c.periodTextColorHex, v => c.periodTextColorHex = v, SaveAndRebuildScoreboard);
            AddSliderRow(sections, "TIME BOX WIDTH", null, c.timeBoxWidth, 60f, 300f, v => c.timeBoxWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "TIME BOX COLOR", null, c.timeBoxColorHex, v => c.timeBoxColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "TIME BOX BORDER", null, c.timeBoxBorderColorHex, v => c.timeBoxBorderColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "TIME TEXT COLOR", null, c.timeTextColorHex, v => c.timeTextColorHex = v, SaveAndRebuildScoreboard);

            // ---- Logo files ----
            var logoFiles = GetLogoFiles();
            var files = AddCfgSection(container, "Logo files", "PNG files in config/ModHub/Scoreboard/scorebuglogos. Workshop packs drop theirs in here too.");
            files.Add(MakePickerRow("LEAGUE LOGO FILE", "Logo on the strip between the teams", logoFiles, c.leagueLogoFile, value =>
            {
                c.leagueLogoFile = value;
                SaveAndHotswapLogos();
            }));
            files.Add(MakePickerRow("BLUE TEAM LOGO FILE", null, logoFiles, c.blueTeamLogoFile, value =>
            {
                c.blueTeamLogoFile = value;
                SaveAndHotswapLogos();
            }));
            files.Add(MakePickerRow("RED TEAM LOGO FILE", null, logoFiles, c.redTeamLogoFile, value =>
            {
                c.redTeamLogoFile = value;
                SaveAndHotswapLogos();
            }));

            // ---- Logo positions ----
            var positions = AddCfgSection(container, "Logo positions",
                "The league logo is centred on its strip; X and Y nudge it from there. Team logos are placed from the top-left of their section.");
            AddSliderRow(positions, "LEAGUE LOGO X", "Nudge right (+) or left (-) from the centre of the strip", c.leagueLogoOffsetX, -200f, 200f, v => c.leagueLogoOffsetX = v, SaveAndHotswapLogos);
            AddSliderRow(positions, "LEAGUE LOGO Y", "Nudge down (+) or up (-) from the centre of the strip", c.leagueLogoOffsetY, -200f, 200f, v => c.leagueLogoOffsetY = v, SaveAndHotswapLogos);
            AddSliderRow(positions, "BLUE LOGO X", null, c.blueLogoOffsetX, -1000f, 1000f, v => c.blueLogoOffsetX = v, SaveAndHotswapLogos);
            AddSliderRow(positions, "BLUE LOGO Y", null, c.blueLogoOffsetY, -1000f, 1000f, v => c.blueLogoOffsetY = v, SaveAndHotswapLogos);
            AddSliderRow(positions, "RED LOGO X", null, c.redLogoOffsetX, -1000f, 1000f, v => c.redLogoOffsetX = v, SaveAndHotswapLogos);
            AddSliderRow(positions, "RED LOGO Y", null, c.redLogoOffsetY, -1000f, 1000f, v => c.redLogoOffsetY = v, SaveAndHotswapLogos);

            // ---- Logo sizes ----
            var sizes = AddCfgSection(container, "Logo sizes", "In scorebug pixels, before the overall scale is applied.");
            AddSliderRow(sizes, "LEAGUE LOGO WIDTH", null, c.leagueLogoWidth, 20f, 400f, v => c.leagueLogoWidth = v, SaveAndHotswapLogos);
            AddSliderRow(sizes, "LEAGUE LOGO HEIGHT", null, c.leagueLogoHeight, 20f, 400f, v => c.leagueLogoHeight = v, SaveAndHotswapLogos);
            AddSliderRow(sizes, "BLUE LOGO WIDTH", null, c.blueLogoWidth, 20f, 300f, v => c.blueLogoWidth = v, SaveAndHotswapLogos);
            AddSliderRow(sizes, "BLUE LOGO HEIGHT", null, c.blueLogoHeight, 20f, 300f, v => c.blueLogoHeight = v, SaveAndHotswapLogos);
            AddSliderRow(sizes, "RED LOGO WIDTH", null, c.redLogoWidth, 20f, 300f, v => c.redLogoWidth = v, SaveAndHotswapLogos);
            AddSliderRow(sizes, "RED LOGO HEIGHT", null, c.redLogoHeight, 20f, 300f, v => c.redLogoHeight = v, SaveAndHotswapLogos);

            // ---- Position & scale ----
            var position = AddCfgSection(container, "Position & scale", "Where the whole scorebug sits on screen. Popups and animations follow it.");
            AddSliderRow(position, "X POSITION", "Pixels from the centre of the screen", c.scoreboardX, -2000f, 1000f, v => c.scoreboardX = v, SaveAndReposition);
            AddSliderRow(position, "Y POSITION", "Pixels from the top of the screen", c.scoreboardY, -1000f, 1000f, v => c.scoreboardY = v, SaveAndReposition);
            AddSliderRow(position, "SCALE", "Overall size multiplier", c.scoreboardScale, 0.3f, 3.0f, v => c.scoreboardScale = v, SaveAndReposition);

            // ---- Goal / win animation logo ----
            var anim = AddCfgSection(container, "Goal / win animation logo", "The team logo shown behind the goal and win animations.");
            anim.Add(MakeToggleRow("SHOW TEAM LOGO", "Draw the scoring team's logo behind the animation", c.showAnimationLogo, value =>
            {
                c.showAnimationLogo = value;
                SaveScoreboardConfig(c);
            }));
            AddSliderRow(anim, "TEAM LOGO WIDTH", null, c.animationLogoWidth, 50f, 500f, v => c.animationLogoWidth = v, SaveConfigDebounced);
            AddSliderRow(anim, "TEAM LOGO HEIGHT", null, c.animationLogoHeight, 50f, 500f, v => c.animationLogoHeight = v, SaveConfigDebounced);
            AddSliderRow(anim, "TEAM LOGO OPACITY", null, c.animationLogoOpacity, 0f, 1f, v => c.animationLogoOpacity = v, SaveConfigDebounced);
        }
    }
}
