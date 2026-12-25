// MemeEffects.cs - the rest of meme mode: how the scorebug is turned, coloured and lettered.
//
// Four small pieces, all driven from CustomBroadcastScoreboard.MemeMode:
//
//   MemePose   rolls, squashes, sways and shakes it
//   MemeLook   the colour effects, LSD MODE among them
//   MemeTrail  the rainbow it leaves behind it
//   MemeText   the silly fonts and the Roman numerals
//
// None of them changes what the scorebug holds. The pose is a transform, the look is a UI Toolkit
// filter over the finished picture and the trail is a sibling behind it, so switching any of them
// off is a matter of taking it away: there are no original colours to remember and put back. The
// text is the exception - a font is set on every label as it is built - so the two text switches
// go through ScorebugStyle.LayoutKey and rebuild the bug instead.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    /// <summary>How the bug is turned and stretched this frame, on top of where it is.</summary>
    internal sealed class MemePose
    {
        public float Angle { get; private set; }
        public Vector2 Stretch { get; private set; }
        public Vector2 Nudge { get; private set; }

        private const float RollSeconds = 0.8f;
        private const float SquashSeconds = 1.1f;
        private const float ShakeSeconds = 1.3f;

        // Seconds since each of these was set off; at or past its length it is not running.
        private float _roll = RollSeconds;
        private float _rollWay = 1f;
        private float _squash = SquashSeconds;
        private bool _squashSideways;
        private float _shake = ShakeSeconds;
        private float _clock;

        public MemePose()
        {
            Stretch = Vector2.one;
        }

        public void Reset()
        {
            _roll = RollSeconds;
            _squash = SquashSeconds;
            _shake = ShakeSeconds;
            _clock = 0f;
        }

        public void Bounced(ScoreboardConfig c, bool side)
        {
            if (c.memeBarrelRoll) Roll();
            if (c.memeJelly) { _squash = 0f; _squashSideways = side; }
        }

        public void Goal(ScoreboardConfig c)
        {
            if (!c.memeGoalParty) return;
            Roll();
            _shake = 0f;
        }

        private void Roll()
        {
            // Not restarted mid-turn: a second wall a moment after the first would snap it back.
            if (_roll < RollSeconds) return;
            _roll = 0f;
            _rollWay = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        }

        public void Tick(ScoreboardConfig c, float dt)
        {
            _clock += dt;
            _roll = Mathf.Min(RollSeconds, _roll + dt);
            _squash = Mathf.Min(SquashSeconds, _squash + dt);
            _shake = Mathf.Min(ShakeSeconds, _shake + dt);

            float angle = c.memeUpsideDown ? 180f : 0f;
            float wide = 1f, tall = 1f;
            Vector2 nudge = Vector2.zero;

            if (_roll < RollSeconds) angle += _rollWay * 360f * Mathf.SmoothStep(0f, 1f, _roll / RollSeconds);

            if (c.memeWobble)
            {
                // Two waves of unrelated length, so it never settles into a pattern.
                angle += 4f * Mathf.Sin(_clock * 2.1f) + 2f * Mathf.Sin(_clock * 3.7f);
                float breath = 1f + 0.05f * Mathf.Sin(_clock * 1.6f);
                wide *= breath;
                tall *= 2f - breath;
            }

            if (_squash < SquashSeconds)
            {
                // Flattened against whatever it hit and bulging the other way, then the reverse,
                // dying away.
                float give = 0.32f * Mathf.Exp(-4f * _squash) * Mathf.Cos(16f * _squash);
                if (_squashSideways) { wide *= 1f - give; tall *= 1f + give * 0.7f; }
                else { tall *= 1f - give; wide *= 1f + give * 0.7f; }
            }

            if (_shake < ShakeSeconds)
            {
                float left = 1f - _shake / ShakeSeconds;
                nudge = new Vector2(Mathf.Sin(_shake * 61f), Mathf.Cos(_shake * 47f)) * (16f * left * left);
                angle += 3f * left * Mathf.Sin(_shake * 53f);
            }

            if (c.memeMirror) wide = -wide;

            Angle = angle;
            Stretch = new Vector2(wide, tall);
            Nudge = nudge;
        }
    }

    /// <summary>
    /// The colour effects, as UI Toolkit filters on the whole bug.
    ///
    /// LSD MODE turns the hue wheel rather than picking new colours. That has a property worth
    /// having: white, black and grey have no hue to turn, so the lettering stays as it was while
    /// the team colours melt behind it, and the score can still be read.
    /// </summary>
    internal static class MemeLook
    {
        public const string Off = "off";

        // Stored value, and the name the panel shows for it.
        private static readonly string[,] Looks =
        {
            { Off, "Off" },
            { "negative", "Negative" },
            { "blackandwhite", "Black and white TV" },
            { "sepia", "Old film" },
            { "deepfried", "Deep fried" },
            { "blurry", "Lost my glasses" },
            { "alien", "Alien broadcast" }
        };

        public static List<string> Names()
        {
            var names = new List<string>();
            for (int i = 0; i < Looks.GetLength(0); i++) names.Add(Looks[i, 1]);
            return names;
        }

        public static string NameOf(string value)
        {
            for (int i = 0; i < Looks.GetLength(0); i++)
                if (string.Equals(Looks[i, 0], value, StringComparison.OrdinalIgnoreCase)) return Looks[i, 1];
            return Looks[0, 1];
        }

        public static string ValueOf(string name)
        {
            for (int i = 0; i < Looks.GetLength(0); i++)
                if (Looks[i, 1] == name) return Looks[i, 0];
            return Off;
        }

        /// <summary>
        /// The filters for a config, or null for none. <paramref name="turns"/> is how far LSD
        /// MODE has got round the colour wheel.
        /// </summary>
        private static List<FilterFunction> Filters(ScoreboardConfig c, float turns)
        {
            var filters = new List<FilterFunction>();
            switch ((c.memeLook ?? Off).ToLowerInvariant())
            {
                case "negative": filters.Add(Make(FilterFunctionType.Invert, 1f)); break;
                case "blackandwhite": filters.Add(Make(FilterFunctionType.Grayscale, 1f)); break;
                case "sepia": filters.Add(Make(FilterFunctionType.Sepia, 1f)); break;
                case "deepfried": filters.Add(Make(FilterFunctionType.Contrast, 2.6f)); break;
                case "blurry": filters.Add(Make(FilterFunctionType.Blur, 2.2f)); break;
                case "alien":
                    filters.Add(Make(FilterFunctionType.Grayscale, 1f));
                    filters.Add(Make(FilterFunctionType.Tint, new Color(0.35f, 1f, 0.35f, 1f)));
                    break;
            }
            if (c.memeLsd) filters.Add(Make(FilterFunctionType.HueRotate, turns * Mathf.PI * 2f));
            return filters.Count > 0 ? filters : null;
        }

        private static FilterFunction Make(FilterFunctionType type, float amount)
        {
            var f = new FilterFunction(type);
            f.AddParameter(new FilterParameter(amount));
            return f;
        }

        private static FilterFunction Make(FilterFunctionType type, Color color)
        {
            var f = new FilterFunction(type);
            f.AddParameter(new FilterParameter(color));
            return f;
        }

        public static void Apply(VisualElement bug, ScoreboardConfig c, float turns)
        {
            if (bug == null || c == null) return;
            var filters = Filters(c, turns);
            if (filters == null) { Clear(bug); return; }

            bug.usageHints |= UsageHints.DynamicPostProcessing;
            bug.style.filter = new StyleList<FilterFunction>(filters);
        }

        public static void Clear(VisualElement bug)
        {
            if (bug != null) bug.style.filter = new StyleList<FilterFunction>(StyleKeyword.Null);
        }
    }

    /// <summary>
    /// The rainbow behind a moving bug: the shape of it, in one colour after another, where it was
    /// a moment ago and a moment before that.
    /// </summary>
    internal sealed class MemeTrail
    {
        private const int Ghosts = 12;
        private const float Spacing = 0.06f; // seconds between one ghost and the next

        private struct Pose
        {
            public float Time;
            public Vector2 At;
            public float Angle;
            public Vector2 Scale;
        }

        private VisualElement _holder;
        private readonly List<VisualElement> _ghosts = new List<VisualElement>();
        private readonly List<Pose> _past = new List<Pose>(); // newest last
        private VisualElement _bug;
        private float _clock;

        /// <summary>
        /// One frame: remembers where the bug is and puts each ghost where the bug was.
        /// <paramref name="shape"/> draws one ghost of the bug's outline in a colour.
        /// </summary>
        public void Tick(VisualElement bug, float dt, Func<Color, VisualElement> shape)
        {
            if (bug == null || bug.parent == null) { Clear(); return; }
            if (!ReferenceEquals(bug, _bug)) { Clear(); _bug = bug; }

            if (_holder == null) Build(shape);

            // Straight behind the bug, wherever that is: the game's root, or the preview's stage.
            // The bug can be moved from one to the other, and is put back first in the root by
            // every rebuild.
            VisualElement parent = bug.parent;
            if (_holder.parent != parent || parent.IndexOf(_holder) != parent.IndexOf(bug) - 1)
            {
                _holder.RemoveFromHierarchy();
                parent.Insert(parent.IndexOf(bug), _holder);
            }

            _clock += dt;
            Translate at = bug.style.translate.value;
            Vector2 scale = bug.style.scale.value.value;
            _past.Add(new Pose
            {
                Time = _clock,
                At = new Vector2(at.x.value, at.y.value),
                Angle = bug.style.rotate.value.angle.value,
                Scale = scale
            });
            while (_past.Count > 2 && _past[1].Time < _clock - Spacing * (Ghosts + 1)) _past.RemoveAt(0);

            int from = _past.Count - 1;
            for (int i = 0; i < _ghosts.Count; i++)
            {
                float when = _clock - Spacing * (i + 1);
                while (from > 0 && _past[from].Time > when) from--;

                Pose a = _past[from];
                Pose b = _past[Mathf.Min(from + 1, _past.Count - 1)];
                float t = b.Time > a.Time ? Mathf.Clamp01((when - a.Time) / (b.Time - a.Time)) : 0f;

                VisualElement ghost = _ghosts[i];
                Vector2 p = Vector2.Lerp(a.At, b.At, t);
                ghost.style.translate = new StyleTranslate(new Translate(new Length(p.x), new Length(p.y)));
                ghost.style.rotate = new StyleRotate(new Rotate(Mathf.Lerp(a.Angle, b.Angle, t)));
                ghost.style.scale = new StyleScale(new Scale(Vector2.Lerp(a.Scale, b.Scale, t)));
            }
        }

        private void Build(Func<Color, VisualElement> shape)
        {
            _holder = new VisualElement();
            _holder.name = "memeTrail";
            _holder.style.position = Position.Absolute;
            _holder.style.left = 0f;
            _holder.style.top = 0f;
            _holder.style.width = 0f;
            _holder.style.height = 0f;
            _holder.pickingMode = PickingMode.Ignore;

            // Furthest back first, so each ghost is painted over the one it is trailing.
            for (int i = 0; i < Ghosts; i++)
            {
                Color colour = Color.HSVToRGB(i / (float)Ghosts, 0.9f, 1f);
                VisualElement ghost = shape(colour);
                ghost.style.opacity = 0.75f * (1f - i / (float)Ghosts);
                ghost.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
                ghost.usageHints = UsageHints.DynamicTransform;
                _ghosts.Add(ghost);
                _holder.Insert(0, ghost);
            }
        }

        public void Clear()
        {
            if (_holder != null) _holder.RemoveFromHierarchy();
            _holder = null;
            _ghosts.Clear();
            _past.Clear();
            _bug = null;
        }
    }

    /// <summary>SILLY FONT and ROMAN NUMERALS.</summary>
    internal static class MemeText
    {
        public const string Off = "";

        /// <summary>Every label in a font of its own, like a letter cut out of magazines.</summary>
        public const string Ransom = "ransom";
        private const string RansomName = "Ransom note";

        // In the order the picker lists them. The symbol fonts first: those are the ones the FONT
        // picker under ADVANCED leaves out, because nothing can be read in them.
        private static readonly string[] Silly =
        {
            "Wingdings", "Wingdings 2", "Wingdings 3", "Webdings", "Symbol", "Comic Sans MS", "Papyrus",
            "Chiller", "Jokerman", "Curlz MT", "Old English Text MT", "Snap ITC", "Impact"
        };

        // For the ransom note: ones that can be told apart at a glance and still be read.
        private static readonly string[] Cuttings =
        {
            "Comic Sans MS", "Impact", "Courier New", "Papyrus", "Old English Text MT", "Chiller", "Jokerman",
            "Curlz MT", "Algerian", "Ravie", "Stencil", "Broadway", "Snap ITC", "Magneto", "Showcard Gothic",
            "Segoe Script", "Ink Free", "Georgia", "Bauhaus 93", "Harrington", "MV Boli", "Times New Roman"
        };

        // How big a letter can be in the ones drawn much wider than the scorebug's own font, for
        // the clock to stay in its box.
        private static readonly Dictionary<string, float> Wide = new Dictionary<string, float>
        {
            { "Wingdings", 0.68f }, { "Wingdings 2", 0.75f }, { "Wingdings 3", 0.75f }, { "Webdings", 0.65f },
            { "Jokerman", 0.85f }, { "Snap ITC", 0.8f }
        };

        /// <summary>What to multiply a type size by in the font meme mode has on.</summary>
        public static float Size(ScoreboardConfig c)
        {
            float size;
            return On(c) && c.memeFont != null && Wide.TryGetValue(c.memeFont, out size) ? size : 1f;
        }

        private static bool On(ScoreboardConfig c) { return c != null && c.enableMemeMode; }

        /// <summary>
        /// The part of the config that only a rebuild can apply, for ScorebugStyle.LayoutKey.
        /// </summary>
        public static string Key(ScoreboardConfig c)
        {
            if (!On(c)) return "";
            return (c.memeFont ?? "") + (c.memeRomanNumerals ? "+roman" : "");
        }

        /// <summary>The names for the picker: the ones this computer has.</summary>
        public static List<string> Names()
        {
            var names = new List<string> { "Off", RansomName };
            foreach (string font in Silly)
                if (ScorebugFont.IsInstalled(font)) names.Add(font);
            return names;
        }

        public static string NameOf(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Off";
            return value == Ransom ? RansomName : value;
        }

        public static string ValueOf(string name)
        {
            if (name == RansomName) return Ransom;
            return name == "Off" ? Off : name;
        }

        /// <summary>
        /// The font meme mode wants the scorebug in, or null for the one it would have anyway.
        /// The ransom note gives a different answer every time, so each popup gets its own.
        /// </summary>
        public static Font Override(ScoreboardConfig c)
        {
            if (!On(c) || string.IsNullOrEmpty(c.memeFont)) return null;
            if (c.memeFont == Ransom) return Cutting();
            return ScorebugFont.IsInstalled(c.memeFont) ? ScorebugFont.Resolve(c.memeFont) : null;
        }

        private static List<string> _cuttings;

        private static Font Cutting()
        {
            if (_cuttings == null)
            {
                _cuttings = new List<string>();
                foreach (string font in Cuttings)
                    if (ScorebugFont.IsInstalled(font)) _cuttings.Add(font);
            }
            if (_cuttings.Count == 0) return null;
            return ScorebugFont.Resolve(_cuttings[UnityEngine.Random.Range(0, _cuttings.Count)]);
        }

        /// <summary>
        /// The last touch on a finished piece of scorebug: a wide font brought down to a size
        /// that fits, or for the ransom note every label cut out of a different magazine.
        /// </summary>
        public static void Dress(VisualElement piece, ScoreboardConfig c)
        {
            if (piece == null || !On(c)) return;
            float size = Size(c);
            bool ransom = c.memeFont == Ransom;
            if (size == 1f && !ransom) return;

            foreach (Label label in piece.Query<Label>().ToList())
            {
                Font font = ransom ? Cutting() : null;
                if (font != null) ScorebugFont.ApplyTo(label, font);

                float was = label.style.fontSize.value.value;
                if (size != 1f && was > 0f) label.style.fontSize = Mathf.Max(6f, was * size);
            }
        }

        // No longer than HAT TRICK!, which is what the banner's type is sized to fit.
        private static readonly string[] GoalWords =
        {
            "YEET!", "BOOP!", "BONK!", "KABOOM!", "SHEESH!", "GET REKT!", "NO SCOPE!", "OOF!",
            "EZ CLAP!", "LETS GOOO!", "ANOTHER 1!", "SKRRRT!", "WOMBO!", "GOOOOAL!", "MOM LOOK!",
            "BIG SHOT!", "SKILL GAP!", "POGGERS!"
        };

        /// <summary>What the goal banner says after the team's name.</summary>
        public static string GoalWord(ScoreboardConfig c)
        {
            if (!On(c) || !c.memeSillyWords) return "GOAL!";
            return GoalWords[UnityEngine.Random.Range(0, GoalWords.Length)];
        }

        /// <summary>
        /// A score as it goes on the bug. The Romans had no nought, so nil is N for nulla, which
        /// is what the monks who needed one wrote.
        /// </summary>
        public static string Score(int score, ScoreboardConfig c)
        {
            if (!On(c) || !c.memeRomanNumerals || score < 0 || score > 3999) return score.ToString();
            if (score == 0) return "N";

            var numeral = new System.Text.StringBuilder();
            for (int i = 0; i < Values.Length; i++)
                while (score >= Values[i]) { numeral.Append(Numerals[i]); score -= Values[i]; }
            return numeral.ToString();
        }

        private static readonly int[] Values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
        private static readonly string[] Numerals =
            { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
    }
}
