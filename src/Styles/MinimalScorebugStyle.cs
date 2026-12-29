// MinimalScorebugStyle.cs - text on a translucent plate, for streamers who want almost nothing
// on screen.
//
//   AWY 2 - 1 HME      SOG 12-9  1ST 05:00
//
// No logos, no gradients, no league strip. Shots are there, written the compact broadcast way
// ("SOG 12-9"), because every style carries them. The team colours tint the abbreviations and
// scores, since there is no fill for them to sit on.

using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public sealed class MinimalScorebugStyle : ScorebugStyle
    {
        private const float Height = 26f;
        private const float TeamWidth = 90f;

        /// <summary>As wide as a team's text can be and leave the line room for everything else.</summary>
        private const float AbbrRoom = 48f;

        /// <summary>The plate is half-transparent before the opacity slider is applied: "minimal"
        /// is the point of the style, so it never reads as a solid block.</summary>
        private const float PlateAlpha = 0.55f;

        public override string Id { get { return "minimal"; } }
        public override string DisplayName { get { return "Minimal Line"; } }

        public override string Description
        {
            get
            {
                return "One line of text on a translucent plate - abbreviations, score, shots, "
                    + "period and clock. No logos or fills. 300 x 26.";
            }
        }

        public override bool Supports(ScorebugFeature feature)
        {
            // The clock segment is the TIME BOX WIDTH slider, and the line carries a shots
            // count; nothing else here has a part for a slider to drive.
            return feature == ScorebugFeature.TimeBoxWidth || feature == ScorebugFeature.Shots
                || feature == ScorebugFeature.Flip;
        }

        /// <summary>Barely rounded, matching the plate's own 3px corners.</summary>
        public override float OverlayCornerRadius { get { return 3f; } }

        public override float PopupCornerRadius { get { return 3f; } }

        public override float RecommendedScale { get { return 1.8f; } }
        public override float RecommendedTimeWidth { get { return 120f; } }
        public override float RecommendedBorderWidth { get { return 0f; } }

        public override ScorebugMetrics Metrics(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            float time = Mathf.Max(0f, c.timeBoxWidth);

            var m = new ScorebugMetrics();
            // Flipped, the clock and the shots lead the line and the score ends it.
            bool flipped = Flipped(c);
            m.BlueLeft = flipped ? time : 0f;
            m.BlueWidth = TeamWidth;
            m.LeagueLeft = m.BlueRight;
            m.LeagueWidth = 0f;
            m.RedLeft = m.BlueRight;
            m.RedWidth = TeamWidth;
            m.PeriodLeft = flipped ? 0f : TeamWidth * 2f;
            m.PeriodWidth = time;
            m.TimeLeft = m.PeriodLeft;
            m.TimeWidth = time;

            m.Width = TeamWidth * 2f + time;
            m.ContentHeight = Height;
            m.Height = Height;
            m.PopupSlideTo = Height;

            m.StatPopupWidth = Mathf.Max(0f, c.statPopupWidth);
            m.FlushStatPopups();
            // 300px of plate is narrower than any popup's content reads at, so the popups widen
            // past the bug and overhang it evenly rather than squeezing three columns of names.
            m.LineupReadableWidth = LineupReadableWidth;
            m.LineupColumnsAcrossPopup();
            return m;
        }

        /// <summary>
        /// The one fill here is the plate, not a team colour: the team colours tint the text.
        /// Without this override the opacity slider would paint the whole plate blue.
        /// </summary>
        public override void ApplyOpacity(ScorebugParts parts, ScoreboardConfig c, Color blueTeamColor, Color redTeamColor)
        {
            if (parts == null || c == null || parts.BlueSection == null) return;

            // Set directly rather than through Paint, which would apply the opacity a second time
            // on top of the plate's own half-transparency.
            Color plate = Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f));
            plate.a = PlateAlpha * c.scoreboardOpacity;
            parts.BlueSection.style.backgroundColor = plate;
            // Nothing else is painted in this style today, so this is a no-op; it is here so a
            // later league strip or clock block is carried along without anyone remembering to.
            PaintFurniture(parts, c);
        }

        public override void Build(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var c = ctx.Config;
            var m = ctx.Metrics;

            // The plate: the period box colour, at the configured opacity and half again, since
            // "translucent" is the point of this style.
            Color plate = Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f));
            plate.a = PlateAlpha * (c != null ? c.scoreboardOpacity : 1f);

            var line = Box(m.Width, Height, plate);
            line.style.flexDirection = FlexDirection.Row;
            line.style.paddingLeft = 8;
            line.style.paddingRight = 8;
            // A long period label ("SHOOTOUT") is clipped rather than allowed to stretch the
            // plate past the width the popups and overlays were placed against.
            line.style.overflow = Overflow.Hidden;
            Round(line, 3f);
            Border(line, c, Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f)));
            ctx.Container.Add(line);

            Color dim = new Color(1f, 1f, 1f, 0.45f);

            var blueAbbr = Fit(Text(Abbreviation(c, true), 13, ctx.BlueTeamColor, ctx.Font), AbbrRoom);
            var blueScore = Text("0", 15, ctx.BlueTeamColor, ctx.Font);
            blueScore.style.marginLeft = 5;
            var dash = Text("-", 13, dim, ctx.Font);
            dash.style.marginLeft = 5;
            dash.style.marginRight = 5;
            var redScore = Text("0", 15, ctx.RedTeamColor, ctx.Font);
            var redAbbr = Fit(Text(Abbreviation(c, false), 13, ctx.RedTeamColor, ctx.Font), AbbrRoom);
            redAbbr.style.marginLeft = 5;

            // An empty element, not a character. This was a "·" with flexGrow on it, which
            // stretched the glyph's own box across all the slack in the line and left a dot
            // marooned in the middle of the plate with nothing either side of it.
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1f;
            spacer.pickingMode = PickingMode.Ignore;

            // Shots, the compact way a broadcast writes them: "SOG 12-9". Small and dimmed, so
            // the line still reads as score first - this style is for people who want almost
            // nothing on screen, and the count is the one stat worth that much room.
            var sogCaption = Text("SOG", 8, dim, ctx.Font);
            sogCaption.style.marginRight = 3;
            var blueShots = Text("0", 11, dim, ctx.Font);
            var shotDash = Text("-", 9, dim, ctx.Font);
            shotDash.style.marginLeft = 2;
            shotDash.style.marginRight = 2;
            var redShots = Text("0", 11, dim, ctx.Font);

            var period = Text("1ST", 11, Hex(c.periodTextColorHex, Color.white), ctx.Font);
            var time = Text("5:00", 13, Hex(c.timeTextColorHex, Color.white), ctx.Font);
            time.style.marginLeft = 6;

            var score = new VisualElement[] { blueAbbr, blueScore, dash, redScore, redAbbr };
            var shots = new VisualElement[] { sogCaption, blueShots, shotDash, redShots };
            var clock = new VisualElement[] { period, time };

            // Flipped, the three groups change places and each still reads left to right: "1ST
            // 5:00", never "5:00 1ST".
            if (Flipped(c))
            {
                sogCaption.style.marginLeft = 8;
                foreach (var e in clock) line.Add(e);
                foreach (var e in shots) line.Add(e);
                line.Add(spacer);
                foreach (var e in score) line.Add(e);
            }
            else
            {
                period.style.marginLeft = 8;
                foreach (var e in score) line.Add(e);
                line.Add(spacer);
                foreach (var e in shots) line.Add(e);
                foreach (var e in clock) line.Add(e);
            }

            parts.BlueSection = line;   // one plate, so the opacity update writes it once
            parts.BlueNameLabel = blueAbbr;
            parts.RedNameLabel = redAbbr;
            parts.BlueScoreLabel = blueScore;
            parts.RedScoreLabel = redScore;
            parts.BlueShotLabel = blueShots;
            parts.RedShotLabel = redShots;
            parts.PeriodLabel = period;
            parts.TimeLabel = time;
        }
    }
}
