// CustomBroadcastScoreboard.MemeMode.cs - the scorebug's side of meme mode.
//
// MemeMode does the travelling and says when a corner was hit; MemeClipPlayer plays the clip.
// This is the part that knows about the scorebug: when the bounce may run, what a bounce does to
// the bug's appearance, and putting the bug back when it stops. The effects themselves are in
// MemeEffects.
//
// WHY A BOUNCE IS NOT A FULL RE-TINT
//
// The screensaver recolours its logo outright, and the obvious reading of "DVD mode" is to do
// the same to the scorebug. A bounce does not: the bug's colours are the TEAM colours, and a new
// random one on every wall is a bug on which nobody can tell blue from red. What it changes is a
// coloured outline round the whole bug, which reads unmistakably as "it changed colour on the
// bounce" and leaves the teams alone. Melting the colours as well is LSD MODE, which is a switch
// of its own for that reason.
//
// The outline is its own element, drawn round what the style draws. It used to be a border on
// the container, and a border is inside the box: it pushed the whole bug three pixels right and
// down, which left the bug covering its own outline along the right and bottom, and it followed
// the box rather than the bug - square corners round a capsule, and an empty lower corner on
// Touchline, whose second row is shorter than its first.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        private MemeMode _meme;
        private MemeClipPlayer _memeClips;
        private readonly MemePose _memePose = new MemePose();
        private readonly MemeTrail _memeTrail = new MemeTrail();

        /// <summary>How far LSD MODE has got round the colour wheel, 0 to 1.</summary>
        private float _memeHue;

        /// <summary>
        /// The bug and the effects its filter was last set for. A filter that is standing still is
        /// written once: writing one makes the panel draw the whole bug into a texture again.
        /// </summary>
        private VisualElement _memeLookOn;
        private string _memeLookKey;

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
                _memePose.Reset();
                Meme.Start(c);
                DebugLog("[CustomScoreboard] Meme mode on - the scorebug is loose.");
                return;
            }

            StopMemeMode(c);
        }

        private void StopMemeMode(ScoreboardConfig c)
        {
            if (_meme == null) return;

            _meme.Stop();
            if (_memeClips != null) _memeClips.Hide();
            ClearMemeOutline();
            ClearMemeEffects();
            PlaceScoreboard(c); // back where it is parked

            DebugLog("[CustomScoreboard] Meme mode off - the scorebug is back where it was.");
        }

        private void ClearMemeEffects()
        {
            _memeTrail.Clear();
            MemeLook.Clear(_memeLookOn);
            _memeLookOn = null;
            _memeLookKey = null;
        }

        /// <summary>
        /// Puts the scorebug where it belongs: at the config's own position, or wherever meme mode
        /// has got to with it. Every path that places the bug comes through here, so changing a
        /// setting mid-flight does not flash it back to its parked spot for a frame.
        /// </summary>
        private void PlaceScoreboard(ScoreboardConfig c)
        {
            if (scoreboardContainer == null || c == null) return;

            if (_meme == null || !_meme.IsRunning)
            {
                ScorebugAnchorLayout.Apply(scoreboardContainer, c, Metrics);
                return;
            }

            Vector2 at = _meme.Position;
            ScorebugAnchorLayout.ApplyPose(scoreboardContainer, c, Metrics, at.x, at.y,
                _memePose.Angle, _memePose.Stretch, _memePose.Nudge);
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
                _memeTrail.Clear();
                return;
            }

            _meme.Tick(config, ScorebugAnchorLayout.TravelSpan(scoreboardContainer, config, Metrics),
                Time.unscaledDeltaTime);
            float dt = _meme.SmoothDelta;
            _memePose.Tick(config, dt);
            PlaceScoreboard(config);

            // The outline belongs to the bounce, so it goes when either is switched off.
            if (_memeTint.HasValue && (!config.memeBounce || !config.memeTintOnBounce)) ClearMemeOutline();

            if (config.memeTrail) _memeTrail.Tick(scoreboardContainer, dt, MemeGhost);
            else _memeTrail.Clear();

            TickMemeLook(dt);
            if (_memeClips != null) _memeClips.Tick();
        }

        private void TickMemeLook(float dt)
        {
            if (config.memeLsd) _memeHue = Mathf.Repeat(_memeHue + Mathf.Clamp01(config.memeLsdSpeed) * dt, 1f);

            string key = config.memeLook + (config.memeLsd ? "+lsd" : "");
            if (!config.memeLsd && key == _memeLookKey && ReferenceEquals(_memeLookOn, scoreboardContainer)) return;

            MemeLook.Apply(scoreboardContainer, config, _memeHue);
            _memeLookOn = scoreboardContainer;
            _memeLookKey = key;
        }

        /// <summary>One ghost of the bug for the trail: its outline, filled with one colour.</summary>
        private VisualElement MemeGhost(Color colour)
        {
            var ghost = new VisualElement();
            ghost.style.position = Position.Absolute;
            ghost.style.left = 0f;
            ghost.style.top = 0f;
            ghost.style.width = Metrics.Width;
            ghost.style.height = Metrics.Height;
            ghost.pickingMode = PickingMode.Ignore;

            var points = new List<Vector2>();
            if (Style.OutlineShape(Metrics, config, points))
            {
                ghost.Add(new ScorebugPoly(points, colour));
                return ghost;
            }

            var rects = new List<Rect>();
            Style.Silhouette(Metrics, config, rects);
            foreach (Rect r in rects)
            {
                var box = new VisualElement();
                box.style.position = Position.Absolute;
                box.style.left = r.x;
                box.style.top = r.y;
                box.style.width = r.width;
                box.style.height = r.height;
                box.style.backgroundColor = colour;
                box.pickingMode = PickingMode.Ignore;
                if (rects.Count == 1) ScorebugStyle.Round(box, Style.OverlayCornerRadius);
                ghost.Add(box);
            }
            return ghost;
        }

        private void OnMemeBounced(bool side, bool end)
        {
            if (config == null || scoreboardContainer == null) return;
            _memePose.Bounced(config, side);
            if (!config.memeTintOnBounce) return;

            _memeTint = MemeMode.RandomTint();
            // The outline is the same shape on every bounce, so an outline that is already there
            // is recoloured. Building a new one laid the bug out again on the very frame it
            // turned, which is the frame a stumble shows on most.
            if (_memeOutline != null && ReferenceEquals(_memeOutline.parent, scoreboardContainer))
                TintMemeOutline(_memeTint.Value);
            else
                DrawMemeOutline(_memeTint.Value);
        }

        private void TintMemeOutline(Color tint)
        {
            foreach (VisualElement piece in _memeOutline.Children())
            {
                var poly = piece as ScorebugPoly;
                if (poly != null) { poly.SetFill(tint); continue; }
                if (_memeRects.Count > 1) { piece.style.backgroundColor = tint; continue; }
                piece.style.borderLeftColor = tint;
                piece.style.borderRightColor = tint;
                piece.style.borderTopColor = tint;
                piece.style.borderBottomColor = tint;
            }
        }

        private const float MemeOutlineWidth = 3f;

        private VisualElement _memeOutline;

        /// <summary>The colour the last bounce picked, or null when there is no outline up.</summary>
        private Color? _memeTint;

        private readonly List<Rect> _memeRects = new List<Rect>();

        /// <summary>
        /// Puts the outline back on a scorebug that has just been rebuilt. The bounce carries on
        /// through a rebuild, so without this a setting changed mid-flight took the colour off
        /// until the next wall.
        /// </summary>
        private void RedrawMemeOutline()
        {
            if (!_memeTint.HasValue || _meme == null || !_meme.IsRunning) return;
            if (config == null || !config.memeTintOnBounce) { ClearMemeOutline(); return; }
            DrawMemeOutline(_memeTint.Value);
        }

        private void ClearMemeOutline()
        {
            _memeTint = null;
            RemoveMemeOutline();
        }

        private void RemoveMemeOutline()
        {
            if (_memeOutline != null) _memeOutline.RemoveFromHierarchy();
            _memeOutline = null;
        }

        /// <summary>
        /// Draws the outline just outside the bug's silhouette, all the way round, without
        /// touching the bug's own layout.
        /// </summary>
        private void DrawMemeOutline(Color tint)
        {
            RemoveMemeOutline();
            if (scoreboardContainer == null || Metrics == null) return;

            _memeRects.Clear();
            Style.Silhouette(Metrics, config, _memeRects);
            var points = new List<Vector2>();
            bool shaped = Style.OutlineShape(Metrics, config, points);
            if (_memeRects.Count == 0 && !shaped) return;

            // An empty holder at the container's own corner, so everything below is in the same
            // coordinates the silhouette is.
            var outline = new VisualElement();
            outline.name = "memeOutline";
            outline.style.position = Position.Absolute;
            outline.style.left = 0f;
            outline.style.top = 0f;
            outline.style.width = 0f;
            outline.style.height = 0f;
            outline.pickingMode = PickingMode.Ignore;

            if (shaped) outline.Add(ScorebugPoly.Ring(points, MemeOutlineWidth, tint));
            else if (_memeRects.Count == 1) AddOutlineBox(outline, _memeRects[0], tint);
            else foreach (var r in _memeRects) AddOutlineStrips(outline, r, tint);

            // Over the bug and its popups, but under the logos that stand proud of it and under
            // the goal and win banners.
            int at = scoreboardContainer.childCount;
            foreach (var over in new[] { leagueLogo, blueTeamLogo, redTeamLogo, goalOverlay, winOverlay })
            {
                if (over != null && ReferenceEquals(over.parent, scoreboardContainer))
                    at = Mathf.Min(at, scoreboardContainer.IndexOf(over));
            }
            scoreboardContainer.Insert(at, outline);
            _memeOutline = outline;
        }

        /// <summary>One rectangle: a single hollow box, rounded the way the style's bug is.</summary>
        private void AddOutlineBox(VisualElement into, Rect r, Color tint)
        {
            const float w = MemeOutlineWidth;
            var box = new VisualElement();
            box.style.position = Position.Absolute;
            box.style.left = r.xMin - w;
            box.style.top = r.yMin - w;
            box.style.width = r.width + w * 2f;
            box.style.height = r.height + w * 2f;
            box.style.borderLeftWidth = w;
            box.style.borderRightWidth = w;
            box.style.borderTopWidth = w;
            box.style.borderBottomWidth = w;
            box.style.borderLeftColor = tint;
            box.style.borderRightColor = tint;
            box.style.borderTopColor = tint;
            box.style.borderBottomColor = tint;
            float radius = Style.OverlayCornerRadius;
            if (radius > 0f) ScorebugStyle.Round(box, radius + w);
            box.pickingMode = PickingMode.Ignore;
            into.Add(box);
        }

        /// <summary>
        /// One rectangle out of several: a strip outside each of its edges, except where another
        /// of them is up against it. Between them the strips go round the shape the rectangles
        /// make together, with no line through the middle.
        /// </summary>
        private void AddOutlineStrips(VisualElement into, Rect r, Color tint)
        {
            const float w = MemeOutlineWidth;

            foreach (bool top in new[] { true, false })
            {
                float y = top ? r.yMin : r.yMax;
                foreach (Vector2 run in OpenRuns(r, true, y, top ? -1f : 1f))
                {
                    // Out over the corner, where this run reaches one: the strips down the sides
                    // stop level with the rectangle, so this is what fills the corner in.
                    float from = run.x <= r.xMin ? run.x - w : run.x;
                    float to = run.y >= r.xMax ? run.y + w : run.y;
                    AddOutlineStrip(into, new Rect(from, top ? y - w : y, to - from, w), tint);
                }
            }

            foreach (bool left in new[] { true, false })
            {
                float x = left ? r.xMin : r.xMax;
                foreach (Vector2 run in OpenRuns(r, false, x, left ? -1f : 1f))
                    AddOutlineStrip(into, new Rect(left ? x - w : x, run.x, w, run.y - run.x), tint);
            }
        }

        private static void AddOutlineStrip(VisualElement into, Rect r, Color tint)
        {
            var strip = new VisualElement();
            strip.style.position = Position.Absolute;
            strip.style.left = r.x;
            strip.style.top = r.y;
            strip.style.width = r.width;
            strip.style.height = r.height;
            strip.style.backgroundColor = tint;
            strip.pickingMode = PickingMode.Ignore;
            into.Add(strip);
        }

        /// <summary>
        /// The stretches of one edge that have open air outside them, as from-to pairs along it.
        /// <paramref name="at"/> is where the edge lies across the other axis and
        /// <paramref name="outward"/> which way is out.
        /// </summary>
        private List<Vector2> OpenRuns(Rect r, bool horizontal, float at, float outward)
        {
            var runs = new List<Vector2>
            {
                horizontal ? new Vector2(r.xMin, r.xMax) : new Vector2(r.yMin, r.yMax)
            };

            // Half a pixel out from the edge: inside any rectangle that is flush against it.
            float probe = at + outward * 0.5f;
            foreach (Rect other in _memeRects)
            {
                if (other == r) continue;
                float near = horizontal ? other.yMin : other.xMin;
                float far = horizontal ? other.yMax : other.xMax;
                if (probe <= near || probe >= far) continue;

                float from = horizontal ? other.xMin : other.yMin;
                float to = horizontal ? other.xMax : other.yMax;
                var left = new List<Vector2>();
                foreach (Vector2 run in runs)
                {
                    if (from > run.x) left.Add(new Vector2(run.x, Mathf.Min(run.y, from)));
                    if (to < run.y) left.Add(new Vector2(Mathf.Max(run.x, to), run.y));
                }
                left.RemoveAll(run => run.y - run.x <= 0.01f);
                runs = left;
            }
            return runs;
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
            if (config == null || !config.enableMemeMode) return;
            _memePose.Goal(config);
            if (!config.memeClipsOnGoal) return;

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
                ClearMemeOutline();
                ClearMemeEffects();
                _memeWasEnabled = false;
            }
            catch { }
        }
    }
}
