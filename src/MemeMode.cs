// MemeMode.cs - the scorebug comes loose and bounces around the screen.
//
// The DVD screensaver, with the broadcast scorebug as the logo. It drifts at a constant speed,
// turns at the edges, and on a corner hit a keyed clip plays over the HUD - see MemeClipPlayer.
// Entirely client-side and entirely cosmetic: the bug keeps showing the same score, clock and
// period it always did, and nothing about the travelling is sent anywhere.
//
// WHERE THE POSITION LIVES
//
// Not in the config. The driver holds its own X and Y in the same 0..100 screen space the
// position sliders use, and pushes them at the container through ScorebugAnchorLayout.ApplyAt,
// which positions without touching the stored numbers. That is the whole reason ApplyAt exists:
// a driver that moved the bug by writing scoreboardX would scribble over wherever the user had
// parked it, and the panel's debounced save would then make that permanent. Stop meme mode and
// Restore() puts the bug back on the pixel it was on, because that pixel was never overwritten.
//
// WHY SPEED IS CONVERTED PER AXIS
//
// 0..100 is a share of the span the bug can travel along, and that span is much longer across a
// 16:9 screen than it is down one. Driving both axes at the same percent-per-second would send
// the bug across the screen in the same time it takes to cross from top to bottom, so it would
// visibly hurry sideways and crawl vertically, which does not look like the screensaver at all.
// memeSpeed is therefore in panel units a second and divided by each axis's own span - see
// ScorebugAnchorLayout.TravelSpan - so the bug moves at one real speed in both directions and
// the diagonal stays at the angle it started on.
//
// WHY CORNERS NEED A TOLERANCE
//
// A corner is both axes turning at once, and with honest floating-point travel that happens
// essentially never - the famous wait for the DVD logo to hit the corner is the joke. Left
// strict, the clips would be unreachable, so a bounce arms a short window and a bounce on the
// other axis while the first is still within memeCornerTolerance of its own end counts as a
// corner. Set the tolerance to 0 for exact corners only and a very long wait.

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Drives the scorebug around the screen and reports corner hits. One of these belongs to the
    /// scorebug; it is ticked from the scorebug's own update and owns no Unity objects, so there
    /// is nothing to tear down beyond putting the position back.
    /// </summary>
    internal sealed class MemeMode
    {
        /// <summary>
        /// Where the bug is, in the 0..100 screen space the position sliders use. Seeded from the
        /// configured position the first time meme mode starts, so the bug sets off from where it
        /// was sitting rather than jumping to a corner.
        /// </summary>
        private float _x, _y;

        /// <summary>
        /// Which way it is going, as a unit vector. Multiplied by the per-axis percent-per-second
        /// rate at tick time rather than being stored in percent space, so a resize or a scale
        /// change does not bend the direction of travel.
        /// </summary>
        private Vector2 _dir = Vector2.one.normalized;

        private bool _running;

        /// <summary>
        /// The position the bug was parked on when meme mode started, to put it back afterwards.
        /// Held here rather than re-read from the config at stop time because the panel can edit
        /// the config while the bug is in flight.
        /// </summary>
        private float _restoreX, _restoreY;
        private bool _hasRestore;

        /// <summary>
        /// Which axis bounced most recently and how long ago, for the corner test. Seconds since
        /// the bounce rather than a frame count: the window has to mean the same thing at 30fps
        /// and at 300.
        /// </summary>
        private int _lastBounceAxis = -1; // 0 = x, 1 = y, -1 = none pending
        private float _lastBounceAge;

        /// <summary>
        /// How long after a bounce on one axis a bounce on the other still counts as a corner.
        /// Only used when memeCornerTolerance is above zero, and derived from it: the tolerance
        /// is a distance in panel units, and this is how long the bug takes to cover it.
        /// </summary>
        private float _cornerWindow;

        /// <summary>Raised on a corner hit, with no argument - the scorebug decides what to do.</summary>
        public event Action CornerHit;

        public bool IsRunning => _running;

        /// <summary>Where the bug is now, 0..100 on each axis. For the config panel's readout.</summary>
        public Vector2 Position => new Vector2(_x, _y);

        /// <summary>
        /// Starts the bounce from wherever the bug is parked. Safe to call again while running -
        /// it does nothing, so a config reload does not reset the travel or re-seed the restore
        /// position with a position the driver itself put there.
        /// </summary>
        public void Start(ScoreboardConfig c)
        {
            if (_running || c == null) return;

            _restoreX = c.scoreboardX;
            _restoreY = c.scoreboardY;
            _hasRestore = true;

            _x = Mathf.Clamp(c.scoreboardX, 0f, 100f);
            _y = Mathf.Clamp(c.scoreboardY, 0f, 100f);

            // A random diagonal, biased away from the axes so the bug actually tours the screen
            // instead of sliding along one edge. 20 to 70 degrees into whichever quadrant, which
            // keeps both components meaningful at any aspect ratio.
            float angle = UnityEngine.Random.Range(20f, 70f) * Mathf.Deg2Rad;
            _dir = new Vector2(
                Mathf.Cos(angle) * (UnityEngine.Random.value < 0.5f ? -1f : 1f),
                Mathf.Sin(angle) * (UnityEngine.Random.value < 0.5f ? -1f : 1f));

            _lastBounceAxis = -1;
            _lastBounceAge = 0f;
            _running = true;
        }

        /// <summary>
        /// Stops the bounce and hands back the position to put the bug back on, or null when it
        /// was never started. The caller applies it, because only the caller knows whether the
        /// container is still alive.
        /// </summary>
        public Vector2? Stop()
        {
            _running = false;
            if (!_hasRestore) return null;
            _hasRestore = false;
            return new Vector2(_restoreX, _restoreY);
        }

        /// <summary>
        /// One frame of travel. Does nothing useful until the panel has a size, which it does not
        /// have for the first frame or two after the scorebug is built - a zero span means the
        /// bug cannot travel, and returning early leaves it where it is rather than dividing by
        /// zero and flinging it off the screen.
        /// </summary>
        public void Tick(VisualElement container, ScoreboardConfig c, ScorebugMetrics metrics, float dt)
        {
            if (!_running || container == null || c == null) return;
            if (dt <= 0f || dt > 0.25f) dt = Mathf.Clamp(dt, 0f, 0.25f); // a hitch must not teleport it
            if (dt <= 0f) return;

            Vector2 span = ScorebugAnchorLayout.TravelSpan(container, c, metrics);
            if (span.x <= 0f && span.y <= 0f) return;

            float speed = Mathf.Max(1f, c.memeSpeed);

            // Panel units a second into percent a second, per axis. An axis with no room left -
            // a bug scaled up until it fills the screen - simply does not travel on that axis
            // rather than bouncing in place at infinite speed.
            float rateX = span.x > 0f ? speed / span.x * 100f : 0f;
            float rateY = span.y > 0f ? speed / span.y * 100f : 0f;

            // The corner window is a distance expressed as a time, so it has to be recomputed as
            // the speed and the span change. Tolerance 0 means exact corners only, which is the
            // same as a window of zero: the two turns must land on the same frame.
            _cornerWindow = c.memeCornerTolerance > 0f ? c.memeCornerTolerance / speed : 0f;

            _x += _dir.x * rateX * dt;
            _y += _dir.y * rateY * dt;

            bool bouncedX = false, bouncedY = false;

            if (_x <= 0f) { _x = -_x; _dir.x = Mathf.Abs(_dir.x); bouncedX = true; }
            else if (_x >= 100f) { _x = 200f - _x; _dir.x = -Mathf.Abs(_dir.x); bouncedX = true; }

            if (_y <= 0f) { _y = -_y; _dir.y = Mathf.Abs(_dir.y); bouncedY = true; }
            else if (_y >= 100f) { _y = 200f - _y; _dir.y = -Mathf.Abs(_dir.y); bouncedY = true; }

            // Reflecting about the wall can overshoot the far side when the bug is travelling
            // faster than the span is long, which is only reachable with a silly speed on a tiny
            // span - clamp rather than let it leave the screen.
            _x = Mathf.Clamp(_x, 0f, 100f);
            _y = Mathf.Clamp(_y, 0f, 100f);

            ScorebugAnchorLayout.ApplyAt(container, _x, _y, c.scoreboardScale);

            bool corner = ResolveCorner(bouncedX, bouncedY, dt);

            if (bouncedX || bouncedY) OnBounced();
            if (corner && CornerHit != null) CornerHit();
        }

        /// <summary>
        /// Whether this frame's bounces amount to a corner. Both axes turning on the one frame is
        /// always a corner; otherwise one axis turning while the other turned less than
        /// _cornerWindow ago counts, which is what makes a corner reachable in a human lifetime.
        /// </summary>
        private bool ResolveCorner(bool bouncedX, bool bouncedY, float dt)
        {
            if (bouncedX && bouncedY)
            {
                _lastBounceAxis = -1;
                return true;
            }

            if (_lastBounceAxis >= 0)
            {
                _lastBounceAge += dt;
                if (_lastBounceAge > _cornerWindow) _lastBounceAxis = -1;
            }

            if (!bouncedX && !bouncedY) return false;

            int axis = bouncedX ? 0 : 1;

            // The other axis turned recently enough: a corner, and the pending bounce is spent so
            // the next turn on this axis does not count a second time.
            if (_lastBounceAxis >= 0 && _lastBounceAxis != axis && _cornerWindow > 0f)
            {
                _lastBounceAxis = -1;
                return true;
            }

            _lastBounceAxis = axis;
            _lastBounceAge = 0f;
            return false;
        }

        /// <summary>Raised on every bounce, corner or not, for the re-tint.</summary>
        public event Action Bounced;

        private void OnBounced()
        {
            if (Bounced != null) Bounced();
        }

        /// <summary>
        /// A saturated random colour for the re-tint, in the spirit of the screensaver. Full
        /// saturation and value so it reads against the ice at any brightness, and a hue picked
        /// anywhere on the wheel.
        /// </summary>
        public static Color RandomTint()
        {
            return Color.HSVToRGB(UnityEngine.Random.value, 0.85f, 1f);
        }
    }
}
