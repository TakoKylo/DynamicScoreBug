// PillScorebugStyle.cs - one capsule, fully rounded.
//
//   ( [AWY] 2 - 1 [HME] | 1ST 05:00 )
//
// Radius is half the height, so the ends are true semicircles. UI Toolkit has no box-shadow, so
// the drop shadow is a second capsule offset behind the first.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class PillScorebugStyle : ScorebugStyle
    {
        private const float Height = 44f;
        private const float ChipWidth = 120f;
        private const float ScoreWidth = 80f;
        private const float LogoChip = 32f;
        private const float ShadowOffset = 3f;

        public override string Id { get { return "pill"; } }
        public override string DisplayName { get { return "Pill"; } }

        public override string Description
        {
            get
            {
                return "A single rounded capsule: team chip, score - score, team chip, then the "
                    + "clock, with a drop shadow. No league strip or shots. 440 x 44.";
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
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Rounded like the capsule the popup slides out from behind.</summary>
        /// <summary>The banner covers the whole capsule, so it takes the capsule's own full round.</summary>
        public override float OverlayCornerRadius { get { return Height / 2f; } }

        public override float PopupCornerRadius { get { return 12f; } }

        public override float RecommendedScale { get { return 2.4f; } }
        public override float RecommendedTimeWidth { get { return 120f; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float time = Mathf.Max(0f, c.timeBoxWidth);

            var m = new ScorebugMetrics();
            m.BlueLeft = 0f;
            m.BlueWidth = ChipWidth + ScoreWidth / 2f;
            m.RedLeft = m.BlueWidth;
            m.RedWidth = ChipWidth + ScoreWidth / 2f;
            m.LeagueLeft = m.BlueWidth;
            m.LeagueWidth = 0f;
            // The period reads small inside the clock block, so both report that block.
            m.PeriodLeft = m.RedRight;
            m.PeriodWidth = time;
            m.TimeLeft = m.RedRight;
            m.TimeWidth = time;

            m.Width = m.TimeLeft + time;
            m.ContentHeight = Height;
            // The shadow hangs below the capsule, so the container has to be tall enough for it.
            m.Height = Height + ShadowOffset;
            // Popups leave the capsule's own edge, not the shadow's. Sliding to the full height
            // started them three pixels clear of the capsule with a band of shadow between, so
            // the card read as a separate thing floating under the bug; they paint over the
            // shadow instead - see ScorebugParts.PopupsInFrontOf.
            m.PopupSlideTo = Height;
            TeamLogoArea(m, c, LogoChip, Height);

            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.FlushStatPopups();
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            float radius = Height / 2f;

            // Drop shadow: the same capsule in black, offset down and right, drawn first so it
            // paints behind. Absolute, so it does not take part in the row's layout.
            var shadow = new VisualElement();
            shadow.style.position = Position.Absolute;
            shadow.style.left = ShadowOffset;
            shadow.style.top = ShadowOffset;
            shadow.style.width = m.Width;
            shadow.style.height = Height;
            shadow.style.backgroundColor = new Color(0f, 0f, 0f, 0.45f * (c != null ? c.scoreboardOpacity : 1f));
            shadow.pickingMode = PickingMode.Ignore;
            Round(shadow, radius);
            ctx.Container.Add(shadow);
            // Popups slide out in front of the shadow, not behind it: through it they came out
            // of a grey band three pixels clear of the capsule instead of off its edge.
            parts.PopupsInFrontOf = shadow;

            // The capsule itself, clipping its children to the rounded ends.
            var pill = new VisualElement();
            pill.style.position = Position.Absolute;
            pill.style.left = 0;
            pill.style.top = 0;
            pill.style.width = m.Width;
            pill.style.height = Height;
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.overflow = Overflow.Hidden;
            pill.style.backgroundColor = Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c);
            pill.pickingMode = PickingMode.Ignore;
            Round(pill, radius);
            ctx.Container.Add(pill);

            parts.BlueSection = TeamChip(ctx, parts, true, radius);
            pill.Add(parts.BlueSection);

            // The two scores and the dash between them, over the capsule's own dark fill.
            var scores = Box(ScoreWidth, Height, Color.clear);
            scores.style.flexDirection = FlexDirection.Row;
            var blueScore = Text("0", 24, ctx.BlueTextColor, ctx.Font);
            blueScore.style.flexGrow = 1f;
            var dash = Text("-", 18, new Color(1f, 1f, 1f, 0.5f), ctx.Font);
            var redScore = Text("0", 24, ctx.RedTextColor, ctx.Font);
            redScore.style.flexGrow = 1f;
            scores.Add(blueScore);
            scores.Add(dash);
            scores.Add(redScore);
            pill.Add(scores);
            parts.BlueScoreLabel = blueScore;
            parts.RedScoreLabel = redScore;

            parts.RedSection = TeamChip(ctx, parts, false, radius);
            pill.Add(parts.RedSection);

            // Clock block at the trailing end: the period small above the clock.
            var clock = Box(m.TimeWidth, Height,
                Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            clock.style.flexDirection = FlexDirection.Column;
            var period = Text("1ST", 10, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            period.style.whiteSpace = WhiteSpace.Normal;
            period.style.maxWidth = Mathf.Max(10f, m.TimeWidth - 6f);
            var time = Text("5:00", 20, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            clock.Add(period);
            clock.Add(time);
            pill.Add(clock);

            // The capsule's trailing round belongs to whatever is actually last in the row. The
            // red chip used to take it unconditionally, which cut a rounded notch into the middle
            // of the capsule and left the clock sitting past it looking like a separate box.
            // With TIME BOX WIDTH at zero there is no clock, so the chip is last after all.
            var trailing = m.TimeWidth > 0f ? clock : parts.RedSection;
            trailing.style.borderTopRightRadius = radius;
            trailing.style.borderBottomRightRadius = radius;

            parts.PeriodBox = pill;
            parts.TimeBox = clock;
            parts.PeriodLabel = period;
            parts.TimeLabel = time;
        }

        private static VisualElement TeamChip(ScorebugBuildContext ctx, ScorebugParts parts, bool blue, float radius)
        {
            var c = ctx.Config;
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var chip = Box(ChipWidth, Height, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c));
            // Reversed rather than added in the opposite order on the red side, so the crest can
            // be the first child on both - child order is paint order, and a crest bigger than the
            // row now spills sideways and is cut by this capsule rather than by its own chip. See
            // the same note in CenterClockScorebugStyle.
            chip.style.flexDirection = blue ? FlexDirection.Row : FlexDirection.RowReverse;
            chip.style.overflow = Overflow.Hidden;
            chip.style.paddingLeft = 6;
            chip.style.paddingRight = 6;
            // The leading chip carries the capsule's leading round; its inner edge runs square
            // into the score block. The trailing round is applied by Build, to whichever element
            // ends up last in the row.
            if (blue) { chip.style.borderTopLeftRadius = radius; chip.style.borderBottomLeftRadius = radius; }
            MaybeGradient(chip, ChipWidth, c, blue);

            var logoChip = Box(ctx.Metrics.LogoAreaWidth, ctx.Metrics.LogoAreaHeight, Color.clear);
            logoChip.name = LogoChipName;
            var logo = TeamLogo(blue ? ctx.BlueLogo : ctx.RedLogo, ctx.Metrics, c, blue);
            logoChip.Add(logo);

            var abbr = Text(Abbreviate(blue ? c.blueTeamName : c.redTeamName), 16, text, ctx.Font);
            abbr.style.flexGrow = 1f;

            Label shotLabel;
            var shots = ShotsChip(text, ctx.Font, out shotLabel, 10, 6);

            // The shots sit on the inner side of the chip, nearest the scores, so the crest and
            // the abbreviation keep the capsule's outer end to themselves - which the row's
            // direction gives now, rather than this add order.
            chip.Add(logoChip);
            chip.Add(abbr);
            chip.Add(shots);

            if (blue)
            {
                parts.BlueTeamLogo = logo;
                parts.BlueNameLabel = abbr;
                parts.BlueShotLabel = shotLabel;
            }
            else
            {
                parts.RedTeamLogo = logo;
                parts.RedNameLabel = abbr;
                parts.RedShotLabel = shotLabel;
            }
            return chip;
        }
    }
}
