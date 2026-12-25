using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using DG.Tweening;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Partial class containing UI creation methods.
    /// Main scoreboard UI construction and configuration loading/saving.
    /// </summary>
    public partial class CustomBroadcastScoreboard
    {
        /// <summary>
        /// Builds the whole scorebug. <paramref name="liveConfig"/> is the config to build from
        /// when the caller already holds it - the panel does, and its saves are debounced, so
        /// re-reading the file here would build the settings from before the click that asked for
        /// the rebuild. Null means read the file, which is what startup wants.
        /// </summary>
        private void CreateCustomScoreboard(ScoreboardConfig liveConfig = null)
        {
            try
            {
                VisualElement root = GetRootVisualElement();
                if (root == null) return;

                // Get config - create default if needed
                config = liveConfig ?? LoadScoreboardConfig();

                // Resolve the geometry from it before anything is built: every section, popup
                // and overlay below is placed from these numbers.
                RecomputeMetrics(config);

                // Colours, names and minimap numbers while the sync is on; ToasterReskinLoader's
                // own colours handed back the moment it goes off. RESET TO DEFAULTS arrives down
                // this path rather than through the toggle, which is why the release lives in
                // there and not in the toggle's handler.
                SyncToToasterReskinLoader(config);
            
                DebugLog($"[CustomScoreboard] Config loaded: enableCustomScoreboard = {config.enableCustomScoreboard}");
            
                if (!config.enableCustomScoreboard)
                {
                    DebugLog("[CustomScoreboard] Scoreboard disabled in config, not creating UI");
                    // Nothing was built, so nothing stands proud. Left stale, these two told the
                    // next HotswapLogos that the hierarchy disagreed with the metrics and it
                    // rebuilt a scorebug that is switched off, on every logo change.
                    _blueStandsProud = false;
                    _redStandsProud = false;
                    _builtLayout = null;
                    return;
                }

                // Parse team colors from config
                Color blueTeamColor = GetBlueTeamColor();
                Color redTeamColor = GetRedTeamColor();

            // FONT under ADVANCED: a font installed on this machine, or the game's own UI font
            // when it is left at its default - see UI.ScorebugFont. The style, the popups and
            // the overlays below all draw in whatever this resolves to.
            UnityEngine.Font uiFont = GetUIFont();

            // Load logo images from config filenames
            Texture2D leagueLogoTexture = LoadLogoImage(config.leagueLogoFile);
            Texture2D blueLogoTexture = LoadLogoImage(config.blueTeamLogoFile);
            Texture2D redLogoTexture = LoadLogoImage(config.redTeamLogoFile);
            
            // Store team logos for animation use
            blueTeamLogoTexture = blueLogoTexture;
            redTeamLogoTexture = redLogoTexture;

            DebugLog("[CustomScoreboard] Creating scoreboard container (style " + Style.Id + ")...");
            scoreboardContainer = new VisualElement();
            scoreboardContainer.name = "CustomBroadcastScoreboard";
            scoreboardContainer.style.position = Position.Absolute;
            // Sum of the section widths, not a constant 780. With a constant, widening the
            // league strip or the clock boxes past that total made the team sections shrink to
            // fit (they have the default flex-shrink), so the sections no longer lined up with
            // the popups placed under them. At the shipped widths this is still exactly 780.
            scoreboardContainer.style.width = Metrics.Width;
            scoreboardContainer.style.height = Metrics.Height; // sections + 1px on the bar styles
            scoreboardContainer.style.backgroundColor = new Color(0.0f, 0.0f, 0.0f, 0.0f); // Transparent background
            scoreboardContainer.style.display = DisplayStyle.None; // Start hidden until game starts
            scoreboardContainer.pickingMode = PickingMode.Ignore;
            // Meme mode moves the whole bug every frame: this lets it be moved by its transform
            // alone, instead of having every vertex in it written out again.
            scoreboardContainer.usageHints = UsageHints.DynamicTransform;
            // The font on the root as well as on every label. A font is inherited in UI Toolkit,
            // so this catches any text that is built without being handed one - and it means a
            // style that forgets a label gets the chosen font rather than the game's.
            ScorebugFont.ApplyTo(scoreboardContainer, uiFont);
            // Row and centred for the bar styles, a column for the stacked ones.
            Style.ConfigureContainer(scoreboardContainer);
            // Screen anchor, X/Y offset, scale and the origin it scales about.
            PlaceScoreboard(config);

            // League logo is created later by AddLeagueLogo() (anchored to scoreboardContainer).

            // The sections themselves are the style's: classic draws the bar the mod has always
            // drawn, and everything below this point - popups, overlays, the league logo, the
            // animations - is shared and placed from the metrics the style resolved.
            _parts = new ScorebugParts();
            Style.Build(new ScorebugBuildContext
            {
                Container = scoreboardContainer,
                Config = config,
                Metrics = Metrics,
                Font = uiFont,
                BlueLogo = blueLogoTexture,
                RedLogo = redLogoTexture,
                BlueTeamColor = blueTeamColor,
                RedTeamColor = redTeamColor,
                BlueTextColor = ParseHexColor(config.blueTeamTextColorHex, Color.white),
                RedTextColor = ParseHexColor(config.redTeamTextColorHex, Color.white)
            }, _parts);
            AdoptStyleParts(_parts);
            MemeText.Dress(scoreboardContainer, config);

            // The contrast outline on every label the style just built, each one read against
            // the fill it sits on. One pass over the finished tree rather than a line in each
            // style: every style builds its text its own way - classic by hand,
            // the rest through ScorebugStyle.Text - and a style added later would have been the
            // one that forgot. Before the popups and overlays go in, deliberately: those are
            // rebuilt per show and outline themselves where they are drawn.
            ScorebugTextOutline.ApplyToTree(scoreboardContainer, config);

            // Create stat popups and attach them as children of scoreboardContainer
            // (so they follow the scorebug's position/scale automatically).
            CreateStatPopups(uiFont);

            // Insert stat popups BEFORE the flex children so they render behind the scorebug
            // (slide-from-behind look), and in front of anything the style wants them to cover.
            // Each one goes inside its own clipping well, so a statPopupHeight taller than the
            // bug is clipped at rest instead of standing out below the bar - see BuildPopupWell.
            // These two wells are the only ones kept for the life of the scorebug rather than cut
            // per show, so RefreshStatPopupWells has to re-cut them when the geometry moves.
            _blueStatSlide = BuildPopupWell(blueStatPopup, Metrics.BlueStatExit,
                Metrics.StatPopupWidth, Metrics.StatPopupHeight, Metrics.BlueStatPopupTop,
                Metrics.BlueStatPopupLeft);
            _redStatSlide = BuildPopupWell(redStatPopup, Metrics.RedStatExit,
                Metrics.StatPopupWidth, Metrics.StatPopupHeight, Metrics.RedStatPopupTop,
                Metrics.RedStatPopupLeft);
            InsertPopupWell(_blueStatSlide.Well);
            InsertPopupWell(_redStatSlide.Well);
            BuildStrips();

            // Create goal and win overlays. They're children of scoreboardContainer and
            // added at the END so they render ON TOP of the scorebug's flex children
            // (covering the scorebug during the animation).
            CreateGoalOverlay(uiFont);
            CreateWinOverlay(uiFont);
            MemeText.Dress(goalOverlay, config);
            MemeText.Dress(winOverlay, config);

            // League logo anchored to the scorebug's league-logo section. Added BEFORE the
            // goal/win overlays so animations cover it. Only for a style that HAS a league strip:
            // on the others there is nowhere for it to be anchored, and every consumer (the
            // animations, the hotswap, the layout) already null-checks it. Dropped first, because
            // the field still holds the last scorebug's logo and a bug without one of its own
            // would go on animating that.
            leagueLogo = null;
            if (Style.Supports(ScorebugFeature.LeagueStrip) && ScorebugStyle.ShowsLeagueLogo(config))
            {
                AddLeagueLogo(root, leagueLogoTexture);
                scoreboardContainer.Add(leagueLogo);
                HideLogoUnderNotice();
            }
            _builtLayout = ScorebugStyle.LayoutKey(config);

            scoreboardContainer.Add(goalOverlay);
            scoreboardContainer.Add(winOverlay);

            // First child, not last: within a panel UI Toolkit paints children in order, so the
            // scorebug has to go in at the bottom of the stack or it covers the game's own UI -
            // menus, the pause screen, chat and every mod panel drew behind it. Nothing the
            // scorebug owns is clickable (every element is PickingMode.Ignore), so there is no
            // input to lose by putting it at the back. ABOVE THE CHAT and ABOVE THE MINIMAP lift it
            // over those two and nothing else - see ScorebugLayer.
            //
            // Through AttachScoreboardToHost rather than straight into the root, because the
            // PREVIEW window borrows the bug while it is open and a rebuild must not snatch it
            // back out of the window the user is watching it in.
            AttachScoreboardToHost();
            DebugLog("[CustomScoreboard] Attached scoreboardContainer, lent out=" + IsLentOut);

            // Lift the team crests out of the blocks that cut them, if UNCLIPPED LOGOS is on or
            // the crest has outgrown its row. Remembered, so the logo hotswap can tell when a
            // slider drag has crossed that line and rebuild rather than restyle.
            //
            // AFTER the attach, not before it: the lift has to read where the crest's chip
            // actually sits, and an element that is not in a panel yet has no layout to read at
            // all. It used to run up there, so the first attempt could not possibly succeed and
            // every lift went through the retry below.
            UnclipLogos();
            _blueStandsProud = Metrics != null && Metrics.BlueLogoStandsProud;
            _redStandsProud = Metrics != null && Metrics.RedLogoStandsProud;

            DebugLog("[CustomScoreboard] UI created");

            // A rebuild makes a new container, so meme mode has to be told to start on this one
            // if it is meant to be running. Already-running stays running and keeps its travel:
            // SyncMemeMode only acts when the wanted state has changed, so a style switch mid-
            // bounce does not fling the bug back to its parked position and set off again.
            SyncMemeMode(config);
            RedrawMemeOutline();
            
            // The totals we already hold, not zero. These labels are brand new, so whatever the
            // old ones were showing went with them - and writing 0 here used to be how a correct
            // total became an incorrect label: UpdateTeamShotsFromPlayerSOG only pushes a number
            // that differs from the one it last computed, so a freshly built label saying 0 while
            // the total said 7 stayed on 0 until somebody took a shot. Joining a game in progress
            // hit that every time.
            SetBlueShots(blueTeamShots);
            SetRedShots(redTeamShots);

            // And the scores, for the same reason: a rebuild mid-game hands back brand new labels
            // reading 0, and nothing writes a score again until one of them changes. A 2-1 game
            // showed 0-0 on the bug from a colour change until somebody scored.
            SetBlueScore(lastBlueScore);
            SetRedScore(lastRedScore);

            // ...unless the preview has the bug and there is no game, in which case those truths
            // are all zero and a sample reads better. Last, so it writes over them.
            ApplyPreviewSampleIfLent();
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in CreateCustomScoreboard: {ex.Message}");
            }
        }

        /// <summary>What the last scorebug's period and clock said, for the next one's.</summary>
        private string _periodShown, _timeShown;

        /// <summary>
        /// Takes over the elements the style built. Everything the scorebug updates without a
        /// rebuild - the scores, the shots, the clock, the logo hotswap, the opacity - goes
        /// through these fields, and a style leaves null whatever it does not draw. Every
        /// consumer already null-checks, so a style with no SHOTS readout or no league strip
        /// simply has nothing to update there.
        /// </summary>
        private void AdoptStyleParts(ScorebugParts parts)
        {
            blueSection = parts.BlueSection;
            redSection = parts.RedSection;
            leagueLogoSection = parts.LeagueLogoSection;
            blueTeamLogo = parts.BlueTeamLogo;
            redTeamLogo = parts.RedTeamLogo;
            blueNameLabel = parts.BlueNameLabel;
            redNameLabel = parts.RedNameLabel;
            blueScoreLabel = parts.BlueScoreLabel;
            redScoreLabel = parts.RedScoreLabel;
            blueShotLabel = parts.BlueShotLabel;
            redShotLabel = parts.RedShotLabel;
            // The clock and the period go across with the text they were showing. A fresh label
            // reads "1ST 5:00" until the game next says something, which is up to a second away
            // with the clock running and as long as a stoppage lasts without it - so changing a
            // style in warm-up showed a first period that had not started. Kept in fields: a
            // rebuild hands in an empty set of parts before it hands in the new ones.
            if (periodLabel != null) _periodShown = periodLabel.text;
            if (timeLabel != null) _timeShown = timeLabel.text;
            periodLabel = parts.PeriodLabel;
            timeLabel = parts.TimeLabel;
            if (periodLabel != null && !string.IsNullOrEmpty(_periodShown)) periodLabel.text = _periodShown;
            if (timeLabel != null && !string.IsNullOrEmpty(_timeShown)) timeLabel.text = _timeShown;
            popupsInFrontOf = parts.PopupsInFrontOf;

            // The chips these crests were lifted out of belonged to the tree that has just been
            // replaced. Holding on to them would have the logo hotswap resize a chip in a
            // discarded scorebug and leave the live one clipped.
            _blueLogoChip = null;
            _redLogoChip = null;
        }

        /// <summary>
        /// UNCLIPPED LOGOS: takes the two team logos out of the blocks that were clipping them and
        /// hangs them off scoreboardContainer instead, at the same place on screen, so a crest
        /// bigger than its chip spills over the whole bar rather than being cut square at the
        /// chip's edge. Off - the default - this does nothing at all, so the classic bar is drawn
        /// exactly as it always has been.
        ///
        /// Reparenting rather than setting overflow: Visible up the chain, because the chain is
        /// also what decides paint order: a logo left inside the blue block still paints before
        /// the league strip and the red block, so whatever overhung inwards would just be covered.
        /// The blocks use Overflow.Hidden to clip their own gradients and rounded corners as well,
        /// and those would go with it.
        /// </summary>
        /// <summary>
        /// Lifts a team crest clear of the row it is drawn in, so nothing crops it.
        ///
        /// Two reasons to do it. UNCLIPPED LOGOS asks for it outright. And a crest bigger than the
        /// room its style has - past 50 on the slider, see ScorebugMetrics.BlueLogoStandsProud -
        /// has to be lifted whether or not that is on, because the alternative is shrinking it
        /// back to the row and that is what made TEAM LOGO SIZE look broken: on Hoops and Center
        /// Clock the chip is already the full height of its row, so the slider had no upward
        /// travel at all.
        /// </summary>
        private void UnclipLogos()
        {
            if (scoreboardContainer == null || config == null || Metrics == null) return;
            // One team at a time: the sliders are per team, so taking blue over 50 must not lift
            // red out of its row as well.
            if (Metrics.BlueLogoStandsProud) LiftLogo(blueTeamLogo, true);
            if (Metrics.RedLogoStandsProud) LiftLogo(redTeamLogo, false);
        }

        /// <summary>
        /// Moves one logo to scoreboardContainer once the tree has been laid out, which is when
        /// the chip it is sitting in has a position to read. The chip's offset becomes a translate
        /// rather than being written into left/top, because ScorebugStyle.PlaceTeamLogo owns
        /// left/top and the logo hotswap re-runs it - a lift written there would be erased the
        /// first time somebody changed a logo file.
        ///
        /// The crest lands exactly where it already was, to the pixel: the translate is measured
        /// as the difference between where the crest is drawn now and the left/top it carries,
        /// not computed from the chip's corner. Those two differ by whatever border and padding
        /// the chip has - ten pixels and a border on classic's team sections - and computing it
        /// put the crest that far adrift the moment the switch was thrown, so throwing UNCLIPPED
        /// LOGOS appeared to move both crests when all it should change is what crops them.
        /// </summary>
        /// <summary>
        /// The pixels an inline length is set to, or zero when it is not set to pixels at all.
        /// Reads the value that was written rather than the one layout resolved - see LiftLogo.
        /// </summary>
        private static float InlinePx(StyleLength length)
        {
            if (length.value.unit != LengthUnit.Pixel) return 0f;
            float px = length.value.value;
            return float.IsNaN(px) ? 0f : px;
        }

        private void LiftLogo(VisualElement logo, bool blue)
        {
            if (logo == null) return;
            VisualElement container = scoreboardContainer;
            if (container == null) return;
            if (logo.parent == null || ReferenceEquals(logo.parent, container)) return;

            IVisualElementScheduledItem poll = null;
            EventCallback<GeometryChangedEvent> onGeometry = null;
            int tries = 0;
            bool done = false;

            Func<bool> tryLift = () =>
            {
                if (done) return true;
                // A rebuild has happened under us and this logo belongs to the scorebug that was
                // thrown away. Stop, rather than hang a dead element off the live container.
                if (!ReferenceEquals(scoreboardContainer, container)) { done = true; return true; }

                // The container starts hidden, and a hidden element is not laid out: lifting
                // early would measure every chip at the origin and put both logos in the bar's
                // top-left corner. Keep asking until there is a real layout to read.
                // Written as "not greater than", not "less than or equal": an element that has
                // never been laid out reports its width as NaN, and NaN <= 0 is false, so the
                // plain comparison waved exactly the case this guard is here for straight through.
                if (!(container.resolvedStyle.width > 0f)) return false;

                VisualElement chip = logo.parent;
                if (chip == null || ReferenceEquals(chip, container)) { done = true; return true; }

                // Where the crest is drawn right now, and where it would be drawn if its chip's
                // content box started at the container's origin. The difference between them is
                // the chip's content origin in container coordinates, whatever border, padding
                // or nesting lies between - which is the whole point of measuring it rather than
                // adding up the style's own numbers.
                Vector2 here = logo.ChangeCoordinatesTo(container, Vector2.zero);
                if (float.IsNaN(here.x) || float.IsNaN(here.y)) return false;

                // The INLINE left and top - what PlaceTeamLogo wrote - and deliberately not
                // resolvedStyle.left, which is the position layout resolved and therefore already
                // carries the offset the chip's own border and padding contribute. Subtracting
                // that would give the chip's border-box corner rather than the corner its
                // children are measured from, and the crest would land short by exactly that
                // much: ten pixels of padding and a border on classic's team sections. It is the
                // same read that walked the Hoops chip right and down a border width per tick -
                // see ScorebugStyle.PlaceTeamLogo.
                float left = InlinePx(logo.style.left);
                float top = InlinePx(logo.style.top);
                Vector2 origin = new Vector2(here.x - left, here.y - top);

                // Kept so the hotswap can still size the chip the crest is centred against -
                // see _blueLogoChip. The inset is how far into the chip the crest's own left and
                // top are measured from, which is what TrackLiftedLogo re-anchors against.
                Vector2 corner = chip.ChangeCoordinatesTo(container, Vector2.zero);
                Vector2 inset = new Vector2(origin.x - corner.x, origin.y - corner.y);
                if (blue) _blueLogoChip = chip;
                else _redLogoChip = chip;

                logo.RemoveFromHierarchy();
                logo.style.translate = new StyleTranslate(
                    new Translate(new Length(origin.x), new Length(origin.y)));

                // In front of the bar but behind the goal and win overlays, which are the last
                // children: an animation still covers the logo the way it does when the logo is
                // inside the bar.
                int before = goalOverlay != null ? container.IndexOf(goalOverlay) : -1;
                if (before < 0) container.Add(logo);
                else container.Insert(before, logo);

                // The chip is the anchor from here on, and it can still move: the slider resizes
                // it, and anything that relays the bar out slides it along the row. Follow it,
                // or the crest sits where the chip used to be.
                TrackLiftedLogo(logo, chip, container, inset);

                done = true;
                DebugLog("[CustomScoreboard] Unclipped a team logo: lifted to the container at "
                    + origin.x.ToString("0.##") + ", " + origin.y.ToString("0.##"));
                return true;
            };

            Action stopPoll = () => { if (poll != null) poll.Pause(); };
            Action stopAll = () =>
            {
                stopPoll();
                if (onGeometry != null)
                {
                    container.UnregisterCallback(onGeometry);
                    onGeometry = null;
                }
            };

            // Asked for repeatedly rather than waited for as a GeometryChangedEvent alone. That
            // event only fires when a rect actually changes, and rebuilding the scorebug into the
            // same size - which is most style switches, and every rebuild that is not one -
            // changes no rect at all: the logos were then never lifted, and whether a crest hung
            // off the bar or sat cut inside its chip came down to whether the new style happened
            // to be a different width from the old one.
            if (tryLift()) return;

            // ...and waited for as a GeometryChangedEvent as well as polled, because the poll on
            // its own could not win when the scorebug was hidden. TurnOff sets display to None, a
            // display:None element is never laid out, and the forty tries ran out in two seconds
            // and gave up for good. Throwing UNCLIPPED LOGOS from the main menu with no preview
            // window open therefore did nothing at all - and went on doing nothing after a game
            // started, because by then the retry was long dead. The event fires on the first real
            // layout, which is exactly when the bug is shown, however much later that is.
            onGeometry = evt =>
            {
                if (tryLift()) stopAll();
            };
            container.RegisterCallback(onGeometry);

            poll = container.schedule.Execute(() =>
            {
                // Two seconds of polling, then the event above is left to it - stopPoll, not
                // stopAll: tearing the callback down here as well would hand the hidden case
                // straight back to the timeout that could never solve it. A timer running for the
                // life of the session is the thing worth stopping; the callback costs nothing
                // until a layout happens, and a layout happening is the answer.
                if (tryLift()) stopAll();
                else if (++tries > 40) stopPoll();
            }).Every(50);
        }

        /// <summary>
        /// Keeps a lifted crest sitting over its chip. The lift is an absolute offset into the
        /// container, so every time the chip is resized or slides along its row the offset has to
        /// be measured again - otherwise TEAM LOGO SIZE moved the chip and left the crest behind,
        /// which is the drift that made the slider look as though it had stopped working.
        ///
        /// Both the chip and the container are watched: a chip resized by the slider changes its
        /// own rect, while a section widening somewhere else moves the chip without changing it,
        /// and that shows up as a change to the bar's overall width instead.
        /// </summary>
        private void TrackLiftedLogo(VisualElement logo, VisualElement chip,
            VisualElement container, Vector2 inset)
        {
            if (logo == null || chip == null || container == null) return;

            EventCallback<GeometryChangedEvent> reanchor = null;
            reanchor = evt =>
            {
                // Gone home, thrown away, or belonging to a scorebug that has been rebuilt:
                // nothing left to anchor.
                if (logo.parent != container || chip.panel == null
                    || !ReferenceEquals(scoreboardContainer, container))
                {
                    chip.UnregisterCallback(reanchor);
                    container.UnregisterCallback(reanchor);
                    return;
                }

                // The bug has just been hidden - TurnOff on the way back to the menu - and a
                // display:None element is laid out at nothing. Measuring here would anchor the
                // crest to the bar's top-left corner; the layout that comes when it is shown
                // again fires this callback a second time with real numbers, so waiting costs
                // nothing and reading zero costs a crest in the wrong place.
                if (!(container.resolvedStyle.width > 0f)) return;

                Vector2 corner = chip.ChangeCoordinatesTo(container, Vector2.zero);
                if (float.IsNaN(corner.x) || float.IsNaN(corner.y)) return;

                logo.style.translate = new StyleTranslate(new Translate(
                    new Length(corner.x + inset.x), new Length(corner.y + inset.y)));
            };

            chip.RegisterCallback(reanchor);
            container.RegisterCallback(reanchor);
        }

        private void CreateStatPopups(UnityEngine.Font uiFont)
        {
            // Positioned in scoreboardContainer-local coordinates (anchored to scorebug).
            // Each popup's right edge sits flush with its team section's right edge, under the
            // SHOTS column, whatever statPopupWidth a preset asks for - see ScorebugMetrics.
            blueStatPopup = new VisualElement();
            blueStatPopup.style.position = Position.Absolute;
            blueStatPopup.style.width = Metrics.StatPopupWidth;
            blueStatPopup.style.height = Metrics.StatPopupHeight;
            blueStatPopup.style.left = Metrics.BlueStatPopupLeft;
            blueStatPopup.style.top = 0; // replaced by the well with its resting place
            Color blueStatPopupColor = GetBlueTeamColor();
            blueStatPopupColor.a = 0.95f;
            blueStatPopup.style.backgroundColor = blueStatPopupColor;
            Style.ShapePopup(blueStatPopup, config, Metrics.BlueStatExit);
            blueStatPopup.style.alignItems = Align.Center;
            blueStatPopup.style.justifyContent = Justify.Center;
            blueStatPopup.style.display = DisplayStyle.None;
            blueStatPopup.style.overflow = Overflow.Hidden;
            blueStatPopup.pickingMode = PickingMode.Ignore;

            blueStatLabel = new Label("100 MPH");
            blueStatLabel.style.fontSize = 10;
            blueStatLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueStatLabel.style.color = Color.white;
            ScorebugFont.ApplyTo(blueStatLabel, uiFont);
            blueStatLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            blueStatPopup.Add(blueStatLabel);

            redStatPopup = new VisualElement();
            redStatPopup.style.position = Position.Absolute;
            redStatPopup.style.width = Metrics.StatPopupWidth;
            redStatPopup.style.height = Metrics.StatPopupHeight;
            redStatPopup.style.left = Metrics.RedStatPopupLeft;
            redStatPopup.style.top = 0;
            Color redStatPopupColor = GetRedTeamColor();
            redStatPopupColor.a = 0.95f;
            redStatPopup.style.backgroundColor = redStatPopupColor;
            Style.ShapePopup(redStatPopup, config, Metrics.RedStatExit);
            redStatPopup.style.alignItems = Align.Center;
            redStatPopup.style.justifyContent = Justify.Center;
            redStatPopup.style.display = DisplayStyle.None;
            redStatPopup.style.overflow = Overflow.Hidden;
            redStatPopup.pickingMode = PickingMode.Ignore;

            redStatLabel = new Label("100 MPH");
            redStatLabel.style.fontSize = 10;
            redStatLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            redStatLabel.style.color = Color.white;
            ScorebugFont.ApplyTo(redStatLabel, uiFont);
            redStatLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            redStatPopup.Add(redStatLabel);
        }

        private void CreateGoalOverlay(UnityEngine.Font uiFont)
        {
            // Goal overlay is a child of scoreboardContainer (added later, in CreateCustomScoreboard).
            // Covers the full scorebug; width animates 0 → Metrics.OverlayWidth during the wipe.
            goalOverlay = new VisualElement();
            goalOverlay.style.position = Position.Absolute;
            goalOverlay.style.width = 0; // animated by ShowGoalAnimation
            goalOverlay.style.height = Metrics.OverlayHeight;
            goalOverlay.style.alignItems = Align.Center;
            goalOverlay.style.justifyContent = Justify.Center;
            goalOverlay.style.display = DisplayStyle.None;
            goalOverlay.style.overflow = Overflow.Hidden;
            goalOverlay.style.left = Metrics.OverlayLeft;
            goalOverlay.style.top = Metrics.OverlayTop;
            // The banner takes the bug's own shape, or a square panel sits over a capsule.
            ScorebugStyle.Round(goalOverlay, Style.OverlayCornerRadius);
            goalOverlay.pickingMode = PickingMode.Ignore;
            
            goalOverlayLabel = new Label("GOAL!");
            goalOverlayLabel.style.fontSize = Metrics.OverlayFontSize;
            goalOverlayLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            goalOverlayLabel.style.color = Color.white;
            ScorebugFont.ApplyTo(goalOverlayLabel, uiFont);
            goalOverlayLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            LayOutBannerText(goalOverlayLabel);
            goalOverlayLabel.style.textShadow = new TextShadow { offset = new Vector2(2, 2), blurRadius = 4, color = new Color(0, 0, 0, 0.8f) };
            goalOverlay.Add(goalOverlayLabel);
        }

        /// <summary>
        /// Sizes a banner's label to the bug and turns it the way this style's banners run. On
        /// every bar that is the bug's own width and height at no angle at all. On a tall bug the
        /// label is the strip the text is set in, longer than the overlay is wide, so it must not
        /// be shrunk to fit; it is centred on the overlay and turned about its own middle, which
        /// puts it exactly over the bug.
        /// </summary>
        private void LayOutBannerText(Label label)
        {
            label.style.width = Metrics.OverlayTextLength;
            label.style.height = Metrics.OverlayTextThickness;
            label.style.rotate = BannerAngle(0f);
            if (!Metrics.OverlayVertical) return;

            label.style.flexShrink = 0f;
            label.style.marginLeft = 0f;
            label.style.marginRight = 0f;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
        }

        /// <summary>An angle for a banner's text, measured from the angle it rests at.</summary>
        private StyleRotate BannerAngle(float angle)
        {
            return new StyleRotate(new Rotate(Metrics.OverlayTextAngle + angle));
        }

        // The league logo's anchor maths lives in exactly one place now, ApplyLeagueLogoLayout in
        // CustomBroadcastScoreboard.ConfigHotswap.cs. A LeagueLogoSectionCenterX property used to
        // duplicate the "280 + half the section width" half of it here; it went unreferenced once
        // the layout method took over, and a second copy of that constant is how the two drift.

        private void AddLeagueLogo(VisualElement root, Texture2D leagueLogoTexture)
        {
            // League logo is anchored to scoreboardContainer (sibling of the team sections).
            // Position is purely a function of config (blueSection width + half of league logo
            // section width) so it doesn't depend on Unity's resolved-layout system.
            leagueLogo = new VisualElement();
            leagueLogo.style.position = Position.Absolute;
            leagueLogo.pickingMode = PickingMode.Ignore;
            // Size and anchored position (plus the configured X/Y nudge) - see ApplyLeagueLogoLayout.
            ApplyLeagueLogoLayout(config);
            if (leagueLogoTexture != null)
            {
                // Through the shared fit, not a bare backgroundImage: this is where the league
                // logo used to be left to fill its box and come out stretched until a hotswap
                // fixed it - see ScorebugStyle.FitBackgroundImage.
                ScorebugStyle.FitBackgroundImage(leagueLogo, leagueLogoTexture);
            }
            else
            {
                leagueLogo.style.backgroundColor = new Color(0.3f, 0.3f, 0.3f, 0.3f);
            }
        }

        private void CreateWinOverlay(UnityEngine.Font uiFont)
        {
            // Win overlay is a child of scoreboardContainer. Same anchoring as goal overlay.
            winOverlay = new VisualElement();
            winOverlay.style.position = Position.Absolute;
            winOverlay.style.width = 0; // animated by ShowWinAnimation
            winOverlay.style.height = Metrics.OverlayHeight;
            winOverlay.style.alignItems = Align.Center;
            winOverlay.style.justifyContent = Justify.Center;
            winOverlay.style.overflow = Overflow.Hidden;
            winOverlay.style.display = DisplayStyle.None;
            winOverlay.style.left = Metrics.OverlayLeft;
            winOverlay.style.top = Metrics.OverlayTop;
            ScorebugStyle.Round(winOverlay, Style.OverlayCornerRadius);
            winOverlay.pickingMode = PickingMode.Ignore;
            
            winOverlayLabel = new Label("");
            winOverlayLabel.style.fontSize = Metrics.OverlayFontSize;
            winOverlayLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            winOverlayLabel.style.color = Color.white;
            ScorebugFont.ApplyTo(winOverlayLabel, uiFont);
            winOverlayLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            LayOutBannerText(winOverlayLabel);
            winOverlayLabel.style.textShadow = new TextShadow { offset = new Vector2(2, 2), blurRadius = 4, color = new Color(0, 0, 0, 0.8f) };
            winOverlay.Add(winOverlayLabel);
        }

        private CustomScoreboard.ScoreboardConfig LoadScoreboardConfig()
        {
            // Shared with the config panel so both sides read the same file the same way
            // (legacy-location migration and schema upgrade included).
            return CustomScoreboard.ScoreboardConfigIO.Load();
        }

        private void SaveScoreboardConfig(CustomScoreboard.ScoreboardConfig config)
        {
            CustomScoreboard.ScoreboardConfigIO.Save(config);
            DebugLog("[CustomScoreboard] Config saved");
        }
    }
}
