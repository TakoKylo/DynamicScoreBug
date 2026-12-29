// StackedScorebugStyle.cs - one row per team, built for a screen edge.
//
//   [ L ][ logo  AWY   2 ][ period ]
//   [ L ][ logo  HME   1 ][ 05:00  ]
//
// The league strip runs down the left, the two team rows stack in the middle, and the period and
// clock sit in a block on the right. This is what ScoreboardConfig.enableCompactLayout described
// and never implemented ("teams stacked vertically, period/time on right, league logo on left"),
// so a config with that flag set migrates to this style.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class StackedScorebugStyle : ScorebugStyle
    {
        // 156 + an 88px league strip + a 56px clock is the 300 this style is documented at. The
        // strip and the clock are sliders, so widening either widens the bug rather than
        // squeezing the team rows.
        //
        // The team rows took the 16 the clock gave up when its recommendation came down from 72:
        // a row carries a crest, an abbreviation, a shots chip and a score, and was the tight part
        // of this layout while the clock block had empty fill either side of "5:00".
        private const float TeamWidth = 156f;
        private const float RowHeight = 42f;
        private const float LogoChip = 34f;

        public override string Id { get { return "stacked"; } }
        public override string DisplayName { get { return "Stacked"; } }

        public override string Description
        {
            get
            {
                return "Two rows, one per team - logo, abbreviation, shots, score - with the "
                    + "league strip down the left and the period over the clock on the right, "
                    + "each its own block. Narrow, for a screen edge. 300 x 84.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.LeagueStrip:
                // Not PeriodBoxWidth: the period sits on top of the clock rather than beside it,
                // so the two share one width and TIME BOX WIDTH is the one that sets it. The row
                // used to be offered and did nothing, which is worse than a row greyed out with a
                // reason on it.
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.Shots:
                case ScorebugFeature.SidePopups:
                case ScorebugFeature.Flip:
                    return true;
                default:
                    return false; // abbreviations rather than full team names
            }
        }

        /// <summary>
        /// Everything leaves past the clock. This bug is built for a screen edge and is twice as
        /// tall as it is anything else, so a card sliding down from it reaches a long way into the
        /// rink; out the side it sits beside the bug in the room the two rows already occupy.
        ///
        /// One direction for all four popups, unlike Hoops: the two team rows share a horizontal
        /// span, so there is no left end that belongs to one team and right end that belongs to the
        /// other - sending the blue popup out the left would put it beside both rows and under
        /// neither.
        /// </summary>
        public override void ApplyPopupExits(ScorebugMetrics m, ScoreboardConfig c)
        {
            if (m == null || c == null || !c.popupsExitSide) return;

            // Out past the clock - the right as drawn, the left when the layout is flipped -
            // unless the bug sits where past the clock is off the screen. Then they go out the
            // other way instead, past the team rows, which is the only side left and better than
            // a popup that slides out of view.
            bool right = Flipped(c)
                ? !ScorebugAnchorLayout.HasRoomLeft(c)
                : ScorebugAnchorLayout.HasRoomRight(c);
            ScorebugPopupExit side = right ? ScorebugPopupExit.Right : ScorebugPopupExit.Left;

            // The stat popups only. The cards keep dropping out of the bottom, the same as they do
            // on Hoops: a stat popup is a strip the height of one row and sits beside the bar as
            // its continuation, but a card is 300 wide and several rows deep, and out the side
            // that is a slab reaching a third of the way across the screen from a bug already
            // sitting at one edge of it. Under the bar the card has the whole rink to drop into.
            m.BlueStatExit = side;
            m.RedStatExit = side;

            // A stat popup beside the row it belongs to: blue against the top row, red against the
            // bottom one. Centred - what a sideways popup does by default - would put both in the
            // same place, and showing both at once (which SAVE % does, one goalie a side) would
            // leave the second covering the first.
            //
            // Cut to the row's own height, not to STAT POPUP HEIGHT. Out of the bottom of the bar
            // a stat popup is a tab hanging under it and its height is a matter of taste; beside
            // the bar it is the row carrying on past the clock, and a 22-pixel tab floating in the
            // middle of a 42-pixel row is not that. The team colour it is already painted in does
            // the rest: top and bottom flush with the row, it reads as the row itself.
            m.StatPopupHeight = RowHeight;
            m.BlueStatPopupTop = 0f;
            m.RedStatPopupTop = RowHeight;
        }

        public override string SidePopupsHint
        {
            get
            {
                return "Send the shot speed and save % out past the clock instead of down, one "
                    + "beside each team row. This bug is two rows tall, so a strip sliding down "
                    + "from it reaches a long way into the rink, where beside the clock it sits "
                    + "in the span the rows already take. The cards still drop out of the bottom "
                    + "either way - a card is far too wide to hang off the side. FLIP LAYOUT "
                    + "swaps the side along with the clock, and wherever past the clock would be "
                    + "off the screen they come out the other side instead";
            }
        }

        public override float RecommendedScale { get { return 2f; } }

        // Far wider than classic's 20: here the strip is a full-height column down the side
        // rather than a sliver between the teams, and it carries a logo big enough to read at
        // this style's size. The clock gives up exactly what the strip takes, so the bug is the
        // 300 wide it has always been - the two numbers are a split of one budget.
        public override float RecommendedLeagueWidth { get { return 88f; } }

        // 56, not 72. The clock block is a period over a clock, both centred, and neither needs
        // the room a full-width TIME BOX asks for - the old 72 left a band of empty fill either
        // side of "5:00" and made the block read as the widest thing on a bug whose point is the
        // two team rows. The 16 it gives up went into TeamWidth, so the bug is the same 300.
        public override float RecommendedTimeWidth { get { return 56f; } }

        /// <summary>
        /// The logo is drawn larger than the bug is tall, so a third of it hangs off the left
        /// edge and the rest stands proud above and below the two rows - the way a broadcast
        /// roundel sits over the panel it belongs to rather than being boxed inside it. The
        /// strip is the only block it crosses and there is nothing above or below that strip to
        /// cover, so the only thing it ever sits on is the rink.
        /// See <see cref="LeagueOverhangFraction"/> for the offset arithmetic.
        /// </summary>
        private const float LeagueLogoSize = 104f;
        private const float LeagueOverhangFraction = 1f / 3f;

        public override void ApplyRecommendedDefaults(ScoreboardConfig c)
        {
            base.ApplyRecommendedDefaults(c);
            if (c == null) return;
            c.leagueLogoWidth = LeagueLogoSize;
            c.leagueLogoHeight = LeagueLogoSize;
            // The logo is centred on the strip before the nudge, so the nudge is the distance
            // from there to where a third of it is off the left edge of the bug:
            //   centred left edge = strip/2 - size/2 = 44 - 52 = -8
            //   wanted left edge  = -size/3          = -34.67
            c.leagueLogoOffsetX =
                -LeagueLogoSize * LeagueOverhangFraction
                - (RecommendedLeagueWidth / 2f - LeagueLogoSize / 2f);
            c.leagueLogoOffsetY = 0f;
        }

        public override ScorebugTeams Teams { get { return ScorebugTeams.Rows; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float league = LeagueStripWidth(c);
            float time = Mathf.Max(0f, c.timeBoxWidth);
            // Flipped: clock, rows, strip. The rows themselves are the same either way.
            bool flipped = Flipped(c);
            float rows = flipped ? time : league;
            float clock = flipped ? 0f : league + TeamWidth;

            var m = new ScorebugMetrics();
            m.ContentHeight = RowHeight * 2f;
            m.Height = m.ContentHeight;
            m.Width = league + TeamWidth + time;

            m.LeagueLeft = flipped ? time + TeamWidth : 0f;
            m.LeagueWidth = league;
            // The roundel hangs off the strip's outer edge, which is now the other one.
            m.LeagueNudgeSign = flipped ? -1f : 1f;
            // Both teams share one horizontal span; they are stacked, not side by side. Anything
            // that needs them apart horizontally (the stat popups below, the lineup popup's
            // columns) is given its own geometry rather than reading these.
            m.BlueLeft = rows;
            m.BlueWidth = TeamWidth;
            m.RedLeft = rows;
            m.RedWidth = TeamWidth;
            // The period sits above the clock in one block, so both report that block.
            m.PeriodLeft = clock;
            m.PeriodWidth = time;
            m.TimeLeft = clock;
            m.TimeWidth = time;

            m.PopupSlideTo = m.ContentHeight;
            TeamLogoArea(m, c, LogoChip, RowHeight);

            // Side by side under the bug rather than flush with a team section: the sections are
            // stacked, so FlushStatPopups would put both popups at the same left.
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.BlueStatPopupLeft = 0f;
            m.RedStatPopupLeft = Mathf.Max(0f, m.Width - m.StatPopupWidth);

            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void ConfigureContainer(VisualElement container)
        {
            if (container == null) return;
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.Stretch;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            // Three blocks across, added in the order they are drawn. Swapped by adding them the
            // other way round rather than by reversing the container, because ConfigureContainer
            // is not told the config.
            if (Flipped(c))
            {
                BuildClock(ctx, parts);
                BuildRows(ctx, parts);
                BuildStrip(ctx, parts);
            }
            else
            {
                BuildStrip(ctx, parts);
                BuildRows(ctx, parts);
                BuildClock(ctx, parts);
            }
        }

        /// <summary>The league strip, full height down one side.</summary>
        private static void BuildStrip(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            if (m.LeagueWidth > 0f)
            {
                var strip = Box(m.LeagueWidth, m.ContentHeight,
                    Faded(Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f)), c));
                strip.style.overflow = Overflow.Visible;
                strip.style.unityOverflowClipBox = OverflowClipBox.ContentBox;
                Border(strip, c, Hex(c.leagueLogoSectionBorderColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)));
                ctx.Container.Add(strip);
                parts.LeagueLogoSection = strip;
            }
        }

        /// <summary>The two team rows.</summary>
        private static void BuildRows(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var rows = new VisualElement();
            rows.style.flexDirection = FlexDirection.Column;
            rows.style.width = TeamWidth;
            rows.style.flexShrink = 0f;
            rows.pickingMode = PickingMode.Ignore;
            ctx.Container.Add(rows);

            parts.BlueSection = TeamRow(ctx, parts, true);
            parts.RedSection = TeamRow(ctx, parts, false);
            rows.Add(parts.BlueSection);
            rows.Add(parts.RedSection);
        }

        private static void BuildClock(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            // Period over clock: two blocks, each with its own fill and its own
            // border, the way every other style draws them. It was one block with a hairline
            // ruled across it, which kept the two numbers apart but left PERIOD BOX COLOUR
            // painting both of them and TIME BOX COLOUR doing nothing at all on this style - the
            // one bar where the clock could not be told apart from the period by colour.
            //
            // The period takes a team row's height, so the seam between the two lands on the seam
            // between the two team rows and one line runs straight across the bug.
            float periodHeight = Mathf.Min(RowHeight, m.ContentHeight);

            var clockColumn = new VisualElement();
            clockColumn.style.flexDirection = FlexDirection.Column;
            clockColumn.style.width = m.TimeWidth;
            clockColumn.style.flexShrink = 0f;
            clockColumn.pickingMode = PickingMode.Ignore;
            ctx.Container.Add(clockColumn);

            var periodBox = Box(m.TimeWidth, periodHeight,
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            Border(periodBox, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));
            var period = Text("1ST", 12, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            period.style.whiteSpace = WhiteSpace.Normal;
            period.style.maxWidth = Mathf.Max(10f, m.TimeWidth - 4f);
            periodBox.Add(period);
            clockColumn.Add(periodBox);

            var timeBox = Box(m.TimeWidth, Mathf.Max(0f, m.ContentHeight - periodHeight),
                Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            Border(timeBox, c, Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));
            var time = Text("5:00", 21, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            timeBox.Add(time);
            clockColumn.Add(timeBox);

            parts.PeriodLabel = period;
            parts.TimeLabel = time;
            parts.PeriodBox = periodBox;
            parts.TimeBox = timeBox;
        }

        private static VisualElement TeamRow(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var row = Box(TeamWidth, RowHeight, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c));
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.FlexStart;
            row.style.overflow = Overflow.Hidden;
            row.style.paddingRight = 8;
            Border(row, c, Hex(blue ? c.blueBorderColorHex : c.redBorderColorHex,
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f)));
            MaybeGradient(row, c, blue);

            var logoChip = CrestChip(ctx, parts, blue);
            logoChip.style.marginLeft = 4;
            row.Add(logoChip);

            var abbr = Fit(Text(Abbreviation(c, blue), 16, text, ctx.Font, TextAnchor.MiddleLeft));
            abbr.style.flexGrow = 1f;
            abbr.style.flexBasis = 0f; // the room that is left, whatever the text: see Fit
            // With no crest in front of it the abbreviation starts the row, so it takes the same
            // 8 pixels of air the score has at the other end.
            abbr.style.marginLeft = HasCrests(c) ? 6 : 8;
            row.Add(abbr);

            Label shotLabel;
            var shots = ShotsChip(text, ctx.Font, out shotLabel, 11, 7);
            shots.style.marginRight = 8;
            row.Add(shots);

            var score = Text("0", 22, text, ctx.Font, TextAnchor.MiddleRight);
            row.Add(score);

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
            return row;
        }
    }
}
