// GlassScorebugStyle.cs - one dark, see-through card with rounded corners.
//
//   ( [logo] 2    5:00    1 [logo] )
//   (              1ST             )
//   ( ---------------------------- )
//   ( | TORONTO                 12 )
//   ( | MONTREAL                 8 )
//
// Nothing on it is filled with a team's colour but the two thin bars beside the names, so the logos
// carry it. The rink shows through the card at any opacity: it is drawn at four fifths of whatever
// SCOREBOARD OPACITY says.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class GlassScorebugStyle : ScorebugStyle
    {
        private const float Radius = 14f;
        private const float Glass = 0.82f;
        private const float Pad = 12f;
        private const float TopRow = 48f;
        private const float PeriodRow = 16f;
        private const float LineRow = 17f;
        private const float Height = 114f;
        private const float LogoChip = 42f;
        private const float ScoreWidth = 48f;
        private const float MinClock = 84f;

        public override string Id { get { return "glass"; } }
        public override string DisplayName { get { return "Glass"; } }

        public override string Description
        {
            get
            {
                return "A dark see-through card with rounded corners: a logo and score at each end with the "
                    + "clock and period between them, and under a rule a line for each team with its name "
                    + "and shots. TIME BOX WIDTH sets how much room the clock has. 324 x 114.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Shots:
                case ScorebugFeature.TeamNames:
                    return true;
                default:
                    return false; // nothing on it is wide enough for a gradient to show
            }
        }

        public override float OverlayCornerRadius { get { return Radius; } }
        public override float PopupCornerRadius { get { return 10f; } }

        public override float RecommendedX { get { return 2f; } }
        public override float RecommendedY { get { return 4f; } }
        public override float RecommendedScale { get { return 1.5f; } }

        private static float Clock(ScoreboardConfig c) { return Mathf.Max(MinClock, c.timeBoxWidth); }
        private static float End(ScoreboardConfig c) { return Pad + (HasCrests(c) ? LogoChip : 0f) + ScoreWidth; }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float end = End(c), clock = Clock(c);

            var m = new ScorebugMetrics();
            m.Width = end * 2f + clock;
            m.ContentHeight = Height;
            m.Height = Height;

            m.BlueLeft = 0f;
            m.BlueWidth = end;
            m.RedLeft = end + clock;
            m.RedWidth = end;
            m.LeagueLeft = m.Width / 2f;
            m.PeriodLeft = end;
            m.PeriodWidth = clock;
            m.TimeLeft = end;
            m.TimeWidth = clock;

            m.PopupSlideTo = Height;
            TeamLogoArea(m, c, LogoChip, LogoChip);
            // Clear of the rounded corners, which a tab flush with the end would stick out through.
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.BlueStatPopupLeft = Radius;
            m.RedStatPopupLeft = m.Width - Radius - m.StatPopupWidth;
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void ApplyOpacity(ScorebugParts parts, ScoreboardConfig c, Color blueTeamColor, Color redTeamColor)
        {
            if (parts == null || c == null) return;
            if (parts.PeriodBox != null) parts.PeriodBox.style.backgroundColor = Card(c);
            for (int i = 0; i < parts.Trim.Count; i++)
                parts.Trim[i].style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
        }

        private static Color Card(ScoreboardConfig c)
        {
            Color card = Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c);
            card.a *= Glass;
            return card;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            var card = At(Box(m.Width, Height, Card(c)), 0f, 0f, m.Width, Height);
            Round(card, Radius);
            ctx.Container.Add(card);
            parts.PeriodBox = card;
            parts.TimeBox = card;

            float top = 5f;
            foreach (bool blue in new[] { true, false })
            {
                float end = m.BlueWidth;
                if (HasCrests(c))
                    card.Add(At(CrestChip(ctx, parts, blue), blue ? Pad : m.Width - Pad - LogoChip,
                        top + (TopRow - LogoChip) / 2f, LogoChip, LogoChip));
                card.Add(At(ScoreText(ctx, parts, blue, 34),
                    blue ? end - ScoreWidth : m.RedLeft, top, ScoreWidth, TopRow));
            }

            card.Add(At(ClockText(ctx, parts, 26), m.TimeLeft, top + 2f, m.TimeWidth, 30f));
            card.Add(At(PeriodText(ctx, parts, 12), m.PeriodLeft, top + 32f, m.PeriodWidth, PeriodRow));

            float rule = top + TopRow + 9f;
            var line = At(new VisualElement(), Pad, rule, m.Width - Pad * 2f, 1f);
            line.style.backgroundColor = new Color(1f, 1f, 1f, 0.22f);
            line.pickingMode = PickingMode.Ignore;
            Trim(parts, line, c);
            card.Add(line);

            TeamLine(ctx, parts, card, true, rule + 6f);
            TeamLine(ctx, parts, card, false, rule + 6f + LineRow);
        }

        private static void Trim(ScorebugParts parts, VisualElement piece, ScoreboardConfig c)
        {
            piece.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
            parts.Trim.Add(piece);
        }

        private static void TeamLine(ScorebugBuildContext ctx, ScorebugParts parts, VisualElement card, bool blue, float top)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            Color text = Hex(c.periodTextColorHex, Color.white);

            var bar = At(new VisualElement(), Pad, top + 2f, 4f, LineRow - 4f);
            bar.style.backgroundColor = blue ? ctx.BlueTeamColor : ctx.RedTeamColor;
            bar.pickingMode = PickingMode.Ignore;
            Trim(parts, bar, c);
            card.Add(bar);

            float left = Pad + 10f, shots = 64f, width = m.Width - Pad - left - shots;
            var name = Tighten(Text(((blue ? c.blueTeamName : c.redTeamName) ?? "").Trim().ToUpperInvariant(), 12, text,
                ctx.Font, TextAnchor.MiddleLeft, false));
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            card.Add(At(name, left, top, width, LineRow));
            if (blue) parts.BlueNameLabel = name;
            else parts.RedNameLabel = name;

            var count = At(ShotsLine(ctx, parts, blue, 12, text), left + width, top, shots, LineRow);
            count.style.justifyContent = Justify.FlexEnd;
            card.Add(count);
        }
    }
}
