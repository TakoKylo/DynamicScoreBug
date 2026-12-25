// MemeMode.cs - the scorebug comes loose and bounces around the screen.
//
// The DVD screensaver, with the broadcast scorebug as the logo. It drifts at a constant speed,
// turns at the edges, and on a corner hit a keyed clip plays over the HUD - see MemeClipPlayer.
// Entirely client-side and entirely cosmetic: the bug keeps showing the same score, clock and
// period it always did, and nothing about the travelling is sent anywhere.
//
// This class says WHERE the bug is. How it is turned and stretched while it is there is
// MemePose, what it is coloured is MemeLook, and what it leaves behind it is MemeTrail.
//
// WHERE THE POSITION LIVES
//
// Not in the config. The driver holds its own X and Y in the same 0..100 screen space the
// position sliders use, and hands them to the scorebug, which places itself through
// ScorebugAnchorLayout.ApplyPose without touching the stored numbers. A driver that moved the bug
// by writing scoreboardX would scribble over wherever the user had parked it, and the panel's
// debounced save would then make that permanent. Stop meme mode and the bug goes back on the pixel
// it was on, because that number was never overwritten.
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
// WHY THE FRAME TIME IS SMOOTHED
//
// Frames are shown at an even rate and timed at an uneven one: the clock is read whenever the
// game's own work happens to let it be. Moving by the raw number hands that unevenness to the
// screen as a small stutter, on a thing whose whole job is to move at a constant speed. It does
// not have to be on time, only even, so it moves by a running average instead.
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

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Works out where the scorebug has got to and reports the edges it hits. One of these belongs
    /// to the scorebug; it is ticked from the scorebug's own update and owns no Unity objects.
    /// </summary>
    internal sealed class MemeMode
    {
        /// <summary>memeMovement: drifts in a straight line and turns at every edge.</summary>
        public const string MoveDvd = "dvd";

        /// <summary>memeMovement: hops along the bottom of the screen like a ball.</summary>
        public const string MoveBall = "ball";

        /// <summary>
        /// Where the bug is, in the 0..100 screen space the position sliders use. Seeded from the
        /// configured position, so the bug sets off from where it was sitting rather than jumping
        /// to a corner.
        /// </summary>
        private float _x, _y;

        /// <summary>
        /// Which way it is going, as a unit vector. Multiplied by the per-axis percent-per-second
        /// rate at tick time rather than being stored in percent space, so a resize or a scale
        /// change does not bend the direction of travel.
        /// </summary>
        private Vector2 _dir = Vector2.one.normalized;

        private bool _running;

        /// <summary>Whether it was travelling last frame, to set off afresh when that is switched on.</summary>
        private bool _travelling;

        private float _smoothDt;

        /// <summary>SPEEDS UP: how many times faster than the slider it is going by now.</summary>
        private float _frenzy = 1f;
        private const float FrenzyStep = 1.08f;
        private const float FrenzyMax = 5f;

        // The ball's hop: how far through it is, and how high this one goes.
        private float _hop;
        private float _hopHeight = 80f;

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

        /// <summary>
        /// Raised on every bounce, corner or not: whether it was a side and whether it was the top
        /// or bottom, for the re-tint, the squash and the roll.
        /// </summary>
        public event Action<bool, bool> Bounced;

        public bool IsRunning { get { return _running; } }

        /// <summary>Where the bug is now, 0..100 on each axis.</summary>
        public Vector2 Position { get { return new Vector2(_x, _y); } }

        /// <summary>The evened-out frame time, for the effects that move along with it.</summary>
        public float SmoothDelta { get { return _smoothDt; } }

        /// <summary>
        /// Starts meme mode. Safe to call again while running - it does nothing, so a config
        /// reload does not reset the travel.
        /// </summary>
        public void Start(ScoreboardConfig c)
        {
            if (_running || c == null) return;
            _running = true;
            _travelling = false;
            _smoothDt = 0f;
        }

        public void Stop()
        {
            _running = false;
            _travelling = false;
        }

        /// <summary>
        /// Sets off from the parked position on a random diagonal, biased away from the axes so
        /// the bug actually tours the screen instead of sliding along one edge. 20 to 70 degrees
        /// into whichever quadrant, which keeps both components meaningful at any aspect ratio.
        /// </summary>
        private void SetOff()
        {
            float angle = UnityEngine.Random.Range(20f, 70f) * Mathf.Deg2Rad;
            _dir = new Vector2(
                Mathf.Cos(angle) * (UnityEngine.Random.value < 0.5f ? -1f : 1f),
                Mathf.Sin(angle) * (UnityEngine.Random.value < 0.5f ? -1f : 1f));

            _lastBounceAxis = -1;
            _lastBounceAge = 0f;
            _frenzy = 1f;

            // Halfway through a hop as high as the bug already is, so the ball starts by falling
            // from where it was parked.
            _hop = 0.5f;
            _hopHeight = Mathf.Clamp(100f - _y, 5f, 100f);
        }

        /// <summary>
        /// One frame. <paramref name="span"/> is how far the bug can travel in panel units, and is
        /// zero until the panel has a size, which it does not have for the first frame or two
        /// after the scorebug is built - then the bug simply stays where it is.
        /// </summary>
        public void Tick(ScoreboardConfig c, Vector2 span, float dt)
        {
            if (!_running || c == null) return;

            // Capped, so a hitch slows it down for a moment instead of teleporting it.
            float raw = Mathf.Clamp(dt, 0f, 0.1f);
            _smoothDt = _smoothDt <= 0f ? raw : Mathf.Lerp(_smoothDt, raw, 0.12f);

            if (!c.memeBounce || !_travelling)
            {
                // A config still carrying a legacy offset has no position to read yet, and is
                // drawn in the middle until it is converted - see ScorebugAnchorLayout.Apply.
                bool parked = ScorebugAnchorLayout.IsAbsolute(c);
                _x = parked ? Mathf.Clamp(c.scoreboardX, 0f, 100f) : 50f;
                _y = parked ? Mathf.Clamp(c.scoreboardY, 0f, 100f) : 50f;
                _travelling = false;
                if (!c.memeBounce) return;

                _travelling = true;
                SetOff();
            }

            if (_smoothDt <= 0f || (span.x <= 0f && span.y <= 0f)) return;

            if (!c.memeSpeedsUp) _frenzy = 1f;
            float speed = Mathf.Max(1f, c.memeSpeed) * _frenzy;

            // The corner window is a distance expressed as a time, so it has to be recomputed as
            // the speed and the span change. Tolerance 0 means exact corners only, which is the
            // same as a window of zero: the two turns must land on the same frame.
            _cornerWindow = c.memeCornerTolerance > 0f ? c.memeCornerTolerance / speed : 0f;

            bool ball = string.Equals(c.memeMovement, MoveBall, StringComparison.OrdinalIgnoreCase);
            bool bouncedX = Along(ref _x, ref _dir.x, span.x, speed, _smoothDt);
            bool bouncedY = ball ? Hop(span.y, speed, _smoothDt) : Along(ref _y, ref _dir.y, span.y, speed, _smoothDt);
            if (!bouncedX && !bouncedY)
            {
                if (_lastBounceAxis >= 0) _lastBounceAge += _smoothDt;
                return;
            }

            _frenzy = Mathf.Min(FrenzyMax, _frenzy * FrenzyStep);
            bool corner = ResolveCorner(bouncedX, bouncedY, _smoothDt);

            if (Bounced != null) Bounced(bouncedX, bouncedY);
            if (corner)
            {
                _frenzy = 1f;
                if (CornerHit != null) CornerHit();
            }
        }

        /// <summary>
        /// One axis of the drift: panel units a second into percent a second, and a turn at either
        /// end. An axis with no room left - a bug scaled up until it fills the screen - does not
        /// travel rather than bouncing in place at infinite speed.
        /// </summary>
        private static bool Along(ref float at, ref float direction, float span, float speed, float dt)
        {
            if (span <= 0f) return false;
            at += direction * speed / span * 100f * dt;

            bool bounced = false;
            if (at <= 0f) { at = -at; direction = Mathf.Abs(direction); bounced = true; }
            else if (at >= 100f) { at = 200f - at; direction = -Mathf.Abs(direction); bounced = true; }

            // Reflecting about the wall can overshoot the far side when the bug is travelling
            // faster than the span is long, which is only reachable with a silly speed on a tiny
            // span - clamp rather than let it leave the screen.
            at = Mathf.Clamp(at, 0f, 100f);
            return bounced;
        }

        /// <summary>
        /// The ball: up from the bottom and back down on a parabola, each hop a new height. A
        /// higher hop takes longer, the way it does under one gravity, and BOUNCE SPEED sets how
        /// quickly the whole thing runs. True on the frame it lands.
        /// </summary>
        private bool Hop(float span, float speed, float dt)
        {
            if (span <= 0f) return false;

            // Two seconds for a hop the height of the screen at the shipped speed.
            float seconds = Mathf.Max(0.15f, 2f * Mathf.Sqrt(_hopHeight / 100f) * Mathf.Sqrt(120f / speed));
            _hop += dt / seconds;

            bool landed = _hop >= 1f;
            if (landed)
            {
                _hop = Mathf.Min(_hop - 1f, 0.5f);
                _hopHeight = UnityEngine.Random.Range(45f, 100f);
            }

            float fromPeak = _hop * 2f - 1f;
            _y = 100f - _hopHeight * (1f - fromPeak * fromPeak);
            return landed;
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
