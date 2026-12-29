// ShieldScorebugStyle.cs - a crest-shaped card with a point at the bottom.
//
//   +------+------+
//   | AWY  | HME  |
//   | logo | logo |
//   |  2   |  1   |
//   | SHOTS| SHOTS|
//   +------+------+
//   | 5:00 | 1ST  |
//    \   league   /
//      \  logo  /
//         \/
//
// The two teams stand side by side as columns, with a frame round the lot in the league strip's
// colour and a stripe of each team's down either side of the point. The panel in the point holds
// the league logo until the referee has something to say, and then it holds that.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class ShieldScorebugStyle : ScorebugStyle
    {
        private const float NameRow = 30f;
        private const float CrestRow = 44f;
        private const float ScoreRow = 44f;
        private const float ShotsRow = 18f;
        private const float ClockRow = 28f;
        private const float MinColumn = 76f;

        // The panel in the point: how far its sides run before they turn in, and how far down the
        // point goes from there. Together deep enough in the middle for the league logo at 50.
        private const float PanelSide = 16f;
        private const float PointDrop = 36f;

        // From the panel's edge outwards: a gap, a stripe for each team, and the frame.
        private const float Gap = 3f;
        private const float Stripe = 5f;

        private const float CardsWidth = 300f;

        public override string Id { get { return "shield"; } }
        public override string DisplayName { get { return "Shield"; } }

        public override string Description
        {
            get
            {
                return "A shield with a column for each team - abbreviation, logo, score, shots - over the "
                    + "clock and the period, and the league logo in the point. Ruleset calls replace the "
                    + "league logo while they are up. TIME BOX WIDTH sets how wide the columns are and "
                    + "LEAGUE LOGO SECTION WIDTH how heavy the frame is. Popups come out of the sides. "
                    + "204 x 245.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.LeagueStrip:
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.Shots:
                    return true;
                default:
                    return false; // side popups are not a choice here - see ApplyPopupExits
            }
        }

        public override string SidePopupsHint
        {
            get
            {
                return "Always on for this style: a shield ends in a point, so there is no edge under it for "
                    + "a popup to come out of. Each team's popups leave by its own side, or both by the same "
                    + "one when the other is off the screen";
            }
        }

        public override float RecommendedX { get { return 2f; } }
        public override float RecommendedY { get { return 4f; } }
        public override float RecommendedScale { get { return 1.3f; } }

        private static float Column(ScoreboardConfig c) { return Mathf.Max(MinColumn, c.timeBoxWidth * 0.8f); }
        private static float Frame(ScoreboardConfig c) { return Mathf.Clamp(c.leagueLogoSectionWidth * 0.2f, 2f, 8f); }

        private static float TeamHeight(ScoreboardConfig c)
        {
            return NameRow + (HasCrests(c) ? CrestRow : 0f) + ScoreRow + ShotsRow;
        }

        private static float ClockTop(ScoreboardConfig c) { return Frame(c) * 2f + TeamHeight(c); }
        private static float PanelTop(ScoreboardConfig c) { return ClockTop(c) + ClockRow + Frame(c); }

        /// <summary>How far below the panel's own edge the shield's outline runs.</summary>
        private static float Rim(ScoreboardConfig c) { return Gap + Stripe * 2f + Frame(c); }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float column = Column(c), frame = Frame(c);

            var m = new ScorebugMetrics();
            m.Width = column * 2f + frame * 3f;
            m.ContentHeight = PanelTop(c) + PanelSide + Rim(c) + PointDrop;
            m.Height = m.ContentHeight;

            m.BlueLeft = frame;
            m.BlueWidth = column;
            m.RedLeft = frame * 2f + column;
            m.RedWidth = column;
            m.TimeLeft = m.BlueLeft;
            m.TimeWidth = column;
            m.PeriodLeft = m.RedLeft;
            m.PeriodWidth = column;
            m.LeagueLeft = 0f;
            m.LeagueWidth = m.Width;
            m.LeagueCenterY = PanelTop(c) + 23f;
            m.OverlayStacked = true;

            TeamLogoArea(m, c, CrestRow, CrestRow);
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.PopupSlideTo = m.ContentHeight;
            m.CardWidth = CardsWidth;
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        /// <summary>Blue out of the left and red out of the right, wherever both have room.</summary>
        public override void ApplyPopupExits(ScorebugMetrics m, ScoreboardConfig c)
        {
            if (m == null || c == null) return;

            bool left = ScorebugAnchorLayout.HasRoomLeft(c), right = ScorebugAnchorLayout.HasRoomRight(c);
            bool both = left && right;
            m.CardExit = right ? ScorebugPopupExit.Right : ScorebugPopupExit.Left;
            m.BlueStatExit = both ? ScorebugPopupExit.Left : m.CardExit;
            m.RedStatExit = m.CardExit;

            m.StripSideways = true;
            m.BlueStripExit = m.BlueStatExit;
            m.RedStripExit = m.RedStatExit;

            // Out of its own side a popup is level with its team's score and the penalties with
            // the top of its column. Out of the same side, each has a place of its own down it.
            float top = Frame(c);
            float score = ClockTop(c) - Frame(c) - ShotsRow - ScoreRow;
            m.StatPopupHeight = ScoreRow;
            m.RedStatPopupTop = both ? score : top + ScoreRow + 2f;
            m.BlueStatPopupTop = both ? score : top;
            m.BlueStripTop = both ? top : top + (ScoreRow + 2f) * 2f;
            m.RedStripTop = both ? top : m.BlueStripTop + 56f;
        }

        public override bool OutlineShape(ScorebugMetrics m, ScoreboardConfig c, List<Vector2> into)
        {
            if (m == null || c == null || into == null) return false;
            float shoulder = m.Height - PointDrop;
            into.AddRange(Corners(0f, 0f, m.Width, 0f, m.Width, shoulder, m.Width / 2f, m.Height, 0f, shoulder));
            return true;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float frame = Frame(c), column = Column(c);
            float clockTop = ClockTop(c), panelTop = PanelTop(c);

            BuildFrame(ctx, parts);

            parts.BlueSection = TeamColumn(ctx, parts, true);
            parts.RedSection = TeamColumn(ctx, parts, false);
            ctx.Container.Add(parts.BlueSection);
            ctx.Container.Add(parts.RedSection);

            parts.TimeBox = ClockBox(ctx, false, frame, clockTop, column, ClockRow);
            parts.TimeBox.Add(ClockText(ctx, parts, 18));
            ctx.Container.Add(parts.TimeBox);
            parts.PeriodBox = ClockBox(ctx, true, m.PeriodLeft, clockTop, column, ClockRow);
            parts.PeriodBox.Add(PeriodText(ctx, parts, 13));
            ctx.Container.Add(parts.PeriodBox);

            // The panel in the point, in the period's colour.
            float inner = m.Width - frame * 2f;
            float drop = PointDrop * inner / m.Width;
            var panel = new ScorebugPoly(
                Corners(frame, panelTop, m.Width - frame, panelTop, m.Width - frame, panelTop + PanelSide,
                    m.Width / 2f, panelTop + PanelSide + drop, frame, panelTop + PanelSide),
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            ctx.Container.Add(panel);
            parts.ExtraPeriodToned.Add(panel);

            // What the referee says goes across the top of it, where it is widest.
            var notice = At(Box(inner, 28f, Color.clear), 0f, 1f, inner, 28f);
            panel.Add(notice);
            parts.NoticePanel = notice;
            parts.NoticeReplacesLeagueLogo = true;
            parts.NoticeColor = Hex(c.periodTextColorHex, Color.white);
            parts.NoticeSize = 12;
            parts.NoticeTwoLines = true;
            parts.NoticeNames = false;
        }

        /// <summary>
        /// The frame, the rules between the blocks, and the point with its two stripes. The point
        /// is drawn a half at a time, because a chevron is not a convex shape and its halves are.
        /// </summary>
        private static void BuildFrame(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float frame = Frame(c), column = Column(c);
            float shoulder = PanelTop(c) + PanelSide;
            Color rim = Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f));

            var layer = TrimLayer(ctx, parts);
            Rule(layer, rim, 0f, 0f, m.Width, frame);
            Rule(layer, rim, 0f, frame, frame, shoulder - frame);
            Rule(layer, rim, m.Width - frame, frame, frame, shoulder - frame);
            Rule(layer, rim, frame + column, frame, frame, ClockTop(c) + ClockRow - frame);
            Rule(layer, rim, frame, ClockTop(c) - frame, column, frame);
            Rule(layer, rim, frame * 2f + column, ClockTop(c) - frame, column, frame);
            Rule(layer, rim, frame, PanelTop(c) - frame, m.Width - frame * 2f, frame);

            // The rim of the point: from the panel's edge out to the shield's.
            float innerDrop = PointDrop * (m.Width - frame * 2f) / m.Width;
            foreach (bool left in new[] { true, false })
            {
                Chevron(layer, rim, m.Width, left, shoulder, Rim(c), PointDrop, PointDrop - innerDrop);
                Chevron(layer, Solid(ctx.BlueTeamColor), m.Width, left, shoulder + Gap, Stripe, PointDrop, 0f);
                Chevron(layer, Solid(ctx.RedTeamColor), m.Width, left, shoulder + Gap + Stripe, Stripe, PointDrop, 0f);
            }
        }

        private static Color Solid(Color color) { color.a = 1f; return color; }

        private static void Rule(VisualElement layer, Color color, float left, float top, float width, float height)
        {
            layer.Add(At(Box(width, height, color), left, top, width, height));
        }

        /// <summary>
        /// Half of a band that follows the point down: <paramref name="thick"/> deep, starting at
        /// <paramref name="top"/> at the shield's edge. <paramref name="over"/> starts it that much
        /// higher in the middle, to tuck in under a panel whose own slope begins further in.
        /// </summary>
        private static void Chevron(VisualElement layer, Color color, float width, bool left, float top,
            float thick, float drop, float over)
        {
            // Past the middle by the width of the soft edge, so the two halves meet without a seam.
            const float lap = 0.4f;
            float mid = width / 2f;
            layer.Add(new ScorebugPoly(left
                ? Corners(0f, top, mid + lap, top + drop - over, mid + lap, top + drop + thick, 0f, top + thick)
                : Corners(mid - lap, top + drop - over, width, top, width, top + thick, mid - lap, top + drop + thick),
                color));
        }

        private static VisualElement TeamColumn(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float width = Column(c), height = TeamHeight(c);
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var column = At(Box(width, height, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c)),
                blue ? m.BlueLeft : m.RedLeft, Frame(c), width, height);
            column.style.flexDirection = FlexDirection.Column;
            column.style.overflow = Overflow.Hidden;
            Border(column, c, TeamEdge(c, blue));
            MaybeGradient(column, c, blue);

            column.Add(Row(AbbrText(ctx, parts, blue, 24, width - 12f), NameRow));
            if (HasCrests(c))
            {
                var crest = Box(width, CrestRow, Color.clear);
                crest.Add(CrestChip(ctx, parts, blue));
                column.Add(crest);
            }
            column.Add(Row(ScoreText(ctx, parts, blue, 40), ScoreRow));
            var shots = ShotsLine(ctx, parts, blue, 12, text);
            shots.style.height = ShotsRow;
            column.Add(shots);
            return column;
        }
    }
}
