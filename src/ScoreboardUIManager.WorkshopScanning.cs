using System;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        // Workshop preset packs: every sibling folder of this mod's install folder is a subscribed
        // workshop item, and any sub-folder of one that holds a ScoreboardPresets.json is a pack.
        // Its presets are appended to the in-memory list tagged with the pack name (they are never
        // written to the user's own presets file), and its logos are copied into the logo folder.
        // A pack is a sub-folder of a workshop item. Items built for the game's per-version layout
        // keep their content one level down, in B<number> folders, so those are looked into too.
        private static List<string> GetPackFolders(string modFolder)
        {
            var result = new List<string>();
            foreach (var sub in Directory.GetDirectories(modFolder))
            {
                result.Add(sub);
                if (!ScoreboardPaths.IsVersionDir(sub)) continue;
                try { result.AddRange(Directory.GetDirectories(sub)); }
                catch { }
            }
            return result;
        }

        private void ScanWorkshopForPresets()
        {
            try
            {
                string thisModFolder = ScoreboardPaths.ModRoot;
                string workshopContentFolder = string.IsNullOrEmpty(thisModFolder) ? null : Path.GetDirectoryName(thisModFolder);

                if (string.IsNullOrEmpty(workshopContentFolder) || !Directory.Exists(workshopContentFolder))
                {
                    Debug.Log("[Scoreboard] Workshop content folder not found, skipping preset scan");
                    return;
                }

                int presetsFound = 0;
                int logosFound = 0;

                foreach (var modFolder in Directory.GetDirectories(workshopContentFolder))
                {
                    // Skip our own mod folder
                    string modFolderName = Path.GetFileName(modFolder);
                    if (modFolderName == "3608332960") continue;
                    if (string.Equals(Path.GetFullPath(modFolder), Path.GetFullPath(thisModFolder), StringComparison.OrdinalIgnoreCase)) continue;

                    foreach (var packFolder in GetPackFolders(modFolder))
                    {
                        string packName = Path.GetFileName(packFolder);
                        string presetFile = Path.Combine(packFolder, "ScoreboardPresets.json");

                        if (File.Exists(presetFile))
                        {
                            try
                            {
                                var workshopPresets = ParsePresetsJson(File.ReadAllText(presetFile));

                                foreach (var preset in workshopPresets.teamPresets)
                                {
                                    preset.packName = packName;
                                    _presetsConfig.teamPresets.Add(preset);
                                    presetsFound++;
                                }

                                foreach (var preset in workshopPresets.sizePresets)
                                {
                                    preset.packName = packName;
                                    _presetsConfig.sizePresets.Add(preset);
                                    presetsFound++;
                                }

                                Debug.Log("[Scoreboard] Loaded presets from workshop pack: " + packName);
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning("[Scoreboard] Failed to load workshop preset from " + packFolder + ": " + e.Message);
                            }
                        }

                        // Copy logo files from the pack into our scorebuglogos folder
                        string packLogosFolder = Path.Combine(packFolder, "scorebuglogos");
                        if (Directory.Exists(packLogosFolder))
                        {
                            try
                            {
                                string targetLogosFolder = ScoreboardPaths.LogosDir;
                                Directory.CreateDirectory(targetLogosFolder);

                                foreach (var logoFile in Directory.GetFiles(packLogosFolder, "*.png"))
                                {
                                    string fileName = Path.GetFileName(logoFile);
                                    string targetPath = Path.Combine(targetLogosFolder, fileName);

                                    // Only copy if missing or the pack's copy is newer
                                    if (!File.Exists(targetPath) || File.GetLastWriteTime(logoFile) > File.GetLastWriteTime(targetPath))
                                    {
                                        File.Copy(logoFile, targetPath, true);
                                        logosFound++;
                                    }
                                }
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning("[Scoreboard] Failed to copy logos from " + packFolder + ": " + e.Message);
                            }
                        }
                    }
                }

                if (presetsFound > 0 || logosFound > 0)
                {
                    Debug.Log("[Scoreboard] Workshop scan complete: " + presetsFound + " presets, " + logosFound + " logos");
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Workshop scanning failed: " + e);
            }
        }
    }
}
