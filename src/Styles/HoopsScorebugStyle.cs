// HoopsScorebugStyle.cs - the basketball slab.
//
//   [ AWY ][  2  ][  1  ][ HME ]
//   [------ 1ST   05:00 ------]
//
// Big centre scores with the abbreviations outside them, and a strip spanning the full width
// underneath carrying the period and the clock.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class HoopsScorebugStyle : ScorebugStyle
    {
        private const float AbbrWidth = 150f;
        private const float ScoreWidth = 130f;
        private const float MainRowHeight = 48f;
        private const float StripHeight = 22f;
        private const float LogoChip = 48f;

        public override string Id { get { return "hoops"; } }
        public override string DisplayName { get { return "Hoops Slab"; } }

        public override string Description
        {
            get
            {
                return "Basketball: large scores in the middle with team abbreviations outside "
                    + "them, and a period and clock strip across the full width underneath. "
                    + "560 x 70.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            switch (feature)
            {
                case ScorebugFeature.PeriodBoxWidth:
                case ScorebugFeature.TimeBoxWidth:
                case ScorebugFeature.TeamLogos:
                case ScorebugFeature.Gradients:
                case ScorebugFeature.Shots:
                case ScorebugFeature.SidePopups:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// One end of the slab each for the two stat popups: blue out the left, red out the right,
        /// which is the side each team's score is already on. The slab is the widest bug here and
        /// its ends are where the eye already goes for a team's numbers.
        ///
        /// The cards keep leaving the way they always have. The lineup and the three summaries are
        /// one card covering both teams, so there is no end that belongs to it - and at 560 wide
        /// this bug has the width those cards are laid out for, which is the reason to send a
        /// narrow bug's cards sideways in the first place.
        /// </summary>
        public override void ApplyPopupExits(ScorebugMetrics m, ScoreboardConfig c)
        {
            if (m == null || c == null || !c.popupsExitSide) return;

            // This style wants both ends of the slab at once - blue out one, red out the other -
            // so it needs room on both sides and takes neither when it cannot have both. A bug
            // dragged into a corner has screen on one side only; sending one popup out the end it
            // fits and dropping the other down the bar would read as a fault rather than a layout,
            // so both go back to leaving the way every other style's do.
            if (!ScorebugAnchorLayout.HasRoomLeft(c) || !ScorebugAnchorLayout.HasRoomRight(c)) return;

            m.BlueStatExit = ScorebugPopupExit.Left;
            m.RedStatExit = ScorebugPopupExit.Right;

            // Cut to the main row and lined up with its top, so each popup is the team's own
            // abbreviation block carrying on past the end of the slab. Centred on the whole bug -
            // the default for a sideways popup - would straddle the strip underneath, which
            // belongs to neither team, and leave the popup reading as a label for the clock.
            m.StatPopupHeight = MainRowHeight;
            m.BlueStatPopupTop = 0f;
            m.RedStatPopupTop = 0f;
        }

        public override string SidePopupsHint
        {
            get
            {
                return "Send the shot speed and save % out of the ends of the slab - blue left, "
                    + "red right - instead of down. The lineup and summary cards still slide "
                    + "down: they cover both teams, so neither end is theirs. Needs screen on "
                    + "both sides, so against either edge both popups go back to sliding down";
            }
        }

        /// <summary>
        /// The seam in the team's own border colour rather than the clock's.
        ///
        /// On this style a side popup comes out of a team's abbreviation block, and which end it
        /// is says which team: blue out the left, red out the right, the way ApplyPopupExits sent
        /// them. So the join is with that team's block and is drawn in that block's edge, which is
        /// the one place on the slab the two blocks are already separated by.
        /// </summary>
        public override void DressSidePopup(VisualElement popup, ScoreboardConfig c, ScorebugPopupExit exit)
        {
            if (popup == null) return;

            bool blue = exit == ScorebugPopupExit.Left;
            Color seam = Faded(Hex(blue ? (c != null ? c.blueBorderColorHex : null)
                                        : (c != null ? c.redBorderColorHex : null),
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f)), c);

            // 2px, the same as the slab's own borders, so the popup is edged like the block it
            // came out of rather than hairlined like a dropdown.
            popup.Add(PopupSeam(exit == ScorebugPopupExit.Right, 2f, seam));
        }

        /// <summary>Square: the slab has no rounded edge anywhere.</summary>
        public override float PopupCornerRadius { get { return 0f; } }

        public override float RecommendedScale { get { return 2.2f; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float period = Mathf.Max(0f, c.periodBoxWidth);
            float time = Mathf.Max(0f, c.timeBoxWidth);

            var m = new ScorebugMetrics();
            // Each team owns its abbreviation block and its score block together, which puts the
            // division at the middle of the bug and lands the stat popups under the two scores.
            m.BlueLeft = 0f;
            m.BlueWidth = AbbrWidth + ScoreWidth;
            m.LeagueLeft = m.BlueWidth;
            m.LeagueWidth = 0f;
            m.RedLeft = m.BlueWidth;
            m.RedWidth = AbbrWidth + ScoreWidth;
            m.Width = m.RedRight;

            // Period and clock sit together, centred on the strip below.
            float clockBlock = period + time;
            m.PeriodLeft = (m.Width - clockBlock) / 2f;
            m.PeriodWidth = period;
            m.TimeLeft = m.PeriodLeft + period;
            m.TimeWidth = time;

            m.ContentHeight = MainRowHeight + StripHeight;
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

            var mainRow = new VisualElement();
            mainRow.style.flexDirection = FlexDirection.Row;
            mainRow.style.height = MainRowHeight;
            mainRow.style.flexShrink = 0f;
            mainRow.pickingMode = PickingMode.Ignore;
            ctx.Container.Add(mainRow);

            Color scorePlate = Faded(Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)), c);

            parts.BlueSection = AbbrBlock(ctx, parts, true);
            mainRow.Add(parts.BlueSection);
            parts.BlueScoreLabel = ScoreBlock(mainRow, ctx, scorePlate, ctx.BlueTextColor);
            parts.RedScoreLabel = ScoreBlock(mainRow, ctx, scorePlate, ctx.RedTextColor);
            // Two plates in the period block's colour, so neither fits the single PeriodBox slot.
            parts.ExtraPeriodToned.Add(parts.BlueScoreLabel.parent);
            parts.ExtraPeriodToned.Add(parts.RedScoreLabel.parent);
            parts.RedSection = AbbrBlock(ctx, parts, false);
            mainRow.Add(parts.RedSection);

            // The strip: period then clock, centred, with a shots count at each end. Its width is
            // set rather than left to the container's stretch, so it lines up with the row above
            // it exactly however the blocks there round.
            var strip = new VisualElement();
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.width = m.Width;
            strip.style.height = StripHeight;
            strip.style.flexShrink = 0f;
            strip.style.alignItems = Align.Center;
            strip.style.justifyContent = Justify.Center;
            strip.style.backgroundColor = Faded(Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c);
            strip.pickingMode = PickingMode.Ignore;
            Border(strip, c, Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));
            ctx.Container.Add(strip);
            parts.TimeBox = strip;

            var period = Text("1ST", 12, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            period.style.width = m.PeriodWidth;
            period.style.whiteSpace = WhiteSpace.Normal;
            var time = Text("5:00", 16, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            time.style.width = m.TimeWidth;
            strip.Add(period);
            strip.Add(time);

            // Shots at the two ends, each under its own team. Absolute, so they cannot shift the
            // clock off the centre of the strip however many digits they grow to.
            parts.BlueShotLabel = StripShots(strip, ctx, ctx.BlueTextColor, true);
            parts.RedShotLabel = StripShots(strip, ctx, ctx.RedTextColor, false);

            parts.PeriodLabel = period;
            parts.TimeLabel = time;
        }

        private static VisualElement AbbrBlock(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var c = ctx.Config;
            Color text = blue ? ctx.BlueTextColor : ctx.RedTextColor;

            var block = Box(AbbrWidth, MainRowHeight, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c));
            block.style.overflow = Overflow.Hidden;
            Border(block, c, Hex(blue ? c.blueBorderColorHex : c.redBorderColorHex,
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f)));
            MaybeGradient(block, AbbrWidth, c, blue);

            // The logo sits behind the abbreviation, centred in the block, as a watermark.
            var logoChip = new VisualElement();
            logoChip.name = LogoChipName;
            logoChip.style.position = Position.Absolute;
            float chip = ctx.Metrics.LogoAreaWidth;
            logoChip.style.left = (AbbrWidth - chip) / 2f;
            logoChip.style.top = (MainRowHeight - ctx.Metrics.LogoAreaHeight) / 2f;
            logoChip.style.width = chip;
            logoChip.style.height = ctx.Metrics.LogoAreaHeight;
            logoChip.pickingMode = PickingMode.Ignore;
            var logo = TeamLogo(blue ? ctx.BlueLogo : ctx.RedLogo, ctx.Metrics, c, blue);
            logoChip.Add(logo);
            block.Add(logoChip);

            var abbr = Text(Abbreviate(blue ? c.blueTeamName : c.redTeamName), 24, text, ctx.Font);
            abbr.style.position = Position.Relative;
            block.Add(abbr);

            if (blue)
            {
                parts.BlueTeamLogo = logo;
                parts.BlueNameLabel = abbr;
            }
            else
            {
                parts.RedTeamLogo = logo;
                parts.RedNameLabel = abbr;
            }
            return block;
        }

        /// <summary>
        /// A "SOG 12" readout pinned to one end of the clock strip, under its own team.
        /// </summary>
        private static Label StripShots(VisualElement strip, ScorebugBuildContext ctx, Color text, bool blue)
        {
            var holder = new VisualElement();
            holder.style.position = Position.Absolute;
            holder.style.top = 0;
            holder.style.bottom = 0;
            if (blue) holder.style.left = 10; else holder.style.right = 10;
            holder.style.flexDirection = FlexDirection.Row;
            holder.style.alignItems = Align.Center;
            holder.pickingMode = PickingMode.Ignore;
            strip.Add(holder);

            var caption = Text("SOG", 8, new Color(text.r, text.g, text.b, 0.6f), ctx.Font);
            var count = Text("0", 12, text, ctx.Font);

            // Caption outside, count inside, so both readouts mirror about the clock. The gap
            // goes on whichever side the caption actually sits, or the mirrored one reads "0SOG".
            if (blue) { caption.style.marginRight = 4; holder.Add(caption); holder.Add(count); }
            else { caption.style.marginLeft = 4; holder.Add(count); holder.Add(caption); }
            return count;
        }

        private static Label ScoreBlock(VisualElement row, ScorebugBuildContext ctx, Color plate, Color text)
        {
            var box = Box(ScoreWidth, MainRowHeight, plate);
            var score = Text("0", 36, text, ctx.Font);
            box.Add(score);
            row.Add(box);
            return score;
        }
    }
}
