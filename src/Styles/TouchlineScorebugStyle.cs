// TouchlineScorebugStyle.cs - the football/soccer corner tab.
//
//   |[L] AWY 2 - 1 HME [L]|
//   [ 1ST 05:00 ][ SOG 12-9 ]
//
// A team colour bar at each end of a dark tab, a small crest beside each, abbreviations and
// scores between them, and a clock block tucked under the leading corner with the shots beside
// it. Square corners throughout - the shape is the whole point of this one.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class TouchlineScorebugStyle : ScorebugStyle
    {
        private const float TabWidth = 300f;

        /// <summary>As wide as a team's text can be and leave its half of the tab room for the score.</summary>
        private const float AbbrRoom = 64f;
        private const float TabHeight = 34f;
        private const float ClockHeight = 22f;
        private const float ColorBarWidth = 10f;
        private const float LogoChip = 22f;
        private const float ShotsWidth = 78f;

        public override string Id { get { return "touchline"; } }
        public override string DisplayName { get { return "Touchline Tab"; } }

        public override string Description
        {
            get
            {
                return "The football corner tab: a team colour bar at each end, abbreviations and "
                    + "scores between, crests beside the bars, and a clock and shots block "
                    + "under the left corner. Square corners. 300 x 56.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.TimeBoxWidth:   // the clock block's width
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Shots:
                case ScorebugFeature.Flip:
                    return true;
                default:
                    return false;  // the colour bars are 10px, so a gradient has nowhere to go
            }
        }

        /// <summary>Square, like every other corner on this style.</summary>
        public override float PopupCornerRadius { get { return 0f; } }

        public override float RecommendedScale { get { return 2f; } }
        public override float RecommendedTimeWidth { get { return 90f; } }
        public override float RecommendedBorderWidth { get { return 0f; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float clockWidth = Mathf.Max(0f, c.timeBoxWidth);

            var m = new ScorebugMetrics();
            // The wider of the two rows, not the tab alone. The lower row is the clock block with
            // the shots box beside it, and TIME BOX WIDTH drives the clock, so past about 222 that
            // row is the longer one - reporting the tab's 300 then left the shots box hanging off
            // the right of a bug that the popups, the overlays and the goal wipe had all been cut
            // to 300 for, so none of them reached it.
            m.Width = Mathf.Max(TabWidth, clockWidth + ShotsWidth);

            // Flipped, both rows line up on the right instead of the left, with the clock under
            // the trailing corner. The tab itself is drawn the same either way.
            bool flipped = Flipped(c);
            float tab = flipped ? m.Width - TabWidth : 0f;
            m.BlueLeft = tab;
            m.BlueWidth = TabWidth / 2f;
            m.LeagueLeft = m.BlueRight;
            m.LeagueWidth = 0f;
            m.RedLeft = m.BlueRight;
            m.RedWidth = TabWidth / 2f;
            // The clock block is a second row under a corner, not a column of the tab.
            m.PeriodLeft = flipped ? m.Width - clockWidth : 0f;
            m.PeriodWidth = clockWidth;
            m.TimeLeft = m.PeriodLeft;
            m.TimeWidth = clockWidth;

            m.ContentHeight = TabHeight + ClockHeight;
            m.Height = m.ContentHeight;
            m.PopupSlideTo = m.ContentHeight;
            TeamLogoArea(m, c, LogoChip, TabHeight);

            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.FlushStatPopups();
            m.LineupReadableWidth = LineupReadableWidth;
            // The clock block overlaps the blue half horizontally, so the lineup popup's columns
            // are a split of the popup rather than of the bug above it.
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void ConfigureContainer(VisualElement container)
        {
            if (container == null) return;
            container.style.flexDirection = FlexDirection.Column;
            container.style.alignItems = Align.FlexStart;
        }

        /// <summary>The two rows separately: they are different lengths, so the bug is an L.</summary>
        public override void Silhouette(ScorebugMetrics m, ScoreboardConfig c, System.Collections.Generic.List<Rect> into)
        {
            if (m == null || into == null) return;
            bool flipped = Flipped(c);
            float lower = m.TimeWidth + ShotsWidth;
            into.Add(new Rect(flipped ? m.Width - TabWidth : 0f, 0f, TabWidth, TabHeight));
            into.Add(new Rect(flipped ? m.Width - lower : 0f, TabHeight, lower, ClockHeight));
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            bool flipped = Flipped(c);

            var tab = Box(TabWidth, TabHeight,
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            tab.style.flexDirection = FlexDirection.Row;
            tab.style.overflow = Overflow.Hidden;
            Border(tab, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));
            if (flipped) tab.style.alignSelf = Align.FlexEnd;
            ctx.Container.Add(tab);

            var blueBar = Box(ColorBarWidth, TabHeight, Faded(ctx.BlueTeamColor, c));
            var blueCrest = Crest(ctx, parts, true);
            var blueAbbr = Fit(Text(Abbreviation(c, true), 14, Hex(c.periodTextColorHex, Color.white), ctx.Font, TextAnchor.MiddleLeft), AbbrRoom);
            blueAbbr.style.flexGrow = 1f;
            blueAbbr.style.marginLeft = 6;
            var blueScore = Text("0", 20, ctx.BlueTeamColor, ctx.Font);
            blueScore.style.minWidth = 26;

            var dash = Text("-", 14, new Color(1f, 1f, 1f, 0.4f), ctx.Font);
            dash.style.marginLeft = 4;
            dash.style.marginRight = 4;

            var redScore = Text("0", 20, ctx.RedTeamColor, ctx.Font);
            redScore.style.minWidth = 26;
            var redAbbr = Fit(Text(Abbreviation(c, false), 14, Hex(c.periodTextColorHex, Color.white), ctx.Font, TextAnchor.MiddleRight), AbbrRoom);
            redAbbr.style.flexGrow = 1f;
            redAbbr.style.marginRight = 6;
            var redCrest = Crest(ctx, parts, false);
            var redBar = Box(ColorBarWidth, TabHeight, Faded(ctx.RedTeamColor, c));

            // A half-row each, rather than all nine elements in one row, so the red half can be
            // laid out in reverse. Child order is paint order in UI Toolkit, and the crest is no
            // longer cropped to its own little chip - a crest bigger than the row spills sideways
            // and is cut by the tab instead, the way classic's has always been cut by the team
            // section. In one row the red crest came near the end and that spill painted over the
            // red abbreviation and score, while the blue crest came early and sat behind them.
            // Reversed, the crest is the second child of its own half on both sides, behind that
            // half's text either way, and the halves still read outward from the dash.
            //
            // Each half grows equally, which is the same share of the slack the two abbreviations
            // split between them when they were siblings in one row.
            var blueHalf = Half(false);
            blueHalf.Add(blueBar);
            blueHalf.Add(blueCrest);
            blueHalf.Add(blueAbbr);
            blueHalf.Add(blueScore);

            var redHalf = Half(true);
            redHalf.Add(redBar);
            redHalf.Add(redCrest);
            redHalf.Add(redAbbr);
            redHalf.Add(redScore);

            tab.Add(blueHalf);
            tab.Add(dash);
            tab.Add(redHalf);

            // Second row: the clock block below the leading corner, with the shots beside it -
            // or the trailing corner, flipped, with the shots on the inside of it still.
            // Both sit in a row of their own so the shots cannot push the clock out of the
            // corner it belongs in.
            var lower = new VisualElement();
            lower.style.flexDirection = flipped ? FlexDirection.RowReverse : FlexDirection.Row;
            if (flipped) lower.style.alignSelf = Align.FlexEnd;
            lower.style.flexShrink = 0f;
            lower.pickingMode = PickingMode.Ignore;
            ctx.Container.Add(lower);

            var clock = Box(m.TimeWidth, ClockHeight,
                Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            clock.style.flexDirection = FlexDirection.Row;
            clock.style.justifyContent = Justify.Center;
            Border(clock, c, Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));
            lower.Add(clock);

            var period = Text("1ST", 10, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            period.style.marginRight = 5;
            var time = Text("5:00", 14, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            clock.Add(period);
            clock.Add(time);

            // Shots, written across one line the way the clock is, rather than as a stacked chip:
            // this row is 22px tall and a caption above a count will not fit in it.
            var shotsBox = Box(ShotsWidth, ClockHeight,
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            shotsBox.style.flexDirection = FlexDirection.Row;
            Border(shotsBox, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));
            lower.Add(shotsBox);

            Color dim = new Color(1f, 1f, 1f, 0.45f);
            var sogCaption = Text("SOG", 8, dim, ctx.Font);
            sogCaption.style.marginRight = 4;
            var blueShots = Text("0", 12, ctx.BlueTeamColor, ctx.Font);
            var shotDash = Text("-", 10, dim, ctx.Font);
            shotDash.style.marginLeft = 3;
            shotDash.style.marginRight = 3;
            var redShots = Text("0", 12, ctx.RedTeamColor, ctx.Font);
            shotsBox.Add(sogCaption);
            shotsBox.Add(blueShots);
            shotsBox.Add(shotDash);
            shotsBox.Add(redShots);

            parts.BlueShotLabel = blueShots;
            parts.RedShotLabel = redShots;

            // The colour bars are what the team colours fill, so they are what an opacity change
            // repaints.
            parts.BlueSection = blueBar;
            parts.RedSection = redBar;
            // The scoreline tab and the shots box are both the period block's colour; the clock
            // is the clock's. All three follow SCOREBOARD OPACITY.
            parts.PeriodBox = tab;
            parts.TimeBox = clock;
            parts.ExtraPeriodToned.Add(shotsBox);
            parts.BlueNameLabel = blueAbbr;
            parts.RedNameLabel = redAbbr;
            parts.BlueScoreLabel = blueScore;
            parts.RedScoreLabel = redScore;
            parts.PeriodLabel = period;
            parts.TimeLabel = time;
        }

        /// <summary>
        /// One team's half of the score tab: colour bar, crest, abbreviation and score, outward
        /// from the dash. <paramref name="mirrored"/> lays it out right to left, which is what
        /// lets both halves be filled in the same order - see the note at the call site.
        /// </summary>
        private static VisualElement Half(bool mirrored)
        {
            var half = new VisualElement();
            half.style.flexDirection = mirrored ? FlexDirection.RowReverse : FlexDirection.Row;
            half.style.alignItems = Align.Center;
            // Grows from its content width rather than from zero, which is what the two
            // abbreviations did when they were siblings in one row: each half takes the room its
            // own parts need and then half of whatever is left, so the dash stays in the middle
            // and neither team's three letters are squeezed by the other's.
            half.style.flexGrow = 1f;
            half.style.flexShrink = 1f;
            half.pickingMode = PickingMode.Ignore;
            return half;
        }

        /// <summary>
        /// The small crest beside a team's colour bar. A chip rather than a bare logo so the
        /// sliders that size and nudge team logos keep working here, read as an offset from the
        /// chip's centre - see ScorebugMetrics.LogoAreaWidth.
        /// </summary>
        private static VisualElement Crest(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var chip = CrestChip(ctx, parts, blue);
            chip.style.marginLeft = 4;
            chip.style.marginRight = 4;
            return chip;
        }
    }
}
