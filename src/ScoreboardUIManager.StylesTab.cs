// ScoreboardUIManager.StylesTab.cs - the STYLES tab: which scorebug layout, where on screen it
// hangs, and which way its popups leave it.
//
// Positioning lives here rather than being mirrored from Advanced. Two rows writing the same
// config field cannot be kept in step - each tab is built once per open and keeps its rows, so an
// X typed here would leave a stale number sitting on the Advanced slider, and SEARCH would turn up
// both of them with no way to tell which is current. Advanced keeps a line pointing at this tab.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        /// <summary>
        /// What SCREEN ANCHOR shows while the X and Y sliders sit between two presets. Not one of
        /// the nine, and never written to the config: the sliders are the position, and this only
        /// reports that they are not on a preset.
        /// </summary>
        private const string CustomPositionLabel = "Custom";

        /// <summary>The style the config currently names. Never null.</summary>
        private ScorebugStyle ActiveStyle
        {
            get { return ScorebugStyleRegistry.Resolve(_config != null ? _config.styleId : null); }
        }

        /// <summary>Whether the active style draws a part, for enabling or disabling a row.</summary>
        private bool StyleHas(ScorebugFeature feature)
        {
            return ActiveStyle.Supports(feature);
        }

        /// <summary>
        /// A row's description, with a note of which styles the setting applies to when the active
        /// one is not among them. The row is disabled rather than hidden, so the note is what tells
        /// the user why it is greyed out instead of leaving them to guess.
        /// </summary>
        /// <param name="verb">
        /// How the style fails to have the feature. "drawn" for a part of the bar, which is what
        /// most of these rows are about; a row for a behaviour rather than a part passes its own
        /// word, because a popup direction is not something a style draws.
        /// </param>
        private string FeatureNote(string description, ScorebugFeature feature, string verb = "drawn")
        {
            if (StyleHas(feature)) return description;

            string prefix = string.IsNullOrEmpty(description) ? "" : description + ". ";
            return prefix + "Not " + verb + " by " + ActiveStyle.DisplayName
                + "; used by: " + ScorebugStyleRegistry.StylesWith(feature);
        }

        private void BuildStylesTab(UITK.VisualElement container)
        {
            var c = _config;

            // ---- Style ----
            var style = AddCfgSection(container, "Scorebug style",
                "The shape of the scorebug. Every style is driven by the same colours, logos and "
                + "sliders as the others - only the layout changes. Switching style leaves your "
                + "numbers alone.");

            var styleNames = ScorebugStyleRegistry.DisplayNames();
            style.Add(MakePickerRow("STYLE", StyleDescriptions(), styleNames, ActiveStyle.DisplayName, value =>
            {
                var picked = ScorebugStyleRegistry.ByDisplayName(value);
                if (picked.Id == c.styleId) return;
                c.styleId = picked.Id;
                FlushDebounced();
                SaveScoreboardConfig(c);
                // A different layout is a different element tree, so this is the full rebuild
                // path, not the light apply.
                if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI(_config);
                // And the preview, which is drawn from the style rather than from the bug: without
                // this it went on showing the old layout until the next slider moved, which is the
                // one change you would most want to see it answer.
                RefreshPreview();
                // Advanced's rows change from enabled to disabled with the style, and this tab's
                // own note of what the style draws changes with it.
                RefreshUI();
            }));

            // Tagged like a section heading so SEARCH hides it with them: it describes the tab
            // rather than being a setting, and left behind it would read as a stray result.
            var about = GameUI.Note(ActiveStyle.Description);
            about.AddToClassList("cfg-header");
            style.Add(about);

            style.Add(MakeToggleRow("FLIP LAYOUT",
                FeatureNote("Draw the layout the other way round: the clock, the league strip and "
                    + "the shots move to the other end, and popups that come out of the side come "
                    + "out of the other one. Text is not mirrored and the teams stay where they "
                    + "are, so blue is still on the left", ScorebugFeature.Flip, "supported"),
                c.flipLayout, value =>
            {
                c.flipLayout = value;
                SaveAndRebuildScoreboard();
            }, enabled: StyleHas(ScorebugFeature.Flip)));

            // ---- Screen position ----
            var position = AddCfgSection(container, "Screen position",
                "X and Y are where the scorebug is, as a percent of the screen: X 0 sits against "
                + "the left edge, 50 is centred, 100 is against the right, and Y is the same from "
                + "top to bottom. So 50 / 50 is dead centre and 0 / 0 is the top-left corner. "
                + "Both ends keep a small margin off the screen edge rather than touching it, "
                + "and nothing between 0 and 100 can be off screen, at any scale. "
                + "A percent rather than a pixel count, so the same numbers place the scorebug "
                + "the same way on a 16:9 monitor and on an ultrawide. Popups, overlays and "
                + "summaries all follow the scorebug.");

            // A scorebug nudged off a preset is at no preset at all, and the picker has to say so.
            // Passing null left it showing the FIRST entry as though that were the position, which
            // both misreported where the bug was and made that corner unreachable: picking the
            // entry already displayed is not a change, so nothing fired.
            string anchorPreset = ScorebugAnchorLayout.PresetFor(c) ?? CustomPositionLabel;

            position.Add(MakePickerRow("SCREEN ANCHOR",
                "Nine preset positions. Picking one writes the X and Y it stands for and does "
                + "nothing else, so you can pick the corner you want and then nudge it with the "
                + "sliders - the sliders are always the real position",
                new List<string>(ScorebugAnchorLayout.All),
                anchorPreset, value =>
            {
                // The sentinel is a readout, not a position: it is only ever there because the
                // sliders are between presets, and choosing it would mean nothing.
                if (value == CustomPositionLabel) return;

                string picked = ScorebugAnchorLayout.Normalize(value);
                c.scorebugAnchor = picked;
                c.scoreboardX = ScorebugAnchorLayout.PresetX(picked);
                c.scoreboardY = ScorebugAnchorLayout.PresetY(picked);

                SaveAndReposition();

                // The X and Y rows were built with the old numbers in them, so the tab has to be
                // rebuilt or the sliders would sit at values the config no longer holds.
                RefreshUI();
            }));

            // 0 to 100 and no further: both ends are already flush against a screen edge, so
            // there is nothing past them to reach, and the range is what makes the scorebug
            // impossible to lose. One decimal place is finer than a pixel on every display.
            AddSliderRow(position, "X POSITION",
                "Across the screen: 0 against the left edge, 50 centred, 100 against the right",
                c.scoreboardX, 0f, 100f, v => c.scoreboardX = v, SaveAndReposition, "0.#");
            AddSliderRow(position, "Y POSITION",
                "Down the screen: 0 against the top edge, 50 centred, 100 against the bottom",
                c.scoreboardY, 0f, 100f, v => c.scoreboardY = v, SaveAndReposition, "0.#");
            AddSliderRow(position, "SCALE", "Overall size multiplier",
                c.scoreboardScale, 0.3f, 3.0f, v => c.scoreboardScale = v, SaveAndReposition);

            position.Add(MakeToggleRow("ABOVE THE CHAT",
                "Draw the scorebug over the chat where the two overlap, instead of under it. "
                + "Menus and windows still open over the scorebug, and it never takes a click",
                c.aboveChat, value => { c.aboveChat = value; SaveAndRebuildScoreboard(); }));
            position.Add(MakeToggleRow("ABOVE THE MINIMAP",
                "Draw the scorebug over the minimap where the two overlap, instead of under it",
                c.aboveMinimap, value => { c.aboveMinimap = value; SaveAndRebuildScoreboard(); }));

            // ---- Popups ----
            var popups = AddCfgSection(container, "Popups",
                "Shot speed, save %, lineup and the summaries all slide out from behind the "
                + "scorebug.");

            // Low on the screen, so down would take a popup off the bottom of it. Read from Y
            // rather than from the anchor: the anchor is only the preset last picked, and the
            // scorebug may have been dragged somewhere else entirely since.
            bool forcedUp = c.scoreboardY >= ScorebugAnchorLayout.SlideUpBelow;
            // A style whose cards leave by the side without being asked has no up or down to
            // choose between, so both rows say what it does instead of offering it.
            bool forcedSide = !StyleHas(ScorebugFeature.SidePopups)
                && ScorebugMetrics.IsSideways(ScorebugMetrics.For(c).CardExit);
            popups.Add(MakeToggleRow("POPUPS SLIDE UP",
                forcedSide
                    ? "Not used by " + ActiveStyle.DisplayName + ": its popups come out of the side"
                    : forcedUp
                    ? "Already on, because the scorebug sits low enough on the screen that "
                      + "sliding down would put the popups off it"
                    : "Send popups out of the top of the scorebug instead of the bottom",
                c.popupsSlideUp || (forcedUp && !forcedSide), value =>
            {
                c.popupsSlideUp = value;
                // Through the reposition path, not a bare save: the scorebug holds its own copy
                // of the config, so writing the file alone left the toggle doing nothing until
                // the next rebuild. This is also what re-cuts the stat popups' clipping wells,
                // which are the piece that carries the direction.
                SaveAndReposition();
            }, enabled: !forcedUp && !forcedSide));

            // Only the tall styles have room beside them for this, so it is gated on the feature
            // rather than offered everywhere: on a 41px classic bar there is no side to come out
            // of. The rebuild path, not the reposition one - which way a popup leaves changes the
            // shape of the popup itself (which corners are rounded), and that is cut at build.
            popups.Add(MakeToggleRow("POPUPS OUT THE SIDE",
                forcedSide
                    ? ActiveStyle.SidePopupsHint
                    : FeatureNote(ActiveStyle.SidePopupsHint, ScorebugFeature.SidePopups, "supported"),
                c.popupsExitSide || forcedSide, value =>
            {
                c.popupsExitSide = value;
                SaveAndRebuildScoreboard();
            }, enabled: StyleHas(ScorebugFeature.SidePopups)));

            // ---- Ruleset ----
            var ruleset = AddCfgSection(container, "Ruleset calls & penalties",
                "On a server running the Ruleset mod, the referee's calls and the penalties being "
                + "served come out of the scorebug's edge. Without Ruleset on the server none of "
                + "this does anything. RULESET CALL and PENALTY CLOCKS in the preview window show "
                + "what it looks like.");
            ruleset.Add(MakeToggleRow("SHOW CALLS",
                "Offside, icing, high stick, goalie interference, penalties, disallowed goals and faceoff "
                + "violations, in the colours of the team they are on",
                c.showRulesetCalls, value => { c.showRulesetCalls = value; SaveAndApplyLight(); }));
            ruleset.Add(MakeToggleRow("SHOW DELAYED CALLS",
                "Also show a call while the referee's arm is still up, until it is called or waved off",
                c.showDelayedCalls, value => { c.showDelayedCalls = value; SaveAndApplyLight(); }));
            ruleset.Add(MakeToggleRow("SHOW PENALTY CLOCKS",
                "List who is in the box and for how much longer, with POWER PLAY on the other team's side",
                c.showPenaltyClocks, value => { c.showPenaltyClocks = value; SaveAndApplyLight(); }));
            ruleset.Add(MakeToggleRow("HIDE RULESET'S OWN CLOCKS",
                "Ruleset lists the same penalties at the bottom of the screen. This hides that list while the "
                + "scorebug is showing them, and brings it back when switched off",
                c.hideRulesetPenaltyLabels, value => { c.hideRulesetPenaltyLabels = value; SaveAndApplyLight(); }));

            // Under the popup toggles: meme mode is the other thing that changes where the
            // scorebug goes and what comes out over the screen, so it belongs with placement
            // rather than with the general switches.
            BuildMemeModeSection(container);
        }

        /// <summary>Every style's one-line description, for the STYLE picker's info tip.</summary>
        private static string StyleDescriptions()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var style in ScorebugStyleRegistry.All)
            {
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(style.DisplayName).Append(" - ").Append(style.Description);
            }
            return sb.ToString();
        }

    }
}
