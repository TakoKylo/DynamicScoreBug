// CompactScorebugStyle.cs - the classic bar shrunk down: three-letter abbreviations instead of
// full team names, and a small shots count beside each score instead of a full SHOTS column.
//
//   [ logo AWY 3 2 ][ L ][ 1 4 HME logo ][ period ][ 05:00 ]
//
// Same five areas as classic and the same three width sliders drive it, so the two read as the
// same scorebug at two sizes rather than as two different ones.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class CompactScorebugStyle : ScorebugStyle
    {
        private const float TeamWidth = 130f;
        private const float RowHeight = 35f;
        private const float LogoChip = 30f;

        public override string Id { get { return "compact"; } }
        public override string DisplayName { get { return "Compact Bar"; } }

        public override string Description
        {
            get
            {
                return "The classic bar at two thirds the size: three-letter abbreviations "
                    + "instead of full team names and a small shots count by each score. "
                    + "496 x 35.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.LeagueStrip:
                case ScorebugFeature.PeriodBoxWidth:
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.Shots:
                case ScorebugFeature.Flip:
                    return true;
                default:
                    return false;
            }
        }

        public override float RecommendedScale { get { return 2.2f; } }

        // Wider than classic's 20px hairline: this bar keeps its league logo off the scores
        // either side rather than letting it overhang them, so the strip is the logo's whole
        // sideways budget and has to be wide enough to be worth looking at. The clock gives up
        // exactly what the strip takes - 130 + 60 + 130 + 80 + 96 is the 496 this style is
        // documented at - so a bigger roundel does not come at the cost of a wider bug.
        public override float RecommendedLeagueWidth { get { return 60f; } }
        public override float RecommendedTimeWidth { get { return 96f; } }

        /// <summary>
        /// Drawn taller than the bar, so the roundel stands proud above and below it rather than
        /// being squeezed into a 35px row. Nothing is above or below the strip to cover - the
        /// team sections either side are the same 35px - so the only thing the overhang sits on
        /// is the rink.
        /// </summary>
        private const float LeagueLogoSize = 58f;

        public override void ApplyRecommendedDefaults(ScoreboardConfig c)
        {
            base.ApplyRecommendedDefaults(c);
            if (c == null) return;
            // A bigger roundel than the shipped 50, because this bar's strip is 60 wide and a
            // 50 on it leaves the strip looking empty. Only a recommendation: the slider itself
            // is free to go as large as you like on any style.
            c.leagueLogoWidth = LeagueLogoSize;
            c.leagueLogoHeight = LeagueLogoSize;
            // Centred on the strip, unlike Stacked's: this strip sits between the two scores, so
            // a sideways nudge would put the roundel over one of them.
            c.leagueLogoOffsetX = 0f;
            c.leagueLogoOffsetY = 0f;
        }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float league = LeagueStripWidth(c);
            float period = Mathf.Max(0f, c.periodBoxWidth);
            float time = Mathf.Max(0f, c.timeBoxWidth);

            var m = new ScorebugMetrics();
            // Flipped the way the classic bar is: clock and period lead, the teams follow in the
            // order they always have.
            bool flipped = Flipped(c);
            m.BlueLeft = flipped ? time + period : 0f;
            m.BlueWidth = TeamWidth;
            m.LeagueLeft = m.BlueRight;
            m.LeagueWidth = league;
            m.RedLeft = m.LeagueLeft + league;
            m.RedWidth = TeamWidth;
            m.PeriodLeft = flipped ? time : m.RedRight;
            m.PeriodWidth = period;
            m.TimeLeft = flipped ? 0f : m.PeriodRight;
            m.TimeWidth = time;

            m.Width = flipped ? m.RedRight : m.TimeLeft + time;
            m.ContentHeight = RowHeight;
            // No spare pixel here. Classic carries one, and with alignItems=Center that leaves
            // half a pixel of empty container above and below its row - invisible on a bar whose
            // rows reach the container's edges, but on this bar it read as a seam along the top
            // and bottom. Classic keeps it because its popup slide is tuned to it; this style
            // matches its container to its row instead.
            m.Height = RowHeight;
            m.PopupSlideTo = RowHeight;
            TeamLogoArea(m, c, LogoChip, RowHeight);

            // No league-logo ceiling is reported, so the roundel stands proud of this bar the way
            // classic's does. Capped flat at the bar's height, as it was, the shipped 50 x 55
            // roundel came out around 32 x 35 and the LEAGUE LOGO SIZE slider stopped moving
            // anything on screen past about 70 - see ApplyLeagueLogoLayout.
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.FlushStatPopups();
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            bool flipped = Flipped(ctx.Config);
            if (flipped) { AddTimeBox(ctx, parts); AddPeriodBox(ctx, parts); }
            AddTeams(ctx, parts);
            if (!flipped) { AddPeriodBox(ctx, parts); AddTimeBox(ctx, parts); }
        }

        private static void AddTeams(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            parts.BlueSection = TeamBox(ctx, parts, true);
            ctx.Container.Add(parts.BlueSection);

            if (m.LeagueWidth > 0f)
            {
                var strip = Box(m.LeagueWidth, RowHeight,
                    Faded(Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f)), c));
                strip.style.overflow = Overflow.Visible;
                strip.style.unityOverflowClipBox = OverflowClipBox.ContentBox;
                Border(strip, c, Hex(c.leagueLogoSectionBorderColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)));
                ctx.Container.Add(strip);
                parts.LeagueLogoSection = strip;
            }

            parts.RedSection = TeamBox(ctx, parts, false);
            ctx.Container.Add(parts.RedSection);
        }

        private static void AddPeriodBox(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            var periodBox = Box(m.PeriodWidth, RowHeight,
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            Border(periodBox, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));
            var period = Text("1ST", 13, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            period.style.whiteSpace = WhiteSpace.Normal;
            period.style.maxWidth = Mathf.Max(10f, m.PeriodWidth - 6f);
            periodBox.Add(period);
            ctx.Container.Add(periodBox);
            parts.PeriodBox = periodBox;
            parts.PeriodLabel = period;
        }

        private static void AddTimeBox(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            var timeBox = Box(m.TimeWidth, RowHeight,
                Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            Border(timeBox, c, Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));
            var time = Text("5:00", 21, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            timeBox.Add(time);
            ctx.Container.Add(timeBox);
            parts.TimeBox = timeBox;
            parts.TimeLabel = time;
        }

        // Mirrored: the away team reads logo-abbreviation-score, the home team score-abbreviation-logo,
        // so the two scores meet either side of the league strip the way they do on the classic bar.
        private static VisualElement TeamBox(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var box = Box(TeamWidth, RowHeight, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c));
            // Reversed rather than added in the opposite order on the red side, so the crest can
            // be the first child on both - child order is paint order, and a crest bigger than the
            // row now spills sideways and is cut by this box rather than by its own chip. See the
            // same note in CenterClockScorebugStyle.
            box.style.flexDirection = blue ? FlexDirection.Row : FlexDirection.RowReverse;
            box.style.overflow = Overflow.Hidden;
            box.style.paddingLeft = 4;
            box.style.paddingRight = 4;
            Border(box, c, Hex(blue ? c.blueBorderColorHex : c.redBorderColorHex,
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f)));
            MaybeGradient(box, c, blue);

            var logoChip = CrestChip(ctx, parts, blue);

            var abbr = Fit(Text(Abbreviation(c, blue), 15, text, ctx.Font));
            abbr.style.flexGrow = 1f;
            abbr.style.flexBasis = 0f; // the room that is left, whatever the text: see Fit

            var score = Text("0", 24, text, ctx.Font);
            score.style.paddingLeft = 4;
            score.style.paddingRight = 4;

            Label shotLabel;
            var shots = ShotsChip(text, ctx.Font, out shotLabel, 11, 7);

            // The crest is outermost on each side and the scores meet either side of the league
            // strip the way they do on the classic bar - the row's direction mirrors that now,
            // rather than this add order.
            box.Add(logoChip);
            box.Add(abbr);
            box.Add(shots);
            box.Add(score);

            if (blue)
            {

                parts.BlueNameLabel = abbr;
                parts.BlueScoreLabel = score;
                parts.BlueShotLabel = shotLabel;
            }
            else
            {

                parts.RedNameLabel = abbr;
                parts.RedScoreLabel = score;
                parts.RedShotLabel = shotLabel;
            }
            return box;
        }
    }
}
