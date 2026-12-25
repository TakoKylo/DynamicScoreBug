// GridironScorebugStyle.cs - a chunky bar with its corners cut off.
//
//    ____________________________
//   / [logo] AWY   2 | 1   HME [logo] \
//   |        ______________________   |
//    \______/ 12  1ST  5:00  8     \__/
//
// Two team halves meeting in the middle with the scores side by side, and a dark strip let into the
// bottom edge for the shots, the period and the clock.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class GridironScorebugStyle : ScorebugStyle
    {
        private const float Height = 64f;
        private const float TopRow = 40f;
        private const float LogoChip = 46f;

        // Either side of the strip, and what the strip has on top of the clock's own width for the
        // period and the two shot counts.
        private const float Wing = 84f;
        private const float StripExtra = 112f;

        // How far the corners are cut in, and down or up.
        private const float CutTop = 10f, CutTopDown = 13f;
        private const float CutBottom = 24f, CutBottomUp = 26f;

        public override string Id { get { return "gridiron"; } }
        public override string DisplayName { get { return "Gridiron"; } }

        public override string Description
        {
            get
            {
                return "A chunky bar with its corners cut off: logo, abbreviation and score for each team, the "
                    + "scores meeting in the middle, over a dark strip with the shots, period and clock. "
                    + "TIME BOX WIDTH stretches the strip and the bar with it. 400 x 64.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.Shots:
                    return true;
                default:
                    return false;
            }
        }

        public override float RecommendedScale { get { return 2f; } }

        private static float Strip(ScoreboardConfig c) { return Mathf.Max(80f, c.timeBoxWidth) + StripExtra; }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float strip = Strip(c);

            var m = new ScorebugMetrics();
            m.Width = strip + Wing * 2f;
            m.ContentHeight = Height;
            m.Height = Height;

            m.BlueLeft = 0f;
            m.BlueWidth = m.Width / 2f;
            m.RedLeft = m.Width / 2f;
            m.RedWidth = m.Width / 2f;
            m.LeagueLeft = m.Width / 2f;
            m.PeriodLeft = Wing;
            m.PeriodWidth = strip;
            m.TimeLeft = Wing;
            m.TimeWidth = strip;

            m.PopupSlideTo = Height;
            TeamLogoArea(m, c, LogoChip, LogoChip);

            // The popups come out of the flat part of the bottom, short of the cut corners.
            m.CardWidth = m.Width - CutBottom * 2f;
            m.CenteredPopupLeft = CutBottom;
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.BlueStatPopupLeft = CutBottom;
            m.RedStatPopupLeft = m.Width - CutBottom - m.StatPopupWidth;
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override bool OutlineShape(ScorebugMetrics m, ScoreboardConfig c, List<Vector2> into)
        {
            if (m == null || into == null) return false;
            float w = m.Width;
            into.AddRange(Corners(CutTop, 0f, w - CutTop, 0f, w, CutTopDown, w, Height - CutBottomUp,
                w - CutBottom, Height, CutBottom, Height, 0f, Height - CutBottomUp, 0f, CutTopDown));
            return true;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            parts.BlueSection = TeamHalf(ctx, parts, true);
            parts.RedSection = TeamHalf(ctx, parts, false);
            ctx.Container.Add(parts.BlueSection);
            ctx.Container.Add(parts.RedSection);

            float strip = Strip(c), slant = 12f;
            var bar = new ScorebugPoly(
                Corners(Wing + slant, TopRow, Wing + strip - slant, TopRow, Wing + strip, Height, Wing, Height),
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            ctx.Container.Add(bar);
            parts.PeriodBox = bar;
            parts.TimeBox = bar;

            // Placed rather than laid out in a row, so a count going from 9 to 10 cannot push the
            // clock off the centre.
            float row = Height - TopRow, middle = strip / 2f;
            Color dim = Hex(c.periodTextColorHex, Color.white);
            var blueShots = ShotsLine(ctx, parts, true, 11, dim);
            var redShots = ShotsLine(ctx, parts, false, 11, dim, true);
            bar.Add(At(blueShots, slant + 4f, 0f, 52f, row));
            bar.Add(At(redShots, strip - slant - 56f, 0f, 52f, row));

            var clock = At(Box(strip - 136f, row, Color.clear), 68f, 0f, strip - 136f, row);
            clock.style.flexDirection = FlexDirection.Row;
            var period = PeriodText(ctx, parts, 12);
            period.style.marginRight = 8f;
            clock.Add(period);
            clock.Add(ClockText(ctx, parts, 16));
            bar.Add(clock);
        }

        private static VisualElement TeamHalf(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var m = ctx.Metrics;
            float mid = m.Width / 2f, w = m.Width;

            var half = TeamShape(ctx, blue
                ? Corners(CutTop, 0f, mid, 0f, mid, Height, CutBottom, Height, 0f, Height - CutBottomUp, 0f, CutTopDown)
                : Corners(mid, 0f, w - CutTop, 0f, w, CutTopDown, w, Height - CutBottomUp, w - CutBottom, Height, mid, Height),
                blue);

            // The crest first on both sides, so that one spilling out of its chip goes behind the
            // name and the score rather than over them.
            float room = ctx.Metrics.LogoAreaWidth, inset = 14f;
            bool crests = HasCrests(ctx.Config);
            if (crests)
            {
                var chip = CrestChip(ctx, parts, blue);
                half.Add(At(chip, blue ? inset : mid - inset - room, (TopRow + 14f - room) / 2f, room, room));
            }

            float score = 66f, name = mid - score - 6f - (crests ? inset + LogoChip : inset);
            half.Add(At(AbbrText(ctx, parts, blue, 18), blue ? mid - 6f - score - name : 6f + score, 1f, name, TopRow));
            half.Add(At(ScoreText(ctx, parts, blue, 34), blue ? mid - 6f - score : 6f, 0f, score, TopRow));
            return half;
        }
    }
}
