// VerticalScorebugStyle.cs - one of the long bars, stood on its end.
//
//   [  logo  ]
//   [  AWY   ]
//   [   2    ]
//   [ SHOTS  ]
//   [ league ]
//   [  logo  ]
//   [  HME   ]
//   [   1    ]
//   [ SHOTS  ]
//   [ period ]
//   [  5:00  ]
//
// The same blocks the classic bar has, in the same order, read from top to bottom instead of from
// left to right. That is the difference from Stacked, which is two short bars on top of each
// other: this is one bar, and nothing in it sits beside anything else.
//
// Two of the bar's assumptions do not survive the turn. A popup cannot come out of the bottom,
// because a card under a bug this narrow would be a card as narrow as the bug, so they all leave
// by the side. And there is no line across the bug long enough for "RANGERS WINS!", so the goal and
// win banners run up it - see ScorebugMetrics.OverlayVertical.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class VerticalScorebugStyle : ScorebugStyle
    {
        // The rows of a team's block. The padding above and below them is as deep as the league
        // logo overhangs its strip at the shipped sizes (a 50 logo on a strip of 20), so the logo
        // sits across the seam between the two teams without touching the shots above it or the
        // crest below it.
        private const float CrestRow = 44f;
        private const float NameRow = 18f;
        private const float ScoreRow = 34f;
        private const float ShotsRow = 12f;
        private const float BlockPadding = 15f;

        private const float PeriodHeight = 22f;
        private const float ClockHeight = 32f;

        // Narrower than this the clock and PRE-GAME no longer fit across the column.
        private const float MinWidth = 72f;

        // Wide enough for the stacked lineup and the narrow summaries, which are what the other
        // small styles show at about this size.
        private const float CardsWidth = 300f;

        public override string Id { get { return "vertical"; } }
        public override string DisplayName { get { return "Vertical"; } }

        public override string Description
        {
            get
            {
                return "One of the long bars stood on its end: logo, abbreviation, score and shots "
                    + "for one team, the league strip, the other team, then the period and the "
                    + "clock. For the side of the screen. TIME BOX WIDTH sets how wide the column "
                    + "is, down to 72, and LEAGUE LOGO SECTION WIDTH how deep the strip is. Popups "
                    + "come out of the side. 96 x 350.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.LeagueStrip:
                // Not PeriodBoxWidth: every block is the width of the column, and the one slider
                // that sets it is TIME BOX WIDTH, as on Stacked.
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.Shots:
                case ScorebugFeature.Flip:
                    return true;
                default:
                    return false; // side popups are not a choice here - see ApplyPopupExits
            }
        }

        public override string SidePopupsHint
        {
            get
            {
                return "Always on for this style. A card under a column this narrow would be as "
                    + "narrow as the column, so its popups come out of the side whatever this is "
                    + "set to: the right if there is room, or the left. FLIP LAYOUT prefers the "
                    + "left";
            }
        }

        public override float RecommendedX { get { return 0f; } }
        public override float RecommendedY { get { return 50f; } }
        public override float RecommendedTimeWidth { get { return 96f; } }

        private static float BlockHeight(ScoreboardConfig c)
        {
            return BlockPadding * 2f + (HasCrests(c) ? CrestRow : 0f) + NameRow + ScoreRow + ShotsRow;
        }

        public override ScorebugTeams Teams { get { return ScorebugTeams.Column; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float width = Mathf.Max(MinWidth, c.timeBoxWidth);
            float block = BlockHeight(c);
            float league = LeagueStripWidth(c);

            var m = new ScorebugMetrics();
            m.Width = width;
            m.ContentHeight = block * 2f + league + PeriodHeight + ClockHeight;
            m.Height = m.ContentHeight;

            // Every block spans the column, so every one of these reports the whole of it.
            m.BlueLeft = 0f;
            m.BlueWidth = width;
            m.RedLeft = 0f;
            m.RedWidth = width;
            m.LeagueLeft = 0f;
            m.LeagueWidth = width;
            m.LeagueCenterY = BlueTop(c) + block + league / 2f;
            m.PeriodLeft = 0f;
            m.PeriodWidth = width;
            m.TimeLeft = 0f;
            m.TimeWidth = width;

            TeamLogoArea(m, c, CrestRow, CrestRow);

            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.PopupSlideTo = m.ContentHeight;
            m.CardWidth = CardsWidth;
            m.OverlayVertical = true;

            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        /// <summary>Where the first team's block starts: under the clock when flipped.</summary>
        private float BlueTop(ScoreboardConfig c)
        {
            return Flipped(c) ? ClockHeight + PeriodHeight : 0f;
        }

        /// <summary>
        /// Everything out of the side, whatever POPUPS OUT THE SIDE says. Right unless the bug is
        /// too far over for it, and the other way about when the layout is flipped.
        /// </summary>
        public override void ApplyPopupExits(ScorebugMetrics m, ScoreboardConfig c)
        {
            if (m == null || c == null) return;

            bool right = Flipped(c)
                ? !ScorebugAnchorLayout.HasRoomLeft(c)
                : ScorebugAnchorLayout.HasRoomRight(c);
            ScorebugPopupExit side = right ? ScorebugPopupExit.Right : ScorebugPopupExit.Left;
            m.CardExit = side;
            m.BlueStatExit = side;
            m.RedStatExit = side;

            // Level with the team's own score and cut to its height, so a shot speed reads as
            // that row carrying on out of the bug - the same idea as Stacked's.
            float block = BlockHeight(c);
            float scoreTop = BlockPadding + (HasCrests(c) ? CrestRow : 0f) + NameRow;
            m.StatPopupHeight = ScoreRow;
            m.BlueStatPopupTop = BlueTop(c) + scoreTop;
            m.RedStatPopupTop = BlueTop(c) + block + LeagueStripWidth(c) + scoreTop;

            // The penalties go beside the team serving them, at the top of its block: three rows
            // end where the shot speed begins.
            m.StripSideways = true;
            m.BlueStripExit = side;
            m.RedStripExit = side;
            m.BlueStripTop = BlueTop(c);
            m.RedStripTop = BlueTop(c) + block + LeagueStripWidth(c);
        }

        public override void ConfigureContainer(VisualElement container)
        {
            if (container == null) return;
            container.style.flexDirection = FlexDirection.Column;
            container.style.alignItems = Align.Stretch;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            bool flipped = Flipped(ctx.Config);
            if (flipped) { AddClock(ctx, parts); AddPeriod(ctx, parts); }

            parts.BlueSection = TeamBlock(ctx, parts, true);
            ctx.Container.Add(parts.BlueSection);
            AddStrip(ctx, parts);
            parts.RedSection = TeamBlock(ctx, parts, false);
            ctx.Container.Add(parts.RedSection);

            if (!flipped) { AddPeriod(ctx, parts); AddClock(ctx, parts); }
        }

        private static void AddStrip(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            float depth = LeagueStripWidth(c);
            if (depth <= 0f) return;

            var strip = Box(ctx.Metrics.Width, depth,
                Faded(Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f)), c));
            Border(strip, c, Hex(c.leagueLogoSectionBorderColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)));
            ctx.Container.Add(strip);
            parts.LeagueLogoSection = strip;
        }

        private static void AddPeriod(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var box = Box(ctx.Metrics.Width, PeriodHeight,
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            Border(box, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));
            var period = Text("1ST", 11, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            box.Add(period);
            ctx.Container.Add(box);
            parts.PeriodBox = box;
            parts.PeriodLabel = period;
        }

        private static void AddClock(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var box = Box(ctx.Metrics.Width, ClockHeight,
                Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            Border(box, c, Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));
            var time = Text("5:00", 20, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            box.Add(time);
            ctx.Container.Add(box);
            parts.TimeBox = box;
            parts.TimeLabel = time;
        }

        private static VisualElement TeamBlock(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;
            float width = ctx.Metrics.Width;

            var block = Box(width, BlockHeight(c), Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c));
            block.style.flexDirection = FlexDirection.Column;
            block.style.overflow = Overflow.Hidden;
            Border(block, c, Hex(blue ? c.blueBorderColorHex : c.redBorderColorHex,
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f)));
            MaybeGradient(block, c, blue);

            if (HasCrests(c))
            {
                // A row of its own height whatever size the crest is, so TEAM LOGO SIZE cannot
                // push the rest of the block down.
                var crest = Box(width, CrestRow, Color.clear);
                crest.Add(CrestChip(ctx, parts, blue));
                block.Add(crest);
            }

            var abbr = Row(Text(Abbreviate(blue ? c.blueTeamName : c.redTeamName), 15, text, ctx.Font), NameRow);
            block.Add(abbr);

            var score = Row(Text("0", 30, text, ctx.Font), ScoreRow);
            block.Add(score);

            // One line rather than the count over its caption: this block has height to spare for
            // the big numbers and none for a second small one.
            var shots = Box(width, ShotsRow, Color.clear);
            shots.style.flexDirection = FlexDirection.Row;
            var caption = Row(Text("SHOTS", 8, text, ctx.Font), ShotsRow);
            caption.style.opacity = 0.75f;
            var count = Row(Text("0", 11, text, ctx.Font), ShotsRow);
            count.style.marginLeft = 4f;
            shots.Add(caption);
            shots.Add(count);
            block.Add(shots);

            if (blue)
            {
                parts.BlueNameLabel = abbr;
                parts.BlueScoreLabel = score;
                parts.BlueShotLabel = count;
            }
            else
            {
                parts.RedNameLabel = abbr;
                parts.RedScoreLabel = score;
                parts.RedShotLabel = count;
            }
            return block;
        }
    }
}
