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
                    ? " The TRL column links a ToasterReskinLoader preset that is applied to the same side."
                    : ""));

            var teamRows = new UITK.VisualElement();
            teams.Add(teamRows);
            BuildTeamPresetRows(teamRows);

            teams.Add(MakeActionsRow(new[] { "save team preset left right side" },
                GameUI.Button("SAVE LEFT SIDE", () => AddPresetRow(true, "New Team Preset"), small: true),
                GameUI.Button("SAVE RIGHT SIDE", () => AddPresetRow(false, "New Team Preset"), small: true)));

            // ---- Layout presets ----
            var sizes = AddCfgSection(container, "Layout presets",
                "A saved layout: the style, where the scorebug sits and how big it is, and the league logo. "
                + "Nothing else - colours, section widths and popup placement stay where you set them, "
                + "so switching layout does not undo the rest of your setup.");

            var sizeRows = new UITK.VisualElement();
            sizes.Add(sizeRows);
            BuildSizePresetRows(sizeRows);

            sizes.Add(MakeActionsRow(new[] { "save size preset layout" },
                GameUI.Button("SAVE CURRENT LAYOUT", () => AddSizePresetRow("New Layout Preset"), small: true)));

            // ---- Sharing ----
            var share = AddCfgSection(container, "Sharing",
                "Presets from subscribed workshop packs appear above under their pack name. Export your own presets and the logos they use as a pack, ready to upload to the Steam Workshop.");
            share.Add(MakeActionsRow(new[] { "export preset pack workshop" },
                GameUI.Button("EXPORT PRESET PACK", ShowExportPackDialog, small: true)));
        }
    }
}
