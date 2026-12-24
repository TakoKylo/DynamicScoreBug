// ScoreboardUIManager.Export.cs - exporting presets as a workshop pack, and the window for it.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;
using PUI = global::UI;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        // The EXPORT PRESET PACK window sits in a slot beside the panel's window, where MATCH
        // HISTORY shows a match's details and PlayerQoL shows a player's.
        private UITK.VisualElement _exportSlot;

        // The slide, through the game's own transition machinery rather than a hand-rolled tween:
        // UIMatchHistory builds exactly this to bring its match-details window out, so an export
        // window driven by the same classes moves with the same curve and timing as every other
        // secondary window in the game. It used to be added at its final position and simply
        // appear.
        private global::UITransitionPlayer _exportTransitionPlayer;

        /// <summary>The gap between the panel's window and the one beside it.</summary>
        private const float SlotGap = 8f;

        private bool IsExportDialogOpen => _exportSlot != null;

        /// <summary>
        /// Where a window in the right-hand slot sits while it is hidden: far enough left that its
        /// right edge lands on the panel window's right edge, so it comes out from behind the
        /// panel rather than out of nowhere.
        ///
        /// UIMatchHistory takes this from the two elements' worldBound. The arithmetic is the same
        /// and needs no layout, which matters here because the slot is built the moment it is
        /// shown: read off worldBound, a window one frame old measures zero and the slide would
        /// start from the wrong place.
        /// </summary>
        private static Vector2 SlotHiddenOffset()
        {
            return new Vector2(-(WindowWidth + SlotGap), 0f);
        }

        /// <summary>Closes the export window the way it opened: sliding back behind the panel.</summary>
        private void CloseExportDialog()
        {
            if (_exportSlot == null) return;

            UITK.VisualElement slot = _exportSlot;
            var player = _exportTransitionPlayer;

            // Let go of both now, so the window counts as closed the instant it starts leaving and
            // EXPORT can be pressed again without waiting out the slide.
            _exportSlot = null;
            _exportTransitionPlayer = null;

            if (player == null)
            {
                slot.RemoveFromHierarchy();
                // The same hand-back as the slide path below: the slot is free either way, and a
                // preview that stood aside for this window must not be stranded just because
                // there was no transition to play it out.
                RestorePreviewAfterExport();
                return;
            }

            player.Hide(new global::SlideFadeTransition(SlotHiddenOffset), () =>
            {
                player.Kill();
                slot.RemoveFromHierarchy();
                // The slot is free again, so a preview that stood aside for this window comes back.
                RestorePreviewAfterExport();
            });
        }

        /// <summary>
        /// Takes the export window away without the slide: the panel itself is closing, so there
        /// is nothing left to slide out of, and a tween still running against a detached window
        /// would hold the player alive past the panel it belonged to.
        /// </summary>
        private void CloseExportDialogAtOnce()
        {
            if (_exportTransitionPlayer != null)
            {
                _exportTransitionPlayer.HideAtOnce();
                _exportTransitionPlayer.Kill();
                _exportTransitionPlayer = null;
            }
            if (_exportSlot == null) return;
            _exportSlot.RemoveFromHierarchy();
            _exportSlot = null;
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

        // ========== WINDOW ==========

        private void ShowExportPackDialog()
        {
            try
            {
                if (_layer == null) return;
                // At once, not with the slide: a second window sliding away while this one slides
                // in would cross it on screen.
                CloseExportDialogAtOnce();
                // One slot beside the panel, and this window wants it. The preview stands aside
                // and is put back by CloseExportDialog.
                if (IsPreviewOpen) { _previewWaitingForSlot = true; ClosePreviewAtOnce(); }
                GameUI.CloseOpenDropdowns(_layer);

                var slot = new UITK.VisualElement { name = "Scorebug_ExportSlot", pickingMode = UITK.PickingMode.Ignore };
                slot.style.position = UITK.Position.Absolute;
                slot.style.left = WindowLeft + WindowWidth + SlotGap;
                slot.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
                slot.style.translate = new UITK.Translate(new UITK.Length(0), new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
                slot.style.width = WindowWidth;
                slot.style.height = WindowHeight;

                var window = new PUI.Window { name = "Scorebug_Export" };
                window.Title = "EXPORT PRESET PACK";
                window.Closable = true;
                window.CloseClicked += CloseExportDialog;
                window.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                window.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
                slot.Add(window);

                var content = new UITK.VisualElement { name = "Content" };
                content.style.flexDirection = UITK.FlexDirection.Column;
                content.style.flexShrink = 1;
                content.style.minHeight = 0;
                window.Add(content);

                var scroll = new UITK.ScrollView(UITK.ScrollViewMode.Vertical)
                {
                    verticalScrollerVisibility = UITK.ScrollerVisibility.Auto,
                    horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden
                };
                scroll.style.flexGrow = 1;
                scroll.style.minHeight = 0;
                content.Add(scroll);

                var intro = GameUI.Note("Writes the presets you tick, and the logos they use, to config/ModHub/Scoreboard/PresetPacks/<pack name>, then opens that folder. Upload the pack folder to the Steam Workshop. Workshop packs' own presets are never re-exported.");
                intro.style.marginTop = 0;
                scroll.Add(intro);

                UITK.TextField packNameField;
                var nameRow = GameUI.TextFieldInput("PACK NAME", "My Preset Pack", null, out packNameField, null, false);
                GameUI.AddInfoTip(nameRow, "Folder and workshop title. Spaces become underscores.");
                nameRow.style.marginBottom = 16;
                scroll.Add(nameRow);

                var selectedTeam = new List<int>();
                var selectedSize = new List<int>();

                scroll.Add(BuildExportList("TEAM PRESETS", _presetsConfig.teamPresets.Count,
                    i => IsBuiltIn(_presetsConfig.teamPresets[i].packName),
                    i => _presetsConfig.teamPresets[i].presetName + "  (" + (_presetsConfig.teamPresets[i].teamName ?? "").Trim() + ")",
                    selectedTeam));
                scroll.Add(BuildExportList("SIZE PRESETS", _presetsConfig.sizePresets.Count,
                    i => IsBuiltIn(_presetsConfig.sizePresets[i].packName),
                    i => _presetsConfig.sizePresets[i].presetName,
                    selectedSize));

                // Footer: CANCEL / EXPORT PACK on the right, like the panel's CLOSE.
                var footer = new PUI.ChildClassifier { name = "Footer" };
                var spacer = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                spacer.style.flexGrow = 1;
                footer.Add(spacer);
                footer.Add(GameUI.Button("CANCEL", CloseExportDialog));
                footer.Add(GameUI.Button("EXPORT PACK", () =>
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
                }, primary: true));
                window.Add(footer);

                _layer.Add(slot);
                _exportSlot = slot;

                // The window inside the slot is what moves, not the slot: the slot holds the
                // place, exactly as MatchDetailsSlot does for the match-details window. Show poses
                // it hidden and tweens it out in one call, so there is no frame of it sitting at
                // its final position first.
                _exportTransitionPlayer = new global::UITransitionPlayer(window);
                _exportTransitionPlayer.Show(new global::SlideFadeTransition(SlotHiddenOffset));
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to show export window: " + e);
                // A half-built window must not be left holding the slot: without this a throw
                // after _exportSlot was set leaves it on screen with no transition player, which
                // no close path can slide away, and the preview that stood aside above waits for
                // a window that is never coming. Both are given back here.
                CloseExportDialogAtOnce();
                RestorePreviewAfterExport();
            }
        }

        // One list in the export window: a heading, the game's checkbox row for each of the
        // user's own presets (pack presets are never re-exported), and SELECT ALL / NONE.
        private UITK.VisualElement BuildExportList(string heading, int count,
            Func<int, bool> isOwn, Func<int, string> labelOf, List<int> selected)
        {
            var wrap = new UITK.VisualElement();
            wrap.style.marginBottom = 16;
            wrap.Add(GameUI.Heading(heading));

            var section = GameUI.SettingsSection();
            wrap.Add(section);

            var toggles = new List<UITK.Toggle>();
            for (int i = 0; i < count; i++)
            {
                if (!isOwn(i)) continue;
                int index = i;

                UITK.Toggle toggle;
                section.Add(GameUI.ToggleInput(labelOf(i), false, on =>
                {
                    if (on && !selected.Contains(index)) selected.Add(index);
                    else if (!on) selected.Remove(index);
                }, out toggle));
                toggles.Add(toggle);
            }

            if (toggles.Count == 0)
            {
                section.Add(GameUI.Note("Nothing of your own to export here."));
            }
            else
            {
                var actions = MakeActionsRow(null,
                    GameUI.Button("SELECT ALL", () => { foreach (var t in toggles) t.value = true; }, small: true),
                    GameUI.Button("SELECT NONE", () => { foreach (var t in toggles) t.value = false; }, small: true));
                actions.style.marginTop = 8;
                wrap.Add(actions);
            }

            GameUI.SpaceRows(section);
            return wrap;
        }
    }
}
