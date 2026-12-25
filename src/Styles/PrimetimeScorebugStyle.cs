// PrimetimeScorebugStyle.cs - a long bar with slanted ends.
//
//   \ [ logo ] \  2  \   SHOTS 12 - 8   /  1  / [ logo ] /
//    \__________\_____\__1ST___5:00____/_____/__________/
//
// Every division leans the way the end nearest to it does, so the bar narrows towards the bottom all
// the way in. The lighter panel at the top of the middle has the shots on it until there is a call to
// put there instead.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class PrimetimeScorebugStyle : ScorebugStyle
    {
        private const float Height = 46f;
        private const float CrestWidth = 104f;
        private const float ScoreWidth = 76f;
        private const float Slant = 22f;

        // How far a division leans over the height of the bar. Less than the ends do.
        private const float Lean = 12f;

        // What the middle has on top of the clock's own width, for the period beside it.
        private const float MiddleExtra = 128f;
        private const float PanelHeight = 24f;

        public override string Id { get { return "primetime"; } }
        public override string DisplayName { get { return "Primetime"; } }

        public override string Description
        {
            get
            {
                return "A long bar with slanted ends: logo and score for each team, and between them the shots "
                    + "on a light panel over the period and clock. Ruleset calls take over the panel. A team "
                    + "without a logo gets its abbreviation. TIME BOX WIDTH sets the middle. 608 x 46.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.ScoreShade:
                case ScorebugFeature.Shots:
                    return true;
                default:
                    return false;
            }
        }

        public override float RecommendedScale { get { return 1.7f; } }

        private static float Middle(ScoreboardConfig c) { return Mathf.Max(70f, c.timeBoxWidth) + MiddleExtra; }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float middle = Middle(c), team = CrestWidth + ScoreWidth;

            var m = new ScorebugMetrics();
            m.Width = team * 2f + middle;
            m.ContentHeight = Height;
            m.Height = Height;

            m.BlueLeft = 0f;
            m.BlueWidth = team;
            m.RedLeft = team + middle;
            m.RedWidth = team;
            m.LeagueLeft = m.Width / 2f;
            m.PeriodLeft = team;
            m.PeriodWidth = middle;
            m.TimeLeft = team;
            m.TimeWidth = middle;

            m.PopupSlideTo = Height;
            TeamLogoArea(m, c, Height, Height);

            // Out of the flat part of the bottom, between the two slants.
            m.CardWidth = m.Width - Slant * 2f;
            m.CenteredPopupLeft = Slant;
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.BlueStatPopupLeft = Slant;
            m.RedStatPopupLeft = m.Width - Slant - m.StatPopupWidth;
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override bool OutlineShape(ScorebugMetrics m, ScoreboardConfig c, List<Vector2> into)
        {
            if (m == null || into == null) return false;
            into.AddRange(Corners(0f, 0f, m.Width, 0f, m.Width - Slant, Height, Slant, Height));
            return true;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float w = m.Width, team = m.BlueWidth;

            parts.BlueSection = CrestBlock(ctx, parts, true);
            parts.RedSection = CrestBlock(ctx, parts, false);
            ctx.Container.Add(parts.BlueSection);
            ctx.Container.Add(parts.RedSection);

            // The middle first and the scores over it, so their leaning edges cover its ends.
            var middle = new ScorebugPoly(
                Corners(team, 0f, w - team, 0f, w - team - Lean, Height, team + Lean, Height),
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            ctx.Container.Add(middle);
            parts.PeriodBox = middle;

            ctx.Container.Add(ScoreBlock(ctx, parts, true));
            ctx.Container.Add(ScoreBlock(ctx, parts, false));

            // The light panel, leaning with the sides, a little in from them.
            float gap = 7f, leanHere = Lean * PanelHeight / Height, middleWidth = w - team * 2f;
            var panel = new ScorebugPoly(
                Corners(gap, 0f, middleWidth - gap, 0f, middleWidth - gap - leanHere, PanelHeight, gap + leanHere, PanelHeight),
                Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            middle.Add(panel);
            parts.TimeBox = panel;

            float panelWidth = middleWidth - gap * 2f;
            Color light = Hex(c.timeTextColorHex, Color.white);
            var shots = At(Box(panelWidth, PanelHeight, Color.clear), 0f, 0f, panelWidth, PanelHeight);
            shots.style.flexDirection = FlexDirection.Row;
            shots.Add(Count(ctx, parts, true, light));
            var caption = Tighten(Text("SHOTS", 11, light, ctx.Font));
            caption.style.opacity = 0.75f;
            shots.Add(caption);
            shots.Add(Count(ctx, parts, false, light));
            panel.Add(shots);

            var notice = At(Box(panelWidth, PanelHeight, Color.clear), leanHere, 0f, panelWidth - leanHere * 2f, PanelHeight);
            panel.Add(notice);
            parts.NoticePanel = notice;
            parts.NoticeReplaces = shots;
            parts.NoticeColor = light;
            parts.NoticeSize = 13;
            parts.NoticeNames = false;

            float row = Height - PanelHeight;
            var clock = At(Box(middleWidth, row, Color.clear), 0f, PanelHeight, middleWidth, row);
            clock.style.flexDirection = FlexDirection.Row;
            var period = PeriodText(ctx, parts, 12);
            period.style.marginRight = 14f;
            clock.Add(period);
            clock.Add(ClockText(ctx, parts, 17));
            middle.Add(clock);
        }

        private static Label Count(ScorebugBuildContext ctx, ScorebugParts parts, bool blue, Color color)
        {
            var count = ShotsText(ctx, parts, blue, 15, color);
            count.style.width = 34f;
            return count;
        }

        /// <summary>A team's whole end of the bar, crest and score, which one gradient runs across.</summary>
        private static Rect TeamEnd(float w, bool blue)
        {
            const float length = CrestWidth + ScoreWidth + Lean;
            return new Rect(blue ? 0f : w - length, 0f, length, Height);
        }

        /// <summary>The end of the bar: the team's colour, and its crest cut off by the block's edges.</summary>
        private static VisualElement CrestBlock(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var m = ctx.Metrics;
            float w = m.Width;
            // Under the score block by the whole of its lean, so there is no gap along the join.
            // Not with a gradient, which can be see-through there: the light line covers the join.
            float inner = CrestWidth + Lean, top = ctx.Config.enableGradients ? CrestWidth : inner;
            var block = TeamShape(ctx, blue
                ? Corners(0f, 0f, top, 0f, inner, Height, Slant, Height)
                : Corners(w - top, 0f, w, 0f, w - Slant, Height, w - inner, Height), blue, TeamEnd(w, blue));

            // Centred on what is left of the block once its slant is taken off one side and the
            // score block's lean off the other.
            float middle = blue ? (Slant / 2f + CrestWidth + Lean / 2f) / 2f : inner - (Slant / 2f + CrestWidth + Lean / 2f) / 2f;
            if (ShowsTeamLogo(ctx.Config, blue))
            {
                float chip = m.LogoAreaWidth;
                block.Add(At(CrestChip(ctx, parts, blue), middle - chip / 2f, (Height - chip) / 2f, chip, chip));
            }
            else block.Add(At(AbbrText(ctx, parts, blue, 24), middle - 40f, 0f, 80f, Height));
            return block;
        }

        /// <summary>
        /// The score, on a darker shade of the team's colour, with a light line down either side.
        /// SCORE BLOCK SHADE is how much darker: at 0 the crest's block runs straight on under it.
        /// </summary>
        private static VisualElement ScoreBlock(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float w = m.Width, near = CrestWidth, far = CrestWidth + ScoreWidth;

            var layer = At(new VisualElement(), 0f, 0f, 0f, 0f);
            layer.pickingMode = PickingMode.Ignore;

            float darker = Mathf.Clamp01(c.scoreBlockShade / 100f);
            Color shade = Color.Lerp(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, Color.black, darker);
            shade.a = 1f;
            var plate = new ScorebugPoly(blue
                ? Corners(near, 0f, far, 0f, far + Lean, Height, near + Lean, Height)
                : Corners(w - far, 0f, w - near, 0f, w - near - Lean, Height, w - far - Lean, Height), shade);
            var gradient = TeamGradient(c, blue);
            if (gradient != null) plate.SetGradient(gradient.Shaded(darker), TeamEnd(w, blue));
            plate.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
            parts.Trim.Add(plate);
            layer.Add(plate);

            foreach (float x in new[] { near, far })
            {
                float at = blue ? x : w - x, lean = blue ? Lean : -Lean;
                var line = new ScorebugPoly(
                    Corners(at - 1.2f, 0f, at + 1.2f, 0f, at + 1.2f + lean, Height, at - 1.2f + lean, Height),
                    new Color(1f, 1f, 1f, 0.8f));
                line.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
                parts.Trim.Add(line);
                layer.Add(line);
            }

            var score = ScoreText(ctx, parts, blue, 34);
            layer.Add(At(score, blue ? near + Lean / 2f : w - far - Lean / 2f, 0f, ScoreWidth, Height));
            return layer;
        }
    }
}
