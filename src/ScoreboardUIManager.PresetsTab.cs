using System;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private void BuildPresetsTab(UITK.VisualElement container)
        {
            if (_presetsConfig == null) _presetsConfig = LoadPresetsConfig();

            // ---- Team presets ----
            var teams = AddCfgSection(container, "Team presets",
                "A saved team look: name, colours, borders, gradients and logo. LEFT applies it to the blue side, RIGHT to the red side."
                + (Integration.ToasterReskinLoaderPresetSync.IsPresetSystemAvailable
                    ? " The TRL picker links a ToasterReskinLoader preset that is applied to the same side."
                    : ""));

            var teamRows = new UITK.VisualElement();
            teams.Add(teamRows);
            BuildTeamPresetRows(teamRows);

            var teamActions = new UITK.VisualElement();
            teamActions.style.flexDirection = UITK.FlexDirection.Row;
            teamActions.style.justifyContent = UITK.Justify.FlexEnd;
            teamActions.style.marginTop = 4;
            teamActions.style.marginBottom = 8;

            var saveBlue = new UITK.Button(() => AddPresetRow(true, "New Team Preset")) { text = "Save left side as preset" };
            ScorebugTheme.StyleCompactButton(saveBlue);
            ScorebugTheme.AddButtonFlash(saveBlue);
            teamActions.Add(saveBlue);

            var saveRed = new UITK.Button(() => AddPresetRow(false, "New Team Preset")) { text = "Save right side as preset" };
            ScorebugTheme.StyleCompactButton(saveRed);
            ScorebugTheme.AddButtonFlash(saveRed);
            teamActions.Add(saveRed);

            teams.Add(teamActions);

            // ---- Size presets ----
            var sizes = AddCfgSection(container, "Size presets",
                "A saved layout: position, scale, league logo, section widths and colours, popup and animation placement.");

            var sizeRows = new UITK.VisualElement();
            sizes.Add(sizeRows);
            BuildSizePresetRows(sizeRows);

            var sizeActions = new UITK.VisualElement();
            sizeActions.style.flexDirection = UITK.FlexDirection.Row;
            sizeActions.style.justifyContent = UITK.Justify.FlexEnd;
            sizeActions.style.marginTop = 4;
            sizeActions.style.marginBottom = 8;

            var saveSize = new UITK.Button(() => AddSizePresetRow("New Size Preset")) { text = "Save current layout as preset" };
            ScorebugTheme.StyleCompactButton(saveSize);
            ScorebugTheme.AddButtonFlash(saveSize);
            sizeActions.Add(saveSize);

            sizes.Add(sizeActions);

            // ---- Sharing ----
            var share = AddCfgSection(container, "Sharing",
                "Presets from subscribed workshop packs appear above under their pack name. Your own presets can be exported as a pack with EXPORT PACK in the footer.");
            share.Add(MakeButtonRow("EXPORT PRESET PACK", "Pick presets and their logos, then upload the folder to the Steam Workshop", "Export", ShowExportPackDialog));
        }
    }
}
