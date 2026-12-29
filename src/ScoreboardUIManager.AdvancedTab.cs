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
            string current, Action<string> set, Action after, bool allowEmpty = false, bool enabled = true)
        {
            card.Add(MakeColorRow(title, description, current, hex =>
            {
                set(hex);
                after();
            }, allowEmpty, enabled));
        }

        private void AddSliderRow(UITK.VisualElement card, string title, string description,
            float current, float min, float max, Action<float> set, Action after, string format = "0.##",
            bool enabled = true)
        {
            card.Add(MakeSliderRow(title, description, current, min, max, v =>
            {
                set(v);
                after();
            }, format, enabled));
        }

        // A row for a part the active scorebug style does not draw: disabled, with its
        // description saying which styles do draw it. Never hidden and never cleared - the stored
        // value is waiting when the user switches back to a style that uses it.
        private void AddFeatureColorRow(UITK.VisualElement card, ScorebugFeature feature, string title,
            string description, string current, Action<string> set, Action after)
        {
            AddColorRow(card, title, FeatureNote(description, feature), current, set, after,
                allowEmpty: false, enabled: StyleHas(feature));
        }

        private void AddFeatureSliderRow(UITK.VisualElement card, ScorebugFeature feature, string title,
            string description, float current, float min, float max, Action<float> set, Action after, string format = "0.##")
        {
            AddSliderRow(card, title, FeatureNote(description, feature), current, min, max, set, after,
                format, StyleHas(feature));
        }

        /// <summary>
        /// A team's name and what the scorebug writes for it. The empty abbreviation field says
        /// what the style makes of the name, so it is changed along with the name.
        ///
        /// The name row does not call SyncTeamNames. SaveAndRebuildScoreboard runs
        /// CreateCustomScoreboard, which pushes names to TRL from INSIDE the syncTeamColorsToTRL
        /// gate. Calling it straight from the row was both redundant and a bypass: editing a team
        /// name overwrote ToasterReskinLoader's names even with that toggle switched off, which is
        /// the one thing the toggle is supposed to prevent.
        /// </summary>
        private void AddTeamNameRows(UITK.VisualElement card, bool blue)
        {
            var c = _config;
            string team = blue ? "BLUE" : "RED", side = blue ? "Left side. " : "Right side. ";

            UITK.TextField abbreviation = null;
            card.Add(MakeTextRow(team + " TEAM NAME", side + "Shown on the banners, the cards and the summaries",
                blue ? c.blueTeamName : c.redTeamName, value =>
            {
                if (blue) c.blueTeamName = value;
                else c.redTeamName = value;
                abbreviation.textEdition.placeholder = AutomaticAbbreviationHint(value);
                SaveAndRebuildScoreboard();
            }));
            card.Add(MakeTextRow(team + " TEAM ABBREVIATION", side + "Shown on the scorebug, exactly as you type it. "
                + "Empty makes it from the name: the first letter of each word, or the first three letters of a "
                + "single word. Classic Bar shows the whole name instead",
                blue ? c.blueTeamAbbreviation : c.redTeamAbbreviation, value =>
            {
                if (blue) c.blueTeamAbbreviation = value;
                else c.redTeamAbbreviation = value;
                SaveAndRebuildScoreboard();
            }, out abbreviation, AutomaticAbbreviationHint(blue ? c.blueTeamName : c.redTeamName)));
        }

        // The game draws a placeholder as white as typed text, so this one has to say what it is.
        private string AutomaticAbbreviationHint(string teamName)
        {
            string made = (ActiveStyle.AutomaticAbbreviation(teamName) ?? "").Trim();
            return made.Length > 0 ? "AUTO (" + made + ")" : "AUTO";
        }

        private void BuildAdvancedTab(UITK.VisualElement container)
        {
            var c = _config;

            // ---- Team names ----
            var names = AddCfgSection(container, "Team names",
                "The name goes on the goal and win banners, the cards and the summaries. The "
                + "abbreviation is what the scorebug itself shows, so a team can be SJS there and "
                + "Sharks everywhere else. Leave it empty to have it made from the name. Ballpark and "
                + "Glass also have a line for the name. ToasterReskinLoader gets the names too, but "
                + "only while SYNC COLORS AND NAMES is on under General.");
            AddTeamNameRows(names, true);
            AddTeamNameRows(names, false);
            names.Add(MakePickerRow("WIN BANNER WORDING",
                "What the win banner says after the name. WIN! goes with a plural name: Sharks WIN! "
                + "Shutout, overtime and shootout wins have their own wording.",
                new List<string> { "WINS!", "WIN!" }, c.winBannerWording, value =>
            {
                c.winBannerWording = value;
                SaveAndApplyLight();
            }));

            // ---- Text ----
            // Every piece of scorebug text at once: the names and scores on the bar, the clock,
            // the stat popups, the cards and the end-of-game summary. Not the config panel,
            // which is the game's own controls and stays in the game's font.
            //
            // The list is what Windows has installed, less the icon and emoji fonts that cannot
            // draw text (see ScorebugFont.AvailableNames), and nothing else: Unity can only build a
            // runtime font out of an installed one, so there is no scorebugfonts folder to drop
            // a .ttf into the way there is for logos. A font named by a config from another PC
            // stays selected even when it is missing here (MakePickerRow keeps a value it does
            // not recognise), so opening someone else's setup does not quietly reassign it - the
            // scorebug just draws in the game font until that font is installed.
            var text = AddCfgSection(container, "Text",
                "The font the scorebug and its popups are drawn in. Fonts installed in Windows, "
                + "plus the game's own - install a font and reopen the game to see it here.");
            text.Add(MakePickerRow("FONT",
                "Applies to the bar, the clock, the popups and the summary card. A font this PC "
                + "does not have falls back to the game's font.",
                ScorebugFont.AvailableNames(), ScorebugFont.LabelFor(c.scorebugFontName), value =>
            {
                c.scorebugFontName = ScorebugFont.ValueFor(value);
                SaveAndRebuildScoreboard();
            }));

            // ---- Team colours ----
            var colors = AddCfgSection(container, "Team colours", "Section fills and the text on them. Type a hex or PICK to open the picker.");
            AddColorRow(colors, "BLUE TEAM COLOR", "Fill of the blue section (and, when synced, the blue team in TRL)", c.blueTeamColorHex, v => c.blueTeamColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(colors, "RED TEAM COLOR", "Fill of the red section (and, when synced, the red team in TRL)", c.redTeamColorHex, v => c.redTeamColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(colors, "BLUE TEXT COLOR", "Name, score and shots on the blue section", c.blueTeamTextColorHex, v => c.blueTeamTextColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(colors, "RED TEXT COLOR", "Name, score and shots on the red section", c.redTeamTextColorHex, v => c.redTeamTextColorHex = v, SaveAndRebuildScoreboard);

            // The rescue for a text colour that lands on the same tone as the fill under it -
            // a navy name on a near-black card reads as a smudge without it. Every style and
            // every popup honours it; see ScorebugTextOutline for which way round the edge goes
            // and why it is read off the text rather than the backdrop.
            colors.Add(MakeToggleRow("TEXT OUTLINE",
                "Thin outline around every piece of scorebug text, in the opposite tone to the "
                + "text itself: light around dark text, dark around light. Widest where the text "
                + "and the colour under it are close enough to blend.",
                c.textContrastOutline, value =>
            {
                c.textContrastOutline = value;
                SaveAndRebuildScoreboard();
            }));
            // Left enabled while the toggle above is off: the row is built once when the tab
            // opens, so greying it out on the toggle would leave it grey until the panel was
            // reopened. 0 draws nothing, which is the slider saying off in its own words.
            AddSliderRow(colors, "OUTLINE THICKNESS",
                "How heavy that outline is. 1 is the standard weight; the big numbers keep a "
                + "heavier edge than the small captions at every setting.",
                c.textOutlineThickness, 0f, 3f, v => c.textOutlineThickness = v, SaveAndRebuildScoreboard);

            // ---- Minimap numbers ----
            var minimap = AddCfgSection(container, "Minimap numbers",
                "Player numbers on the minimap, through ToasterReskinLoader. Leave empty to follow the team text colour. These only reach the minimap while SYNC COLORS AND NAMES is on under General.");
            AddColorRow(minimap, "BLUE MINIMAP NUMBER COLOR", "Empty = blue text colour", c.blueMinimapNumberColorHex, v => c.blueMinimapNumberColorHex = v, SaveAndApplyLight, true);
            AddColorRow(minimap, "RED MINIMAP NUMBER COLOR", "Empty = red text colour", c.redMinimapNumberColorHex, v => c.redMinimapNumberColorHex = v, SaveAndApplyLight, true);

            // ---- Borders ----
            var borders = AddCfgSection(container, "Borders");
            AddSliderRow(borders, "BORDER WIDTH", "Outline around every section, in pixels", c.borderWidth, 0f, 10f, v => c.borderWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "BLUE BORDER COLOR", null, c.blueBorderColorHex, v => c.blueBorderColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(borders, "RED BORDER COLOR", null, c.redBorderColorHex, v => c.redBorderColorHex = v, SaveAndRebuildScoreboard);

            // ---- Gradients ----
            var fades = AddCfgSection(container, "Gradients & fades",
                "A fade across each team's colour, on both teams alike.");
            fades.Add(MakePickerRow("GRADIENT",
                FeatureNote("What each team's colour fades into. The first three follow the team colours, so "
                    + "they suit every preset. My own colors uses the four at the bottom of this section",
                    ScorebugFeature.Gradients),
                GradientChoices.LookNames(), GradientChoices.LookName(c), value =>
            {
                GradientChoices.PickLook(c, value);
                SaveAndRebuildScoreboard();
            }, StyleHas(ScorebugFeature.Gradients)));
            fades.Add(MakePickerRow("GRADIENT DIRECTION",
                FeatureNote("Which way it runs. Towards and away from the middle make the two teams a mirror "
                    + "image of each other", ScorebugFeature.Gradients),
                GradientChoices.DirectionNames(), GradientChoices.DirectionName(c.gradientDirection), value =>
            {
                c.gradientDirection = GradientChoices.DirectionId(value);
                SaveAndRebuildScoreboard();
            }, StyleHas(ScorebugFeature.Gradients)));
            AddFeatureSliderRow(fades, ScorebugFeature.Gradients, "GRADIENT STRENGTH", "How far it goes: 100 is all the way to black, white, see-through or your second colour", c.gradientStrength, 0f, 100f, v => c.gradientStrength = v, SaveAndRebuildScoreboard, "0");
            AddFeatureSliderRow(fades, ScorebugFeature.Gradients, "GRADIENT POSITION", "Where along the block the change sits. Lower fades sooner, higher keeps more of the team colour", c.gradientPosition, 0f, 100f, v => c.gradientPosition = v, SaveAndRebuildScoreboard, "0");
            AddFeatureSliderRow(fades, ScorebugFeature.Gradients, "GRADIENT SOFTNESS", "How gradual the change is: 100 takes the whole block, 0 is a hard line", c.gradientSoftness, 0f, 100f, v => c.gradientSoftness = v, SaveAndRebuildScoreboard, "0");
            AddFeatureSliderRow(fades, ScorebugFeature.ScoreShade, "SCORE BLOCK SHADE", "How much darker than the team colour the block behind the score is. 0 is the same colour, with or without a gradient", c.scoreBlockShade, 0f, 100f, v => c.scoreBlockShade = v, SaveAndRebuildScoreboard, "0");
            AddFeatureSliderRow(fades, ScorebugFeature.EndFade, "END FADE", "How much the two ends of the scorebug fade away. 0 keeps them solid", c.endFade, 0f, 100f, v => c.endFade = v, SaveAndRebuildScoreboard, "0");
            const string ownOnly = "Only used by GRADIENT: My own colors";
            AddFeatureColorRow(fades, ScorebugFeature.Gradients, "BLUE GRADIENT START", ownOnly, c.blueGradientLeftColorHex, v => c.blueGradientLeftColorHex = v, SaveAndRebuildScoreboard);
            AddFeatureColorRow(fades, ScorebugFeature.Gradients, "BLUE GRADIENT END", ownOnly, c.blueGradientRightColorHex, v => c.blueGradientRightColorHex = v, SaveAndRebuildScoreboard);
            AddFeatureColorRow(fades, ScorebugFeature.Gradients, "RED GRADIENT START", ownOnly, c.redGradientLeftColorHex, v => c.redGradientLeftColorHex = v, SaveAndRebuildScoreboard);
            AddFeatureColorRow(fades, ScorebugFeature.Gradients, "RED GRADIENT END", ownOnly, c.redGradientRightColorHex, v => c.redGradientRightColorHex = v, SaveAndRebuildScoreboard);

            // ---- Section styling ----
            var sections = AddCfgSection(container, "Section styling",
                "The league logo strip between the teams, and the period and time boxes. Each style "
                + "uses the widths for whichever of these it actually has; the colours apply to "
                + "every style, since they all draw a period and a clock somewhere.");
            AddFeatureSliderRow(sections, ScorebugFeature.LeagueStrip, "LEAGUE LOGO SECTION WIDTH", "Width of the strip the league logo sits on", c.leagueLogoSectionWidth, 10f, 100f, v => c.leagueLogoSectionWidth = v, SaveAndRebuildScoreboard);
            AddFeatureColorRow(sections, ScorebugFeature.LeagueStrip, "LEAGUE SECTION COLOR", null, c.leagueLogoSectionColorHex, v => c.leagueLogoSectionColorHex = v, SaveAndRebuildScoreboard);
            AddFeatureColorRow(sections, ScorebugFeature.LeagueStrip, "LEAGUE SECTION BORDER", null, c.leagueLogoSectionBorderColorHex, v => c.leagueLogoSectionBorderColorHex = v, SaveAndRebuildScoreboard);
            AddFeatureSliderRow(sections, ScorebugFeature.PeriodBoxWidth, "PERIOD BOX WIDTH", "Width of the period box, where the style has one of its own", c.periodBoxWidth, 40f, 200f, v => c.periodBoxWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "PERIOD BOX COLOR", null, c.periodBoxColorHex, v => c.periodBoxColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "PERIOD BOX BORDER", null, c.periodBoxBorderColorHex, v => c.periodBoxBorderColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "PERIOD TEXT COLOR", null, c.periodTextColorHex, v => c.periodTextColorHex = v, SaveAndRebuildScoreboard);
            AddFeatureSliderRow(sections, ScorebugFeature.TimeBoxWidth, "TIME BOX WIDTH", "Width of the clock box, and on most styles what sets the scorebug's total width", c.timeBoxWidth, 60f, 300f, v => c.timeBoxWidth = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "TIME BOX COLOR", null, c.timeBoxColorHex, v => c.timeBoxColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "TIME BOX BORDER", null, c.timeBoxBorderColorHex, v => c.timeBoxBorderColorHex = v, SaveAndRebuildScoreboard);
            AddColorRow(sections, "TIME TEXT COLOR", null, c.timeTextColorHex, v => c.timeTextColorHex = v, SaveAndRebuildScoreboard);

            // ---- Logo files ----
            var logoFiles = GetLogoFiles();
            logoFiles.Insert(0, NoLogoLabel);
            var files = AddCfgSection(container, "Logo files", "PNG files in config/ModHub/Scoreboard/scorebuglogos. Workshop packs drop theirs in here too.");
            // Above the files, because they decide whether the files are used at all. Rebuild
            // rather than hotswap: the bug closes up over a logo that is not there, so every
            // width after it changes.
            files.Add(MakeToggleRow("SHOW TEAM LOGOS",
                FeatureNote("Draw both teams' logos on the scorebug. Off closes the space up and "
                    + "keeps the files picked below, whatever preset is applied next. The logo "
                    + "behind the goal and win animations has its own switch further down",
                    ScorebugFeature.TeamLogos), c.showTeamLogos, value =>
            {
                c.showTeamLogos = value;
                SaveAndRebuildScoreboard();
            }, enabled: StyleHas(ScorebugFeature.TeamLogos)));
            files.Add(MakeToggleRow("SHOW LEAGUE LOGO",
                FeatureNote("Draw the league logo and the strip it sits on. Off closes the space up "
                    + "and keeps the file picked below", ScorebugFeature.LeagueStrip), c.showLeagueLogo, value =>
            {
                c.showLeagueLogo = value;
                SaveAndRebuildScoreboard();
            }, enabled: StyleHas(ScorebugFeature.LeagueStrip)));
            files.Add(MakePickerRow("LEAGUE LOGO FILE",
                FeatureNote("Logo on the league strip", ScorebugFeature.LeagueStrip),
                logoFiles, LogoLabel(c.leagueLogoFile), value =>
            {
                c.leagueLogoFile = LogoValue(value);
                SaveAndHotswapLogos();
            }, enabled: StyleHas(ScorebugFeature.LeagueStrip)));
            // Not disabled with the style like the league's: a team's logo is also what the goal
            // and win animations draw, on every style.
            files.Add(MakePickerRow("BLUE TEAM LOGO FILE",
                "Also drawn behind the goal and win animations", logoFiles, LogoLabel(c.blueTeamLogoFile), value =>
            {
                c.blueTeamLogoFile = LogoValue(value);
                SaveAndHotswapLogos();
            }));
            files.Add(MakePickerRow("RED TEAM LOGO FILE",
                "Also drawn behind the goal and win animations", logoFiles, LogoLabel(c.redTeamLogoFile), value =>
            {
                c.redTeamLogoFile = LogoValue(value);
                SaveAndHotswapLogos();
            }));

            // ---- Logo positions ----
            var positions = AddCfgSection(container, "Logo positions",
                "Every logo is centred in the room its style gives it and these nudge it from "
                + "there, so 0 is centred. That room is the whole team section on the Classic Bar "
                + "and a small crest chip on the other styles, so the same nudge moves a logo "
                + "further on some styles than others.");
            AddFeatureSliderRow(positions, ScorebugFeature.LeagueStrip, "LEAGUE LOGO X", "Nudge right (+) or left (-) from the centre of the strip", c.leagueLogoOffsetX, -200f, 200f, v => c.leagueLogoOffsetX = v, SaveAndHotswapLogos);
            AddFeatureSliderRow(positions, ScorebugFeature.LeagueStrip, "LEAGUE LOGO Y", "Nudge down (+) or up (-) from the centre of the strip", c.leagueLogoOffsetY, -200f, 200f, v => c.leagueLogoOffsetY = v, SaveAndHotswapLogos);
            AddFeatureSliderRow(positions, ScorebugFeature.TeamLogos, "BLUE LOGO X", "Nudge right (+) or left (-) from the centre of its section", c.blueLogoOffsetX, -1000f, 1000f, v => c.blueLogoOffsetX = v, SaveAndHotswapLogos);
            AddFeatureSliderRow(positions, ScorebugFeature.TeamLogos, "BLUE LOGO Y", "Nudge down (+) or up (-) from the centre of its section", c.blueLogoOffsetY, -1000f, 1000f, v => c.blueLogoOffsetY = v, SaveAndHotswapLogos);
            AddFeatureSliderRow(positions, ScorebugFeature.TeamLogos, "RED LOGO X", "Nudge right (+) or left (-) from the centre of its section", c.redLogoOffsetX, -1000f, 1000f, v => c.redLogoOffsetX = v, SaveAndHotswapLogos);
            AddFeatureSliderRow(positions, ScorebugFeature.TeamLogos, "RED LOGO Y", "Nudge down (+) or up (-) from the centre of its section", c.redLogoOffsetY, -1000f, 1000f, v => c.redLogoOffsetY = v, SaveAndHotswapLogos);

            // ---- Logo sizes ----
            // One slider a logo, not a width and a height. A logo is drawn to fit its box and
            // keeps its own shape inside it, so a separate height only ever changed how much
            // empty room was left around a square crest - and it made the two numbers something
            // to keep in step by hand. The box stays square; the config still has both fields,
            // so a hand-written one or an old pack can set them apart and will be drawn that way.
            var sizes = AddCfgSection(container, "Logo sizes",
                "In scorebug pixels, before the overall scale is applied. A logo is drawn to fit "
                + "the square this sets, keeping its own shape. The Classic Bar draws a team logo "
                + "at twice this, since its team section is far bigger than the crest chip the "
                + "other styles use - 50 is the right number on every style.");
            AddFeatureSliderRow(sizes, ScorebugFeature.LeagueStrip, "LEAGUE LOGO SIZE", null,
                c.leagueLogoWidth, 20f, 400f, v => { c.leagueLogoWidth = v; c.leagueLogoHeight = v; }, SaveAndHotswapLogos);
            // The crest chip grows with these, up to the height of the row it is in, and then
            // stops - so the row says where that is rather than leaving the slider to look broken
            // past it. UNCLIPPED LOGOS is how a crest gets out of the bar entirely.
            string crestCeiling = TeamLogoCeilingNote();
            AddFeatureSliderRow(sizes, ScorebugFeature.TeamLogos, "BLUE LOGO SIZE", crestCeiling,
                c.blueLogoWidth, 20f, 300f, v => { c.blueLogoWidth = v; c.blueLogoHeight = v; }, SaveAndHotswapLogos);
            AddFeatureSliderRow(sizes, ScorebugFeature.TeamLogos, "RED LOGO SIZE", crestCeiling,
                c.redLogoWidth, 20f, 300f, v => { c.redLogoWidth = v; c.redLogoHeight = v; }, SaveAndHotswapLogos);

            // X, Y and SCALE live on the STYLES tab, next to the preset positions that write them,
            // so placement is one tab rather than two. Nothing stands in for them here: each tab
            // is built once per open and keeps its rows, so a second copy of the same slider would
            // sit at a stale number as soon as the other one moved, and a section whose only
            // content is a note pointing elsewhere is furniture between two that do something.

            // ---- Goal / win animation logo ----
            var anim = AddCfgSection(container, "Goal / win animation logo", "The team logo shown behind the goal and win animations.");
            // All three go through the light apply rather than a bare save. The animation reads
            // them off the scorebug's own copy of the config when it fires, and that copy is not
            // the object these rows are editing - saving the file alone left the toggle and both
            // sliders inert until something else rebuilt the scorebug.
            anim.Add(MakeToggleRow("SHOW TEAM LOGO", "Draw the scoring team's logo behind the animation", c.showAnimationLogo, value =>
            {
                c.showAnimationLogo = value;
                SaveAndApplyLight();
            }));
            // One slider, like the logo sizes above: this logo is drawn to fit its box too.
            AddSliderRow(anim, "TEAM LOGO SIZE", null, c.animationLogoWidth, 50f, 500f,
                v => { c.animationLogoWidth = v; c.animationLogoHeight = v; }, SaveAndApplyLight);
            AddSliderRow(anim, "TEAM LOGO OPACITY", null, c.animationLogoOpacity, 0f, 1f, v => c.animationLogoOpacity = v, SaveAndApplyLight);

            // The tests used to be a tab of their own. They are a handful of buttons that fire
            // the popups and animations already configured above, so they read better as the
            // last section of this tab than as a fifth header competing with it.
            BuildTestsTab(container);
        }

        /// <summary>
        /// What the logo pickers call having no logo, which the config stores as an empty name.
        /// </summary>
        private const string NoLogoLabel = "No logo";

        private static string LogoLabel(string file)
        {
            return string.IsNullOrWhiteSpace(file) ? NoLogoLabel : file;
        }

        private static string LogoValue(string label)
        {
            return label == NoLogoLabel ? "" : label;
        }

        /// <summary>
        /// What BLUE / RED LOGO SIZE is worth on the active style, in that style's own pixels,
        /// and where the crest leaves the bar.
        ///
        /// It used to say where the slider stopped, because it did stop - the crest was shrunk
        /// back to the row - and on Hoops and Center Clock, whose chip already fills its row, it
        /// never grew at all. Nothing stops it now; 50 is pinned to the row and the scale runs
        /// straight through it, so the note gives the translation rather than a limit.
        /// </summary>
        private string TeamLogoCeilingNote()
        {
            var m = ScorebugMetrics.For(_config);
            if (m == null) return null;

            // Classic measures no room: its crest has always been allowed to stand taller than the
            // 40-pixel bar and be cut by it, so there is no "fills the row" number to quote and no
            // size at which the crest lifts itself. What there IS on this style is the switch, and
            // it is the only thing that decides whether the bar cuts the crest - which is worth
            // saying here, because it is the one style where the slider alone will not reveal it.
            if (m.LogoRoom <= 0f)
            {
                if (!ScoreboardConfig.ConvertsLegacyClassicLogoOffsets(_config.styleId)) return null;
                return "50 draws a 100-pixel crest on " + ActiveStyle.DisplayName + ", which is "
                    + "what this bar has always drawn. The crest grows about its own centre and "
                    + "the team section is only 40 pixels tall, so anything past 50 shows a taller "
                    + "crest cut top and bottom by the bar - turn on UNCLIPPED LOGOS, on the "
                    + "GENERAL tab, to let it stand over the bar instead";
            }

            // One wording for both states of UNCLIPPED LOGOS, because that toggle rebuilds the
            // scorebug without rebuilding this tab: a note that named the state it was written in
            // would be wrong the moment the toggle moved.
            string room = m.LogoRoom.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return "50 fills the crest's row on " + ActiveStyle.DisplayName + " exactly - " + room
                + " pixels - which is what the shipped setting has always drawn. Below it the "
                + "crest sits inside the bar with its chip around it; above it the crest is "
                + "bigger than the row, so the row crops it: 100 is twice the row's height. Turn "
                + "on UNCLIPPED LOGOS, on the GENERAL tab, to lift the crest clear instead, so "
                + "nothing crops it at any size";
        }
    }
}
