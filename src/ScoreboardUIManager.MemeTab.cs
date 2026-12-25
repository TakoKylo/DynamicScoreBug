// ScoreboardUIManager.MemeTab.cs - the MEME MODE section of the STYLES tab.
//
// Sections rather than a tab of its own: the tab strip is already as wide as the panel. They sit
// under POPUPS, at the end of the tab, because what they change is where the scorebug goes, what
// it looks like and what comes out over the screen - which is what the rest of the STYLES tab is
// about. The first holds the switch for all of them and the travelling, then the colours, the
// movement, the lettering and the clips.
//
// Everything here saves and applies light. Meme mode is driven from the live config through
// SyncMemeMode, and the two settings that do need the scorebug rebuilt, the font and the Roman
// numerals, are in its layout key and get it that way.

using System;
using System.Collections.Generic;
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
                + "screensaver, along with whatever else is switched on below. Entirely on your "
                + "side: nobody else sees any of it, and the scorebug keeps showing the real score "
                + "all the way through.");

            meme.Add(MakeToggleRow("ENABLE MEME MODE",
                "The switch for everything under meme mode. Switching it off puts the scorebug back exactly "
                + "as it was, where it was - the position under STYLES is never overwritten while it travels",
                _config.enableMemeMode, value =>
            {
                _config.enableMemeMode = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakeActionsRow(
                new[] { "meme", "surprise", "random", "reset", "effects", "off" },
                GameUI.Button("SURPRISE ME", () => { RollMemeEffects(true); }),
                GameUI.Button("ALL EFFECTS OFF", () => { RollMemeEffects(false); })));

            meme.Add(MakeToggleRow("BOUNCE AROUND",
                "Travel the screen. Off leaves the scorebug where it is parked with the effects below still on "
                + "it, for LSD mode on a scorebug that stays put",
                _config.memeBounce, value =>
            {
                _config.memeBounce = value;
                SaveAndApplyLight();
            }));

            meme.Add(MakePickerRow("MOVEMENT",
                "DVD logo drifts in a straight line and turns at every edge. Beach ball hops along the bottom "
                + "of the screen and back",
                new List<string> { MoveDvdName, MoveBallName },
                _config.memeMovement == MemeMode.MoveBall ? MoveBallName : MoveDvdName, picked =>
            {
                _config.memeMovement = picked == MoveBallName ? MemeMode.MoveBall : MemeMode.MoveDvd;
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

            AddMemeToggle(meme, "SPEEDS UP",
                "A little faster after every bounce, up to five times the speed above. A corner hit calms it down",
                _config.memeSpeedsUp, value => _config.memeSpeedsUp = value);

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

            BuildMemeEffectSections(container);

            // ---- the clips ----

            meme = AddCfgSection(container, "Meme mode: clips",
                "Green-screened clips played over the HUD. They need ENABLE MEME MODE on.");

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
                + "rather than every frame in the game. The clips that come with the mod are cut "
                + "from WooX's green screen pack. tools/build-memeclips.ps1 in the mod's source builds more: "
                + "it takes a green-screen video, keys it with ffmpeg, cuts it into clips and writes them "
                + "here. Any other keyed WebM you drop in is picked up too. RESCAN re-reads the folder without restarting the game.",
                "meme clips folder rescan webm alpha ffmpeg green screen dvd"));
        }

        private const string MoveDvdName = "DVD logo";
        private const string MoveBallName = "Beach ball";

        private void AddMemeToggle(UITK.VisualElement into, string title, string description, bool value,
            Action<bool> set)
        {
            into.Add(MakeToggleRow(title, description, value, on => { set(on); SaveAndApplyLight(); }));
        }

        private void BuildMemeEffectSections(UITK.VisualElement container)
        {
            var c = _config;

            var colour = AddCfgSection(container, "Meme mode: colours",
                "What the scorebug is seen through. None of it touches the colours you have set.");

            AddMemeToggle(colour, "LSD MODE",
                "The scorebug's colours melt round the rainbow and never stop. White and black stay put, so "
                + "the score can still be read",
                c.memeLsd, on => c.memeLsd = on);
            colour.Add(MakeSliderRow("LSD SPEED",
                "Trips round the rainbow a second", c.memeLsdSpeed, 0.02f, 1f, value =>
            {
                c.memeLsdSpeed = value;
                SaveAndApplyLight();
            }));
            colour.Add(MakePickerRow("PICTURE",
                "What is wrong with the television. Works together with LSD mode",
                MemeLook.Names(), MemeLook.NameOf(c.memeLook), picked =>
            {
                c.memeLook = MemeLook.ValueOf(picked);
                SaveAndApplyLight();
            }));
            AddMemeToggle(colour, "RAINBOW TRAIL",
                "Leave a rainbow behind the scorebug while it moves",
                c.memeTrail, on => c.memeTrail = on);

            var moves = AddCfgSection(container, "Meme mode: moves");
            AddMemeToggle(moves, "JELLY",
                "Squash against every wall and wobble back into shape", c.memeJelly, on => c.memeJelly = on);
            AddMemeToggle(moves, "BARREL ROLL",
                "A full turn on every bounce", c.memeBarrelRoll, on => c.memeBarrelRoll = on);
            AddMemeToggle(moves, "WOBBLE",
                "Sway and breathe, whether it is bouncing or not", c.memeWobble, on => c.memeWobble = on);
            AddMemeToggle(moves, "PARTY ON A GOAL",
                "Spin and shake on every goal", c.memeGoalParty, on => c.memeGoalParty = on);
            AddMemeToggle(moves, "UPSIDE DOWN",
                "Exactly what it says", c.memeUpsideDown, on => c.memeUpsideDown = on);
            AddMemeToggle(moves, "MIRROR",
                "Back to front, like a photo of a scorebug taken in a mirror", c.memeMirror, on => c.memeMirror = on);

            var words = AddCfgSection(container, "Meme mode: lettering");
            words.Add(MakePickerRow("SILLY FONT",
                "Wingdings and the other symbol fonts live here, because nothing can be read in them. Ransom "
                + "note gives every label a different font. Lists the ones installed on this computer",
                MemeText.Names(), MemeText.NameOf(c.memeFont), picked =>
            {
                c.memeFont = MemeText.ValueOf(picked);
                SaveAndApplyLight();
            }));
            AddMemeToggle(words, "ROMAN NUMERALS",
                "Keep the score the way the Colosseum did. Nil is N",
                c.memeRomanNumerals, on => c.memeRomanNumerals = on);
            AddMemeToggle(words, "SILLY GOAL WORDS",
                "Something other than GOAL! on the goal banner, different every time",
                c.memeSillyWords, on => c.memeSillyWords = on);
        }

        /// <summary>
        /// SURPRISE ME picks a handful of the effects at random and switches meme mode on; ALL
        /// EFFECTS OFF goes back to the plain bounce. Neither touches the speed, the clips or the
        /// corner setting, which are tastes rather than effects.
        /// </summary>
        private void RollMemeEffects(bool roll)
        {
            Func<float, bool> chance = odds => roll && UnityEngine.Random.value < odds;
            var c = _config;

            if (roll) c.enableMemeMode = true;
            c.memeMovement = chance(0.35f) ? MemeMode.MoveBall : MemeMode.MoveDvd;
            c.memeSpeedsUp = chance(0.3f);
            c.memeLsd = chance(0.5f);
            c.memeTrail = chance(0.5f);
            c.memeJelly = chance(0.5f);
            c.memeBarrelRoll = chance(0.35f);
            c.memeWobble = chance(0.35f);
            c.memeGoalParty = chance(0.6f);
            c.memeUpsideDown = chance(0.12f);
            c.memeMirror = chance(0.12f);
            c.memeRomanNumerals = chance(0.3f);
            c.memeSillyWords = chance(0.6f);

            var looks = MemeLook.Names();
            c.memeLook = chance(0.4f)
                ? MemeLook.ValueOf(looks[UnityEngine.Random.Range(1, looks.Count)])
                : MemeLook.Off;
            var fonts = MemeText.Names();
            c.memeFont = chance(0.4f)
                ? MemeText.ValueOf(fonts[UnityEngine.Random.Range(1, fonts.Count)])
                : MemeText.Off;

            // Some of these only show on a bounce or a goal, so a roll of nothing but those on a
            // bug that stands still would look like a button that does nothing.
            bool shows = c.memeBounce || c.memeWobble || c.memeBarrelRoll || c.memeUpsideDown || c.memeMirror
                || c.memeRomanNumerals || c.memeLook != MemeLook.Off || c.memeFont != MemeText.Off;
            if (roll && !shows) c.memeLsd = true;

            SaveAndApplyLight();
            RefreshUI(); // so the rows show what was picked
        }

        private string ClipCountLabel()
        {
            int n = _scoreboardReference != null ? _scoreboardReference.MemeClipCount : 0;
            if (n == 0) return "NO CLIPS - RESCAN";
            return n == 1 ? "1 CLIP - RESCAN" : n + " CLIPS - RESCAN";
        }
    }
}
