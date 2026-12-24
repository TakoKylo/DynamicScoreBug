// CustomBroadcastScoreboard.MemeMode.cs - the scorebug's side of meme mode.
//
// MemeMode does the travelling and says when a corner was hit; MemeClipPlayer plays the clip.
// This is the part that knows about the scorebug: when the bounce may run, what a bounce does to
// the bug's appearance, and putting the bug back when it stops.
//
// WHY THE BOUNCE IS NOT A FULL RE-TINT
//
// The screensaver recolours its logo outright, and the obvious reading of "DVD mode" is to do
// the same to the scorebug. It is deliberately not done: the bug's colours are the TEAM colours,
// and a bug flashing random hues is a bug on which nobody can tell blue from red - the one job
// it has while it is bouncing. UI Toolkit also has no tint-all-descendants property, so doing it
// honestly would mean walking the tree, storing every original colour and putting them all back,
// which is a second colour system fighting the real one in ConfigHotswap.
//
// What a bounce changes instead is a coloured outline around the whole bug, which is one
// property, reads unmistakably as "it changed colour on the bounce", and leaves the score
// readable. Switch memeTintOnBounce off and even that stops.

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        private MemeMode _meme;
        private MemeClipPlayer _memeClips;

        /// <summary>
        /// Whether the bounce was running last time it was synced, so a config change that did
        /// not touch meme mode does not restart it and reset the travel.
        /// </summary>
        private bool _memeWasEnabled;

        private MemeMode Meme
        {
            get
            {
                if (_meme == null)
                {
                    _meme = new MemeMode();
                    _meme.CornerHit += OnMemeCornerHit;
                    _meme.Bounced += OnMemeBounced;
                }
                return _meme;
            }
        }

        private MemeClipPlayer MemeClips
        {
            get
            {
                if (_memeClips == null) _memeClips = new MemeClipPlayer(gameObject, DebugLog);
                return _memeClips;
            }
        }

        /// <summary>
        /// Starts or stops the bounce to match the config. Called from every path that adopts a
        /// config, so the panel's toggle takes effect without a rebuild.
        /// </summary>
        public void SyncMemeMode(ScoreboardConfig c)
        {
            if (c == null) return;

            bool wanted = c.enableMemeMode && c.enableCustomScoreboard;
            if (wanted == _memeWasEnabled) return;
            _memeWasEnabled = wanted;

            if (wanted)
            {
                Meme.Start(c);
                DebugLog("[CustomScoreboard] Meme mode on - the scorebug is loose.");
                return;
            }

            StopMemeMode(c);
        }

        private void StopMemeMode(ScoreboardConfig c)
        {
            if (_meme == null) return;

            Vector2? restore = _meme.Stop();
            if (_memeClips != null) _memeClips.Hide();
            ClearMemeOutline();

            // Back where it was parked. Straight through ApplyAt with the remembered numbers
            // rather than through Apply with the config, because the config the panel holds may
            // already have moved on - and these are the numbers the bug left from.
            if (restore.HasValue && scoreboardContainer != null && c != null)
                ScorebugAnchorLayout.ApplyAt(scoreboardContainer, restore.Value.x, restore.Value.y, c.scoreboardScale);

            DebugLog("[CustomScoreboard] Meme mode off - the scorebug is back where it was.");
        }

        /// <summary>
        /// One frame of meme mode. Called from Update, and does nothing at all when meme mode is
        /// off - the usual state - so the cost on a normal game is one bool test.
        /// </summary>
        private void TickMemeMode()
        {
            if (_meme == null || !_meme.IsRunning) return;
            if (config == null || scoreboardContainer == null) return;

            // Hidden scorebug, hidden bounce. The bug is display:none between games and in the
            // main menu; travelling while invisible would have it reappear somewhere surprising.
            if (scoreboardContainer.resolvedStyle.display == DisplayStyle.None)
            {
                if (_memeClips != null) _memeClips.Hide();
                return;
            }

            _meme.Tick(scoreboardContainer, config, Metrics, Time.unscaledDeltaTime);
            if (_memeClips != null) _memeClips.Tick();
        }

        private void OnMemeBounced()
        {
            if (config == null || scoreboardContainer == null) return;
            if (!config.memeTintOnBounce) { ClearMemeOutline(); return; }

            Color tint = MemeMode.RandomTint();
            var w = new StyleFloat(3f);
            scoreboardContainer.style.borderLeftWidth = w;
            scoreboardContainer.style.borderRightWidth = w;
            scoreboardContainer.style.borderTopWidth = w;
            scoreboardContainer.style.borderBottomWidth = w;
            scoreboardContainer.style.borderLeftColor = tint;
            scoreboardContainer.style.borderRightColor = tint;
            scoreboardContainer.style.borderTopColor = tint;
            scoreboardContainer.style.borderBottomColor = tint;
        }

        private void ClearMemeOutline()
        {
            if (scoreboardContainer == null) return;
            var none = new StyleFloat(0f);
            scoreboardContainer.style.borderLeftWidth = none;
            scoreboardContainer.style.borderRightWidth = none;
            scoreboardContainer.style.borderTopWidth = none;
            scoreboardContainer.style.borderBottomWidth = none;
        }

        private void OnMemeCornerHit()
        {
            DebugLog("[CustomScoreboard] Corner hit.");
            if (config == null || !config.memeClipsOnCorner) return;

            if (config.memeClipsOnlyAtWhistle && IsPuckLive())
            {
                DebugLog("[CustomScoreboard] Corner hit held - the puck is live.");
                return;
            }

            var root = GetRootVisualElement();
            if (root == null) return;
            MemeClips.PlayRandom(root, config);
        }

        /// <summary>
        /// Plays a clip on a goal, when that is switched on. Gated on enableMemeMode along with
        /// the rest of the section, so the toggle at the top of it means what it says - and
        /// deliberately NOT gated on ONLY AT A WHISTLE: a goal is a stoppage, and holding the
        /// clip back for one would mean it never played at all.
        /// </summary>
        private void MemeClipOnGoal()
        {
            if (config == null || !config.enableMemeMode || !config.memeClipsOnGoal) return;

            var root = GetRootVisualElement();
            if (root == null) return;
            MemeClips.PlayRandom(root, config);
        }

        /// <summary>
        /// Whether play is actually running, for the hold-until-a-whistle option. Anything other
        /// than the play phase - a face-off, an intermission, the warmup, no game at all - counts
        /// as a whistle, so the clips play freely in every state but live action.
        /// </summary>
        private bool IsPuckLive()
        {
            try
            {
                // GameState is a value type here, so there is nothing to null-check: with no
                // game running the phase reads as None, which is not Play, which is the answer
                // this wants anyway.
                return GameAccess.GameState.Phase == GamePhase.Play;
            }
            catch { return false; }
        }

        // ---- the panel's entry points ----

        /// <summary>Fires a corner hit by hand, for the TESTS tab. Plays a clip if one is there.</summary>
        public void TestMemeCorner()
        {
            OnMemeCornerHit();
        }

        /// <summary>Re-reads the clips folder, for the panel's RESCAN button.</summary>
        public void RefreshMemeClips()
        {
            MemeClips.Refresh();
        }

        /// <summary>How many clips are installed, for the panel's readout.</summary>
        public int MemeClipCount => MemeClips.ClipCount;

        private void DisposeMemeMode()
        {
            try
            {
                if (_meme != null)
                {
                    _meme.CornerHit -= OnMemeCornerHit;
                    _meme.Bounced -= OnMemeBounced;
                    _meme.Stop();
                    _meme = null;
                }
                if (_memeClips != null) { _memeClips.Dispose(); _memeClips = null; }
                _memeWasEnabled = false;
            }
            catch { }
        }
    }
}
