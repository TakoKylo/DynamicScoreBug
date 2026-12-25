// ScorebugAnchorLayout.cs - where on screen the scorebug sits.
//
// X and Y ARE the position, not an offset from something else. Each is a percentage of the screen,
// and each runs from one edge to the opposite one:
//
//   X   0 = against the left edge         Y   0 = against the top edge
//   X  50 = horizontally centred          Y  50 = vertically centred
//   X 100 = against the right edge        Y 100 = against the bottom edge
//
// "Against" leaves EdgeMargin of breathing room rather than touching the glass, at both ends of
// both sliders, so a corner position reads as a choice rather than a clipping bug.
//
// So 50 / 50 is dead centre of the screen, 0 / 0 is the top-left corner, and 100 / 100 is the
// bottom-right. Nothing in between needs explaining: the number is where the
// scorebug is. SCREEN ANCHOR is now just nine preset positions - picking one writes the X and Y it
// stands for and changes nothing else - so the picker is a shortcut and the sliders are the truth.
//
// It used to be the other way round: the anchor decided which screen edge the bug hung off, and
// X and Y were an offset away from that edge, which meant the same Y of 40 was 40 down from the
// top at one anchor and 40 UP from the bottom at another, and a slider reading 0 could put the
// scorebug anywhere depending on a dropdown above it.
//
// One formula does all of it, with no per-anchor branches:
//
//   left   = X% of the screen        (percentages of left/right resolve against the screen's width)
//   margin = EdgeMargin * (1 - 2X/100)  (the buffer, leaning inward at both ends)
//   translate = -X%, -Y%             (percentages of translate resolve against the element's own box)
//   origin = X%, Y%                  (so it scales about the same point it is positioned by)
//
// which puts the scorebug's visible left edge at
//
//   EdgeMargin + X/100 * (screenWidth - scorebugWidth * scale - 2 * EdgeMargin)
//
// and its top edge at the same fraction of the leftover height. X is therefore how far along the
// usable span the bug sits, which is why 0 and 100 land a margin in from the edges at any scale
// and why nothing between them can ever be off screen. Scaling up eats the free space from both ends at
// once, so a scorebug at 100 grows leftwards and a scorebug at 50 grows about its own middle.
//
// Because X and Y are a share of the screen and not a pixel count, one setting places the scorebug
// the same way on 16:9 and on an ultrawide. The game's UI panel is already scaled to the display,
// so the bug's SIZE follows screen height on its own; what pixels got wrong was horizontal
// placement, since the panel is as many units wide as the aspect ratio gives it (about 1920 on
// 16:9, about 3840 on 32:9) and a stored X of 400 was a fifth of the way across one and a tenth
// across the other.
//
// Four rounds of bookkeeping in ScoreboardConfig.Migrate carried the old configs here without
// moving anybody's scorebug. v5 and v6 corrected two bugs in the old anchor-relative model (a
// centre anchor pinned the bug's LEFT edge to the centre line; TopCenter alone scaled about its
// middle rather than its edge). v7 and v8 label what the stored numbers mean - panel units, or
// percentages, both still anchor-relative - so TryConvertToAbsolute can turn them into real
// positions once the panel has a size. None of that can happen in Migrate itself, because the
// config file is read long before the game's UI exists and the answer depends on the display.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public static class ScorebugAnchorLayout
    {
        public const string Default = "TopCenter";

        /// <summary>scorebugPositionUnits: X and Y are the position, as a percent of the screen.</summary>
        public const string Screen = "screen";

        /// <summary>
        /// scorebugPositionUnits: the configVersion 7 shape - a percentage of the screen, but an
        /// OFFSET from the anchor rather than a position. Converted by TryConvertToAbsolute.
        /// </summary>
        public const string Percent = "percent";

        /// <summary>
        /// scorebugPositionUnits: the pre-v7 shape - an offset from the anchor, in panel units.
        /// Converted by TryConvertToAbsolute.
        /// </summary>
        public const string Pixels = "pixels";

        /// <summary>The nine preset positions, in the order the SCREEN ANCHOR picker lists them.</summary>
        public static readonly string[] All =
        {
            "TopLeft", "TopCenter", "TopRight",
            "MiddleLeft", "Center", "MiddleRight",
            "BottomLeft", "BottomCenter", "BottomRight"
        };

        /// <summary>
        /// How far from the screen's edge the extremes of the sliders sit. X 0 insets the
        /// scorebug by this much rather than jamming it against the glass, and X 100 holds the
        /// same gap on the right; the same vertically. Without it a corner position looked like a
        /// mistake rather than a choice, and an edge position sat under the screen's own bezel
        /// curvature on some displays. In panel units, which are the same share of the screen's
        /// height on every display.
        /// </summary>
        public const float EdgeMargin = 24f;

        /// <summary>
        /// A scorebug at or below this Y is close enough to the bottom of the screen that popups
        /// sliding down would go off it, so they are sent upwards instead. Two thirds of the way
        /// down rather than halfway: a popup is a good deal shorter than the space below a
        /// centred scorebug.
        /// </summary>
        public const float SlideUpBelow = 66f;

        /// <summary>
        /// How far across the screen the scorebug can sit and still have room beside it for a
        /// popup to come out of that side. Two thirds, mirrored: past 66 there is a third of the
        /// usable span left to the right of the bug and a popup as wide as the bug would not fit
        /// in it; below 34 the same is true on the left.
        ///
        /// A fraction rather than a pixel count because this is asked while the geometry is being
        /// resolved, which is before anything knows how big the screen is. It only has to be
        /// right about the corners and the edges, which is where popups actually run off.
        /// </summary>
        public const float SideRoomCutoff = 66f;

        /// <summary>Whether there is screen to the right of the scorebug for a popup to use.</summary>
        public static bool HasRoomRight(ScoreboardConfig c)
        {
            // A config still carrying a legacy offset has no position to read yet; it is converted
            // the first time the bug is placed, and until then the style's own preference stands.
            if (c == null || !IsAbsolute(c)) return true;
            return c.scoreboardX <= SideRoomCutoff;
        }

        /// <summary>Whether there is screen to the left of the scorebug for a popup to use.</summary>
        public static bool HasRoomLeft(ScoreboardConfig c)
        {
            if (c == null || !IsAbsolute(c)) return true;
            return c.scoreboardX >= 100f - SideRoomCutoff;
        }

        /// <summary>A stored anchor, or the default if it is empty or not one of the nine.</summary>
        public static string Normalize(string anchor)
        {
            if (!string.IsNullOrEmpty(anchor))
                foreach (string candidate in All)
                    if (string.Equals(candidate, anchor, System.StringComparison.OrdinalIgnoreCase))
                        return candidate;
            return Default;
        }

        public static bool IsTop(string anchor) { return Normalize(anchor).StartsWith("Top"); }
        public static bool IsBottom(string anchor) { return Normalize(anchor).StartsWith("Bottom"); }
        public static bool IsLeft(string anchor) { return Normalize(anchor).EndsWith("Left"); }
        public static bool IsRight(string anchor) { return Normalize(anchor).EndsWith("Right"); }

        /// <summary>The X this preset position stands for: 0 left, 50 centred, 100 right.</summary>
        public static float PresetX(string anchor)
        {
            return IsLeft(anchor) ? 0f : IsRight(anchor) ? 100f : 50f;
        }

        /// <summary>The Y this preset position stands for: 0 top, 50 centred, 100 bottom.</summary>
        public static float PresetY(string anchor)
        {
            return IsTop(anchor) ? 0f : IsBottom(anchor) ? 100f : 50f;
        }

        /// <summary>
        /// The preset whose position matches this config's, or null when it sits somewhere of its
        /// own. Lets the picker show which preset is in effect without storing a second copy of
        /// the position: the sliders remain the only record of where the scorebug is.
        /// </summary>
        public static string PresetFor(ScoreboardConfig c)
        {
            if (c == null) return Default;
            foreach (string candidate in All)
                if (Mathf.Approximately(PresetX(candidate), c.scoreboardX)
                    && Mathf.Approximately(PresetY(candidate), c.scoreboardY))
                    return candidate;
            return null;
        }

        /// <summary>Whether a config's X and Y are a position rather than an offset from an anchor.</summary>
        public static bool IsAbsolute(ScoreboardConfig c)
        {
            if (c == null) return true;
            // Anything that is not one of the two legacy markers counts as current, so a
            // hand-edited or truncated file reads as a position rather than being converted again.
            return !string.Equals(c.scorebugPositionUnits, Pixels, System.StringComparison.OrdinalIgnoreCase)
                && !string.Equals(c.scorebugPositionUnits, Percent, System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether popups should leave the top of the scorebug rather than the bottom.</summary>
        public static bool SlidesUp(ScoreboardConfig c)
        {
            if (c == null) return false;
            return c.popupsSlideUp || (IsAbsolute(c) && c.scoreboardY >= SlideUpBelow)
                || (!IsAbsolute(c) && IsBottom(c.scorebugAnchor));
        }

        /// <summary>
        /// The panel's size, in the units the layout works in, or a zero rect before the panel has
        /// been laid out. This is the game's own UI panel, so it is already scaled to the display.
        /// </summary>
        private static Rect ScreenRect(VisualElement container)
        {
            if (container == null || container.panel == null || container.panel.visualTree == null)
                return new Rect(0f, 0f, 0f, 0f);

            Rect screen = container.panel.visualTree.layout;
            if (float.IsNaN(screen.width) || float.IsNaN(screen.height)) return new Rect(0f, 0f, 0f, 0f);
            if (screen.width <= 0f || screen.height <= 0f) return new Rect(0f, 0f, 0f, 0f);
            return screen;
        }

        /// <summary>
        /// Turns a legacy anchor-and-offset config into the position it is currently drawing at,
        /// so an upgrade does not move anybody's scorebug. Returns true when it changed something,
        /// which is the caller's cue to save; it does nothing, and returns false, until the panel
        /// has a size, so it is safe to call from every reposition.
        /// </summary>
        public static bool TryConvertToAbsolute(VisualElement container, ScoreboardConfig c,
            ScorebugMetrics metrics)
        {
            if (c == null || IsAbsolute(c)) return false;

            Rect screen = ScreenRect(container);
            if (screen.width <= 0f || screen.height <= 0f) return false;
            if (metrics == null || metrics.Width <= 0f || metrics.Height <= 0f) return false;

            float scale = c.scoreboardScale > 0f ? c.scoreboardScale : 1f;
            string anchor = Normalize(c.scorebugAnchor);

            // v7 stored the offset as a percentage of the screen; everything older stored panel
            // units. Either way it is an offset, and both resolve to units here.
            bool wasPercent = string.Equals(c.scorebugPositionUnits, Percent,
                System.StringComparison.OrdinalIgnoreCase);
            float x = wasPercent ? c.scoreboardX / 100f * screen.width : c.scoreboardX;
            float y = wasPercent ? c.scoreboardY / 100f * screen.height : c.scoreboardY;

            c.scoreboardX = AbsoluteFromOffset(x, screen.width, metrics.Width, scale,
                IsLeft(anchor), IsRight(anchor));
            c.scoreboardY = AbsoluteFromOffset(y, screen.height, metrics.Height, scale,
                IsTop(anchor), IsBottom(anchor));
            c.scorebugPositionUnits = Screen;
            return true;
        }

        /// <summary>
        /// One axis of the legacy conversion. Works out where the old model actually drew the
        /// scorebug's visible edge, then expresses that as a fraction of the free space, which is
        /// what the new model's X and Y mean.
        /// </summary>
        private static float AbsoluteFromOffset(float offset, float screen, float size, float scale,
            bool low, bool high)
        {
            // Where the unscaled element's leading edge sat, by anchor.
            float edge = low ? offset
                : high ? screen + offset - size
                : screen / 2f + offset - size / 2f;

            // Scaling about the old origin moved the visible edge without moving the element's box.
            float origin = low ? 0f : high ? 1f : 0.5f;
            float visible = edge + origin * size * (1f - scale);

            // The span the sliders sweep starts EdgeMargin in from one edge and stops EdgeMargin
            // short of the other, so the buffer comes off both ends before the fraction is taken
            // - otherwise every converted scorebug would land a margin's width from where it was.
            float free = screen - size * scale - 2f * EdgeMargin;
            if (free <= 0f) return 50f;
            return Mathf.Clamp((visible - EdgeMargin) / free * 100f, 0f, 100f);
        }

        /// <summary>
        /// Positions and scales scoreboardContainer. Called from every path that adopts a config,
        /// so moving the scorebug is a cheap reposition rather than a rebuild.
        /// </summary>
        public static void Apply(VisualElement container, ScoreboardConfig c, ScorebugMetrics metrics)
        {
            if (container == null || c == null) return;

            if (!IsAbsolute(c))
            {
                // A legacy config that has not been converted yet - the panel had no size the last
                // time anything asked. Drawing it at the old anchor would need the whole previous
                // model kept alive here; putting it in the middle for the frame or two before the
                // conversion lands is both simpler and impossible to lose.
                ApplyPosition(container, 50f, 50f, c.scoreboardScale);
                return;
            }

            ApplyPosition(container, c.scoreboardX, c.scoreboardY, c.scoreboardScale);
        }


        /// <summary>
        /// Positions the scorebug for a frame of meme mode: the same 0..100 space, with a turn, a
        /// stretch and a nudge on top.
        ///
        /// Meme mode must not write where the bug has got to into the config: the stored position
        /// is what it goes back to the moment meme mode stops, and a driver that moved it by
        /// editing scoreboardX would scribble over the user's own placement and save it.
        ///
        /// The sum lands where Apply would put it, but it is written entirely into translate.
        /// Apply's percentages of left and top are LAYOUT, and layout rounds to whole pixels
        /// while the percentage in translate does not, so a bug moved a fraction of a pixel a
        /// frame was a rounded number plus an unrounded one: it crept and jumped by turns. A
        /// transform is never rounded, and changing only the transform costs no layout pass
        /// either.
        ///
        /// Everything turns and stretches about the middle of the bug, which is why the position
        /// is worked out as a centre and not as a corner.
        /// </summary>
        public static void ApplyPose(VisualElement container, ScoreboardConfig c, ScorebugMetrics metrics,
            float x, float y, float angle, Vector2 stretch, Vector2 nudge)
        {
            if (container == null || c == null) return;

            Vector2 size;
            Vector2 free;
            if (!TryFreeSpan(container, c, metrics, out size, out free))
            {
                ApplyPosition(container, x, y, c.scoreboardScale);
                return;
            }

            float scale = c.scoreboardScale > 0f ? c.scoreboardScale : 1f;
            Vector2 centre = new Vector2(
                EdgeMargin + Mathf.Clamp(x, 0f, 100f) / 100f * free.x + size.x * scale / 2f + nudge.x,
                EdgeMargin + Mathf.Clamp(y, 0f, 100f) / 100f * free.y + size.y * scale / 2f + nudge.y);

            container.style.right = StyleKeyword.Auto;
            container.style.bottom = StyleKeyword.Auto;
            container.style.marginLeft = 0f;
            container.style.marginTop = 0f;
            container.style.left = 0f;
            container.style.top = 0f;
            container.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            container.style.translate = new StyleTranslate(new Translate(
                new Length(centre.x - size.x / 2f), new Length(centre.y - size.y / 2f)));
            container.style.rotate = new StyleRotate(new Rotate(angle));
            container.style.scale = new StyleScale(new Scale(new Vector2(scale * stretch.x, scale * stretch.y)));
        }

        /// <summary>
        /// The bug's own size and the room left over for it to sit in, both in panel units. The
        /// room is negative on an axis the bug is bigger than; false before the panel is laid out.
        /// </summary>
        private static bool TryFreeSpan(VisualElement container, ScoreboardConfig c, ScorebugMetrics metrics,
            out Vector2 size, out Vector2 free)
        {
            size = Vector2.zero;
            free = Vector2.zero;

            var panel = container != null ? container.parent : null;
            if (panel == null || c == null) return false;

            float screenW = panel.resolvedStyle.width;
            float screenH = panel.resolvedStyle.height;
            // Written this way round because a size that is not known yet is NaN, and every
            // comparison with NaN is false.
            if (!(screenW > 0f) || !(screenH > 0f)) return false;

            float scale = c.scoreboardScale > 0f ? c.scoreboardScale : 1f;
            size.x = metrics != null && metrics.Width > 0f ? metrics.Width : container.resolvedStyle.width;
            size.y = metrics != null && metrics.Height > 0f ? metrics.Height : container.resolvedStyle.height;
            if (float.IsNaN(size.x) || float.IsNaN(size.y)) return false;

            free.x = screenW - size.x * scale - 2f * EdgeMargin;
            free.y = screenH - size.y * scale - 2f * EdgeMargin;
            return true;
        }

        /// <summary>
        /// How far the scorebug can travel along each axis, in panel units: the screen less the
        /// bug's own scaled size and the margin at both ends. This is the span 0..100 maps onto,
        /// so it is what turns a speed in panel units a second into one in percent a second -
        /// without it the bug crosses a wide screen in the same time as a short one and the
        /// bounce looks faster sideways than it does up and down.
        ///
        /// Zero on an axis with no room (a bug wider than the screen, or a panel not laid out
        /// yet); callers treat that as "cannot travel" rather than dividing by it.
        /// </summary>
        public static Vector2 TravelSpan(VisualElement container, ScoreboardConfig c, ScorebugMetrics metrics)
        {
            Vector2 size;
            Vector2 free;
            if (!TryFreeSpan(container, c, metrics, out size, out free)) return Vector2.zero;
            return new Vector2(Mathf.Max(0f, free.x), Mathf.Max(0f, free.y));
        }

        /// <summary>
        /// The whole layout, in one place: X and Y are clamped to the screen, the element is
        /// positioned by its leading edges and pulled back by its own size, and it scales about
        /// the same point. No anchor branches, and nothing here needs to know the screen size -
        /// every percentage is resolved by UI Toolkit against the right box.
        /// </summary>
        private static void ApplyPosition(VisualElement container, float x, float y, float scale)
        {
            // Out of range is not a position anyone can see, and 0..100 already reaches both
            // edges, so there is nothing past them worth keeping. This is what makes the scorebug
            // impossible to lose: no value of the sliders puts it off the screen.
            x = Mathf.Clamp(x, 0f, 100f);
            y = Mathf.Clamp(y, 0f, 100f);

            // right and bottom are cleared in case an older build left them set; an element with
            // both left and right is stretched between them instead of positioned by one.
            container.style.right = StyleKeyword.Auto;
            container.style.bottom = StyleKeyword.Auto;
            // The edge buffer, as a plain pixel nudge that leans inward at both ends and vanishes
            // in the middle: +EdgeMargin at 0, zero at 50, -EdgeMargin at 100. That is exactly
            // what is needed to turn the span the percentages sweep from "edge to edge" into
            // "a margin in from each edge", and it needs no screen size, because the whole
            // correction is a constant times how far along the span the scorebug is.
            container.style.marginLeft = EdgeMargin * (1f - 2f * x / 100f);
            container.style.marginTop = EdgeMargin * (1f - 2f * y / 100f);

            container.style.left = new StyleLength(Length.Percent(x));
            container.style.top = new StyleLength(Length.Percent(y));
            container.style.translate = new StyleTranslate(
                new Translate(Length.Percent(-x), Length.Percent(-y)));
            container.style.transformOrigin = new TransformOrigin(Length.Percent(x), Length.Percent(y));
            container.style.rotate = new StyleRotate(new Rotate(0f)); // meme mode's, if it was on
            container.style.scale = new StyleScale(new Scale(new Vector2(scale, scale)));
        }
    }
}
