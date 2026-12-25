// ScorebugGradient.cs - the fade across a team's colour.
//
// One colour running into another across a block: which two colours, which way, where along the
// block the change sits and how long it takes. The settings are the config's; this works out what
// they come to for one team and draws it.
//
// WHAT IT IS MADE OF
//
// UI Toolkit has no gradient fill, so it is drawn as a mesh with a colour on each corner. That only
// gives a straight run from one colour to another, so a fade that starts late, ends early or turns
// round in the middle is cut into bands that are each a straight run, side by side. This used to
// be one VisualElement per pixel, several hundred to a scorebug; it is now one element with a
// handful of corners.
//
// Two things draw with it. ScorebugGradientFill covers a rectangular block, inside its border and
// cut to its rounded corners like any other child. ScorebugPoly uses it for the shapes that are
// not rectangles.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    /// <summary>The choices behind the GRADIENT and DIRECTION pickers, as stored and as shown.</summary>
    internal static class GradientChoices
    {
        public const string Darker = "darker", Lighter = "lighter", SeeThrough = "clear", Own = "custom";

        public const string Right = "right", Left = "left", Down = "down", Up = "up",
            Inwards = "in", Outwards = "out", Middle = "middle", Diagonal = "diagonal";

        private const string OffName = "Off";

        private static readonly string[,] Looks =
        {
            { Darker, "Team color to dark" },
            { Lighter, "Team color to light" },
            { SeeThrough, "Team color to see-through" },
            { Own, "My own colors" }
        };

        private static readonly string[,] Directions =
        {
            { Inwards, "Towards the middle" },
            { Outwards, "Away from the middle" },
            { Right, "Left to right" },
            { Left, "Right to left" },
            { Down, "Top to bottom" },
            { Up, "Bottom to top" },
            { Middle, "Out from each center" },
            { Diagonal, "Diagonal" }
        };

        public static List<string> LookNames()
        {
            var names = Column(Looks);
            names.Insert(0, OffName);
            return names;
        }

        public static List<string> DirectionNames() { return Column(Directions); }

        /// <summary>What the GRADIENT picker shows: the switch and the look are one row.</summary>
        public static string LookName(ScoreboardConfig c)
        {
            return c.enableGradients ? NameOf(Looks, c.gradientLook) : OffName;
        }

        public static string DirectionName(string id) { return NameOf(Directions, id); }

        public static void PickLook(ScoreboardConfig c, string name)
        {
            c.enableGradients = name != OffName;
            if (c.enableGradients) c.gradientLook = IdOf(Looks, name);
        }

        public static string DirectionId(string name) { return IdOf(Directions, name); }

        private static List<string> Column(string[,] table)
        {
            var names = new List<string>();
            for (int i = 0; i < table.GetLength(0); i++) names.Add(table[i, 1]);
            return names;
        }

        // A hand-written value that is none of these is the first of them, here and in the drawing.
        private static string NameOf(string[,] table, string id)
        {
            for (int i = 0; i < table.GetLength(0); i++) if (table[i, 0] == id) return table[i, 1];
            return table[0, 1];
        }

        private static string IdOf(string[,] table, string name)
        {
            for (int i = 0; i < table.GetLength(0); i++) if (table[i, 1] == name) return table[i, 0];
            return table[0, 0];
        }
    }

    /// <summary>How a style sets its two teams out, for a fade that treats them as a pair.</summary>
    public enum ScorebugTeams
    {
        /// <summary>Blue on the left and red on the right: towards the middle is a mirror image.</summary>
        SideBySide,
        /// <summary>A row each, one over the other. The two rows run the same way.</summary>
        Rows,
        /// <summary>A block each in a tall column, so towards the middle is down for one and up for the other.</summary>
        Column
    }

    /// <summary>One team's fade, ready to draw at any size.</summary>
    internal sealed class ScorebugGradient
    {
        // The least room a change is given. Nothing at all is a hard line, which a mesh draws
        // as a staircase on the diagonal.
        private const float LeastSoftness = 0.015f;

        private struct Band
        {
            public float From, To;
            public Color Start, End;
        }

        private enum Axis { Across, Down, Slash, Backslash }

        private readonly List<Band> _bands = new List<Band>();
        private Axis _axis;

        /// <summary>The colours at either end of the change.</summary>
        public Color First { get; private set; }
        public Color Last { get; private set; }

        private ScorebugGradient() { }

        /// <summary>The fade a config asks for on one team's blocks, or null when it asks for none.</summary>
        public static ScorebugGradient For(ScoreboardConfig c, bool blue, ScorebugTeams teams)
        {
            if (c == null || !c.enableGradients) return null;

            float strength = Mathf.Clamp01(c.gradientStrength / 100f);
            Color team = ScorebugStyle.Hex(blue ? c.blueTeamColorHex : c.redTeamColorHex,
                blue ? new Color(0.15f, 0.35f, 0.75f) : new Color(0.85f, 0.15f, 0.15f));
            Color first = team, last;
            switch (c.gradientLook)
            {
                case GradientChoices.Own:
                    first = ScorebugStyle.Hex(blue ? c.blueGradientLeftColorHex : c.redGradientLeftColorHex, team);
                    last = Color.Lerp(first, ScorebugStyle.Hex(
                        blue ? c.blueGradientRightColorHex : c.redGradientRightColorHex, team), strength);
                    break;
                case GradientChoices.Lighter:
                    last = Color.Lerp(team, Color.white, strength);
                    break;
                case GradientChoices.SeeThrough:
                    last = team;
                    last.a = 1f - strength;
                    break;
                default:
                    last = Color.Lerp(team, Color.black, strength);
                    break;
            }

            var fade = new ScorebugGradient { First = first, Last = last };

            bool reverse = false, fromCentre = false;
            switch (c.gradientDirection)
            {
                case GradientChoices.Right: break;
                case GradientChoices.Left: reverse = true; break;
                case GradientChoices.Down: fade._axis = Axis.Down; break;
                case GradientChoices.Up: fade._axis = Axis.Down; reverse = true; break;
                case GradientChoices.Middle: fromCentre = true; break;
                case GradientChoices.Diagonal:
                    // Leaning the other way for red where the two face each other.
                    bool facing = !blue && teams == ScorebugTeams.SideBySide;
                    fade._axis = facing ? Axis.Backslash : Axis.Slash;
                    break;
                default:
                    if (teams == ScorebugTeams.Column) fade._axis = Axis.Down;
                    reverse = !blue && teams != ScorebugTeams.Rows;
                    if (c.gradientDirection == GradientChoices.Outwards) reverse = !reverse;
                    break;
            }

            // Where the change starts and ends. Either can be off the end of the block, which
            // leaves the block somewhere part of the way through it.
            float half = Mathf.Max(LeastSoftness, Mathf.Clamp01(c.gradientSoftness / 100f)) / 2f;
            float at = Mathf.Clamp01(c.gradientPosition / 100f);
            fade.Lay(at - half, at + half, reverse, fromCentre);
            return fade;
        }

        private void Lay(float start, float end, bool reverse, bool fromCentre)
        {
            var run = new List<Band>();
            if (start > 0f) run.Add(new Band { From = 0f, To = start, Start = First, End = First });
            float from = Mathf.Max(0f, start), to = Mathf.Min(1f, end);
            if (to > from)
                run.Add(new Band
                {
                    From = from,
                    To = to,
                    Start = Color.Lerp(First, Last, Mathf.InverseLerp(start, end, from)),
                    End = Color.Lerp(First, Last, Mathf.InverseLerp(start, end, to))
                });
            if (end < 1f) run.Add(new Band { From = end, To = 1f, Start = Last, End = Last });

            if (fromCentre)
            {
                for (int i = run.Count - 1; i >= 0; i--) _bands.Add(Moved(run[i], 0.5f, -0.5f));
                for (int i = 0; i < run.Count; i++) _bands.Add(Moved(run[i], 0.5f, 0.5f));
            }
            else if (reverse)
                for (int i = run.Count - 1; i >= 0; i--) _bands.Add(Moved(run[i], 1f, -1f));
            else _bands.AddRange(run);
        }

        /// <summary>A band put somewhere else along the block, turned round if the scale is negative.</summary>
        private static Band Moved(Band b, float origin, float scale)
        {
            return scale >= 0f
                ? new Band { From = origin + b.From * scale, To = origin + b.To * scale, Start = b.Start, End = b.End }
                : new Band { From = origin + b.To * scale, To = origin + b.From * scale, Start = b.End, End = b.Start };
        }

        /// <summary>The same fade with black mixed into all of it.</summary>
        public ScorebugGradient Shaded(float amount)
        {
            var shaded = new ScorebugGradient { _axis = _axis, First = Shade(First, amount), Last = Shade(Last, amount) };
            foreach (Band b in _bands)
                shaded._bands.Add(new Band { From = b.From, To = b.To, Start = Shade(b.Start, amount), End = Shade(b.End, amount) });
            return shaded;
        }

        private static Color Shade(Color color, float amount)
        {
            return new Color(color.r * (1f - amount), color.g * (1f - amount), color.b * (1f - amount), color.a);
        }

        /// <summary>
        /// The colour of the two ends that text on this is hardest to read against, or null when
        /// one end is see-through enough that what is behind the text is the game.
        /// </summary>
        public Color? HardestBehind(Color text, float opacity, float solidEnough)
        {
            if (Mathf.Min(First.a, Last.a) * opacity < solidEnough) return null;
            float tone = ScorebugTextOutline.Luminance(text);
            return Mathf.Abs(ScorebugTextOutline.Luminance(First) - tone) < Mathf.Abs(ScorebugTextOutline.Luminance(Last) - tone)
                ? First : Last;
        }

        // ---- drawing ----

        /// <summary>How far along the fade a point is, 0 to 1 across the area it covers.</summary>
        private float Along(Vector2 p, Rect area)
        {
            float x = p.x - area.x, y = p.y - area.y;
            switch (_axis)
            {
                case Axis.Down: return area.height > 0f ? y / area.height : 0f;
                // Real 45 degrees whatever shape the block is, not corner to corner: on a long
                // bar that would be a line lying almost flat.
                case Axis.Slash: return area.width + area.height > 0f ? (x + y) / (area.width + area.height) : 0f;
                case Axis.Backslash: return area.width + area.height > 0f ? (area.width - x + y) / (area.width + area.height) : 0f;
                default: return area.width > 0f ? x / area.width : 0f;
            }
        }

        /// <summary>Fills a convex shape with the fade as it falls across an area.</summary>
        public void Fill(MeshGenerationContext context, List<Vector2> shape, Rect area, float opacity)
        {
            for (int i = 0; i < _bands.Count; i++)
            {
                Band band = _bands[i];
                // The first and last run on past the ends, for a shape that sticks out of the area.
                List<Vector2> part = shape;
                if (i > 0) part = ScorebugPoly.Cut(part, p => Along(p, area) - band.From);
                if (i < _bands.Count - 1) part = ScorebugPoly.Cut(part, p => band.To - Along(p, area));
                if (part.Count < 3) continue;

                var mesh = context.Allocate(part.Count, (part.Count - 2) * 3);
                foreach (Vector2 p in part) ScorebugPoly.Put(mesh, p, Shown(band, Along(p, area), opacity));
                for (int k = 1; k < part.Count - 1; k++) ScorebugPoly.Triangle(mesh, 0, k, k + 1);
            }
        }

        /// <summary>
        /// The soft edge round a filled shape: from the fade along the inner outline to nothing
        /// along the outer one, corner for corner.
        /// </summary>
        public void Skirt(MeshGenerationContext context, List<Vector2> inner, List<Vector2> outer, Rect area, float opacity)
        {
            for (int e = 0; e < inner.Count; e++)
            {
                int next = (e + 1) % inner.Count;
                float a = Along(inner[e], area), b = Along(inner[next], area);
                for (int i = 0; i < _bands.Count; i++)
                {
                    Band band = _bands[i];
                    float low = i == 0 ? float.NegativeInfinity : band.From;
                    float high = i == _bands.Count - 1 ? float.PositiveInfinity : band.To;

                    // How much of this edge is in the band.
                    float from = 0f, to = 1f;
                    if (Mathf.Approximately(a, b))
                    {
                        if (a < low || a >= high) continue;
                    }
                    else
                    {
                        float u = (low - a) / (b - a), v = (high - a) / (b - a);
                        from = Mathf.Max(0f, Mathf.Min(u, v));
                        to = Mathf.Min(1f, Mathf.Max(u, v));
                        if (to <= from) continue;
                    }

                    var mesh = context.Allocate(4, 6);
                    for (int k = 0; k < 2; k++)
                    {
                        float t = k == 0 ? from : to;
                        Vector2 p = Vector2.Lerp(inner[e], inner[next], t);
                        Color color = Shown(band, Along(p, area), opacity);
                        ScorebugPoly.Put(mesh, p, color);
                        color.a = 0f;
                        ScorebugPoly.Put(mesh, Vector2.Lerp(outer[e], outer[next], t), color);
                    }
                    ScorebugPoly.Quad(mesh, 1, 3, 2, 0);
                }
            }
        }

        private static Color Shown(Band band, float along, float opacity)
        {
            Color color = band.To > band.From
                ? Color.Lerp(band.Start, band.End, Mathf.InverseLerp(band.From, band.To, along))
                : band.End;
            color.a *= opacity;
            return color;
        }
    }

    /// <summary>
    /// A fade over the whole of a rectangular block, behind whatever else is in it. The block
    /// cuts it to its rounded corners the way it does any child.
    /// </summary>
    internal sealed class ScorebugGradientFill : VisualElement
    {
        public readonly ScorebugGradient Fade;

        /// <param name="opacity">SCOREBOARD OPACITY, which <see cref="ScorebugStyle"/> keeps up to date.</param>
        public ScorebugGradientFill(ScorebugGradient fade, float opacity)
        {
            Fade = fade;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.opacity = opacity;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect area = contentRect;
            if (!(area.width > 0f) || !(area.height > 0f)) return;
            Fade.Fill(context, new List<Vector2>
            {
                new Vector2(area.xMin, area.yMin), new Vector2(area.xMax, area.yMin),
                new Vector2(area.xMax, area.yMax), new Vector2(area.xMin, area.yMax)
            }, area, 1f);
        }
    }
}
