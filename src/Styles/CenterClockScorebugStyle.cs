// CenterClockScorebugStyle.cs - the modern hockey-broadcast shape.
//
//   [ away logo | away score ][ period ][ home score | home logo ]
//                             [ clock  ]
//   [--------------- shots -----------------]
//
// Team colours fill the two outer chips, the clock column between them is the config's period-box
// dark, and a thin shots strip runs under the whole thing. The clock column's width is the TIME
// BOX WIDTH slider, which is what sets the bug's total width.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class CenterClockScorebugStyle : ScorebugStyle
    {
        private const float TeamWidth = 200f;
        private const float MainRowHeight = 44f;
        private const float ShotsStripHeight = 12f;
        private const float LogoChip = 44f;
        private const float Corner = 8f;

        public override string Id { get { return "center-clock"; } }
        public override string DisplayName { get { return "Center Clock"; } }

        public override string Description
        {
            get
            {
                return "Team-coloured chips either side of a dark centre column with the period "
                    + "above the clock, and a thin shots strip beneath. No league strip. 520 x 56.";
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
                    return false; // no league strip, no separate period box, abbreviations only
            }
        }

        /// <summary>Matches the blocks the banner covers.</summary>
        public override float OverlayCornerRadius { get { return 8f; } }

        /// <summary>The same 8px the style's own blocks are rounded to.</summary>
        public override float PopupCornerRadius { get { return 8f; } }

        public override float RecommendedScale { get { return 2.5f; } }
        public override float RecommendedTimeWidth { get { return 120f; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float time = Mathf.Max(0f, c.timeBoxWidth);

            var m = new ScorebugMetrics();
            m.BlueLeft = 0f;
            m.BlueWidth = TeamWidth;
            // No league strip. The zero-width slice sits where the centre column starts, so
            // nothing that reads the league area can land it somewhere misleading.
            m.LeagueLeft = TeamWidth;
            m.LeagueWidth = 0f;
            m.RedLeft = TeamWidth + time;
            m.RedWidth = TeamWidth;
            // Period and clock share one column, so both report it and ClockBlock comes out as
            // that column rather than as the sum of two boxes side by side.
            m.PeriodLeft = TeamWidth;
            m.PeriodWidth = time;
            m.TimeLeft = TeamWidth;
            m.TimeWidth = time;

            m.Width = TeamWidth * 2f + time;
            m.ContentHeight = MainRowHeight + ShotsStripHeight;
            m.Height = m.ContentHeight;
            m.PopupSlideTo = m.ContentHeight;
            TeamLogoArea(m, c, LogoChip, MainRowHeight);

            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.FlushStatPopups();
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        public override void ConfigureContainer(VisualElement container)
        {
            if (container == null) return;
            container.style.flexDirection = FlexDirection.Column;
            container.style.alignItems = Align.Stretch;
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            // The shots strip goes in first, so the main row paints over it. It reaches a corner
            // radius up behind the row, which puts grey rather than ice inside the row's rounded
            // bottom corners, and carries the same radius along its own bottom edge - the two
            // then read as one shape instead of a rounded bar with a square tray stuck under it.
            ctx.Container.Add(ShotsStrip(ctx, parts));

            var mainRow = new VisualElement();
            mainRow.style.flexDirection = FlexDirection.Row;
            mainRow.style.height = MainRowHeight;
            mainRow.style.flexShrink = 0f;
            mainRow.pickingMode = PickingMode.Ignore;
            ctx.Container.Add(mainRow);

            parts.BlueSection = TeamChip(ctx, parts, true);
            mainRow.Add(parts.BlueSection);
            mainRow.Add(ClockColumn(ctx, parts, m.TimeWidth));
            parts.RedSection = TeamChip(ctx, parts, false);
            mainRow.Add(parts.RedSection);
        }

        // One team's chip: the logo in a square at the outer end, the score filling the rest.
        private static VisualElement TeamChip(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            Color fill = Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c);
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var chip = Box(TeamWidth, MainRowHeight, fill);
            // Reversed rather than added in the opposite order on the red side, so that the crest
            // can be the FIRST child on both sides. Child order is paint order in UI Toolkit, and
            // the crest is no longer cropped to its own little chip - a crest bigger than the row
            // spills sideways and is cut by this block instead, the way classic's has always been
            // cut by the team section. Added last, as it was on red, that spill painted over the
            // abbreviation and the score on one side of the bug while sitting behind them on the
            // other. The row reverses; the gradient does not, because its strips are in a fill of
            // their own - see ScorebugStyle.Gradient.
            chip.style.flexDirection = blue ? FlexDirection.Row : FlexDirection.RowReverse;
            chip.style.justifyContent = Justify.FlexStart;
            chip.style.overflow = Overflow.Hidden; // clips the gradient strips to the rounded corner
            if (blue)
            {
                chip.style.borderTopLeftRadius = Corner;
                chip.style.borderBottomLeftRadius = Corner;
            }
            else
            {
                chip.style.borderTopRightRadius = Corner;
                chip.style.borderBottomRightRadius = Corner;
            }
            Border(chip, c, Hex(blue ? c.blueBorderColorHex : c.redBorderColorHex,
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f)));
            MaybeGradient(chip, TeamWidth, c, blue);

            var logoChip = CrestChip(ctx, parts, blue);

            var abbr = Text(Abbreviate(blue ? c.blueTeamName : c.redTeamName), 15, text, ctx.Font);
            abbr.style.marginLeft = 4;
            // With no crest the abbreviation is what sits in the chip's rounded outer end, and
            // the same 4 pixels that spaced it off a crest would put it into the corner.
            if (!HasCrests(c))
            {
                if (blue) abbr.style.marginLeft = 14;
                else abbr.style.marginRight = 14;
            }

            var score = Text("0", 28, text, ctx.Font);
            score.style.flexGrow = 1f;

            // The logo always sits at the bug's outer edge, so the two chips mirror each other -
            // which the row's direction does now, rather than this add order. One order for both
            // teams is what puts the crest first on both, and first is what paints behind.
            chip.Add(logoChip);
            chip.Add(abbr);
            chip.Add(score);

            if (blue)
            {

                parts.BlueNameLabel = abbr;
                parts.BlueScoreLabel = score;
            }
            else
            {

                parts.RedNameLabel = abbr;
                parts.RedScoreLabel = score;
            }
            return chip;
        }

        private static VisualElement ClockColumn(ScorebugBuildContext ctx, ScorebugParts parts, float width)
        {
            var c = ctx.Config;

            var column = Box(width, MainRowHeight,
                Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c));
            column.style.flexDirection = FlexDirection.Column;
            Border(column, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));

            var period = Text("1ST", 11, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            period.style.whiteSpace = WhiteSpace.Normal;
            period.style.maxWidth = Mathf.Max(10f, width - 6f);

            var clock = Text("5:00", 21, Hex(c.timeTextColorHex, Color.white), ctx.Font);

            column.Add(period);
            column.Add(clock);
            parts.PeriodBox = column;
            parts.PeriodLabel = period;
            parts.TimeLabel = clock;
            return column;
        }

        private static VisualElement ShotsStrip(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;

            // Absolute, and a corner radius taller than it looks: it starts that much above the
            // bottom of the main row so the row's rounded corners are cut out of grey, and the
            // padding puts the readout back in the part of it that shows. Absolute also keeps it
            // out of the container's column flow, so the row above still owns the whole height.
            var strip = new VisualElement();
            strip.style.position = Position.Absolute;
            strip.style.left = 0f;
            strip.style.right = 0f;
            strip.style.top = MainRowHeight - Corner;
            strip.style.height = ShotsStripHeight + Corner;
            strip.style.paddingTop = Corner;
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.flexShrink = 0f;
            strip.style.alignItems = Align.Center;
            strip.style.justifyContent = Justify.SpaceBetween;
            strip.style.paddingLeft = 8;
            strip.style.paddingRight = 8;
            strip.style.borderBottomLeftRadius = Corner;
            strip.style.borderBottomRightRadius = Corner;
            strip.style.backgroundColor = Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c);
            strip.pickingMode = PickingMode.Ignore;
            parts.TimeBox = strip;

            Color label = Hex(c.timeTextColorHex, Color.white);
            Color dim = new Color(label.r, label.g, label.b, 0.6f);

            var blueShots = Text("0", 9, label, ctx.Font, TextAnchor.MiddleLeft);
            var caption = Text("SHOTS", 8, dim, ctx.Font);
            var redShots = Text("0", 9, label, ctx.Font, TextAnchor.MiddleRight);

            strip.Add(blueShots);
            strip.Add(caption);
            strip.Add(redShots);

            parts.BlueShotLabel = blueShots;
            parts.RedShotLabel = redShots;
            return strip;
        }
    }
}
