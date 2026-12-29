// BallparkScorebugStyle.cs - a box score: two lines of detail over a big score.
//
//   +--------------------------+
//   | TORONTO         SHOTS 12 |
//   | MONTREAL        SHOTS  8 |
//   +-------+----------+-------+
//   |  AWY  |   1ST    |  HME  |
//   |   2   |  5:00    |   1   |
//   +-------+----------+-------+
//
// The two lines at the top are where a call goes when the referee makes one, being the only part of
// it that nobody needs for the few seconds that takes.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class BallparkScorebugStyle : ScorebugStyle
    {
        private const float LineRow = 20f;
        private const float MainRow = 62f;
        private const float TeamWidth = 92f;
        private const float Accent = 4f;
        private const float MinClock = 84f;

        public override string Id { get { return "ballpark"; } }
        public override string DisplayName { get { return "Ballpark"; } }

        public override string Description
        {
            get
            {
                return "A box score: a line for each team with its full name and shots, over the abbreviations "
                    + "and scores with the period and clock between them. Each logo sits faded behind its "
                    + "score, and Ruleset calls take over the two lines at the top. TIME BOX WIDTH sets the "
                    + "middle block. 304 x 102.";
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
                case ScorebugFeature.TeamNames:
                    return true;
                default:
                    return false;
            }
        }

        public override float RecommendedX { get { return 2f; } }
        public override float RecommendedY { get { return 4f; } }
        public override float RecommendedScale { get { return 1.6f; } }

        private static float Clock(ScoreboardConfig c) { return Mathf.Max(MinClock, c.timeBoxWidth); }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float clock = Clock(c);

            var m = new ScorebugMetrics();
            m.Width = TeamWidth * 2f + clock;
            m.ContentHeight = LineRow * 2f + MainRow;
            m.Height = m.ContentHeight;

            m.BlueLeft = 0f;
            m.BlueWidth = TeamWidth;
            m.RedLeft = TeamWidth + clock;
            m.RedWidth = TeamWidth;
            m.LeagueLeft = m.Width / 2f;
            m.PeriodLeft = TeamWidth;
            m.PeriodWidth = clock;
            m.TimeLeft = TeamWidth;
            m.TimeWidth = clock;

            m.PopupSlideTo = m.ContentHeight;
            TeamLogoArea(m, c, MainRow, MainRow);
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
            float mainTop = LineRow * 2f;

            // Behind the two lines, for the call that covers them.
            var top = At(Box(m.Width, mainTop, Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c)),
                0f, 0f, m.Width, mainTop);
            ctx.Container.Add(top);
            parts.PeriodBox = top;

            var lines = At(new VisualElement(), 0f, 0f, m.Width, mainTop);
            lines.pickingMode = PickingMode.Ignore;
            top.Add(lines);
            lines.Add(TeamLine(ctx, parts, true));
            lines.Add(TeamLine(ctx, parts, false));
            parts.NoticePanel = top;
            parts.NoticeReplaces = lines;
            parts.NoticeColor = Hex(c.periodTextColorHex, Color.white);
            parts.NoticeSize = 13;
            parts.NoticeTwoLines = true;

            parts.BlueSection = TeamBlock(ctx, parts, true);
            parts.RedSection = TeamBlock(ctx, parts, false);
            ctx.Container.Add(parts.BlueSection);
            ctx.Container.Add(parts.RedSection);

            parts.TimeBox = ClockBox(ctx, false, TeamWidth, mainTop, m.TimeWidth, MainRow);
            parts.TimeBox.style.flexDirection = FlexDirection.Column;
            parts.TimeBox.Add(Row(PeriodText(ctx, parts, 14), 20f));
            parts.TimeBox.Add(Row(ClockText(ctx, parts, 26), 30f));
            ctx.Container.Add(parts.TimeBox);
        }

        /// <summary>One team's line: a bar in its colour, its name, and its shots at the far end.</summary>
        private static VisualElement TeamLine(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            Color text = Hex(c.periodTextColorHex, Color.white);
            float width = ctx.Metrics.Width;

            var line = At(Box(width, LineRow, Color.clear), 0f, blue ? 0f : LineRow, width, LineRow);
            line.style.flexDirection = FlexDirection.Row;
            line.style.paddingLeft = 12f;
            line.style.paddingRight = 10f;

            var bar = At(new VisualElement(), 0f, 3f, 5f, LineRow - 6f);
            bar.style.backgroundColor = blue ? ctx.BlueTeamColor : ctx.RedTeamColor;
            bar.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
            bar.pickingMode = PickingMode.Ignore;
            parts.Trim.Add(bar);
            line.Add(bar);

            var name = Tighten(Text(((blue ? c.blueTeamName : c.redTeamName) ?? "").Trim().ToUpperInvariant(), 12, text,
                ctx.Font, TextAnchor.MiddleLeft));
            name.style.flexGrow = 1f;
            name.style.flexShrink = 1f;
            name.style.flexBasis = 0f;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            line.Add(name);
            line.Add(ShotsLine(ctx, parts, blue, 12, text));
            return line;
        }

        private static VisualElement TeamBlock(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            var block = At(Box(TeamWidth, MainRow, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c)),
                blue ? m.BlueLeft : m.RedLeft, LineRow * 2f, TeamWidth, MainRow);
            block.style.flexDirection = FlexDirection.Column;
            block.style.overflow = Overflow.Hidden;
            Border(block, c, TeamEdge(c, blue));
            MaybeGradient(block, c, blue);

            // The crest behind the numbers, faded far enough back for them to be read over it.
            if (HasCrests(c))
            {
                float chip = m.LogoAreaWidth;
                var crest = At(CrestChip(ctx, parts, blue), (TeamWidth - chip) / 2f - c.borderWidth,
                    (MainRow - chip) / 2f - c.borderWidth, chip, chip);
                Watermark(blue ? parts.BlueTeamLogo : parts.RedTeamLogo);
                block.Add(crest);
            }

            block.Add(Row(AbbrText(ctx, parts, blue, 18, TeamWidth - 14f), 22f));
            block.Add(Row(ScoreText(ctx, parts, blue, 32), 34f));

            // An underline in the team's own text colour, so it shows on any fill the name does.
            var accent = At(new VisualElement(), 0f, 0f, TeamWidth, Accent);
            accent.style.top = StyleKeyword.Auto;
            accent.style.bottom = 0f;
            accent.style.backgroundColor = blue ? ctx.BlueTextColor : ctx.RedTextColor;
            accent.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
            accent.pickingMode = PickingMode.Ignore;
            parts.Trim.Add(accent);
            block.Add(accent);
            return block;
        }
    }
}
