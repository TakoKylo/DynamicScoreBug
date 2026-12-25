// ScorebugTextOutline.cs - the outline that keeps scorebug text readable on its own backdrop.
//
// THE PROBLEM
//
// Every colour on the scorebug is the user's to choose, text and fill alike, and nothing stops
// the two from landing on the same tone. A navy team text colour on a near-black card, or a dark
// team colour written as the team's name on the summary panel, is text you can barely find - the
// glyphs are there, at full opacity, and they read as a smudge.
//
// THE RULE
//
// One outline, picked per label from the one thing that always separates a glyph from whatever is
// behind it: an edge in the OPPOSITE tone to the glyph. Dark text gets a light outline, light
// text a dark one. That is the whole rule, and it is the right one in every case rather than
// just the broken one:
//
//   dark text on a dark fill   -> light edge, and the glyph finally has a shape (the complaint)
//   light text on a light fill -> dark edge, the same fix the other way up
//   light text on a dark fill  -> dark edge: the broadcast keyline, already how this looks
//   dark text on a light fill  -> light edge, invisible against the fill and so harmless
//
// Deciding from the BACKDROP instead was the first try and it is wrong: a dark fill would hand
// white text a white edge, which does not separate anything - it just fattens the glyph. The
// backdrop still gets a say, but only in HOW MUCH edge, not which tone.
//
// WHY AN OUTLINE AND NOT A SHADOW
//
// This started as a text shadow, and a shadow is the wrong tool for the job. To rescue a navy
// score on a black block a shadow has to be wide and nearly opaque, and wide plus opaque reads
// as a glow around the number rather than as an edge on it - which is exactly what it looked
// like on the bar. An outline is the same contrast in a tenth of the width: it draws the glyph's
// own shape rather than a cloud behind it, so the type stays type. UI Toolkit has it natively in
// -unity-text-outline-width and -unity-text-outline-color, rendered by the same SDF the glyphs
// are, so it costs nothing and stays sharp at any scale.
//
// HOW MUCH
//
// Text that already stands out needs an edge for definition, not for rescue, so it gets a
// hairline. Text that does not stand out - its tone within RescueSeparation of its backdrop -
// gets the widest edge here, which is still under three quarters of a pixel. A backdrop we
// cannot read (no fill, or a fill faded by the opacity slider until the ice shows through) sits
// between the two: the game is behind the text and the game can be any colour.
//
// Every width scales with the font, because an edge that frames a 32px score closes up the
// counters of an 8px SHOTS caption, and every one fades with the glyph's own alpha so a
// half-faded caption does not come back with a solid edge around it. On top of all three sits
// OUTLINE THICKNESS, one multiplier the user drives: the tiers keep their proportions to each
// other whatever it is set to, so the score stays heavier-edged than the caption at 2 as it is
// at 1. These three numbers are half what they first shipped as - the first pass was drawn at
// twice this and read as a keyline around the score rather than an edge on it.
//
// WHERE IT IS APPLIED
//
// ApplyToTree runs over the finished scorebug, which is every label of every style in one pass -
// including the ten the classic bar builds by hand - and so cannot be forgotten by a style added
// later. It runs again when the opacity slider repaints the fills without a rebuild, since the
// fills are half of the sum. The cards are swept the same way as each is assembled: the lineup,
// the scoring and period summaries and the end-of-game panel are built fresh per show, so the
// sweep goes at the end of each build, where the whole card is there to be read. The stat popups
// are the one exception - their two labels live for as long as the scorebug and are recoloured on
// every show - so those are outlined one at a time, against the fill just painted behind them.
//
// A label that carries a text shadow set by hand is left alone entirely: the goal and win
// overlays style their own banners and an outline on top of that is not this file's call. An
// outline this file wrote is recomputed rather than kept, which is what lets the opacity pass
// arrive at a different answer than the build did.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    internal static class ScorebugTextOutline
    {
        /// <summary>
        /// Marks the labels whose outline is this file's to rewrite, so a second pass can tell
        /// its own work from an edge set anywhere else and redo the sums against the new fills.
        /// </summary>
        private const string Marker = "scorebug-auto-outline";

        /// <summary>Below this luminance a colour counts as dark and is outlined in light.</summary>
        private const float DarkCutoff = 0.5f;

        /// <summary>
        /// How close in tone a glyph and its backdrop have to be before the hairline is not
        /// enough and the full edge takes over. 0.35 of the luminance range: navy on black
        /// (0.01 apart) and white on ice (0.05) are well inside it, white on navy (0.86) is not.
        /// </summary>
        private const float RescueSeparation = 0.35f;

        /// <summary>
        /// A fill this transparent is not a backdrop. The scorebug's own opacity slider fades
        /// fills and leaves text solid, so past a point what is actually behind the glyph is the
        /// rink, not the colour the config names - and an edge sized from that colour would be
        /// sized from something nobody can see.
        ///
        /// Set above Minimal's 0.55 plate on purpose: that style is translucent by design, the
        /// ice shows through it at any opacity setting, and its text is better served by the
        /// middle width for an unknown backdrop than by one measured off a plate that is only
        /// half there.
        /// </summary>
        private const float OpaqueEnough = 0.6f;

        /// <summary>The size a label is outlined for when it never set a font size of its own.</summary>
        private const float AssumedFontSize = 14f;

        /// <summary>Whether the user has this on at all. Null config counts as on, as it does elsewhere.</summary>
        public static bool Enabled(ScoreboardConfig c)
        {
            return c == null || c.textContrastOutline;
        }

        /// <summary>
        /// The OUTLINE THICKNESS slider, as a multiplier on every width here. 1 is the shipped
        /// weight; 0 draws no edge at all, which is the slider's own way of saying off.
        /// </summary>
        private static float Thickness(ScoreboardConfig c)
        {
            return c != null ? Mathf.Max(0f, c.textOutlineThickness) : 1f;
        }

        /// <summary>
        /// Perceived brightness, 0 (black) to 1 (white). The usual broadcast weighting rather
        /// than a flat average: green carries most of what the eye reads as brightness, which is
        /// why a saturated blue (0.11 here, 0.33 averaged) is correctly treated as dark.
        /// </summary>
        public static float Luminance(Color color)
        {
            return 0.299f * color.r + 0.587f * color.g + 0.114f * color.b;
        }

        /// <summary>
        /// Outlines one label against a backdrop it knows - the card colour a popup just painted,
        /// for instance. Pass the colour as drawn, alpha included.
        /// </summary>
        public static void Apply(Label label, Color backdrop, ScoreboardConfig c)
        {
            Write(label, backdrop.a >= OpaqueEnough ? (Color?)backdrop : null, c);
        }

        /// <summary>
        /// Outlines one label against whatever is painted behind it, found by walking up its
        /// parents to the first fill solid enough to count. Only useful once the label is in the
        /// tree it will be drawn in.
        /// </summary>
        public static void Apply(Label label, ScoreboardConfig c)
        {
            Write(label, Backdrop(label, c), c);
        }

        /// <summary>
        /// Outlines every label under <paramref name="root"/>, each against its own backdrop. One
        /// call covers a whole built scorebug whichever style drew it.
        /// </summary>
        public static void ApplyToTree(VisualElement root, ScoreboardConfig c)
        {
            if (root == null || !Enabled(c)) return;
            foreach (var label in root.Query<Label>().ToList())
                Write(label, Backdrop(label, c), c);
        }

        /// <summary>
        /// The first fill above this element that is solid enough to be what the glyph is read
        /// against, or null if there is none - a transparent scorebug over the rink, or a fill
        /// the opacity slider has taken below OpaqueEnough. A gradient counts as whichever of its
        /// ends the text is hardest to read on, since the text can be anywhere along it.
        /// </summary>
        private static Color? Backdrop(Label label, ScoreboardConfig c)
        {
            VisualElement element = label;
            for (VisualElement e = element; e != null; e = e.parent)
            {
                // The inline value, not the resolved one: this runs before the scorebug is
                // attached to a panel, and an element with no layout yet resolves to nothing.
                // Every fill the mod paints is set inline, so there is nothing to miss.
                // A block that is not a rectangle has its fill drawn rather than set.
                var poly = e as ScorebugPoly;
                var fade = ScorebugStyle.GradientOn(e);
                var gradient = poly != null ? poly.Gradient : fade != null ? fade.Fade : null;
                if (gradient != null)
                    return gradient.HardestBehind(TextColor(label),
                        poly != null ? poly.Fill.a : c != null ? c.scoreboardOpacity : 1f, OpaqueEnough);
                Color fill = poly != null ? poly.Fill : e.style.backgroundColor.value;
                if (fill.a >= OpaqueEnough) return fill;
            }
            return null;
        }

        /// <summary>
        /// The one place the outline is actually written.
        /// </summary>
        private static void Write(Label label, Color? backdrop, ScoreboardConfig c)
        {
            if (label == null || !Enabled(c)) return;

            // A label somebody has styled by hand keeps what it was given. The goal and win
            // banners set their own drop shadow, and an edge added on top of that would be this
            // file second-guessing a deliberate look.
            if (label.style.textShadow.value.color.a > 0f) return;

            // An outline from anywhere but here is left alone too; one from here is recomputed,
            // so a pass after the fills have moved lands on the right answer.
            if (!label.ClassListContains(Marker) && label.style.unityTextOutlineWidth.value > 0f) return;

            Color text = TextColor(label);
            if (text.a <= 0.01f) return; // invisible text needs no help being invisible

            float size = FontSize(label);
            float separation = backdrop.HasValue
                ? Mathf.Abs(Luminance(text) - Luminance(backdrop.Value))
                : -1f; // unknown: the middle width, below

            float width;
            float strength;
            if (!backdrop.HasValue)
            {
                // Over the rink, or over a fill faded until the rink shows through.
                width = Mathf.Clamp(size * 0.0175f, 0.2f, 0.6f);
                strength = 0.95f;
            }
            else if (separation < RescueSeparation)
            {
                width = Mathf.Clamp(size * 0.0225f, 0.25f, 0.75f);
                strength = 1f;
            }
            else
            {
                width = Mathf.Clamp(size * 0.011f, 0.15f, 0.35f);
                strength = 0.85f;
            }

            // The user's own multiplier, on top of the width this picked. It scales all three
            // tiers together, so turning it up keeps a 32px score heavier-edged than an 8px
            // caption rather than flattening the two to the same line.
            width *= Thickness(c);

            bool darkText = Luminance(text) < DarkCutoff;
            var edge = darkText ? Color.white : Color.black;
            edge.a = strength * text.a;

            label.style.unityTextOutlineColor = edge;
            label.style.unityTextOutlineWidth = width;
            if (!label.ClassListContains(Marker)) label.AddToClassList(Marker);
        }

        /// <summary>The colour the glyphs are drawn in, inline if it was set that way.</summary>
        private static Color TextColor(Label label)
        {
            StyleColor inline = label.style.color;
            if (inline.keyword == StyleKeyword.Null)
            {
                Color resolved = label.resolvedStyle.color;
                return resolved.a > 0f ? resolved : Color.white;
            }
            return inline.value;
        }

        /// <summary>The font size the outline is sized against.</summary>
        private static float FontSize(Label label)
        {
            StyleLength inline = label.style.fontSize;
            if (inline.keyword != StyleKeyword.Null && inline.value.value > 0f)
                return inline.value.value;

            float resolved = label.resolvedStyle.fontSize;
            return resolved > 0f ? resolved : AssumedFontSize;
        }
    }
}
