// ScoreboardUIManager.MemeTab.cs - the MEME MODE section of the STYLES tab.
//
// A section rather than a tab of its own: it is one feature with nine settings, and the tab
// strip is already as wide as the panel. It sits under POPUPS, at the end of the tab, because
// what it changes is where the scorebug goes and what comes out over the screen - which is what
// the rest of the STYLES tab is about.
//
// Everything here saves and applies light - meme mode is driven from the live config through
// SyncMemeMode, so no setting in this section needs the scorebug rebuilt.

using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private UITK.Button _memeClipCountButton;

        private void BuildMemeModeSection(UITK.VisualElement container)
        {
            var meme = AddCfgSection(container, "Meme mode",
                "The scorebug comes off its anchor and bounces around the screen like the DVD "
                + "screensaver. On a corner hit it plays a green-screened clip over the HUD. "
                + "Entirely on your side: nobody else sees any of it, and the scorebug keeps "
                + "showing the real score the whole time it is travelling.");

            meme.Add(MakeToggleRow("ENABLE MEME MODE",
                "Let the scorebug loose. Switching it off puts the bug back exactly where it was parked - "
                + "the position under STYLES is never overwritten while it travels",
                _config.enableMemeMode, value =>
            {
                _config.enableMemeMode = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeSliderRow("BOUNCE SPEED",
                "How fast the scorebug travels, in panel units a second. The same real speed in both "
                + "directions whatever the shape of your screen, so the diagonal holds its angle",
                _config.memeSpeed, 20f, 600f, value =>
            {
                _config.memeSpeed = value;
                SaveAndApplyLight();
            }, "0"));

            meme.Add(MakeToggleRow("RECOLOUR ON BOUNCE",
                "Outline the scorebug in a new random colour every time it hits an edge. An outline rather "
                + "than a full recolour on purpose: the bug's own colours are the team colours, and a bug "
                + "flashing random hues is one you cannot read the teams off",
                _config.memeTintOnBounce, value =>
            {
                _config.memeTintOnBounce = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeSliderRow("CORNER TOLERANCE",
                "How close to a corner still counts as hitting one, in panel units. A true corner needs both "
                + "edges on the same frame, which essentially never happens - that is the joke, but it also "
                + "means a strict reading would make the clips unreachable. 0 is the purist setting: exact "
                + "corners only, and a very long wait",
                _config.memeCornerTolerance, 0f, 200f, value =>
            {
                _config.memeCornerTolerance = value;
                SaveAndApplyLight();
            }, "0"));

            // ---- the clips ----

            meme.Add(MakeToggleRow("PLAY A CLIP ON A CORNER HIT",
                "Play a random green-screened clip over the HUD when the scorebug hits a corner. Needs a clip "
                + "pack in the folder below; with none there the bounce just runs on its own",
                _config.memeClipsOnCorner, value =>
            {
                _config.memeClipsOnCorner = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeToggleRow("PLAY A CLIP ON A GOAL",
                "Play a clip on every goal as well. Off by default, and the one here most likely to wear "
                + "out: a corner hit is rare enough to stay funny and a goal is not. Fires whoever scored, "
                + "and plays even with ENABLE POPUPS off",
                _config.memeClipsOnGoal, value =>
            {
                _config.memeClipsOnGoal = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeSliderRow("CLIP VOLUME",
                "Volume of the clip's own audio. These are airhorn clips, so this starts well short of full",
                _config.memeClipVolume, 0f, 1f, value =>
            {
                _config.memeClipVolume = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeSliderRow("CLIP SIZE",
                "How much of the screen's height a clip fills. It keeps its aspect ratio and plays centred",
                _config.memeClipScale, 0.1f, 1f, value =>
            {
                _config.memeClipScale = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeSliderRow("CLIP TIME LIMIT",
                "Seconds a clip may run before it is taken down, whatever its own length",
                _config.memeClipMaxSeconds, 1f, 30f, value =>
            {
                _config.memeClipMaxSeconds = value;
                SaveAndApplyLight();
            }, "0"));

            meme.Add(MakeToggleRow("ONLY AT A WHISTLE",
                "Hold the clips back while the puck is live, so they only play at a stoppage. Off by default: "
                + "a clip over the net at the wrong moment is rather the point",
                _config.memeClipsOnlyAtWhistle, value =>
            {
                _config.memeClipsOnlyAtWhistle = value;
                SaveAndApplyLight();
            }));

            // ---- the clip folder ----

            var openFolder = GameUI.Button("OPEN CLIPS FOLDER", () =>
            {
                try
                {
                    Directory.CreateDirectory(MemeClipPlayer.ClipsFolder);
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = MemeClipPlayer.ClipsFolder,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("[Scoreboard] Could not open the clips folder: " + ex.Message);
                }
            });

            _memeClipCountButton = GameUI.Button(ClipCountLabel(), () =>
            {
                if (_scoreboardReference != null) _scoreboardReference.RefreshMemeClips();
                GameUI.SetText(_memeClipCountButton, ClipCountLabel());
            });

            meme.Add(MakeActionsRow(
                new[] { "meme", "clips", "folder", "rescan", "dvd", "corner" },
                openFolder, _memeClipCountButton));

            meme.Add(MakeNoteRow(
                "Clips are WebM files with a real alpha channel - the green is keyed out once, up front, "
                + "rather than every frame in the game. Nothing ships in the folder: build a pack with "
                + "tools/build-memeclips.ps1 in the mod's source, which takes a green-screen video, keys it "
                + "with ffmpeg, cuts it into clips and writes them here. Any other keyed WebM you drop in "
                + "is picked up too. RESCAN re-reads the folder without restarting the game.",
                "meme clips folder rescan webm alpha ffmpeg green screen dvd"));
        }

        private string ClipCountLabel()
        {
            int n = _scoreboardReference != null ? _scoreboardReference.MemeClipCount : 0;
            if (n == 0) return "NO CLIPS - RESCAN";
            return n == 1 ? "1 CLIP - RESCAN" : n + " CLIPS - RESCAN";
        }
    }
}
