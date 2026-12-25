// FadeScorebugStyle.cs - two solid team blocks on a plate that melts away at both ends.
//
//   ...  league  [ AWY  2 ][ HME  1 ]   5:00  ...
//   ...   logo   [  12   SHOTS   8  ]   1ST   ...
//
// The league logo and the clock have no block of their own, only the last of the plate as it fades
// into the rink, so the two teams are all that is really there.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class FadeScorebugStyle : ScorebugStyle
    {
        private const float TeamWidth = 108f;
        private const float TeamHeight = 44f;
        private const float ShotsHeight = 20f;
        private const float LogoRoom = 74f;

        // What is left of an end with nothing on it: just the fade.
        private const float BareEnd = 26f;

        public override string Id { get { return "fade"; } }
        public override string DisplayName { get { return "Fade"; } }

        public override string Description
        {
            get
            {
                return "Two solid team blocks over a line with the shots, on a plate that fades out at both ends "
                    + "with the league logo on one and the clock over the period on the other. Team logos sit "
                    + "faded behind the names. TIME BOX WIDTH sets the clock's end. 374 x 64.";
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
                case ScorebugFeature.EndFade:
                case ScorebugFeature.Shots:
                case ScorebugFeature.Flip:
                    return true;
                default:
                    return false;
            }
        }

        public override float RecommendedScale { get { return 2f; } }

        private static float League(ScoreboardConfig c)
        {
            return ShowsLeagueLogo(c) ? Mathf.Max(LogoRoom, c.leagueLogoSectionWidth) : BareEnd;
        }

        private static float Clock(ScoreboardConfig c) { return Mathf.Max(64f, c.timeBoxWidth * 0.7f); }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float league = League(c), clock = Clock(c), teams = TeamWidth * 2f;
            bool flipped = Flipped(c);
            float left = flipped ? clock : league;

            var m = new ScorebugMetrics();
            m.Width = league + teams + clock;
            m.ContentHeight = TeamHeight + ShotsHeight;
            m.Height = m.ContentHeight;

            m.BlueLeft = left;
            m.BlueWidth = TeamWidth;
            m.RedLeft = left + TeamWidth;
            m.RedWidth = TeamWidth;
            m.LeagueLeft = flipped ? left + teams : 0f;
            m.LeagueWidth = league;
            m.LeagueNudgeSign = flipped ? -1f : 1f;
            m.TimeLeft = flipped ? 0f : left + teams;
            m.TimeWidth = clock;
            m.PeriodLeft = m.TimeLeft;
            m.PeriodWidth = clock;

            m.PopupSlideTo = m.ContentHeight;
            TeamLogoArea(m, c, TeamHeight, TeamHeight);
            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.BlueStatPopupLeft = m.BlueLeft;
            m.RedStatPopupLeft = m.RedRight - m.StatPopupWidth;
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        /// <summary>The solid part: there is no edge to draw round where the plate has faded out.</summary>
        public override void Silhouette(ScorebugMetrics m, ScoreboardConfig c, List<Rect> into)
        {
            if (m == null || into == null) return;
            into.Add(new Rect(m.BlueLeft, 0f, TeamWidth * 2f, m.Height));
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float left = m.BlueLeft, right = m.RedRight;
            Color plate = Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c);

            // The two ends, each fading outwards, and the solid line between them under the teams.
            AddEnd(ctx, parts, plate, 0f, left, true);
            AddEnd(ctx, parts, plate, right, m.Width - right, false);
            var line = At(Box(right - left, ShotsHeight, plate), left, TeamHeight, right - left, ShotsHeight);
            ctx.Container.Add(line);
            parts.ExtraPeriodToned.Add(line);

            Color text = Hex(c.periodTextColorHex, Color.white);
            line.style.flexDirection = FlexDirection.Row;
            var blueShots = ShotsText(ctx, parts, true, 13, text);
            blueShots.style.width = 40f;
            var caption = Tighten(Text("SHOTS", 11, text, ctx.Font));
            caption.style.opacity = 0.8f;
            var redShots = ShotsText(ctx, parts, false, 13, text);
            redShots.style.width = 40f;
            line.Add(blueShots);
            line.Add(caption);
            line.Add(redShots);

            parts.BlueSection = TeamBlock(ctx, parts, true);
            parts.RedSection = TeamBlock(ctx, parts, false);
            ctx.Container.Add(parts.BlueSection);
            ctx.Container.Add(parts.RedSection);

            // Nearer the teams than the middle of their end, where the plate still has some body.
            float inset = Flipped(c) ? 10f : 0f, room = m.TimeWidth - 10f;
            ctx.Container.Add(At(ClockText(ctx, parts, 22), m.TimeLeft + inset, 6f, room, 30f));
            ctx.Container.Add(At(PeriodText(ctx, parts, 13), m.TimeLeft + inset, 37f, room, 18f));
        }

        private static void AddEnd(ScorebugBuildContext ctx, ScorebugParts parts, Color plate, float left, float width, bool leading)
        {
            if (width <= 0f) return;
            // A little under the block it runs up to, so the soft edge of one is behind the other.
            const float lap = 1f;
            var end = new ScorebugPoly(leading
                ? Corners(left, 0f, left + width + lap, 0f, left + width + lap, ctx.Metrics.Height, left, ctx.Metrics.Height)
                : Corners(left - lap, 0f, left + width, 0f, left + width, ctx.Metrics.Height, left - lap, ctx.Metrics.Height),
                plate);
            float rest = 1f - Mathf.Clamp01(ctx.Config.endFade / 100f);
            end.SetFade(leading ? rest : 1f, leading ? 1f : rest);
            ctx.Container.Add(end);
            parts.ExtraPeriodToned.Add(end);
        }

        private static VisualElement TeamBlock(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            var block = At(Box(TeamWidth, TeamHeight, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c)),
                blue ? m.BlueLeft : m.RedLeft, 0f, TeamWidth, TeamHeight);
            block.style.flexDirection = FlexDirection.Row;
            block.style.overflow = Overflow.Hidden;
            Border(block, c, TeamEdge(c, blue));
            MaybeGradient(block, c, blue);

            // The crest is a watermark behind the abbreviation: there is no room beside it.
            if (HasCrests(c))
            {
                float chip = m.LogoAreaWidth;
                var crest = At(CrestChip(ctx, parts, blue), 8f, (TeamHeight - chip) / 2f - c.borderWidth, chip, chip);
                Watermark(blue ? parts.BlueTeamLogo : parts.RedTeamLogo);
                block.Add(crest);
            }

            var abbr = AbbrText(ctx, parts, blue, 21);
            abbr.style.width = 60f;
            var score = ScoreText(ctx, parts, blue, 32);
            score.style.width = 44f;
            block.Add(abbr);
            block.Add(score);
            return block;
        }
    }
}
