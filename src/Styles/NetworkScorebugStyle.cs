// NetworkScorebugStyle.cs - league logo, clock, and two short team rows, in one tight block.
//
//   +--------+-------+--------------------+
//   | league |  1ST  | [logo] AWY    12 2 |
//   |  logo  +-------+--------------------+
//   |        | 5:00  | [logo] HME     8 1 |
//   +--------+-------+--------------------+
//
// The rows are shorter than the crests in them, so each crest is cut off top and bottom by its own
// row, which is how it can be big enough to recognise on a bug this small.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class NetworkScorebugStyle : ScorebugStyle
    {
        private const float RowHeight = 30f;
        private const float CrestSize = 46f;
        private const float RowWidth = 190f;
        private const float MinLeague = 58f;

        public override string Id { get { return "network"; } }
        public override string DisplayName { get { return "Network"; } }

        public override string Description
        {
            get
            {
                return "The league logo, the period over the clock, and two short rows with a big cropped logo, "
                    + "the abbreviation, shots and score. TIME BOX WIDTH sets the clock's block and LEAGUE LOGO "
                    + "SECTION WIDTH the league's, down to 58. 320 x 60.";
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
                case ScorebugFeature.Flip:
                    return true;
                default:
                    return false;
            }
        }

        public override float RecommendedX { get { return 2f; } }
        public override float RecommendedY { get { return 4f; } }
        public override float RecommendedScale { get { return 2f; } }

        private static float League(ScoreboardConfig c)
        {
            return ShowsLeagueLogo(c) ? Mathf.Max(MinLeague, c.leagueLogoSectionWidth) : 0f;
        }

        // The slider is cut to the clock on the long bars. Here the clock is a column with rows
        // either side of it, and the whole of that would be mostly empty.
        private static float Clock(ScoreboardConfig c) { return Mathf.Max(60f, c.timeBoxWidth * 0.6f); }

        public override ScorebugTeams Teams { get { return ScorebugTeams.Rows; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float league = League(c), clock = Clock(c);
            bool flipped = Flipped(c);

            var m = new ScorebugMetrics();
            m.Width = league + clock + RowWidth;
            m.ContentHeight = RowHeight * 2f;
            m.Height = m.ContentHeight;

            m.BlueLeft = flipped ? 0f : league + clock;
            m.BlueWidth = RowWidth;
            m.RedLeft = m.BlueLeft;
            m.RedWidth = RowWidth;
            m.PeriodLeft = flipped ? RowWidth : league;
            m.PeriodWidth = clock;
            m.TimeLeft = m.PeriodLeft;
            m.TimeWidth = clock;
            m.LeagueLeft = flipped ? RowWidth + clock : 0f;
            m.LeagueWidth = league;
            m.LeagueNudgeSign = flipped ? -1f : 1f;

            m.PopupSlideTo = m.ContentHeight;
            TeamLogoArea(m, c, CrestSize, CrestSize);
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.BlueStatPopupLeft = 0f;
            m.RedStatPopupLeft = m.Width - m.StatPopupWidth;
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            if (m.LeagueWidth > 0f)
            {
                var league = At(Box(m.LeagueWidth, m.Height,
                    Faded(Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f)), c)),
                    m.LeagueLeft, 0f, m.LeagueWidth, m.Height);
                Border(league, c, Hex(c.leagueLogoSectionBorderColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)));
                ctx.Container.Add(league);
                parts.LeagueLogoSection = league;
            }

            parts.PeriodBox = ClockBox(ctx, true, m.PeriodLeft, 0f, m.PeriodWidth, RowHeight);
            parts.PeriodBox.Add(PeriodText(ctx, parts, 13));
            ctx.Container.Add(parts.PeriodBox);
            parts.TimeBox = ClockBox(ctx, false, m.TimeLeft, RowHeight, m.TimeWidth, RowHeight);
            parts.TimeBox.Add(ClockText(ctx, parts, 20));
            ctx.Container.Add(parts.TimeBox);

            parts.BlueSection = TeamRow(ctx, parts, true);
            parts.RedSection = TeamRow(ctx, parts, false);
            ctx.Container.Add(parts.BlueSection);
            ctx.Container.Add(parts.RedSection);
        }

        private static VisualElement TeamRow(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var row = At(Box(RowWidth, RowHeight, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c)),
                m.BlueLeft, blue ? 0f : RowHeight, RowWidth, RowHeight);
            row.style.flexDirection = FlexDirection.Row;
            row.style.overflow = Overflow.Hidden;
            row.style.paddingLeft = 6f;
            Border(row, c, TeamEdge(c, blue));
            MaybeGradient(row, c, blue);

            row.Add(CrestChip(ctx, parts, blue));

            var abbr = AbbrText(ctx, parts, blue, 18);
            abbr.style.flexGrow = 1f;
            abbr.style.flexBasis = 0f; // the room that is left, whatever the text: see Fit
            abbr.style.unityTextAlign = TextAnchor.MiddleLeft;
            abbr.style.marginLeft = 8f;
            row.Add(abbr);

            Label count;
            var shots = ShotsChip(text, ctx.Font, out count, 10, 6);
            shots.style.width = 30f;
            row.Add(shots);
            if (blue) parts.BlueShotLabel = count;
            else parts.RedShotLabel = count;

            var score = ScoreText(ctx, parts, blue, 24);
            score.style.width = 38f;
            row.Add(score);
            return row;
        }
    }
}
