// ClassicScorebugStyle.cs - the layout the mod has always drawn, and the default.
//
// Left to right: blue team, league logo strip, red team, period box, time box. The element tree
// and every number in it is the one CustomBroadcastScoreboard.UICreation built before styles
// existed, moved here unchanged - a user who upgrades and never opens the STYLES tab must not be
// able to tell this change happened, so nothing in this file may be "tidied" into something that
// renders a pixel differently.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class ClassicScorebugStyle : ScorebugStyle
    {
        public override string Id { get { return "classic"; } }
        public override string DisplayName { get { return "Classic Bar"; } }

        public override string Description
        {
            get
            {
                return "The original scorebug: one bar, full team names, SHOTS columns, league "
                    + "logo between the teams, period and clock on the right. 780 x 41.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            // The only style with every part. Side popups are not a part: a 41-pixel bar has no
            // side to send one out of, and saying otherwise left that switch live and inert here.
            return feature != ScorebugFeature.SidePopups;
        }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();

            // A hand-edited pack can carry a negative width; the sliders cannot. Clamping at zero
            // keeps the running totals monotonic so no section can start left of the one before.
            float league = LeagueStripWidth(c);
            float period = Mathf.Max(0f, c.periodBoxWidth);
            float time = Mathf.Max(0f, c.timeBoxWidth);

            // Flipped, the clock block leads and the teams follow it, still blue then red. The
            // clock box takes the outer end either way, the mirror of where it has always been.
            bool flipped = Flipped(c);

            var m = new ScorebugMetrics();

            m.BlueLeft = flipped ? time + period : 0f;
            m.BlueWidth = ScorebugMetrics.TeamSectionWidth;
            m.LeagueLeft = m.BlueRight;
            m.LeagueWidth = league;
            m.RedLeft = m.LeagueLeft + league;
            m.RedWidth = ScorebugMetrics.TeamSectionWidth;
            m.PeriodLeft = flipped ? time : m.RedRight;
            m.PeriodWidth = period;
            m.TimeLeft = flipped ? 0f : m.PeriodRight;
            m.TimeWidth = time;

            // Sum of the section widths, not a constant 780. With a constant, widening the league
            // strip or the clock boxes past that total made the team sections shrink to fit (they
            // have the default flex-shrink), so the sections no longer lined up with the popups
            // placed under them. At the shipped widths this is still exactly 780.
            m.Width = flipped ? m.RedRight : m.TimeLeft + time;
            m.ContentHeight = ScorebugMetrics.SectionHeight;
            m.Height = ScorebugMetrics.SectionHeight + ScorebugMetrics.ContainerPadding;
            m.PopupSlideTo = ScorebugMetrics.SectionHeight;
            // The whole team section is the logo's room: a crest is centred across the 280 and
            // the offsets nudge it from there, the same reading every other style uses. Not a
            // ceiling though - a 100 x 100 logo standing taller than the 40px bar and cut by its
            // edge is how this bar has always looked.
            m.LogoAreaWidth = ScorebugMetrics.TeamSectionWidth;
            m.LogoAreaHeight = ScorebugMetrics.SectionHeight;
            // 50 on the slider is a 100-pixel crest here. The slider reads the same on every
            // style, and 50 is right for a crest chip half the height of this bar; on a 280 x 40
            // section it would be a stamp in the middle of an empty bar. 100 is the size this
            // layout has always drawn.
            m.TeamLogoScale = 2f;

            // UNCLIPPED LOGOS, on the bar it matters most on. This style builds its metrics by
            // hand rather than through TeamLogoArea - it has no crest chip and no ceiling to
            // measure - and the two proud flags were simply never set here, so the toggle did
            // nothing whatsoever on the DEFAULT style: the team sections are Overflow.Hidden and
            // every crest taller than the 40-pixel bar stayed cut by it however the switch was
            // set.
            //
            // Size does not lift a crest here, only the switch does - which is now the rule on
            // every style, see ScorebugStyle.TeamLogoArea. A 100 x 100 crest cut by a 40-pixel
            // section is what this bar has always drawn and what the shipped settings still draw.
            // LogoRoom stays zero to say "no room measured", which is what picks this style's
            // wording for the note under the LOGO SIZE sliders.
            bool unclipped = c.unclippedLogos;
            m.BlueLogoStandsProud = unclipped;
            m.RedLogoStandsProud = unclipped;

            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.LineupReadableWidth = 0f; // 780 is already wider than any popup needs
            m.FlushStatPopups();
            m.LineupColumnsFromSections();

            return m;
        }

        /// <summary>
        /// The row rather than the container, which is a pixel taller and leaves half of it above
        /// and half below - see ScorebugMetrics.ContainerPadding.
        /// </summary>
        public override void Silhouette(ScorebugMetrics m, ScoreboardConfig c, System.Collections.Generic.List<Rect> into)
        {
            if (m == null || into == null) return;
            into.Add(new Rect(0f, (m.Height - m.ContentHeight) / 2f, m.Width, m.ContentHeight));
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            bool flipped = Flipped(ctx.Config);
            if (flipped) BuildTimeSection(ctx, parts, true);
            BuildBlueSection(ctx, parts);
            if (ShowsLeagueLogo(ctx.Config)) BuildLeagueLogoSection(ctx, parts);
            BuildRedSection(ctx, parts);
            if (!flipped) BuildTimeSection(ctx, parts, false);
        }

        private static void BuildBlueSection(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            Color blueTextColor = ctx.BlueTextColor;

            var blueSection = new VisualElement();
            blueSection.style.width = m.BlueWidth;
            blueSection.style.height = ScorebugMetrics.SectionHeight;
            // Apply global opacity to background color
            Color blueColorWithOpacity = ctx.BlueTeamColor;
            blueColorWithOpacity.a = c.scoreboardOpacity;
            blueSection.style.backgroundColor = blueColorWithOpacity;
            blueSection.style.flexDirection = FlexDirection.Row;
            blueSection.style.alignItems = Align.Center;
            blueSection.style.position = Position.Relative; // Allow absolute positioned children
            blueSection.style.overflow = Overflow.Hidden; // Clip logos at edges
            blueSection.style.justifyContent = Justify.SpaceBetween;
            blueSection.style.paddingLeft = 10;
            blueSection.style.paddingRight = 10;
            blueSection.pickingMode = PickingMode.Ignore;
            // Add border with opacity
            Color blueBorderColor = Hex(c.blueBorderColorHex, new Color(0.12f, 0.23f, 0.54f, 1f));
            blueBorderColor.a = c.scoreboardOpacity;
            blueSection.style.borderTopWidth = c.borderWidth;
            blueSection.style.borderBottomWidth = c.borderWidth;
            blueSection.style.borderLeftWidth = c.borderWidth;
            blueSection.style.borderTopColor = blueBorderColor;
            blueSection.style.borderBottomColor = blueBorderColor;
            blueSection.style.borderLeftColor = blueBorderColor;

            // Add gradient overlay for blue section (if enabled)
            if (c.enableGradients)
            {
                Gradient(blueSection, m.BlueWidth,
                    Hex(c.blueGradientLeftColorHex, new Color(0.15f, 0.35f, 0.75f)),
                    Hex(c.blueGradientRightColorHex, new Color(0.12f, 0.23f, 0.54f)), c);
            }

            // Blue team logo
            AddTeamLogo(blueSection, ctx, parts, true);

            // Team name container
            VisualElement blueNameContainer = new VisualElement();
            blueNameContainer.style.flexDirection = FlexDirection.Column;
            blueNameContainer.style.position = Position.Relative;
            blueNameContainer.style.justifyContent = Justify.Center;
            blueNameContainer.style.flexGrow = 1f;

            var blueNameLabel = new Label(c.blueTeamName);
            blueNameLabel.style.fontSize = 20;
            blueNameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueNameLabel.style.color = blueTextColor;
            ScorebugFont.ApplyTo(blueNameLabel, ctx.Font);
            blueNameLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            blueNameLabel.style.position = Position.Relative;
            blueNameLabel.style.paddingLeft = 4;
            blueNameContainer.Add(blueNameLabel);
            blueSection.Add(blueNameContainer);

            // Score container
            VisualElement blueScoreContainer = new VisualElement();
            blueScoreContainer.style.justifyContent = Justify.Center;
            blueScoreContainer.style.alignItems = Align.Center;
            blueScoreContainer.style.flexDirection = FlexDirection.Row;
            blueScoreContainer.style.position = Position.Relative;

            var blueScoreLabel = new Label("0");
            blueScoreLabel.style.fontSize = 32;
            blueScoreLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueScoreLabel.style.color = blueTextColor;
            ScorebugFont.ApplyTo(blueScoreLabel, ctx.Font);
            blueScoreLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            blueScoreLabel.style.paddingLeft = 10;
            blueScoreLabel.style.paddingRight = 10;
            blueScoreContainer.Add(blueScoreLabel);
            blueSection.Add(blueScoreContainer);

            // Shot container
            VisualElement blueShotContainer = new VisualElement();
            blueShotContainer.style.justifyContent = Justify.Center;
            blueShotContainer.style.alignItems = Align.Center;
            blueShotContainer.style.flexDirection = FlexDirection.Column;
            blueShotContainer.style.paddingRight = 4;

            var blueShotLabel = new Label("0");
            blueShotLabel.style.fontSize = 18;
            blueShotLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueShotLabel.style.color = blueTextColor;
            ScorebugFont.ApplyTo(blueShotLabel, ctx.Font);
            blueShotLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            blueShotContainer.Add(blueShotLabel);

            Label blueShotsTextLabel = new Label("SHOTS");
            blueShotsTextLabel.style.fontSize = 10;
            blueShotsTextLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueShotsTextLabel.style.color = new Color(blueTextColor.r, blueTextColor.g, blueTextColor.b, 0.6f);
            ScorebugFont.ApplyTo(blueShotsTextLabel, ctx.Font);
            blueShotsTextLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            blueShotContainer.Add(blueShotsTextLabel);

            blueSection.Add(blueShotContainer);
            ctx.Container.Add(blueSection);

            parts.BlueSection = blueSection;

            parts.BlueNameLabel = blueNameLabel;
            parts.BlueScoreLabel = blueScoreLabel;
            parts.BlueShotLabel = blueShotLabel;
        }

        private static void BuildRedSection(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;
            Color redTextColor = ctx.RedTextColor;

            var redSection = new VisualElement();
            redSection.style.width = m.RedWidth;
            redSection.style.height = ScorebugMetrics.SectionHeight;
            // Apply global opacity to background color
            Color redColorWithOpacity = ctx.RedTeamColor;
            redColorWithOpacity.a = c.scoreboardOpacity;
            redSection.style.backgroundColor = redColorWithOpacity;
            redSection.style.flexDirection = FlexDirection.Row;
            redSection.style.alignItems = Align.Center;
            redSection.style.position = Position.Relative;
            redSection.style.overflow = Overflow.Hidden;
            redSection.style.justifyContent = Justify.SpaceBetween;
            redSection.style.paddingLeft = 10;
            redSection.style.paddingRight = 10;
            redSection.pickingMode = PickingMode.Ignore;
            // Add border with opacity
            Color redBorderColor = Hex(c.redBorderColorHex, new Color(0.60f, 0.11f, 0.11f, 1f));
            redBorderColor.a = c.scoreboardOpacity;
            redSection.style.borderTopWidth = c.borderWidth;
            redSection.style.borderBottomWidth = c.borderWidth;
            redSection.style.borderRightWidth = c.borderWidth;
            redSection.style.borderTopColor = redBorderColor;
            redSection.style.borderBottomColor = redBorderColor;
            redSection.style.borderRightColor = redBorderColor;

            // Add gradient overlay for red section (if enabled)
            if (c.enableGradients)
            {
                Gradient(redSection, m.RedWidth,
                    Hex(c.redGradientLeftColorHex, new Color(0.85f, 0.15f, 0.15f)),
                    Hex(c.redGradientRightColorHex, new Color(0.6f, 0.11f, 0.11f)), c);
            }

            // Red team logo
            AddTeamLogo(redSection, ctx, parts, false);

            // Team name container
            VisualElement redNameContainer = new VisualElement();
            redNameContainer.style.flexDirection = FlexDirection.Column;
            redNameContainer.style.position = Position.Relative;
            redNameContainer.style.justifyContent = Justify.Center;
            redNameContainer.style.flexGrow = 1f;

            var redNameLabel = new Label(c.redTeamName);
            redNameLabel.style.fontSize = 20;
            redNameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            redNameLabel.style.color = redTextColor;
            ScorebugFont.ApplyTo(redNameLabel, ctx.Font);
            redNameLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            redNameLabel.style.position = Position.Relative;
            redNameLabel.style.paddingLeft = 4;
            redNameContainer.Add(redNameLabel);
            redSection.Add(redNameContainer);

            // Score container
            VisualElement redScoreContainer = new VisualElement();
            redScoreContainer.style.justifyContent = Justify.Center;
            redScoreContainer.style.alignItems = Align.Center;
            redScoreContainer.style.flexDirection = FlexDirection.Row;
            redScoreContainer.style.position = Position.Relative;

            var redScoreLabel = new Label("0");
            redScoreLabel.style.fontSize = 32;
            redScoreLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            redScoreLabel.style.color = redTextColor;
            ScorebugFont.ApplyTo(redScoreLabel, ctx.Font);
            redScoreLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            redScoreLabel.style.paddingLeft = 10;
            redScoreLabel.style.paddingRight = 10;
            redScoreContainer.Add(redScoreLabel);
            redSection.Add(redScoreContainer);

            // Shot container
            VisualElement redShotContainer = new VisualElement();
            redShotContainer.style.justifyContent = Justify.Center;
            redShotContainer.style.alignItems = Align.Center;
            redShotContainer.style.flexDirection = FlexDirection.Column;
            redShotContainer.style.paddingRight = 4;

            var redShotLabel = new Label("0");
            redShotLabel.style.fontSize = 18;
            redShotLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            redShotLabel.style.color = redTextColor;
            ScorebugFont.ApplyTo(redShotLabel, ctx.Font);
            redShotLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            redShotContainer.Add(redShotLabel);

            Label redShotsTextLabel = new Label("SHOTS");
            redShotsTextLabel.style.fontSize = 10;
            redShotsTextLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            redShotsTextLabel.style.color = new Color(redTextColor.r, redTextColor.g, redTextColor.b, 0.6f);
            ScorebugFont.ApplyTo(redShotsTextLabel, ctx.Font);
            redShotsTextLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            redShotContainer.Add(redShotsTextLabel);

            redSection.Add(redShotContainer);
            ctx.Container.Add(redSection);

            parts.RedSection = redSection;

            parts.RedNameLabel = redNameLabel;
            parts.RedScoreLabel = redScoreLabel;
            parts.RedShotLabel = redShotLabel;
        }

        private static void BuildLeagueLogoSection(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;

            var leagueLogoSection = new VisualElement();
            leagueLogoSection.style.width = ctx.Metrics.LeagueWidth;
            leagueLogoSection.style.height = ScorebugMetrics.SectionHeight;
            // Apply opacity to league logo section
            Color leagueLogoColor = Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f));
            leagueLogoColor.a = c.scoreboardOpacity;
            leagueLogoSection.style.backgroundColor = leagueLogoColor;
            leagueLogoSection.style.borderTopWidth = c.borderWidth;
            leagueLogoSection.style.borderBottomWidth = c.borderWidth;
            Color leagueBorderColor = Hex(c.leagueLogoSectionBorderColorHex, new Color(0.1f, 0.1f, 0.1f, 1f));
            leagueBorderColor.a = c.scoreboardOpacity;
            leagueLogoSection.style.borderTopColor = leagueBorderColor;
            leagueLogoSection.style.borderBottomColor = leagueBorderColor;
            leagueLogoSection.style.overflow = Overflow.Visible;
            leagueLogoSection.style.position = Position.Relative;
            leagueLogoSection.style.unityOverflowClipBox = OverflowClipBox.ContentBox;
            leagueLogoSection.pickingMode = PickingMode.Ignore;

            ctx.Container.Add(leagueLogoSection);
            parts.LeagueLogoSection = leagueLogoSection;
        }

        private static void BuildTimeSection(ScorebugBuildContext ctx, ScorebugParts parts, bool flipped)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            VisualElement timeSection = new VisualElement();
            // Width is exactly the sum of its children (period box + time box) so the section
            // cannot shrink them, and the scorebug's visual width stays equal to the container's.
            // Otherwise popups end up overhanging.
            timeSection.style.width = m.ClockBlockWidth;
            timeSection.style.height = ScorebugMetrics.SectionHeight;
            // Clock outermost at whichever end this is, period between it and the teams.
            timeSection.style.flexDirection = flipped ? FlexDirection.RowReverse : FlexDirection.Row;
            timeSection.style.flexGrow = 0f;
            timeSection.style.flexShrink = 0f;
            timeSection.pickingMode = PickingMode.Ignore;

            // Black box for period
            VisualElement periodBox = new VisualElement();
            periodBox.style.width = m.PeriodWidth;
            periodBox.style.height = ScorebugMetrics.SectionHeight;
            Color periodBoxColor = Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f));
            periodBoxColor.a = c.scoreboardOpacity;
            periodBox.style.backgroundColor = periodBoxColor;
            periodBox.style.alignItems = Align.Center;
            periodBox.style.justifyContent = Justify.Center;
            periodBox.style.borderTopWidth = c.borderWidth;
            periodBox.style.borderBottomWidth = c.borderWidth;
            Color periodBorderColor = Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f));
            periodBorderColor.a = c.scoreboardOpacity;
            periodBox.style.borderTopColor = periodBorderColor;
            periodBox.style.borderBottomColor = periodBorderColor;
            periodBox.pickingMode = PickingMode.Ignore;

            var periodLabel = new Label("1ST");
            periodLabel.style.fontSize = 14;
            periodLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            periodLabel.style.color = Hex(c.periodTextColorHex, Color.white);
            periodLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            ScorebugFont.ApplyTo(periodLabel, ctx.Font);
            periodLabel.style.width = new StyleLength(new Length(100, LengthUnit.Percent));
            periodLabel.style.maxWidth = m.PeriodWidth - 6;
            periodLabel.style.whiteSpace = WhiteSpace.Normal;
            periodLabel.style.flexShrink = 1;
            periodBox.Add(periodLabel);

            timeSection.Add(periodBox);

            // Grey box for time
            VisualElement timeBox = new VisualElement();
            timeBox.style.width = m.TimeWidth;
            timeBox.style.height = ScorebugMetrics.SectionHeight;
            Color timeBoxColor = Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f));
            timeBoxColor.a = c.scoreboardOpacity;
            timeBox.style.backgroundColor = timeBoxColor;
            timeBox.style.alignItems = Align.Center;
            timeBox.style.justifyContent = Justify.Center;
            timeBox.style.borderTopWidth = c.borderWidth;
            timeBox.style.borderBottomWidth = c.borderWidth;
            // The bug's outer edge, which is the only side of these two boxes that carries one.
            if (flipped) timeBox.style.borderLeftWidth = c.borderWidth;
            else timeBox.style.borderRightWidth = c.borderWidth;
            Color timeBorderColor = Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f));
            timeBorderColor.a = c.scoreboardOpacity;
            timeBox.style.borderTopColor = timeBorderColor;
            timeBox.style.borderBottomColor = timeBorderColor;
            timeBox.style.borderLeftColor = timeBorderColor;
            timeBox.style.borderRightColor = timeBorderColor;
            timeBox.pickingMode = PickingMode.Ignore;

            var timeLabel = new Label("5:00");
            timeLabel.style.fontSize = 24;
            timeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            timeLabel.style.color = Hex(c.timeTextColorHex, Color.white);
            timeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            ScorebugFont.ApplyTo(timeLabel, ctx.Font);
            timeBox.Add(timeLabel);

            timeSection.Add(timeBox);
            ctx.Container.Add(timeSection);

            parts.PeriodLabel = periodLabel;
            parts.TimeLabel = timeLabel;
            parts.PeriodBox = periodBox;
            parts.TimeBox = timeBox;
        }
    }
}
