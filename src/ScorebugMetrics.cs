using UnityEngine;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Which edge of the scorebug a popup leaves by. Down is the original, and what every style
    /// still does unless the config says otherwise; Up is the bottom-anchor case. Left and Right
    /// are for the tall styles - Stacked and Hoops - where there is more room beside the bug than
    /// under it, and a card sliding down covers a chunk of the rink that a card sliding sideways
    /// does not.
    /// </summary>
    public enum ScorebugPopupExit
    {
        Down,
        Up,
        Left,
        Right
    }

    /// <summary>
    /// A popup's clipping well and the two ends of its slide, worked out together because they are
    /// one piece of arithmetic: the well is cut to the strip the popup travels into, and the popup
    /// rests exactly one of its own dimensions clear of that strip, so none of it is drawn.
    ///
    /// Returned as a unit rather than as five separate lookups. The five used to be called one at a
    /// time at each of the popups, which worked while every popup moved along the same axis in the
    /// same direction; with four possible exits it is four times the chance of one call site
    /// reading the well from one axis and the slide from the other.
    /// </summary>
    public struct PopupPlacement
    {
        /// <summary>The well, in scoreboardContainer coordinates.</summary>
        public float WellLeft;
        public float WellTop;
        public float WellWidth;
        public float WellHeight;

        /// <summary>True when the slide drives style.left rather than style.top.</summary>
        public bool Horizontal;

        /// <summary>The popup's own style.left or style.top while hidden: outside the well.</summary>
        public float Rest;

        /// <summary>The same, slid out: flush with the well, which is flush with the scorebug.</summary>
        public float Out;
    }

    /// <summary>
    /// The scorebug's resolved geometry, in scoreboard-local pixels.
    ///
    /// Every popup, overlay and summary is a child of scoreboardContainer and is placed in these
    /// coordinates, so they follow the scorebug's position and scale for free. This class is the
    /// one place that knows where a section sits: the numbers used to be consts on a static
    /// ScorebugAnchor class, which pinned the whole mod to a single 780x41 layout and left the
    /// same literals copied into the popup and league-logo code.
    ///
    /// The geometry itself now comes from the active <see cref="ScorebugStyle"/>: each style lays
    /// its sections out from the same config sliders and fills the fields below, and <see
    /// cref="For(ScoreboardConfig)"/> is only the dispatcher. The five named areas (blue, league,
    /// red, period, time) are what the popups line up with, so a style maps its own shape onto
    /// them - Center Clock has no league strip, for instance, so its league area is a zero-width
    /// slice at the centre column and nothing is drawn there.
    /// </summary>
    public sealed class ScorebugMetrics
    {
        /// <summary>Classic's team section width. Other styles size their teams themselves.</summary>
        public const float TeamSectionWidth = 280f;

        /// <summary>Classic's section height.</summary>
        public const float SectionHeight = 40f;

        /// <summary>
        /// Classic's container is one pixel taller than its sections, which with
        /// alignItems=Center leaves the row centred in it. Kept exactly as the original layout
        /// had it: the popups' slide target is measured against the section height, not this one,
        /// and the 1px is what closes the hairline gap under the scorebug during a slide.
        /// </summary>
        public const float ContainerPadding = 1f;

        /// <summary>The style these numbers were resolved for.</summary>
        public string StyleId { get; set; }

        /// <summary>Total size of scoreboardContainer.</summary>
        public float Width { get; set; }
        public float Height { get; set; }

        /// <summary>
        /// Height of the drawn rows themselves, which on classic is 1px less than the container.
        /// Popups slide to this, not to <see cref="Height"/>.
        /// </summary>
        public float ContentHeight { get; set; }

        public float BlueLeft { get; set; }
        public float BlueWidth { get; set; }
        public float LeagueLeft { get; set; }
        public float LeagueWidth { get; set; }
        public float RedLeft { get; set; }
        public float RedWidth { get; set; }
        public float PeriodLeft { get; set; }
        public float PeriodWidth { get; set; }
        public float TimeLeft { get; set; }
        public float TimeWidth { get; set; }

        public float BlueRight { get { return BlueLeft + BlueWidth; } }
        public float RedRight { get { return RedLeft + RedWidth; } }
        public float PeriodRight { get { return PeriodLeft + PeriodWidth; } }

        /// <summary>Centre of the league logo strip: where the league logo is anchored.</summary>
        public float LeagueCenterX { get { return LeagueLeft + LeagueWidth / 2f; } }

        /// <summary>
        /// The period and time boxes together. The lineup popup's production column lines up
        /// with this block, and the time section is sized to it so it cannot squeeze its boxes.
        /// A style that stacks the period above the clock reports the column once, so this comes
        /// out as that column rather than as the sum of two side-by-side boxes.
        /// </summary>
        public float ClockBlockLeft { get { return Mathf.Min(PeriodLeft, TimeLeft); } }
        public float ClockBlockWidth
        {
            get
            {
                float right = Mathf.Max(PeriodRight, TimeLeft + TimeWidth);
                return Mathf.Max(0f, right - ClockBlockLeft);
            }
        }

        /// <summary>
        /// Which way LEAGUE LOGO X pushes on this style: 1 as written, -1 mirrored.
        ///
        /// Only a flipped layout whose league strip has changed sides mirrors it. Stacked hangs a
        /// third of its roundel off the outer edge of the bug, and that is an offset in the
        /// config; with the strip moved to the other side the same number would push the roundel
        /// inwards, over the team rows.
        /// </summary>
        public float LeagueNudgeSign
        {
            get { return _leagueNudgeSign; }
            set { _leagueNudgeSign = value; }
        }
        private float _leagueNudgeSign = 1f;

        /// <summary>
        /// Centre of the league strip down the bug's height, or NaN for the middle of the bug.
        /// NaN on every bar, whose strip runs the full height; a style that stacks its blocks
        /// down a column has the strip somewhere in the middle of the pile and says where.
        /// </summary>
        public float LeagueCenterY
        {
            get { return _leagueCenterY; }
            set { _leagueCenterY = value; }
        }
        private float _leagueCenterY = float.NaN;

        /// <summary>
        /// The chip a style draws its team logos into, when it anchors them rather than placing
        /// them absolutely. Zero means absolute: the classic bar reads blueLogoOffsetX/Y as a
        /// position from its section's top-left corner, which is what those sliders have always
        /// meant there. Every other style centres the logo in a chip far smaller than classic's
        /// 280 x 40 section, so for those the same sliders are a nudge from that centre - the
        /// league logo has worked this way since it was anchored.
        /// </summary>
        public float LogoAreaWidth { get; set; }
        public float LogoAreaHeight { get; set; }

        /// <summary>
        /// The room a team crest has inside the bar on this style: the height of the row the crest
        /// sits in. The chip grows with TEAM LOGO SIZE up to this and no further, because past it
        /// there is nothing left inside the bar to grow into.
        ///
        /// It is not where the slider stops. A crest asked to be bigger than this is lifted clear
        /// of the bar and drawn at the size asked for - see <see cref="LogoStandsProud"/>. It used
        /// to be a hard ceiling, and on the styles whose chip already fills its row - Hoops at 48
        /// in a 48 row, Center Clock at 44 in a 44 - that made the slider do nothing whatsoever in
        /// the upward direction, while on the rest it bought between five and twelve pixels.
        ///
        /// Zero means no room measured, which is classic: there the crest has always been allowed
        /// to stand taller than its 40-pixel section and be cut by it.
        /// </summary>
        public float LogoRoom { get; set; }

        /// <summary>
        /// True when that team's crest is bigger than the room the style has for it, or when
        /// UNCLIPPED LOGOS says so outright. Then it is not shrunk to the chip, and the scorebug
        /// lifts it out of the row into the container so nothing crops it: the crest stands over
        /// the bar the way a broadcast crest does.
        ///
        /// This is what makes TEAM LOGO SIZE work over its whole range on every style. Inside the
        /// room the crest stays in its chip, which is the tidy look and still what the shipped 50
        /// gives; past the room the only choices were to stop honouring the slider or to let the
        /// crest out, and a slider that stops honouring itself reads as broken.
        ///
        /// One per team, because the sliders are per team. Deciding it once from the larger of the
        /// two meant taking blue over 50 lifted red out of its row as well, and both crests moved
        /// for a change to one of them.
        /// </summary>
        public bool BlueLogoStandsProud { get; set; }
        public bool RedLogoStandsProud { get; set; }

        /// <summary>Either crest. The rebuild-or-hotswap question is about the tree, so it is.</summary>
        public bool LogoStandsProud
        {
            get { return BlueLogoStandsProud || RedLogoStandsProud; }
        }

        // LogoFitsArea used to sit here: whether the area above was a ceiling as well as a centre,
        // true on every style but classic. It is gone because the answer is now "no" everywhere.
        // A crest is drawn at the size the slider asks for and the block it sits in crops what
        // will not fit - which is what classic has always done - and UNCLIPPED LOGOS lifts it
        // clear of that block. Scaling the crest back into its chip instead both made the slider
        // look broken past 50 and left the crop unreachable, so there was no setting at all on
        // the chip styles where the switch changed anything you could see.
        // See ScorebugStyle.PlaceTeamLogo and ScorebugStyle.TeamLogoArea.

        /// <summary>
        /// What the LOGO SIZE slider is worth on this style, so one number can read the same
        /// everywhere and still draw right. 1 on the styles that put a crest in a chip: there 50
        /// is already larger than the chip. 2 on the classic bar, whose team section is 280 x 40
        /// and where a 50-pixel crest is lost - a 100 is what that bar wants, and has always had.
        /// </summary>
        public float TeamLogoScale
        {
            get { return _teamLogoScale; }
            set { _teamLogoScale = value; }
        }
        private float _teamLogoScale = 1f;

        /// <summary>Width of the stat popups, from the config.</summary>
        public float StatPopupWidth { get; set; }

        /// <summary>
        /// Height of the stat popups. From the config, unless the style has sent them out of the
        /// side and wants them cut to the block they now sit beside: a popup leaving the bottom of
        /// the bar is a tab under it and any height reads as deliberate, but one leaving the side
        /// sits against a row, and a 22-pixel tab floating halfway up a 42-pixel row reads as a
        /// mistake. See <see cref="ScorebugStyle.ApplyPopupExits"/>.
        /// </summary>
        public float StatPopupHeight { get; set; }

        /// <summary>
        /// Where the shot-speed and save-percentage popups sit. On a left-to-right bar each one
        /// is flush with the right edge of its own team section, under the SHOTS column - see
        /// <see cref="FlushStatPopups"/>. A style whose teams share a horizontal span sets these
        /// itself, or both popups would come out on top of each other.
        /// </summary>
        public float BlueStatPopupLeft { get; set; }
        public float RedStatPopupLeft { get; set; }

        /// <summary>
        /// Puts each stat popup's right edge flush with its team section's right edge. These were
        /// consts of 200 and 500, which only lands flush while statPopupWidth is its default 80 -
        /// a preset pack that widened it pushed the popup out past the section. Call after the
        /// team sections and <see cref="StatPopupWidth"/> are set.
        /// </summary>
        public void FlushStatPopups()
        {
            BlueStatPopupLeft = BlueRight - StatPopupWidth;
            RedStatPopupLeft = RedRight - StatPopupWidth;
        }

        /// <summary>Goal and win overlays cover the whole scorebug during the animation.</summary>
        public float OverlayLeft { get { return 0f; } }
        public float OverlayTop { get { return 0f; } }
        public float OverlayWidth { get { return Width; } }
        public float OverlayHeight { get { return Height; } }

        /// <summary>
        /// Whether the goal and win banners run up the bug instead of across it. A bug several
        /// times taller than it is wide has no line across it long enough for a team name, so
        /// the same banner is drawn turned a quarter turn, the way a spine is lettered.
        /// </summary>
        public bool OverlayVertical { get; set; }

        /// <summary>
        /// Whether the banners set their words one under another. A bug too narrow for a line of
        /// text but too wide to letter like a spine has the height to stack them instead.
        /// </summary>
        public bool OverlayStacked { get; set; }

        /// <summary>The angle the banner's text rests at. The rock and the pulse play about it.</summary>
        public float OverlayTextAngle { get { return OverlayVertical ? -90f : 0f; } }

        /// <summary>The length and thickness of the strip the banner's text is set in.</summary>
        public float OverlayTextLength { get { return OverlayVertical ? OverlayHeight : OverlayWidth; } }
        public float OverlayTextThickness { get { return OverlayVertical ? OverlayWidth : OverlayHeight; } }

        /// <summary>
        /// Type size for GOAL! and the win banner, so the wipe fills its bug instead of
        /// overhanging it. This was a hardcoded 48, which is right for classic's 40px rows and
        /// far too big for a 26px Minimal bar - the text spilled past both ends of the bug it was
        /// supposed to be covering.
        ///
        /// Height sets it, width caps it: a tall narrow bug (Stacked is 300 x 84) would otherwise
        /// pick a size from its height that cannot fit the banner across its width.
        ///
        /// The width factor allows for the longest thing the banner ever says - "&lt;TEAM&gt; HAT
        /// TRICK!", around fifteen characters - and for the 1.3x pulse the label plays at the top
        /// of the animation. Without that headroom the pulse pushed the ends of the word out past
        /// the overlay, which clips them. Classic still comes out at exactly 48 (40 * 1.2, under
        /// its width cap of 74), so the animation it has always drawn is unchanged.
        /// </summary>
        public int OverlayFontSize
        {
            get
            {
                // Turned on its side, the bug's width is what the letters stand in and its height
                // is what the line runs along. Less of the width than a bar gives of its height:
                // the pulse grows the text sideways here, towards the two near edges.
                float fromHeight = OverlayVertical ? Width * 0.5f : ContentHeight * 1.2f;
                float fromWidth = OverlayTextLength * 0.095f;
                return Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(fromHeight, fromWidth)), 10, 64);
            }
        }

        // UnclippedLogos used to sit here, a copy of the config's toggle carried on the metrics.
        // Nothing read it: the switch is answered by BlueLogoStandsProud and RedLogoStandsProud
        // above, which say per team whether the crest is lifted clear of its row, and a style sets
        // those through ScorebugStyle.TeamLogoArea. It is gone rather than left write-only because
        // a property that names the toggle and does nothing is exactly the trap it turned out to
        // be: the classic bar sets its own logo metrics by hand, never called TeamLogoArea, and so
        // never set either flag - UNCLIPPED LOGOS did nothing whatsoever on the default style.

        /// <summary>
        /// The width the lineup popup's three side-by-side columns - away, home, production -
        /// need before the names in them stop being readable. A style narrower than this gets the
        /// stacked lineup instead: see <see cref="StackedLineup"/>.
        /// </summary>
        public float LineupReadableWidth { get; set; }

        /// <summary>
        /// Lineup and summary popups are exactly as wide as the scorebug they hang off, at every
        /// style, so nothing ever overhangs the bar it belongs to.
        ///
        /// They used to be laid out at <see cref="LineupReadableWidth"/> and then scaled down to
        /// the bug's width, which kept the proportions but took the lineup's 7px type down to
        /// about 4px under a 440px capsule - legible in a screenshot, not in a game. A narrow
        /// scorebug now gets a layout drawn for it rather than a wide one squeezed into it.
        /// </summary>
        public float CenteredPopupWidth { get { return CardWidth > 0f ? CardWidth : Width; } }

        /// <summary>
        /// A width of the style's own for those popups, or zero for the bug's.
        ///
        /// For a style whose cards never sit under the bug. A card beside a tall column has
        /// nothing to line its width up with, and cut to the column's own hundred pixels it
        /// could not hold a name.
        /// </summary>
        public float CardWidth { get; set; }

        /// <summary>
        /// Where a centred popup starts: the scorebug's own left edge, unless the style's bottom
        /// edge is shorter than the bug and starts further in. Goes with <see cref="CardWidth"/>.
        /// </summary>
        public float CenteredPopupLeft { get; set; }

        /// <summary>Classic's width: the one every popup's type sizes were chosen at.</summary>
        public const float ClassicPopupWidth = 780f;

        /// <summary>
        /// Whether the popups have to be drawn for a narrow bug rather than for classic's 780px
        /// bar: a two-line goal card, two leaders a category instead of three, a single-column
        /// game summary and the stacked lineup. Every style but classic is narrow by this test -
        /// classic reports no readable width at all, so it keeps every layout it has ever had.
        /// </summary>
        public bool CompactPopups
        {
            get
            {
                return CenteredPopupWidth > 0f && LineupReadableWidth > 0f
                    && CenteredPopupWidth < LineupReadableWidth;
            }
        }

        /// <summary>
        /// Whether this scorebug is too narrow for the lineup's three columns, and should get the
        /// stacked layout: the two teams one above the other across the full width, with the
        /// production credits on a row of their own underneath.
        /// </summary>
        public bool StackedLineup { get { return CompactPopups; } }

        /// <summary>
        /// How big the summary panels' type is, as a fraction of the sizes classic draws them at.
        /// Classic is exactly 1, so the panels it has always shown are unchanged; a 300px bug
        /// cannot carry 38px scores, a 70px CLOSE button and 24px of side padding, so it gets the
        /// same panel drawn smaller rather than the same panel cut off at its edges.
        ///
        /// Floored above the point where a roster line stops being readable: below that the panel
        /// shows less rather than shrinking further.
        /// </summary>
        public float SummaryScale
        {
            get
            {
                if (CenteredPopupWidth <= 0f) return 1f;
                return Mathf.Clamp(CenteredPopupWidth / ClassicPopupWidth, 0.62f, 1f);
            }
        }

        // ---- popup containment ----
        //
        // A popup slides out of the scorebug. It used to be parked behind the bug and left to the
        // bug to cover, which only hides a popup no taller than the bug: a 122px lineup card
        // behind a 26px Minimal bar left 96px of itself permanently on show, and the end-of-game
        // panel - as tall as its own content - appeared whole and then nudged down by the height
        // of the bar instead of sliding out from under it.
        //
        // So a popup is not a direct child of the container. It goes in a well: a box with
        // overflow:hidden covering exactly the strip the popup travels into, and no part of the
        // bug at all. At rest the popup is pushed a full height clear of the well and so is not
        // drawn anywhere; it slides to the well's own top edge, which is the bug's edge, and is
        // then fully on show.
        //
        // Covering none of the bug is the point. The well used to cover the bug as well and park
        // the popup inside it, counting on the bug to paint over that part - and a bug with
        // rounded corners does not paint over all of it. Through those corners a tucked-away
        // popup showed as a sliver of itself: a few pixels of dropdown in the curve of a Center
        // Clock, a Minimal plate or a Pill. Nothing is hidden behind the bug now, so there is no
        // corner for it to show through, whatever shape the style is. It also means a popup can
        // be any height at all and still look contained.

        /// <summary>A popup height usable in arithmetic, whatever the caller passed.</summary>
        private float SanePopupHeight(float popupHeight)
        {
            if (float.IsNaN(popupHeight) || float.IsInfinity(popupHeight) || popupHeight <= 0f)
                return Mathf.Max(0f, PopupSlideTo);
            return popupHeight;
        }

        /// <summary>A popup width usable in arithmetic, whatever the caller passed.</summary>
        private float SanePopupWidth(float popupWidth)
        {
            if (float.IsNaN(popupWidth) || float.IsInfinity(popupWidth) || popupWidth <= 0f)
                return Mathf.Max(1f, Width);
            return popupWidth;
        }

        /// <summary>
        /// The well and the slide for one popup, by the edge it leaves.
        ///
        /// All four exits are the same shape: the well is the strip just outside one edge of the
        /// scorebug, exactly the size of the popup along the axis it travels, and the popup rests
        /// one full size clear of it on the near side - entirely outside the well, so nothing of
        /// it is drawn - and slides to the well's own near edge, which is the bug's edge, where it
        /// is entirely inside. Only the axis and the sign change.
        /// </summary>
        /// <param name="sideTop">
        /// Where a sideways popup sits along the bug's height, or NaN to centre it. The exact
        /// counterpart of <see cref="BlueStatPopupLeft"/> for a popup that leaves by the side: on
        /// Stacked the two stat popups take a team row each, and without it both would be centred
        /// in the same place and the second would cover the first.
        /// </param>
        public PopupPlacement PlacePopup(ScorebugPopupExit exit, float popupWidth, float popupHeight,
            float sideTop = float.NaN)
        {
            float h = SanePopupHeight(popupHeight);
            float w = SanePopupWidth(popupWidth);
            var p = new PopupPlacement();

            if (exit == ScorebugPopupExit.Left || exit == ScorebugPopupExit.Right)
            {
                p.Horizontal = true;
                p.WellWidth = w;
                p.WellHeight = h;
                // Where the style asked for, else: a popup shorter than the bug lines up with the
                // middle of it rather than sitting against an edge, and one taller than the bug
                // hangs over by the same share of the excess as the bug sits down the screen -
                // all of it below a bug at the top, all of it above one at the bottom. That is
                // the rule the bug itself is placed by, so a card that fits the screen is on it.
                p.WellTop = !float.IsNaN(sideTop) ? sideTop
                    : h <= Height ? Mathf.Round((Height - h) / 2f)
                    : Mathf.Round((Height - h) * Mathf.Clamp01(ScreenY / 100f));
                p.WellLeft = exit == ScorebugPopupExit.Right ? Width : -w;
                p.Rest = exit == ScorebugPopupExit.Right ? -w : w;
                p.Out = 0f;
                return p;
            }

            p.Horizontal = false;
            p.WellLeft = 0f;
            p.WellWidth = Width;
            p.WellHeight = h;
            p.WellTop = exit == ScorebugPopupExit.Up ? -h : Mathf.Max(0f, PopupSlideTo);
            p.Rest = exit == ScorebugPopupExit.Up ? h : -h;
            p.Out = 0f;
            return p;
        }

        // ---- the referee's strip ----
        //
        // Where the calls and the penalty clocks come out - see
        // CustomBroadcastScoreboard.Notices. One strip along the straight part of the edge the
        // popups leave by, or a tab a team out of the side for the styles with no such edge.

        /// <summary>The straight part of the bug's open edge.</summary>
        public float StripLeft { get; set; }
        public float StripWidth { get; set; }

        /// <summary>Whether each team has a tab of its own out of the side instead.</summary>
        public bool StripSideways { get; set; }

        /// <summary>Which side each team's tab leaves by, and how far down the bug it starts.</summary>
        public ScorebugPopupExit BlueStripExit { get; set; }
        public ScorebugPopupExit RedStripExit { get; set; }
        public float BlueStripTop { get; set; }
        public float RedStripTop { get; set; }

        /// <summary>How wide a team's tab is: a number, a name cut short and a clock.</summary>
        public const float StripTabWidth = 170f;

        /// <summary>
        /// Finds the straight part of the edge the strip comes out of, from the style's own
        /// outline: the whole of it on a plain bar, short of the round ends on a capsule, and the
        /// second row's own width on Touchline.
        /// </summary>
        private void FitStrip(ScorebugStyle style, ScoreboardConfig c)
        {
            var corners = new System.Collections.Generic.List<Vector2>();
            var rects = new System.Collections.Generic.List<Rect>();
            float inset = 0f;

            if (!style.OutlineShape(this, c, corners))
            {
                style.Silhouette(this, c, rects);
                foreach (Rect r in rects)
                {
                    corners.Add(new Vector2(r.xMin, r.yMin));
                    corners.Add(new Vector2(r.xMax, r.yMin));
                    corners.Add(new Vector2(r.xMax, r.yMax));
                    corners.Add(new Vector2(r.xMin, r.yMax));
                }
                inset = Mathf.Max(0f, style.OverlayCornerRadius);
            }

            float edge = PopupsSlideUp ? float.MaxValue : float.MinValue;
            foreach (Vector2 p in corners) edge = PopupsSlideUp ? Mathf.Min(edge, p.y) : Mathf.Max(edge, p.y);

            float left = float.MaxValue, right = float.MinValue;
            foreach (Vector2 p in corners)
            {
                if (Mathf.Abs(p.y - edge) > 0.5f) continue;
                left = Mathf.Min(left, p.x);
                right = Mathf.Max(right, p.x);
            }

            if (right - left - inset * 2f < 1f) { left = 0f; right = Width; inset = 0f; }
            StripLeft = left + inset;
            StripWidth = right - left - inset * 2f;
        }

        /// <summary>
        /// How far down the screen the bug sits, 0 to 100, for placing a side card taller than
        /// the bug. Filled in by <see cref="For(ScorebugStyle, ScoreboardConfig)"/>.
        /// </summary>
        public float ScreenY { get; set; }

        /// <summary>
        /// The exit the popups that span the bug use - the lineup card and the three summaries.
        /// Set from <see cref="PopupsSlideUp"/> and then given to the style to override, so a
        /// style with room beside it can send its cards that way instead.
        /// </summary>
        public ScorebugPopupExit CardExit { get; set; }

        /// <summary>
        /// The exits for the two stat popups, separately: on Hoops they take one end of the bug
        /// each, which is the whole point of letting a style place them. Everywhere else they
        /// match <see cref="CardExit"/>.
        /// </summary>
        public ScorebugPopupExit BlueStatExit { get; set; }
        public ScorebugPopupExit RedStatExit { get; set; }

        /// <summary>
        /// Where each popup sits along the bug's height when it leaves by the side, NaN meaning
        /// "centre it". Only a style that sends popups sideways sets these, and only where centred
        /// is the wrong answer: Stacked gives each stat popup the team row it belongs to.
        /// </summary>
        public float BlueStatPopupTop { get; set; }
        public float RedStatPopupTop { get; set; }
        public float CardPopupTop { get; set; }

        /// <summary>Whether any popup on this style leaves sideways rather than up or down.</summary>
        public bool AnyPopupExitsSideways
        {
            get { return IsSideways(CardExit) || IsSideways(BlueStatExit) || IsSideways(RedStatExit); }
        }

        public static bool IsSideways(ScorebugPopupExit exit)
        {
            return exit == ScorebugPopupExit.Left || exit == ScorebugPopupExit.Right;
        }

        // ---- popup card rows ----
        //
        // Every row in the lineup, goal, period and game cards is laid out at an explicit height,
        // so a card's total height is arithmetic rather than a guess. A guessed height either
        // clips the card's own last row or leaves a band of dead space under the content, and
        // because the height is also how far the card travels, a wrong guess shows up as a card
        // that will not tuck itself fully back behind the bug.

        public const float StackedRowHeight = 12f;
        public const float StackedRowGap = 2f;

        /// <summary>A team header over a forwards row over a defence-and-goalie row.</summary>
        public const float StackedTeamBlockHeight = (StackedRowHeight + StackedRowGap) * 3f;

        /// <summary>Divider, its padding, and a role over a name.</summary>
        public const float StackedCreditsHeight = 28f;

        /// <summary>The 5px above and below the content of every card.</summary>
        public const float PopupVerticalPadding = 10f;

        /// <summary>Two team blocks and a production footer, inside the card's padding.</summary>
        public const float StackedLineupHeight =
            StackedTeamBlockHeight * 2f + StackedCreditsHeight + PopupVerticalPadding;

        /// <summary>
        /// The height the lineup popup needs. The stacked layout puts the two teams on top of
        /// each other instead of side by side and adds a production row below them, so it needs
        /// more room - taken as a floor rather than a replacement, so anyone who has already
        /// dragged LINEUP HEIGHT taller keeps their number.
        /// </summary>
        public float LineupHeight(float configured)
        {
            if (!StackedLineup) return configured;
            return Mathf.Max(configured, StackedLineupHeight);
        }

        public const float SummaryCategoryTitleHeight = 12f;   // 8px title plus its margin
        public const float SummaryLeaderRowHeight = 9f;         // 6px name plus its margin
        public const float SummaryGoalieGap = 5f;
        public const float GoalCardLineHeight = 11f;

        /// <summary>Leaders shown per category: three at classic, two on a narrow bug.</summary>
        public int SummaryLeadersPerCategory { get { return CompactPopups ? 2 : 3; } }

        /// <summary>One category: its heading over the leaders under it.</summary>
        public float LeaderBlockHeight
        {
            get
            {
                return SummaryCategoryTitleHeight
                    + SummaryLeaderRowHeight * SummaryLeadersPerCategory;
            }
        }

        /// <summary>
        /// The height the period summary needs for the rows it is about to draw, as a floor over
        /// the configured height. End of game adds a goalie block under the leaders, and that is
        /// what used to push the card out through the bottom of its own box.
        /// </summary>
        public float PeriodSummaryHeight(float configured, bool withGoalies)
        {
            float needed = LeaderBlockHeight + PopupVerticalPadding;
            if (withGoalies) needed += SummaryGoalieGap + LeaderBlockHeight;
            return Mathf.Max(configured, needed);
        }

        /// <summary>
        /// The height the goal card needs. Classic keeps the single line it has always drawn; a
        /// narrow bug cannot fit scorer and assists on one line at a readable size, so it gets
        /// two lines and the room for them.
        /// </summary>
        public float ScoringSummaryHeight(float configured)
        {
            if (!CompactPopups) return configured;
            return Mathf.Max(configured, GoalCardLineHeight * 2f + PopupVerticalPadding);
        }

        /// <summary>A length from the classic end-of-game panel, at this bug's panel size.</summary>
        public float SummaryPx(float classic) { return Mathf.Round(classic * SummaryScale); }

        /// <summary>A type size from the classic panel, never shrunk past legible.</summary>
        public int SummaryPt(int classic)
        {
            return Mathf.Max(7, Mathf.RoundToInt(classic * SummaryScale));
        }

        /// <summary>
        /// How many player rows each team gets in the end-of-game panel, inside a ceiling of
        /// <paramref name="cap"/> pixels, once the rows that are always there have taken their
        /// share. Zero is a legitimate answer: a low ceiling shows the score and the team totals
        /// and leaves the roster out, which reads far better than a roster cut off halfway down
        /// its third name.
        ///
        /// The row height is deliberately generous. Over-counting costs a line of roster;
        /// under-counting leaves a half-drawn row against the bottom edge of the panel.
        /// </summary>
        public int GameSummaryRosterRows(float cap, bool hasStars)
        {
            float rowHeight = SummaryPx(17);
            if (rowHeight <= 0f) return 0;

            float fixedRows =
                  SummaryPx(14) + SummaryPx(18) + 4f        // padding and borders
                + SummaryPx(28) + SummaryPx(6)              // header row
                + SummaryPx(44) + SummaryPx(8)              // final score row
                + SummaryPx(8) + SummaryPx(14) + 1f         // divider under it
                + SummaryPx(18) + SummaryPx(8)              // team name
                + (SummaryPx(15) + 2f) * 2f                 // SHOTS and SHOT %
                + SummaryPx(31);                            // one section heading

            if (hasStars)
            {
                fixedRows += SummaryPx(16) + SummaryPx(8)           // THREE STARS heading
                    + (SummaryPx(18) + SummaryPx(3)) * 3f           // the three of them
                    + SummaryPx(14) + SummaryPx(14) + 1f;           // divider under them
            }

            // Stacked, the two teams sit one above the other, so everything below the score row
            // is paid for twice over.
            if (CompactPopups)
            {
                fixedRows += SummaryPx(18) + SummaryPx(8)
                    + (SummaryPx(15) + 2f) * 2f
                    + SummaryPx(31)
                    + SummaryPx(17);                        // the rule between the two teams
            }

            float left = cap - fixedRows;
            if (left <= 0f) return 0;

            int rows = Mathf.FloorToInt(left / rowHeight);
            if (CompactPopups) rows = Mathf.FloorToInt(rows / 2f);   // shared between both teams
            return Mathf.Clamp(rows, 0, 12);
        }

        // ---- lineup popup columns ----
        //
        // The lineup popup splits into a blue column, a red column and a production column. On the
        // classic bar those line up exactly with the sections above them, which is why they used
        // to be read straight off the section rects. That only works while the two teams sit side
        // by side and the popup is as wide as the bug: Stacked puts the teams in two rows sharing
        // one horizontal span, and the small styles widen the popup past the bug, so for those the
        // columns are a split of the popup instead. Hence their own fields.

        public float LineupBlueLeft { get; set; }
        public float LineupBlueWidth { get; set; }
        public float LineupRedLeft { get; set; }
        public float LineupRedWidth { get; set; }
        public float LineupProductionLeft { get; set; }
        public float LineupProductionWidth { get; set; }

        /// <summary>
        /// Lineup columns that sit exactly under the scorebug's own sections. The classic layout,
        /// and the right answer for any style whose teams are side by side at the popup's width.
        /// </summary>
        public void LineupColumnsFromSections()
        {
            LineupBlueLeft = BlueLeft;
            LineupBlueWidth = BlueWidth;
            LineupRedLeft = RedLeft;
            LineupRedWidth = RedWidth;
            LineupProductionLeft = ClockBlockLeft;
            LineupProductionWidth = ClockBlockWidth;
        }

        /// <summary>
        /// Lineup columns split across the popup in the classic bar's proportions (280 : 20 : 280
        /// : 200 of 780), so the popup reads the same whatever shape the scorebug above it is.
        /// Call after the width and the minimum are set.
        /// </summary>
        public void LineupColumnsAcrossPopup()
        {
            float left = CenteredPopupLeft;
            float width = CenteredPopupWidth;

            LineupBlueLeft = left;
            LineupBlueWidth = width * (280f / 780f);
            LineupRedLeft = left + width * (300f / 780f);
            LineupRedWidth = width * (280f / 780f);
            LineupProductionLeft = left + width * (580f / 780f);
            LineupProductionWidth = width * (200f / 780f);
        }

        /// <summary>
        /// True when popups leave the scorebug upwards instead of downwards, because the bug is
        /// anchored near the bottom of the screen (or the user asked for it outright).
        /// </summary>
        public bool PopupsSlideUp { get; set; }

        /// <summary>
        /// Final top of a popup sliding out from behind the scorebug, downwards. Popups start at
        /// top 0, hidden behind it (they are inserted at index 0, so they paint first). The
        /// content height rather than the container height on purpose: the 1px overlap hides a
        /// gap that alignItems=Center rounding opened up mid-slide.
        /// </summary>
        public float PopupSlideTo { get; set; }

        /// <summary>
        /// Resolves the geometry for a config, through whichever style the config names. A null
        /// config gives the shipped defaults, so this never returns null and the scorebug can
        /// always be laid out, even before a config has been read from disk.
        /// </summary>
        public static ScorebugMetrics For(ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            return For(ScorebugStyleRegistry.Resolve(c.styleId), c);
        }

        /// <summary>
        /// Resolves the geometry for one style. An absent style still returns the classic
        /// defaults rather than null.
        /// </summary>
        public static ScorebugMetrics For(ScorebugStyle style, ScoreboardConfig config)
        {
            var c = config ?? new ScoreboardConfig();
            var s = style ?? ScorebugStyleRegistry.Classic;

            var m = s.Metrics(c);
            if (m == null) m = ScorebugStyleRegistry.Classic.Metrics(c);

            m.StyleId = s.Id;
            m.PopupsSlideUp = SlideUp(c);
            // An offset from an old anchor is not a position; it is converted on the first
            // reposition, and until then the middle is the safe guess.
            m.ScreenY = ScorebugAnchorLayout.IsAbsolute(c) ? c.scoreboardY : 50f;

            // Every popup leaves vertically to begin with, which is what every style did before
            // there was a choice, and then the style is asked. Set here rather than in each
            // style's Metrics because the vertical answer depends on where the bug has been
            // dragged to, which a style knows nothing about.
            ScorebugPopupExit vertical = m.PopupsSlideUp ? ScorebugPopupExit.Up : ScorebugPopupExit.Down;
            m.CardExit = vertical;
            m.BlueStatExit = vertical;
            m.RedStatExit = vertical;
            // The configured height, which a style may replace when it redirects the popups - the
            // width it has already had its say on in Metrics.
            m.StatPopupHeight = Mathf.Max(1f, c.statPopupHeight);
            // NaN is "centre it", which is right for every popup until a style says otherwise.
            m.BlueStatPopupTop = float.NaN;
            m.RedStatPopupTop = float.NaN;
            m.CardPopupTop = float.NaN;
            m.BlueStripExit = vertical;
            m.RedStripExit = vertical;
            s.ApplyPopupExits(m, c);
            m.FitStrip(s, c);

            return m;
        }

        /// <summary>
        /// Popups slide up when the scorebug is anchored along the bottom of the screen, where
        /// sliding down would push them off it, or when the user has asked for it outright. The
        /// toggle is a one-way override: it can force popups up, and never forces them down at an
        /// anchor where down leaves them off screen.
        /// </summary>
        public static bool SlideUp(ScoreboardConfig config)
        {
            if (config == null) return false;
            return ScorebugAnchorLayout.SlidesUp(config);
        }
    }
}
