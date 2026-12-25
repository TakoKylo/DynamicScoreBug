// ScorebugStyle.cs - what a scorebug layout is.
//
// A style owns two things: the geometry (Metrics, in scoreboard-local pixels - see
// ScorebugMetrics) and the elements drawn into scoreboardContainer (Build). Everything else about
// the scorebug - popups, overlays, summaries, animations, the league logo, position and scale -
// is shared, and follows from the metrics.
//
// A style never invents a setting. It reads the same ScoreboardConfig the panel has always
// written: team colours, text colours, borders, gradients, opacity, logos, section widths. That
// is the point of the feature - the 23 sliders keep driving every layout - so a style that wants
// a size takes it from a slider that already exists, or derives it from one.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// A part of the scorebug a style may or may not draw. The config panel disables the rows
    /// that drive a part the active style does not have, rather than hiding them or clearing
    /// what they hold: switching back to a style that has the part brings the value back.
    /// </summary>
    public enum ScorebugFeature
    {
        /// <summary>The league logo strip between the teams, and the logo on it.</summary>
        LeagueStrip,
        /// <summary>A period box whose width is its own, rather than shared with the clock.</summary>
        PeriodBoxWidth,
        /// <summary>A clock box whose width is its own.</summary>
        TimeBoxWidth,
        /// <summary>Per-team logos on the bug itself.</summary>
        TeamLogos,
        /// <summary>A SHOTS readout per team.</summary>
        Shots,
        /// <summary>Team fills wide enough for a left-to-right gradient to read.</summary>
        Gradients,
        /// <summary>Full team names rather than three-letter abbreviations.</summary>
        TeamNames,
        /// <summary>
        /// Popups that can leave by the side of the bug instead of the top or bottom. Only the
        /// tall styles offer it: on a 41px bar a card beside the bug is a tower next to a line,
        /// and there is nothing for it to be beside.
        /// </summary>
        SidePopups,
        /// <summary>
        /// A layout with two different ends, so there is something for FLIP LAYOUT to swap. The
        /// symmetrical styles do not have it: Center Clock and Hoops read the same both ways.
        /// </summary>
        Flip
    }

    /// <summary>
    /// The elements a style built that the rest of the scorebug needs to keep updating: scores,
    /// shots, the clock, and the pieces the logo hotswap and the opacity update write to. A style
    /// leaves anything it does not draw null; every consumer already null-checks, so a style
    /// without a SHOTS readout simply has no shot labels.
    /// </summary>
    public sealed class ScorebugParts
    {
        /// <summary>
        /// The elements <see cref="ScorebugStyle.ApplyOpacity"/> repaints - on most styles the
        /// block filled with each team's colour, whatever shape it is (a bar, a chip, a colour
        /// bar). A style with a single fill that is not a team colour puts it here and overrides
        /// ApplyOpacity to paint it correctly.
        /// </summary>
        public VisualElement BlueSection;
        public VisualElement RedSection;
        public VisualElement LeagueLogoSection;

        /// <summary>
        /// The blocks behind the period and the clock, so SCOREBOARD OPACITY can repaint them
        /// along with the team fills. They used to be built at the right opacity and then never
        /// touched again, which meant the slider faded the two team sections live while the
        /// league strip, the period and the clock stayed as they were until the next rebuild.
        /// A style that draws the two in one block puts that block in both.
        /// </summary>
        public VisualElement PeriodBox;
        public VisualElement TimeBox;

        /// <summary>
        /// Any further blocks a style drew in the period block's colour, which one slot cannot
        /// hold: Touchline's shots strip, Hoops' two score plates. Kept here rather than as an
        /// ApplyOpacity override in each of those styles, which would be the same five lines over
        /// again. A style adds to it during Build; nothing ever removes from it.
        /// </summary>
        public readonly List<VisualElement> ExtraPeriodToned = new List<VisualElement>();

        /// <summary>
        /// Blocks with no text on them that follow SCOREBOARD OPACITY as a whole, whatever colours
        /// they are drawn in: a frame, a stripe, a divider. Built solid, faded by their own opacity.
        /// </summary>
        public readonly List<VisualElement> Trim = new List<VisualElement>();

        public VisualElement BlueTeamLogo;
        public VisualElement RedTeamLogo;
        public Label BlueNameLabel;
        public Label RedNameLabel;
        public Label BlueScoreLabel;
        public Label RedScoreLabel;
        public Label BlueShotLabel;
        public Label RedShotLabel;
        public Label PeriodLabel;
        public Label TimeLabel;

        /// <summary>
        /// The last thing in the container that a popup should paint over, or null for none.
        ///
        /// Popups go in at index 0 so the scorebug hides them, which is right until a style puts
        /// something under the bug that is not the bug: Pill's drop shadow hangs three pixels
        /// below the capsule, and a popup behind it slid out through a grey band and looked
        /// detached. A style names that element here and its popups go in directly after it -
        /// still behind the bug itself, now in front of its shadow.
        /// </summary>
        public VisualElement PopupsInFrontOf;

        /// <summary>
        /// A panel the style keeps for the referee's calls, or null to have them come out in the
        /// strip under the bug. The call is written over the panel for as long as it is up, and
        /// <see cref="NoticeReplaces"/> - and the league logo, if the style stands it there - is
        /// hidden to make room for it. See CustomBroadcastScoreboard.Notices.
        /// </summary>
        public VisualElement NoticePanel;
        public VisualElement NoticeReplaces;
        public bool NoticeReplacesLeagueLogo;
        public Color NoticeColor = Color.white;
        public int NoticeSize = 11;
        public bool NoticeTwoLines;

        /// <summary>Whether there is room in it for a player's name as well as the number.</summary>
        public bool NoticeNames = true;
    }

    /// <summary>
    /// Everything a style needs to draw itself. Handed in rather than reached for, so a style has
    /// no dependency on the scorebug MonoBehaviour and can be unit-reasoned about on its own.
    /// </summary>
    public sealed class ScorebugBuildContext
    {
        /// <summary>The scorebug container. A style adds its sections to this.</summary>
        public VisualElement Container;
        public ScoreboardConfig Config;
        public ScorebugMetrics Metrics;
        public Font Font;
        public Texture2D BlueLogo;
        public Texture2D RedLogo;
        public Color BlueTeamColor;
        public Color RedTeamColor;
        public Color BlueTextColor;
        public Color RedTextColor;
    }

    /// <summary>
    /// One scorebug layout. Styles are stateless singletons held by
    /// <see cref="ScorebugStyleRegistry"/>; all their state is the config passed in.
    /// </summary>
    public abstract class ScorebugStyle
    {
        /// <summary>Stable key written to the config file. Never change one of these.</summary>
        public abstract string Id { get; }

        /// <summary>Name shown in the STYLE picker.</summary>
        public abstract string DisplayName { get; }

        /// <summary>One line for the picker's info tip.</summary>
        public abstract string Description { get; }

        /// <summary>This style's geometry, resolved from the shared sliders.</summary>
        public abstract ScorebugMetrics Metrics(ScoreboardConfig config);

        /// <summary>Draws the sections into <c>ctx.Container</c> and reports what it made.</summary>
        public abstract void Build(ScorebugBuildContext ctx, ScorebugParts parts);

        /// <summary>
        /// How the style's own children are laid out inside scoreboardContainer. The default is
        /// the classic bar's: one row, children centred on it. A style built as stacked rows
        /// overrides this to a column.
        /// </summary>
        public virtual void ConfigureContainer(VisualElement container)
        {
            if (container == null) return;
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.Center;
        }

        /// <summary>Whether this style draws a given part at all.</summary>
        public abstract bool Supports(ScorebugFeature feature);

        /// <summary>
        /// Whether to draw this style the other way round.
        ///
        /// FLIP LAYOUT moves the furniture - the clock, the league strip, the shots - to the
        /// other end, and the side popups with it. It never touches the teams: blue stays left of
        /// red (or above it), nothing inside a team's block is reordered and no text is mirrored,
        /// so the bug still reads the way the ice does.
        /// </summary>
        public bool Flipped(ScoreboardConfig c)
        {
            return c != null && c.flipLayout && Supports(ScorebugFeature.Flip);
        }

        /// <summary>
        /// The bug's outline as rectangles in container coordinates, for anything drawn round the
        /// outside of it. The container's own box by default. A style whose box is bigger than
        /// what it draws says so here: Pill's includes its drop shadow, and Touchline is two rows
        /// of different lengths, which is why this is a list.
        /// </summary>
        public virtual void Silhouette(ScorebugMetrics m, ScoreboardConfig c, List<Rect> into)
        {
            if (m == null || into == null) return;
            into.Add(new Rect(0f, 0f, m.Width, m.Height));
        }

        /// <summary>
        /// The same outline as the corners of one convex shape, clockwise, for a style whose bug
        /// is not made of rectangles. False for the rest, which <see cref="Silhouette"/> answers
        /// for. The outline round the bug, the goal and win banners over it and meme mode's
        /// ghosts of it are all cut to this.
        /// </summary>
        public virtual bool OutlineShape(ScorebugMetrics m, ScoreboardConfig c, List<Vector2> into)
        {
            return false;
        }

        /// <summary>
        /// Where this style's popups leave it. The metrics arrive with every exit set to the
        /// vertical answer - down, or up at a bottom anchor - and a style that supports
        /// <see cref="ScorebugFeature.SidePopups"/> redirects whichever of them it has room for
        /// when POPUPS OUT THE SIDE is on. Doing nothing leaves every popup where it has always
        /// gone, which is what every style but Stacked and Hoops wants.
        ///
        /// A style must check <c>c.popupsExitSide</c> itself: the setting is the user's, and a
        /// style that ignored it would be deciding for them.
        /// </summary>
        public virtual void ApplyPopupExits(ScorebugMetrics m, ScoreboardConfig c) { }

        /// <summary>
        /// What POPUPS OUT THE SIDE does on this style, for the toggle's description. Lives here
        /// rather than in the panel because the two styles that support it do different things -
        /// Stacked sends everything one way, Hoops splits the stat popups between its two ends -
        /// and a style added later should not need the panel edited to describe itself.
        /// </summary>
        public virtual string SidePopupsHint
        {
            get { return "Send popups out of the side of the scorebug instead of the bottom"; }
        }

        /// <summary>
        /// Repaints the style's team fills at a new SCOREBOARD OPACITY, without a rebuild. The
        /// default repaints <c>BlueSection</c> and <c>RedSection</c> with the team colour and the
        /// team border colour, which is what the opacity slider has always done; a style whose one
        /// fill is not a team colour (Minimal's plate) overrides this.
        /// </summary>
        public virtual void ApplyOpacity(ScorebugParts parts, ScoreboardConfig c, Color blueTeamColor, Color redTeamColor)
        {
            if (parts == null || c == null) return;

            Paint(parts.BlueSection, c, blueTeamColor,
                Hex(c.blueBorderColorHex, new Color(0.12f, 0.23f, 0.54f, 1f)));
            Paint(parts.RedSection, c, redTeamColor,
                Hex(c.redBorderColorHex, new Color(0.60f, 0.11f, 0.11f, 1f)));
            PaintFurniture(parts, c);
        }

        /// <summary>
        /// Repaints the blocks that are not a team's: the league strip, the period and the clock.
        ///
        /// Separate from the team fills so a style that overrides <see cref="ApplyOpacity"/> for
        /// its own team colours can still call this and not have to repeat it. Each block is
        /// painted from the same hex the style built it with, so the only thing that changes is
        /// the alpha.
        /// </summary>
        protected static void PaintFurniture(ScorebugParts parts, ScoreboardConfig c)
        {
            if (parts == null || c == null) return;

            Color leagueFill = Hex(c.leagueLogoSectionColorHex, new Color(0.15f, 0.15f, 0.15f, 1f));
            Color leagueEdge = Hex(c.leagueLogoSectionBorderColorHex, new Color(0.1f, 0.1f, 0.1f, 1f));
            Color periodFill = Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f));
            Color periodEdge = Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f));

            Paint(parts.LeagueLogoSection, c, leagueFill, leagueEdge);
            Paint(parts.PeriodBox, c, periodFill, periodEdge);
            // A style that draws one block for both puts it in both, so skip the second pass
            // rather than painting the period's block in the clock's colour.
            if (!ReferenceEquals(parts.TimeBox, parts.PeriodBox))
                Paint(parts.TimeBox, c,
                    Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)),
                    Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));

            for (int i = 0; i < parts.ExtraPeriodToned.Count; i++)
                Paint(parts.ExtraPeriodToned[i], c, periodFill, periodEdge);
            for (int i = 0; i < parts.Trim.Count; i++)
                parts.Trim[i].style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
        }

        /// <summary>An empty layer over the whole bug for the pieces that go in <c>Trim</c>.</summary>
        protected static VisualElement TrimLayer(ScorebugBuildContext ctx, ScorebugParts parts)
        {
            var layer = At(new VisualElement(), 0f, 0f, ctx.Metrics.Width, ctx.Metrics.Height);
            layer.style.opacity = Mathf.Clamp01(ctx.Config.scoreboardOpacity);
            layer.pickingMode = PickingMode.Ignore;
            ctx.Container.Add(layer);
            parts.Trim.Add(layer);
            return layer;
        }

        /// <summary>Fill and border of one element at the configured opacity.</summary>
        protected static void Paint(VisualElement element, ScoreboardConfig c, Color fill, Color border)
        {
            if (element == null) return;

            var poly = element as ScorebugPoly;
            if (poly != null) { poly.Repaint(Faded(fill, c), Faded(border, c)); return; }

            element.style.backgroundColor = Faded(fill, c);

            Color faded = Faded(border, c);
            element.style.borderTopColor = faded;
            element.style.borderBottomColor = faded;
            element.style.borderLeftColor = faded;
            element.style.borderRightColor = faded;

            FadeGradient(element, c);
        }

        /// <summary>
        /// Fades a block's gradient along with the block, if it has one. Without this, SCOREBOARD
        /// OPACITY moved and the two team fills did not: the strips are drawn fully opaque so they
        /// cannot show through one another, and they cover the faded background underneath them.
        /// The league strip, the period and the clock faded correctly all along, which is what
        /// made it read as the slider half-working rather than as the gradient.
        /// </summary>
        private static void FadeGradient(VisualElement element, ScoreboardConfig c)
        {
            if (element == null || c == null) return;
            for (int i = 0; i < element.childCount; i++)
            {
                VisualElement child = element[i];
                if (child != null && child.name == GradientFillName)
                {
                    child.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
                    return;
                }
            }
        }

        /// <summary>
        /// Overwrites the position, scale and section widths with the ones this style was drawn
        /// for. Only ever called from the panel's APPLY STYLE DEFAULTS button: switching style
        /// must not silently rewrite numbers the user tuned, the same rule the ToasterReskinLoader
        /// toggles follow.
        /// </summary>
        public virtual void ApplyRecommendedDefaults(ScoreboardConfig c)
        {
            if (c == null) return;
            // The recommendations are percentages, so a config still carrying pre-v7 pixel offsets
            // has to be relabelled as it takes them - otherwise the next reposition would divide
            // these percentages by the screen a second time.
            c.scorebugPositionUnits = ScorebugAnchorLayout.Screen;
            c.scoreboardX = RecommendedX;
            c.scoreboardY = RecommendedY;
            c.scoreboardScale = RecommendedScale;
            c.leagueLogoSectionWidth = RecommendedLeagueWidth;
            c.periodBoxWidth = RecommendedPeriodWidth;
            c.timeBoxWidth = RecommendedTimeWidth;
            c.borderWidth = RecommendedBorderWidth;
            TeamLogoDefaults(c);
        }

        /// <summary>
        /// The narrowest the lineup popup's three side-by-side columns stay readable at: an away
        /// column, a home column and the production credits. A style narrower than this gets the
        /// stacked lineup instead - teams one above the other, production underneath - rather
        /// than the three columns shrunk until the names cannot be read. See
        /// ScorebugMetrics.StackedLineup.
        /// </summary>
        public const float LineupReadableWidth = 700f;

        /// <summary>
        /// The team logo every style recommends: 50 x 50, centred, no nudge. Each style centres
        /// its logos in the room it has - a 280 x 40 section on classic, a small chip elsewhere -
        /// so one pair of numbers reads the same way everywhere and a style switch does not need
        /// its own. A chip smaller than 50 scales the logo down to fit; UNCLIPPED LOGOS turns
        /// that off and draws the 50 as 50, standing proud of the chip.
        /// </summary>
        public const float RecommendedTeamLogoSize = 50f;

        /// <summary>
        /// How much room a style gives a team crest, which is as much as the slider asks for -
        /// bounded by the block the crest sits in, not by the little chip the style draws it in.
        ///
        /// The chip used to be a fixed size and the crest was shrunk into it, so TEAM LOGO SIZE
        /// did nothing at all above 22 on Touchline, 30 on Compact, 32 on Pill or 34 on Stacked:
        /// the slider moved and the screen did not. The chip now follows the crest instead, up to
        /// the height of the row it is in, so the slider works over that whole range on every
        /// style. Past the row there is nowhere left inside the bar to grow into, and the crest is
        /// held there rather than being cut square - UNCLIPPED LOGOS is the switch that lets it
        /// out, and lifts it onto the scorebug so it stands proud instead of being clipped.
        ///
        /// One area for both teams, taken from the larger of the two, because the chip is part of
        /// the row's layout: sizing each team's chip separately would put the two abbreviations at
        /// different places and the rows would no longer line up.
        /// </summary>
        /// <summary>
        /// The name every style's crest chip carries. <see cref="PlaceTeamLogo"/> resizes the chip
        /// along with the crest through it: TEAM LOGO SIZE takes the logo hotswap path rather than
        /// a rebuild, so without this the crest would grow inside a chip still cut for the old
        /// number and be clipped back to it.
        /// </summary>
        public const string LogoChipName = "teamLogoChip";

        /// <summary>
        /// The name the run of gradient strips is wrapped in. <see cref="Paint"/> finds it there
        /// and fades it with the block it fills: each strip is drawn fully opaque so the strips
        /// cannot show through one another, which also meant they sat over the block's own faded
        /// background and SCOREBOARD OPACITY did nothing at all to a team fill with a gradient on
        /// it - while the league strip, the period and the clock, which have no gradient, faded as
        /// they should. Fading the wrapper fades the whole run at once.
        /// </summary>
        public const string GradientFillName = "gradientFill";

        protected static void TeamLogoArea(ScorebugMetrics m, ScoreboardConfig c, float chip, float room)
        {
            if (m == null) return;

            float ceiling = Mathf.Max(chip, room);
            m.LogoRoom = ceiling;

            // What the slider's 50 is worth on this style: exactly the height of the crest's row.
            //
            // 50 is the one number every style recommends and the one the config ships with, and
            // on every chip style it is larger than the row - so the old code quietly scaled it
            // back and the crest came out at the row's height. Pinning the scale here reaches the
            // same answer by arithmetic instead of by clamping: 50 still draws the crest at the
            // row, to the pixel, so nothing moves or resizes at the shipped settings. The
            // difference is what happens either side of it, which is now a straight line rather
            // than a wall - 25 is half the row, 100 is twice it.
            m.TeamLogoScale = ceiling / RecommendedTeamLogoSize;

            // UNCLIPPED LOGOS, and nothing else - the same rule the classic bar follows, so one
            // switch means one thing on every style.
            //
            // Size used to lift a crest here too: anything past the row's height came out of the
            // row whether the switch was on or off. Taken with the crest being scaled back INTO
            // the chip below the row, that left no setting at all where a crest was drawn bigger
            // than the thing holding it - so nothing on these seven styles was ever cropped, and
            // the switch had no visible effect whatever it was set to. It worked on classic alone
            // because classic draws the crest at full size and lets the bar cut it.
            //
            // Now these do the same: the chip crops the crest with the switch off, and the switch
            // lifts it clear of the chip, so the crest stands over the bar at any size.
            bool unclipped = c != null && c.unclippedLogos;
            m.BlueLogoStandsProud = unclipped;
            m.RedLogoStandsProud = unclipped;

            // The crest is drawn at the size the slider asks for and the chip crops whatever will
            // not fit, rather than the crest being shrunk until it does. Shrinking is what made
            // TEAM LOGO SIZE look broken past 50 - and it is also what made the crop unreachable,
            // because a crest scaled to fit has nothing hanging over the edge to cut. See
            // ScorebugStyle.PlaceTeamLogo, which no longer shrinks anything on any style.

            m.LogoAreaWidth = ChipSize(c, chip, ceiling, m.TeamLogoScale);
            m.LogoAreaHeight = m.LogoAreaWidth;
        }

        /// <summary>The bigger of one team's two crest numbers, or zero if it has none.</summary>
        private static float CrestWanted(ScoreboardConfig c, bool blue)
        {
            if (c == null) return 0f;
            float want = blue
                ? Mathf.Max(c.blueLogoWidth, c.blueLogoHeight)
                : Mathf.Max(c.redLogoWidth, c.redLogoHeight);
            return float.IsNaN(want) || want <= 0f ? 0f : want;
        }

        /// <summary>The biggest crest either team has asked for, or zero if neither has.</summary>
        private static float CrestWanted(ScoreboardConfig c)
        {
            return Mathf.Max(CrestWanted(c, true), CrestWanted(c, false));
        }

        /// <summary>
        /// The chip both teams share, sized from the larger crest and never past the row.
        ///
        /// Shared on purpose: sizing each separately would put the two abbreviations at different
        /// places and the rows would stop lining up. It costs nothing, because the chip is capped
        /// at the row either way - so one team's slider can move the chip only while both crests
        /// are still inside the bar, and past that it is pinned and nothing in the row shifts.
        ///
        /// UNCLIPPED LOGOS is deliberately not a special case here. It used to drop the chip back
        /// to the style's base size, which moved the crest - the centring is measured off the
        /// chip - and shifted the row's text with it, so toggling it jumped the bug about instead
        /// of only changing what crops the crest.
        /// </summary>
        private static float ChipSize(ScoreboardConfig c, float chip, float ceiling, float scale)
        {
            float want = CrestWanted(c) * scale;
            if (want <= 0f) return chip;
            return Mathf.Clamp(want, chip, ceiling);
        }

        /// <summary>
        /// Logo sizes and offsets a style recommends: <see cref="RecommendedTeamLogoSize"/>
        /// square, centred in whatever room the style gives it. Only ever reached through APPLY
        /// STYLE DEFAULTS, so merely switching style still leaves the user's own numbers alone.
        /// </summary>
        protected static void TeamLogoDefaults(ScoreboardConfig c)
        {
            if (c == null) return;
            c.blueLogoWidth = RecommendedTeamLogoSize;
            c.blueLogoHeight = RecommendedTeamLogoSize;
            c.redLogoWidth = RecommendedTeamLogoSize;
            c.redLogoHeight = RecommendedTeamLogoSize;
            c.blueLogoOffsetX = 0f;
            c.blueLogoOffsetY = 0f;
            c.redLogoOffsetX = 0f;
            c.redLogoOffsetY = 0f;
        }

        /// <summary>
        /// Corner radius for a popup sliding out from behind this style's bug. A style says it
        /// once here and every popup follows, so the shot-speed box under a capsule is rounded
        /// like the capsule and the one under a square slab is square.
        /// </summary>
        public virtual float PopupCornerRadius { get { return 4f; } }

        /// <summary>
        /// Corner radius for a popup leaving by the side: square, for every style.
        ///
        /// Under the bar a popup is read as part of it - the shared edge runs the full width of
        /// both and the eye joins them - so a few pixels on the far corners stop the tab looking
        /// stamped out. Beside the bar the popup butts against the end of the bar and carries a
        /// seam there, and rounding its outer corners breaks the line the bar's own top and
        /// bottom edges make: the block beside a 42-high row has to be 42 high and flat to read
        /// as its continuation. So the side exits are cornered sharply and the seam does the
        /// separating.
        /// </summary>
        public virtual float SidePopupCornerRadius { get { return 0f; } }

        /// <summary>
        /// Rounds the two corners of a popup that end up away from the scorebug, and squares the
        /// two that stay tucked against it. Both stat popups used to be rounded along the bottom
        /// whichever way they moved, so at a bottom anchor - where popups slide upwards - the
        /// rounded end was the one buried under the bug and the exposed end was square.
        /// </summary>
        public void ShapePopup(VisualElement popup, ScoreboardConfig c, ScorebugPopupExit exit)
        {
            if (popup == null) return;

            float r = Mathf.Max(0f, ScorebugMetrics.IsSideways(exit)
                ? SidePopupCornerRadius
                : PopupCornerRadius);

            // The two corners on the far edge are the ones that show.
            popup.style.borderTopLeftRadius = exit == ScorebugPopupExit.Up || exit == ScorebugPopupExit.Left ? r : 0f;
            popup.style.borderTopRightRadius = exit == ScorebugPopupExit.Up || exit == ScorebugPopupExit.Right ? r : 0f;
            popup.style.borderBottomLeftRadius = exit == ScorebugPopupExit.Down || exit == ScorebugPopupExit.Left ? r : 0f;
            popup.style.borderBottomRightRadius = exit == ScorebugPopupExit.Down || exit == ScorebugPopupExit.Right ? r : 0f;

            // A seam from a previous call goes first. The two stat popups outlive a change of
            // direction - they are the only popups not rebuilt at every show - so switching POPUPS
            // OUT THE SIDE back off would otherwise leave the seam behind on a popup that no
            // longer comes out of a side.
            var stale = popup.Q<VisualElement>(PopupSeamName);
            if (stale != null) stale.RemoveFromHierarchy();

            if (ScorebugMetrics.IsSideways(exit)) DressSidePopup(popup, c, exit);
        }

        /// <summary>
        /// The name a side popup's seam carries, so <see cref="ShapePopup"/> can take an old one
        /// off before the style puts a new one on.
        /// </summary>
        public const string PopupSeamName = "popupSeam";

        /// <summary>
        /// A strip down one edge of a popup, for <see cref="DressSidePopup"/> to mark the join
        /// with. A child rather than a border on the popup itself: the end-of-game panel draws its
        /// own border on all four sides before it is shaped, and a seam written into the same four
        /// properties would either be overwritten by it or overwrite it.
        /// </summary>
        protected static VisualElement PopupSeam(bool onLeftEdge, float thickness, Color color)
        {
            var seam = new VisualElement();
            seam.name = PopupSeamName;
            seam.style.position = Position.Absolute;
            seam.style.top = 0f;
            seam.style.bottom = 0f;
            seam.style.width = Mathf.Max(1f, thickness);
            if (onLeftEdge) seam.style.left = 0f;
            else seam.style.right = 0f;
            seam.style.backgroundColor = color;
            seam.pickingMode = PickingMode.Ignore;
            return seam;
        }

        /// <summary>
        /// Dresses a popup for the room beside the scorebug, which is not the room under it.
        ///
        /// A popup leaving the bottom of the bar emerges from an edge the eye already reads as the
        /// end of the graphic, so nothing has to mark the join. One leaving the side comes out
        /// alongside a row it is the same height as, and with nothing marking the join the two
        /// read as one block that has grown sideways - or, where the colours happen to match, as
        /// the bar having silently got wider. So the edge that touches the bug gets a seam.
        ///
        /// The default is a hairline in the period block's border colour, lifted off whatever it
        /// sits on the same way Stacked's clock divider is. A style whose side popups want
        /// something else - a thicker rule, a team colour, nothing at all - overrides this.
        /// </summary>
        public virtual void DressSidePopup(VisualElement popup, ScoreboardConfig c, ScorebugPopupExit exit)
        {
            if (popup == null) return;

            Color edge = Hex(c != null ? c.periodBoxBorderColorHex : null,
                new Color(0.05f, 0.05f, 0.05f, 1f));
            var seam = new Color(
                Mathf.Lerp(edge.r, 1f, 0.35f),
                Mathf.Lerp(edge.g, 1f, 0.35f),
                Mathf.Lerp(edge.b, 1f, 0.35f),
                0.55f * (c != null ? c.scoreboardOpacity : 1f));

            // On the near edge: the one the popup is still touching when it is fully out.
            popup.Add(PopupSeam(exit == ScorebugPopupExit.Right, 1f, seam));
        }

        /// <summary>
        /// Corner radius for the goal and win overlays, which cover the whole scorebug. Square
        /// by default, because most layouts are; a rounded style says so here or the banner
        /// draws as a rectangle sitting over a capsule.
        /// </summary>
        public virtual float OverlayCornerRadius { get { return 0f; } }


        /// <summary>
        /// Where this style wants to sit, as a percent of the screen away from the anchor - the
        /// same units scoreboardX and scoreboardY are stored in. 50 / 0 is the top edge, centred;
        /// the positioning keeps a small margin off the edge itself, so 0 is as high as the bar
        /// goes rather than half of it off the screen.
        /// </summary>
        public virtual float RecommendedX { get { return 50f; } }
        public virtual float RecommendedY { get { return 0f; } }
        public virtual float RecommendedScale { get { return 1.5f; } }
        public virtual float RecommendedLeagueWidth { get { return 20f; } }
        public virtual float RecommendedPeriodWidth { get { return 80f; } }
        public virtual float RecommendedTimeWidth { get { return 120f; } }
        public virtual float RecommendedBorderWidth { get { return 2f; } }

        // ---------------- which logos are drawn ----------------
        //
        // Two ways to have no logo, and they mean different things. The SHOW switches turn them
        // off without touching which file each side has, so a preset applied later cannot bring
        // them back and switching on again restores the same crests. An empty file name is a team,
        // or a layout, that has no logo - which is what a plain preset carries.
        //
        // Either way the bug closes up: the crest's chip and the league strip are not drawn
        // empty. A file that is NAMED but missing is a mistake to be noticed rather than a
        // choice, so that still draws its placeholder.

        /// <summary>Whether the league logo, and the strip it sits on, is drawn.</summary>
        public static bool ShowsLeagueLogo(ScoreboardConfig c)
        {
            return c != null && c.showLeagueLogo && !string.IsNullOrWhiteSpace(c.leagueLogoFile);
        }

        /// <summary>Whether one team's crest is drawn on the bug.</summary>
        public static bool ShowsTeamLogo(ScoreboardConfig c, bool blue)
        {
            if (c == null || !c.showTeamLogos) return false;
            return !string.IsNullOrWhiteSpace(blue ? c.blueTeamLogoFile : c.redTeamLogoFile);
        }

        /// <summary>
        /// Whether the rows keep a place for a crest: when either team draws one, because the two
        /// abbreviations have to stay in line with each other.
        /// </summary>
        public static bool HasCrests(ScoreboardConfig c)
        {
            return ShowsTeamLogo(c, true) || ShowsTeamLogo(c, false);
        }

        /// <summary>LEAGUE LOGO SECTION WIDTH, or nothing when there is no logo for it to carry.</summary>
        protected static float LeagueStripWidth(ScoreboardConfig c)
        {
            return ShowsLeagueLogo(c) ? Mathf.Max(0f, c.leagueLogoSectionWidth) : 0f;
        }

        /// <summary>
        /// Everything about a config that decides which elements exist, as opposed to how they
        /// look. When it changes, the scorebug has to be rebuilt; restyling cannot get there. Meme
        /// mode's lettering is in it too: a font goes on each label as the label is made.
        /// </summary>
        public static string LayoutKey(ScoreboardConfig c)
        {
            if (c == null) return "";
            return c.styleId
                + (c.flipLayout ? "|flip" : "|")
                + (ShowsLeagueLogo(c) ? "|L" : "|")
                + (ShowsTeamLogo(c, true) ? "|B" : "|")
                + (ShowsTeamLogo(c, false) ? "|R|" : "|")
                + MemeText.Key(c);
        }

        // ---------------- shared drawing helpers ----------------
        //
        // Every style honours the same rules, so they live here once rather than once per style:
        // opacity applies to fills and leaves text solid (what UpdateOpacity does), borders come
        // from borderWidth and the team border colours, and logo elements are built the way
        // HotswapLogos expects to find them.

        /// <summary>A hex from the config, falling back when it is empty or unparseable.</summary>
        public static Color Hex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            if (!hex.StartsWith("#")) hex = "#" + hex;
            Color parsed;
            return ColorUtility.TryParseHtmlString(hex, out parsed) ? parsed : fallback;
        }

        /// <summary>The same colour at the configured scorebug opacity. For fills only.</summary>
        public static Color Faded(Color color, ScoreboardConfig c)
        {
            color.a = c != null ? c.scoreboardOpacity : 1f;
            return color;
        }

        /// <summary>
        /// A team's three-letter abbreviation, derived from its name. An empty name abbreviates
        /// to nothing at all, not to a placeholder: somebody who clears the name wants the space
        /// blank, and "---" is just a different thing to read there.
        /// </summary>
        public static string Abbreviate(string teamName)
        {
            if (string.IsNullOrWhiteSpace(teamName)) return string.Empty;
            string trimmed = teamName.Trim();

            // A multi-word name abbreviates to its initials ("New York Rangers" -> "NYR"), which
            // is how a broadcast would write it; a single word takes its first three letters.
            string[] words = trimmed.Split(new[] { ' ', '\t', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length >= 2)
            {
                var initials = new System.Text.StringBuilder();
                for (int i = 0; i < words.Length && initials.Length < 3; i++)
                    if (char.IsLetterOrDigit(words[i][0])) initials.Append(words[i][0]);
                if (initials.Length >= 2) return initials.ToString().ToUpperInvariant();
            }

            if (trimmed.Length <= 3) return trimmed.ToUpperInvariant();
            return trimmed.Substring(0, 3).ToUpperInvariant();
        }

        /// <summary>A text element with the game's font, used for every readout a style draws.</summary>
        public static Label Text(string text, int fontSize, Color color, Font font,
            TextAnchor align = TextAnchor.MiddleCenter, bool bold = true)
        {
            var label = new Label(text ?? "");
            label.style.fontSize = fontSize;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            label.style.color = color;
            ScorebugFont.ApplyTo(label, font);
            label.style.unityTextAlign = align;
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        /// <summary>
        /// Takes off the margins and padding the game's own theme gives a label. Where labels are
        /// stacked, or set in a row with no room to spare, those add up.
        /// </summary>
        public static Label Tighten(Label label)
        {
            label.style.marginTop = 0f;
            label.style.marginBottom = 0f;
            label.style.marginLeft = 0f;
            label.style.marginRight = 0f;
            label.style.paddingTop = 0f;
            label.style.paddingBottom = 0f;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
            return label;
        }

        // ---- for the styles that place everything themselves ----

        /// <summary>Corners from a run of x, y pairs: clockwise, for a <see cref="ScorebugPoly"/>.</summary>
        protected static List<Vector2> Corners(params float[] xy)
        {
            var corners = new List<Vector2>(xy.Length / 2);
            for (int i = 0; i + 1 < xy.Length; i += 2) corners.Add(new Vector2(xy[i], xy[i + 1]));
            return corners;
        }

        /// <summary>Puts an element at a place of its own instead of leaving it to the row.</summary>
        protected static T At<T>(T element, float left, float top, float width, float height) where T : VisualElement
        {
            element.style.position = Position.Absolute;
            element.style.left = left;
            element.style.top = top;
            element.style.width = width;
            element.style.height = height;
            return element;
        }

        /// <summary>
        /// A block in a team's colour, cut to a shape: its gradient if it has one, and its border.
        /// The counterpart of a <see cref="Box"/> with <see cref="Border"/> and
        /// <see cref="MaybeGradient"/> called on it.
        /// </summary>
        internal static ScorebugPoly TeamShape(ScorebugBuildContext ctx, List<Vector2> corners, bool blue)
        {
            var c = ctx.Config;
            var shape = new ScorebugPoly(corners, Faded(blue ? ctx.BlueTeamColor : ctx.RedTeamColor, c));
            if (c.enableGradients)
                shape.SetGradient(
                    Faded(Hex(blue ? c.blueGradientLeftColorHex : c.redGradientLeftColorHex,
                        blue ? new Color(0.15f, 0.35f, 0.75f) : new Color(0.85f, 0.15f, 0.15f)), c),
                    Faded(Hex(blue ? c.blueGradientRightColorHex : c.redGradientRightColorHex,
                        blue ? new Color(0.12f, 0.23f, 0.54f) : new Color(0.6f, 0.11f, 0.11f)), c));
            shape.SetBorder(c.borderWidth, Faded(TeamEdge(c, blue), c));
            return shape;
        }

        /// <summary>A team's border colour.</summary>
        protected static Color TeamEdge(ScoreboardConfig c, bool blue)
        {
            return Hex(blue ? c.blueBorderColorHex : c.redBorderColorHex,
                blue ? new Color(0.12f, 0.23f, 0.54f, 1f) : new Color(0.60f, 0.11f, 0.11f, 1f));
        }

        /// <summary>
        /// A block in the period's colours or the clock's, bordered, at a place of its own.
        /// </summary>
        protected static VisualElement ClockBox(ScorebugBuildContext ctx, bool period,
            float left, float top, float width, float height)
        {
            var c = ctx.Config;
            var box = Box(width, height, Faded(period
                ? Hex(c.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f))
                : Hex(c.timeBoxColorHex, new Color(0.3f, 0.3f, 0.3f, 1f)), c));
            Border(box, c, period
                ? Hex(c.periodBoxBorderColorHex, new Color(0.05f, 0.05f, 0.05f, 1f))
                : Hex(c.timeBoxBorderColorHex, new Color(0.2f, 0.2f, 0.2f, 1f)));
            return At(box, left, top, width, height);
        }

        /// <summary>The period and the clock, reported to the parts.</summary>
        protected static Label PeriodText(ScorebugBuildContext ctx, ScorebugParts parts, int size)
        {
            parts.PeriodLabel = Tighten(Text("1ST", size, Hex(ctx.Config.periodTextColorHex, Color.white), ctx.Font));
            return parts.PeriodLabel;
        }

        protected static Label ClockText(ScorebugBuildContext ctx, ScorebugParts parts, int size)
        {
            parts.TimeLabel = Tighten(Text("5:00", size, Hex(ctx.Config.timeTextColorHex, Color.white), ctx.Font));
            return parts.TimeLabel;
        }

        /// <summary>A team's abbreviation, score and shot count, reported to the parts.</summary>
        protected static Label AbbrText(ScorebugBuildContext ctx, ScorebugParts parts, bool blue, int size)
        {
            var c = ctx.Config;
            var label = Tighten(Text(Abbreviate(blue ? c.blueTeamName : c.redTeamName), size,
                blue ? ctx.BlueTextColor : ctx.RedTextColor, ctx.Font));
            if (blue) parts.BlueNameLabel = label;
            else parts.RedNameLabel = label;
            return label;
        }

        protected static Label ScoreText(ScorebugBuildContext ctx, ScorebugParts parts, bool blue, int size)
        {
            var label = Tighten(Text("0", size, blue ? ctx.BlueTextColor : ctx.RedTextColor, ctx.Font));
            if (blue) parts.BlueScoreLabel = label;
            else parts.RedScoreLabel = label;
            return label;
        }

        protected static Label ShotsText(ScorebugBuildContext ctx, ScorebugParts parts, bool blue, int size, Color color)
        {
            var label = Tighten(Text("0", size, color, ctx.Font));
            if (blue) parts.BlueShotLabel = label;
            else parts.RedShotLabel = label;
            return label;
        }

        /// <summary>
        /// Fades a crest back for the text that goes over it. The crest and not its chip:
        /// UNCLIPPED LOGOS takes the crest out of the chip, and would leave the fade behind.
        /// </summary>
        protected static void Watermark(VisualElement logo)
        {
            if (logo != null) logo.style.opacity = 0.35f;
        }

        /// <summary>
        /// "SHOTS 12" on one line, or "12 SHOTS" the other way round.
        /// </summary>
        protected static VisualElement ShotsLine(ScorebugBuildContext ctx, ScorebugParts parts, bool blue,
            int size, Color color, bool countFirst = false)
        {
            var line = Box(-1f, -1f, Color.clear);
            line.style.flexDirection = countFirst ? FlexDirection.RowReverse : FlexDirection.Row;
            var caption = Tighten(Text("SHOTS", Mathf.Max(7, size - 3), color, ctx.Font));
            caption.style.opacity = 0.75f;
            var count = ShotsText(ctx, parts, blue, size, color);
            if (countFirst) count.style.marginRight = 4f;
            else count.style.marginLeft = 4f;
            line.Add(caption);
            line.Add(count);
            return line;
        }

        /// <summary>
        /// A label held to a row of a given height with nothing round it, for stacking rows whose
        /// heights have to add up to the block's.
        /// </summary>
        protected static Label Row(Label label, float height)
        {
            label.style.height = height;
            label.style.flexShrink = 0f;
            return Tighten(label);
        }

        /// <summary>A plain block: no picking, relative, children centred unless told otherwise.</summary>
        public static VisualElement Box(float width, float height, Color background)
        {
            var box = new VisualElement();
            if (width >= 0f) box.style.width = width;
            if (height >= 0f) box.style.height = height;
            box.style.backgroundColor = background;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.position = Position.Relative;
            box.style.flexShrink = 0f;
            box.pickingMode = PickingMode.Ignore;
            return box;
        }

        /// <summary>All four corners, for the rounded styles.</summary>
        public static void Round(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        /// <summary>An even border on all four sides, at the configured width and opacity.</summary>
        public static void Border(VisualElement element, ScoreboardConfig c, Color color)
        {
            float width = c != null ? Mathf.Max(0f, c.borderWidth) : 0f;
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
            Color faded = Faded(color, c);
            element.style.borderTopColor = faded;
            element.style.borderBottomColor = faded;
            element.style.borderLeftColor = faded;
            element.style.borderRightColor = faded;
        }

        /// <summary>
        /// Where a team logo sits inside the element it was added to, from the config's own sizes
        /// and offsets so those six sliders keep working on every style. Centred in the room the
        /// style gives it, then nudged by the offsets - a small chip on most styles, the whole
        /// 280 x 40 section on classic - see ScorebugMetrics.LogoAreaWidth. The one place this
        /// maths lives: the logo hotswap re-runs it rather than writing the offsets itself, so a
        /// hotswap can never put the logo somewhere the build would not have.
        ///
        /// Classic used to read the offsets as an absolute position from its section's top-left
        /// corner instead, which is why config v10 converts them: the two readings differ by half
        /// the room left over, and the migration subtracts exactly that so every bar drawn before
        /// the change is drawn the same way after it.
        /// </summary>
        /// <param name="chip">
        /// The crest chip to keep in step with the crest, when the caller knows it. Needed only
        /// once the crest has been lifted clear of the chip by UNCLIPPED LOGOS: the lifted crest's
        /// parent is then the scorebug container, so the chip cannot be found by looking upwards,
        /// and a chip left at the size the bug was built with falls out of step with the
        /// LogoAreaWidth this method centres the crest against - the crest drifts off the chip
        /// still drawn in the row, and because that width is shared by both teams, one team's
        /// slider moved the other team's crest. Null means look upwards, which is every call from
        /// a style's own Build.
        /// </param>
        public static void PlaceTeamLogo(VisualElement logo, ScorebugMetrics m, ScoreboardConfig c,
            bool blue, VisualElement chip = null)
        {
            if (logo == null || c == null) return;

            float width = blue ? c.blueLogoWidth : c.redLogoWidth;
            float height = blue ? c.blueLogoHeight : c.redLogoHeight;
            float offsetX = blue ? c.blueLogoOffsetX : c.redLogoOffsetX;
            float offsetY = blue ? c.blueLogoOffsetY : c.redLogoOffsetY;

            // What the slider's 50 is worth here - see ScorebugMetrics.TeamLogoScale. Applied
            // before anything else, so the chip fit below and the centring both work on the size
            // actually drawn.
            if (m != null && m.TeamLogoScale > 0f && m.TeamLogoScale != 1f)
            {
                width *= m.TeamLogoScale;
                height *= m.TeamLogoScale;
            }

            // The crest is drawn at the size the slider asks for, on every style, and whatever
            // hangs over the edge of the block it sits in is cropped by that block - unless
            // UNCLIPPED LOGOS has lifted it clear, in which case nothing crops it at all.
            //
            // There used to be a shrink here: a crest bigger than its chip was scaled back into
            // it. That was two bugs in one. It made TEAM LOGO SIZE look broken, because on Hoops
            // and Center Clock the chip is already the full height of its row and every size past
            // the shipped one came out identical. And it made the crop unreachable, because a
            // crest scaled to fit has nothing left hanging over the edge to cut - which is why
            // UNCLIPPED LOGOS had no visible effect on any of the seven styles that draw their
            // crest in a chip. The chip grows with the crest up to the height of the row, so a
            // crest inside the row still sits in a chip cut for it and nothing is cropped there
            // either.

            logo.style.width = width;
            logo.style.height = height;

            // The chip the crest grew with, kept in step. TEAM LOGO SIZE comes through here rather
            // than through a rebuild, so a chip left at the size the bug was built with would clip
            // the crest the slider has just made bigger. Only a style's own named chip is touched:
            // on classic the logo's parent is the whole team section and resizing that would take
            // the bar apart.
            //
            // The caller's chip wins over the logo's parent, because a crest standing proud has
            // been lifted out of its chip and its parent is the container - see the chip
            // parameter.
            VisualElement well = chip;
            if (well == null && logo.parent != null && logo.parent.name == LogoChipName)
                well = logo.parent;
            // Size only, never position. An earlier version of this also tried to keep an
            // absolutely placed chip - Hoops is the only style with one - centred as it resized,
            // by reading the chip's left and top back and shifting them. That read is a trap:
            // resolvedStyle.left is the position layout RESOLVED, which includes the offset the
            // parent's border contributes, not the inline value that was written. Adding the
            // difference back on every hotswap therefore walked the chip right and down by the
            // border width on every tick of the slider, and the crest with it. Nothing is lost by
            // leaving it out: the chip the style places absolutely is the one style whose chip
            // never changes size, because its chip and its row are both 48.
            if (m != null && well != null && well.name == LogoChipName && m.LogoAreaWidth > 0f)
            {
                well.style.width = m.LogoAreaWidth;
                well.style.height = m.LogoAreaHeight;
            }

            if (m != null && m.LogoAreaWidth > 0f)
            {
                logo.style.left = (m.LogoAreaWidth - width) / 2f + offsetX;
                logo.style.top = (m.LogoAreaHeight - height) / 2f + offsetY;
            }
            else
            {
                logo.style.left = offsetX;
                logo.style.top = offsetY;
            }
        }

        /// <summary>
        /// Draws a logo into an element at its own shape: scaled to fit the box, centred, never
        /// repeated and never stretched.
        ///
        /// The one place this is set. It used to be written out at each of the five places that
        /// put a logo on screen, and they did not agree: the league logo was given a texture and
        /// nothing else when the scorebug was built, so until something made the logo hotswap
        /// run - changing a logo file, a colour, anything - it was drawn to fill its box and a
        /// crest that was not the shape of that box came out stretched. It looked like the logo
        /// went fat at random; what it actually depended on was whether a hotswap had happened
        /// since the last rebuild.
        /// </summary>
        public static void FitBackgroundImage(VisualElement element, Texture2D texture)
        {
            if (element == null || texture == null) return;
            element.style.backgroundImage = new StyleBackground(texture);
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            element.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            element.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            element.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        }

        /// <summary>
        /// A team logo element, placed by <see cref="PlaceTeamLogo"/> and shaped the way
        /// HotswapLogos rewrites it.
        /// </summary>
        public static VisualElement TeamLogo(Texture2D texture, ScorebugMetrics m, ScoreboardConfig c, bool blue)
        {
            var logo = new VisualElement();
            logo.style.position = Position.Absolute;
            PlaceTeamLogo(logo, m, c, blue);
            logo.pickingMode = PickingMode.Ignore;
            if (texture != null)
            {
                FitBackgroundImage(logo, texture);
                logo.style.backgroundColor = new Color(0, 0, 0, 0);
            }
            else
            {
                logo.style.backgroundColor = new Color(1f, 1f, 1f, 0.2f);
            }
            return logo;
        }

        /// <summary>
        /// The chip a style's crest sits in, with the crest in it, reported to the parts. Empty
        /// but still taking its room when only the other team has a crest, and not laid out at
        /// all when neither does.
        /// </summary>
        protected static VisualElement CrestChip(ScorebugBuildContext ctx, ScorebugParts parts, bool blue)
        {
            var chip = Box(ctx.Metrics.LogoAreaWidth, ctx.Metrics.LogoAreaHeight, Color.clear);
            chip.name = LogoChipName;
            if (!HasCrests(ctx.Config)) chip.style.display = DisplayStyle.None;
            AddTeamLogo(chip, ctx, parts, blue);
            return chip;
        }

        /// <summary>Draws a team's crest into a block, if that team has one, and reports it.</summary>
        protected static void AddTeamLogo(VisualElement into, ScorebugBuildContext ctx,
            ScorebugParts parts, bool blue)
        {
            if (into == null || !ShowsTeamLogo(ctx.Config, blue)) return;

            var logo = TeamLogo(blue ? ctx.BlueLogo : ctx.RedLogo, ctx.Metrics, ctx.Config, blue);
            into.Add(logo);
            if (blue) parts.BlueTeamLogo = logo;
            else parts.RedTeamLogo = logo;
        }

        /// <summary>
        /// A small SHOTS readout - the count over a caption - for the styles with no room for
        /// classic's full column. Shots are the one stat the scorebug tracks itself for both
        /// teams, so every style carries them somewhere rather than only the wide ones.
        ///
        /// The count label comes back through <paramref name="label"/> for the caller to put on
        /// ScorebugParts: SetBlueShots and SetRedShots write a bare number into it.
        /// </summary>
        public static VisualElement ShotsChip(Color color, Font font, out Label label,
            int countSize = 11, int captionSize = 7)
        {
            var chip = new VisualElement();
            chip.style.flexDirection = FlexDirection.Column;
            chip.style.alignItems = Align.Center;
            chip.style.justifyContent = Justify.Center;
            chip.style.flexShrink = 0f;
            chip.pickingMode = PickingMode.Ignore;

            label = Text("0", countSize, color, font);
            chip.Add(label);

            // The caption is what makes a lone number read as shots rather than as a second
            // score. Dimmed so it never competes with the count above it.
            var caption = Text("SHOTS", captionSize, color, font);
            caption.style.opacity = 0.75f;
            chip.Add(caption);

            return chip;
        }

        /// <summary>
        /// A left-to-right gradient across a section, drawn as a run of strips because UI Toolkit
        /// has no gradient fill: one strip per pixel of the section, each 2px wide so they
        /// overlap. Two strips minimum, so t below can never divide by zero on a hairline chip.
        ///
        /// This is the mod's most expensive piece of UI - a gradient on both teams builds one
        /// VisualElement per pixel per section on every rebuild, and a rebuild happens on every
        /// colour change. A coarser step would cost less and look the same, but the classic
        /// layout has to stay pixel-identical across this change, so the step stays at 1 for
        /// every style rather than splitting the maths in two. No style here draws a chip wider
        /// than classic's 280, so none of them makes the cost worse. Worth replacing with a real
        /// gradient fill if it ever shows up in a frame-time profile.
        /// </summary>
        /// <param name="c">
        /// The config, so the run starts at the configured opacity. Without it the gradient is
        /// drawn solid and SCOREBOARD OPACITY only reaches it the next time the slider moves -
        /// a bar built at 50% came up with opaque team fills and faded everything else.
        /// </param>
        public static void Gradient(VisualElement section, float sectionWidth, Color left, Color right,
            ScoreboardConfig c = null)
        {
            // The strips live in a fill of their own rather than going straight into the section.
            //
            // Each strip is placed by an absolute `left`, and Yoga reads a position on an absolute
            // child as an offset from its parent's LEADING edge - which on a row laid out in
            // reverse is the right-hand one. Dropped straight into a RowReverse block the whole
            // gradient came out mirrored, which is why the mirrored styles could not simply
            // reverse their rows. Inside a fill of its own the strips never see the block's flex
            // direction at all.
            //
            // It also leaves the block holding one child instead of several hundred, which is what
            // makes the child order of these rows readable - and child order is paint order, so it
            // is what decides whether a crest spilling out of its chip goes behind the team name
            // or over it.
            var fill = new VisualElement();
            fill.name = GradientFillName;
            fill.style.position = Position.Absolute;
            fill.style.left = 0;
            fill.style.top = 0;
            fill.style.right = 0;
            fill.style.bottom = 0;
            fill.pickingMode = PickingMode.Ignore;
            if (c != null) fill.style.opacity = Mathf.Clamp01(c.scoreboardOpacity);
            section.Add(fill);

            int stripCount = Mathf.Max(2, Mathf.RoundToInt(sectionWidth));
            for (int i = 0; i < stripCount; i++)
            {
                var strip = new VisualElement();
                strip.style.position = Position.Absolute;
                strip.style.left = i;
                strip.style.width = 2;
                // Stretched between top and bottom rather than given a height of 100%. The fill
                // around these gets its own height by being stretched too, and a percentage
                // resolved against a parent that has no height of its own is a question with no
                // good answer; two defined edges is one.
                strip.style.top = 0;
                strip.style.bottom = 0;

                float t = i / (float)(stripCount - 1);
                Color color = Color.Lerp(left, right, t);
                color.a = 1f;
                strip.style.backgroundColor = color;
                fill.Add(strip);
            }
        }

        /// <summary>The gradient for a team section, if the config asks for one.</summary>
        public static void MaybeGradient(VisualElement section, float width, ScoreboardConfig c, bool blue)
        {
            if (c == null || !c.enableGradients) return;
            if (blue)
                Gradient(section, width,
                    Hex(c.blueGradientLeftColorHex, new Color(0.15f, 0.35f, 0.75f)),
                    Hex(c.blueGradientRightColorHex, new Color(0.12f, 0.23f, 0.54f)), c);
            else
                Gradient(section, width,
                    Hex(c.redGradientLeftColorHex, new Color(0.85f, 0.15f, 0.15f)),
                    Hex(c.redGradientRightColorHex, new Color(0.6f, 0.11f, 0.11f)), c);
        }
    }
}
