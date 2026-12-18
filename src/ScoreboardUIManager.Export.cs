// ScoreboardUIManager.Export.cs - exporting presets as a workshop pack, and the dialog for it.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private UITK.VisualElement _exportDialog;

        private bool IsExportDialogOpen => _exportDialog != null;

        private void CloseExportDialog()
        {
            if (_exportDialog == null) return;
            _exportDialog.RemoveFromHierarchy();
            _exportDialog = null;
        }

        /// <summary>
        /// Writes the chosen presets and every logo they reference into
        /// config/ModHub/Scoreboard/PresetPacks/&lt;packName&gt;/, ready to upload.
        /// </summary>
        public void ExportPresetPack(List<int> selectedTeamPresets, List<int> selectedSizePresets, string packName)
        {
            try
            {
                string presetPacksFolder = ScoreboardPaths.PresetPacksDir;
                Directory.CreateDirectory(presetPacksFolder);
                EnsureReadmeExists(presetPacksFolder);

                // Sanitise the folder name. GetInvalidFileNameChars does NOT cover "." or "..",
                // and Path.Combine resolves those to the PresetPacks PARENT - the config folder,
                // where the user's live ScoreboardPresets.json sits. A pack exported as ".."
                // would have written the export straight over it.
                string packFolderName = packName.Replace(" ", "_");
                foreach (char bad in Path.GetInvalidFileNameChars()) packFolderName = packFolderName.Replace(bad, '_');
                packFolderName = packFolderName.Trim().Trim('.');
                if (packFolderName.Length == 0) packFolderName = "My_Preset_Pack";

                string packFolder = Path.Combine(presetPacksFolder, packFolderName);

                // Belt and braces: whatever the name did, the destination must still be a direct
                // child of PresetPacks.
                string packParent = Path.GetDirectoryName(Path.GetFullPath(packFolder));
                string expectedParent = Path.GetFullPath(presetPacksFolder).TrimEnd(Path.DirectorySeparatorChar);
                if (packParent == null || packParent.TrimEnd(Path.DirectorySeparatorChar) != expectedParent)
                {
                    Debug.LogError("[Scoreboard] Refusing to export outside the PresetPacks folder: '" + packName + "'");
                    return;
                }

                Directory.CreateDirectory(packFolder);

                string packLogosFolder = Path.Combine(packFolder, "scorebuglogos");
                Directory.CreateDirectory(packLogosFolder);

                var exportPresets = new PresetsConfig();
                var logoFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (int index in selectedSizePresets)
                {
                    if (index < 0 || index >= _presetsConfig.sizePresets.Count) continue;
                    var copy = _presetsConfig.sizePresets[index].Clone();
                    copy.packName = "";
                    exportPresets.sizePresets.Add(copy);
                    if (!string.IsNullOrEmpty(copy.leagueLogoFile)) logoFiles.Add(copy.leagueLogoFile);
                }

                foreach (int index in selectedTeamPresets)
                {
                    if (index < 0 || index >= _presetsConfig.teamPresets.Count) continue;
                    var copy = _presetsConfig.teamPresets[index].Clone();
                    copy.packName = "";
                    exportPresets.teamPresets.Add(copy);
                    if (!string.IsNullOrEmpty(copy.logoFile)) logoFiles.Add(copy.logoFile);
                }

                int copiedLogos = 0;
                foreach (string logoFile in logoFiles)
                {
                    string sourcePath = Path.Combine(ScoreboardPaths.LogosDir, logoFile);
                    if (File.Exists(sourcePath))
                    {
                        File.Copy(sourcePath, Path.Combine(packLogosFolder, logoFile), true);
                        copiedLogos++;
                    }
                    else
                    {
                        Debug.LogWarning("[Scoreboard] Logo file not found: " + logoFile);
                    }
                }

                SavePresetsConfig(exportPresets, Path.Combine(packFolder, "ScoreboardPresets.json"));

                Debug.Log("[Scoreboard] Exported preset pack '" + packName + "' with " + exportPresets.teamPresets.Count
                    + " team presets, " + exportPresets.sizePresets.Count + " size presets, and " + copiedLogos + " logos to: " + packFolder);

                try { System.Diagnostics.Process.Start("explorer.exe", presetPacksFolder); }
                catch (Exception ex) { Debug.LogWarning("[Scoreboard] Could not open folder in Explorer: " + ex.Message); }
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to export preset pack: " + e);
            }
        }

        private void EnsureReadmeExists(string presetPacksFolder)
        {
            string readmePath = Path.Combine(presetPacksFolder, "README.txt");
            if (File.Exists(readmePath)) return;
            try
            {
                string readmeContent = @"=============================================================================
CUSTOM BROADCAST SCOREBOARD - WORKSHOP PRESET PACKS
=============================================================================

This folder contains preset packs that you've exported from the scoreboard.
Each subfolder is a separate preset pack that can be uploaded to Steam Workshop.

HOW TO UPLOAD TO WORKSHOP:
=============================================================================

1. PREPARE YOUR PACK
   - Each pack folder must contain:
     * ScoreboardPresets.json (automatically created)
     * scorebuglogos/ folder with all logo images (PNG format)

2. FOLDER STRUCTURE (IMPORTANT!)
   - Your pack folder should look like this:
     [PackName]/
       |- ScoreboardPresets.json
       |- scorebuglogos/
          |- logo1.png
          |- logo2.png
          |- etc...

3. UPLOAD TO STEAM WORKSHOP
   - Go to: https://github.com/nihilocrat/SteamWorkshopUploader
   - Download the Steam Workshop Uploader - Upload the ENTIRE PACK FOLDER (not just the JSON file!)
   - Add a clear title, description, and a png image for the workshop mod
   - Set visibility and publish

4. IMPORTANT NOTES
   - Logo files must be PNG format
   - Pack names should use underscores (e.g., ""NHL_Teams"" not ""NHL Teams"")
   - Numbers in ScoreboardPresets.json use a '.' decimal point; fields you leave out use defaults
   - Only upload content you have rights to use
   - Be cautious with official team logos - check with the image owners
   - Subscribers will automatically get updates when they subscribe

5. TESTING YOUR PACK LOCALLY
   - Before uploading, you can test by copying your pack to:
     steamapps/workshop/content/2994020/[any_mod]/[YourPackName]/
   - Launch the game and check if presets appear in the dropdowns
   - They should be grouped under your pack name

For more details look up how to upload mods to the steam workshop!

=============================================================================
";
                File.WriteAllText(readmePath, readmeContent);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Scoreboard] Could not create README.txt: " + ex.Message);
            }
        }

        // ========== DIALOG ==========

        private void ShowExportPackDialog()
        {
            try
            {
                var root = GetUIRoot();
                if (root == null) return;
                CloseExportDialog();
                ScorebugTheme.CloseAllPickers();

                var overlay = ScorebugTheme.MakeModalBackdrop("Scorebug_ExportDialog");
                var card = ScorebugTheme.MakeModalCard(640f);
                overlay.Add(card);

                card.Add(ScorebugTheme.MakeSectionHeader("Export preset pack",
                    "Picks presets and the logos they use, writes them to config/ModHub/Scoreboard/PresetPacks, and opens the folder."));

                // Pack name
                var nameRow = ScorebugTheme.MakeRow(false);
                nameRow.Add(ScorebugTheme.MakeRowText("PACK NAME", "Folder and workshop title. Spaces become underscores."));
                var packNameField = new UITK.TextField { value = "My Preset Pack" };
                ScorebugTheme.StyleTextField(packNameField);
                packNameField.style.width = 260;
                packNameField.style.height = 32;
                packNameField.style.flexShrink = 0;
                nameRow.Add(packNameField);
                card.Add(nameRow);

                var selectedTeam = new List<int>();
                var selectedSize = new List<int>();

                var teamPage = BuildExportPage(card, "Step 1 of 2: team presets", _presetsConfig.teamPresets.Count,
                    i => IsBuiltIn(_presetsConfig.teamPresets[i].packName),
                    i => _presetsConfig.teamPresets[i].presetName + "  (" + (_presetsConfig.teamPresets[i].teamName ?? "").Trim() + ")",
                    selectedTeam);
                var sizePage = BuildExportPage(card, "Step 2 of 2: size presets", _presetsConfig.sizePresets.Count,
                    i => IsBuiltIn(_presetsConfig.sizePresets[i].packName),
                    i => _presetsConfig.sizePresets[i].presetName,
                    selectedSize);
                sizePage.style.display = UITK.DisplayStyle.None;

                // Footer, two states: CANCEL / NEXT on page one, BACK / EXPORT on page two.
                var footer = ScorebugTheme.MakeFooter();
                var page1Buttons = new UITK.VisualElement();
                page1Buttons.style.flexDirection = UITK.FlexDirection.Row;
                var page2Buttons = new UITK.VisualElement();
                page2Buttons.style.flexDirection = UITK.FlexDirection.Row;
                page2Buttons.style.display = UITK.DisplayStyle.None;

                var cancelBtn = new UITK.Button(CloseExportDialog) { text = "Cancel" };
                ScorebugTheme.StyleSecondaryButton(cancelBtn);
                ScorebugTheme.AddButtonFlash(cancelBtn);
                page1Buttons.Add(cancelBtn);

                var nextBtn = new UITK.Button(() =>
                {
                    teamPage.style.display = UITK.DisplayStyle.None;
                    sizePage.style.display = UITK.DisplayStyle.Flex;
                    page1Buttons.style.display = UITK.DisplayStyle.None;
                    page2Buttons.style.display = UITK.DisplayStyle.Flex;
                }) { text = "Next" };
                ScorebugTheme.StylePrimaryButton(nextBtn);
                page1Buttons.Add(nextBtn);

                var backBtn = new UITK.Button(() =>
                {
                    sizePage.style.display = UITK.DisplayStyle.None;
                    teamPage.style.display = UITK.DisplayStyle.Flex;
                    page2Buttons.style.display = UITK.DisplayStyle.None;
                    page1Buttons.style.display = UITK.DisplayStyle.Flex;
                }) { text = "Back" };
                ScorebugTheme.StyleSecondaryButton(backBtn);
                ScorebugTheme.AddButtonFlash(backBtn);
                page2Buttons.Add(backBtn);

                var exportBtn = new UITK.Button(() =>
                {
                    if (selectedTeam.Count == 0 && selectedSize.Count == 0)
                    {
                        Debug.LogWarning("[Scoreboard] No presets selected for export");
                        CloseExportDialog();
                        return;
                    }
                    string packName = packNameField.value;
                    if (string.IsNullOrWhiteSpace(packName)) packName = "My Preset Pack";
                    ExportPresetPack(selectedTeam, selectedSize, packName.Trim());
                    CloseExportDialog();
                }) { text = "Export pack" };
                ScorebugTheme.StylePrimaryButton(exportBtn);
                page2Buttons.Add(exportBtn);

                footer.Add(page1Buttons);
                footer.Add(page2Buttons);
                card.Add(footer);

                // Clicking the wash outside the card dismisses; the card swallows its own clicks.
                overlay.RegisterCallback<UITK.PointerUpEvent>(e =>
                {
                    if (e.target == overlay) CloseExportDialog();
                });

                root.Add(overlay);
                overlay.BringToFront();
                _exportDialog = overlay;
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to show export dialog: " + e);
            }
        }

        // One page of the export dialog: a heading, a scrolling list of checkbox rows for the
        // user's own presets (pack presets are never re-exported), and select all/none.
        private UITK.VisualElement BuildExportPage(UITK.VisualElement card, string heading, int count,
            Func<int, bool> isOwn, Func<int, string> labelOf, List<int> selected)
        {
            var page = new UITK.VisualElement();
            page.style.flexDirection = UITK.FlexDirection.Column;
            page.style.flexShrink = 1;
            page.style.minHeight = 0;

            var head = ScorebugTheme.MakeLabel(heading.ToUpperInvariant(), 12, ScorebugTheme.TextMuted);
            head.style.unityFontStyleAndWeight = FontStyle.Bold;
            head.style.letterSpacing = 2;
            head.style.marginBottom = 8;
            page.Add(head);

            var list = new UITK.ScrollView();
            ScorebugTheme.StyleScrollView(list);
            list.style.maxHeight = 320;
            list.style.marginBottom = 8;

            var toggles = new List<UITK.Toggle>();
            int own = 0;
            for (int i = 0; i < count; i++)
            {
                if (!isOwn(i)) continue;
                own++;
                int index = i;

                var row = ScorebugTheme.MakeRow();
                row.style.marginBottom = 6;
                var toggle = new UITK.Toggle { value = false };
                ScorebugTheme.StyleToggle(toggle);
                toggle.style.marginLeft = 0;
                toggle.style.marginRight = 10;
                toggle.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue && !selected.Contains(index)) selected.Add(index);
                    else if (!evt.newValue) selected.Remove(index);
                });
                toggles.Add(toggle);
                row.Add(toggle);
                row.Add(ScorebugTheme.MakeRowText(labelOf(i), null));
                list.Add(row);
            }
            if (own == 0)
                list.Add(ScorebugTheme.MakeNote("Nothing of your own to export here.", ScorebugTheme.TextDim));
            page.Add(list);

            var actions = new UITK.VisualElement();
            actions.style.flexDirection = UITK.FlexDirection.Row;
            actions.style.justifyContent = UITK.Justify.FlexEnd;
            actions.style.marginBottom = 8;

            var all = new UITK.Button(() => { foreach (var t in toggles) t.value = true; }) { text = "Select all" };
            ScorebugTheme.StyleCompactButton(all);
            ScorebugTheme.AddButtonFlash(all);
            actions.Add(all);

            var none = new UITK.Button(() => { foreach (var t in toggles) t.value = false; }) { text = "Select none" };
            ScorebugTheme.StyleCompactButton(none);
            ScorebugTheme.AddButtonFlash(none);
            actions.Add(none);

            page.Add(actions);
            card.Add(page);
            return page;
        }
    }
}
