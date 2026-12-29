using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using DG.Tweening;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        private static readonly Color SummaryPanelBg = new Color(0.08f, 0.08f, 0.08f, 0.97f);
        private static readonly Color SummaryDivider = new Color(0.25f, 0.25f, 0.25f);
        private static readonly Color StarGold = new Color(1f, 0.82f, 0.10f);

        /// <summary>
        /// Every size the end-of-game panel is drawn at, resolved once for the scorebug it hangs
        /// off and then handed to each row builder.
        ///
        /// The panel used to be laid out at fixed sizes - 22px titles, 38px scores, a 70px CLOSE
        /// button, 24px of side padding - all chosen for classic's 780px bar, and then given the
        /// width of whatever bug it belonged to. Under a 300px Minimal bar the score row on its
        /// own was wider than the panel, so the team names were cut off at both edges. The sizes
        /// come off the width now.
        ///
        /// At classic's width the scale is exactly 1 and every <see cref="Px"/> and
        /// <see cref="Pt"/> gives back the number it was always drawn at, so the panel the classic
        /// bar has always shown is untouched.
        /// </summary>
        private sealed class SummarySizes
        {
            private readonly ScorebugMetrics _metrics;

            public readonly float Scale;
            public readonly bool Compact;

            public SummarySizes(ScorebugMetrics m)
            {
                _metrics = m;
                Scale = m != null ? m.SummaryScale : 1f;
                Compact = m != null && m.CompactPopups;
            }

            /// <summary>A length from the classic panel, at this panel's size.</summary>
            public float Px(float classic)
            {
                return _metrics != null ? _metrics.SummaryPx(classic) : Mathf.Round(classic);
            }

            /// <summary>A type size from the classic panel, never shrunk below legible.</summary>
            public int Pt(int classic)
            {
                return _metrics != null ? _metrics.SummaryPt(classic) : classic;
            }
        }

        private void ShowEndOfGameSummary()
        {
            DebugLog("[CustomScoreboard] ===== ShowEndOfGameSummary START =====");

            if (config == null || !config.enablePopups)
            {
                DebugWarning($"[CustomScoreboard] Cannot show summary - config={(config == null ? "NULL" : "exists")}, enablePopups={(config == null ? "N/A" : config.enablePopups.ToString())}");
                return;
            }

            try
            {
                if (scoreboardContainer == null)
                {
                    DebugWarning("[CustomScoreboard] scoreboardContainer is NULL - cannot display summary");
                    return;
                }

                var sizes = new SummarySizes(Metrics);

                // gameSummaryHeight is the ceiling on this panel, and the only thing standing
                // between a long roster and a card that covers the rink. It used to be dead - the
                // panel was as tall as its content and the field was commented as unused - which
                // is how a full two-team roster ended up several hundred pixels tall with nothing
                // to rein it in.
                float cap = Mathf.Max(60f, config.gameSummaryHeight);

                VisualElement gameSummary = new VisualElement();
                gameSummary.name = "gameSummaryRoot";
                gameSummary.style.position = Position.Absolute;
                gameSummary.style.width = Metrics.CenteredPopupWidth;
                gameSummary.style.maxHeight = cap;
                gameSummary.style.backgroundColor = SummaryPanelBg;
                gameSummary.style.borderTopWidth = 2;
                gameSummary.style.borderBottomWidth = 2;
                gameSummary.style.borderLeftWidth = 2;
                gameSummary.style.borderRightWidth = 2;
                gameSummary.style.borderTopColor = SummaryDivider;
                gameSummary.style.borderBottomColor = SummaryDivider;
                gameSummary.style.borderLeftColor = SummaryDivider;
                gameSummary.style.borderRightColor = SummaryDivider;
                gameSummary.style.paddingTop = sizes.Px(14);
                gameSummary.style.paddingBottom = sizes.Px(18);
                gameSummary.style.paddingLeft = sizes.Px(24);
                gameSummary.style.paddingRight = sizes.Px(24);
                gameSummary.style.flexDirection = FlexDirection.Column;
                // Backstop for the cap: a roster a row longer than the estimate allowed for is
                // clipped at the panel's own edge rather than drawn out over the ice below it.
                gameSummary.style.overflow = Overflow.Hidden;

                Style.ShapePopup(gameSummary, config, Metrics.CardExit);

                UnityEngine.Font uiFont = GetUIFont();

                bool hasStars = !string.IsNullOrEmpty(firstStar) || !string.IsNullOrEmpty(secondStar) || !string.IsNullOrEmpty(thirdStar);

                // How many player rows a team gets. The rows that are always there are measured
                // off the same sizes they are drawn at, and what is left of the cap is shared
                // between the two columns - or given to each in turn when they are stacked.
                int rosterRows = RosterRowBudget(cap, hasStars);

                gameSummary.Add(BuildHeaderRow(uiFont, sizes));
                gameSummary.Add(BuildFinalScoreRow(uiFont, sizes));
                gameSummary.Add(BuildDivider(sizes.Px(8), sizes.Px(14)));

                if (hasStars)
                {
                    gameSummary.Add(BuildThreeStarsSection(uiFont, sizes));
                    gameSummary.Add(BuildDivider(sizes.Px(14), sizes.Px(14)));
                }

                gameSummary.Add(BuildTeamStatsRow(uiFont, sizes, rosterRows));

                // Same contrast outline as the bar, now that the whole panel is assembled and
                // every label can see this card's fill above it. The team names in the score row
                // and over each stats column are drawn in the TEAM colour, so a dark team colour
                // lands dark-on-dark here - the case this panel needs it for.
                ScorebugTextOutline.ApplyToTree(gameSummary, config);

                // Parked in a clipping well, sized for the cap to begin with. The panel is as
                // tall as its content and UI Toolkit only knows that after a layout pass, so the
                // well is trimmed to the height that comes out on the first GeometryChangedEvent
                // and the slide starts from there. Until then the panel is invisible - clipped by
                // the well and hidden behind the bug - so the frame it waits is not one anyone
                // sees.
                //
                // Measuring is what makes this panel behave like every other popup. Slid by
                // config.gameSummaryHeight alone it used to appear whole and then nudge down by
                // the height of the bar, because the distance it travelled had nothing to do with
                // how tall it actually was.
                PopupSlide slide = BuildPopupWell(gameSummary, Metrics.CardExit,
                    Metrics.CenteredPopupWidth, cap, Metrics.CardPopupTop,
                    Metrics.CenteredPopupLeft);
                VisualElement well = slide.Well;

                // One panel at a time: a second game ending while the first is still up would
                // otherwise leave the old one layered underneath and unreachable by Tab.
                CloseEndOfGameSummary();

                InsertPopupWell(well);
                gameSummaryWell = well;
                StartSummarySlideWhenMeasured(slide, gameSummary, cap);

                DebugLog("[CustomScoreboard] End-of-game summary displayed");
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error creating end-of-game summary: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Waits for the panel's first layout, resizes its well to the height that came out, and
        /// slides it.
        ///
        /// Runs once, whichever of the two triggers gets there first. The layout event is the one
        /// that normally fires; the timer behind it is there because a panel that never gets laid
        /// out - the scorebug hidden on the frame the game ended, say - would otherwise never
        /// slide and never be taken away again, leaving the summary of a finished game parked
        /// behind the bug for the next one.
        /// </summary>
        private void StartSummarySlideWhenMeasured(PopupSlide slide, VisualElement gameSummary, float cap)
        {
            bool started = false;
            EventCallback<GeometryChangedEvent> onMeasured = null;
            VisualElement well = slide.Well;

            Action begin = () =>
            {
                if (started) return;
                started = true;
                if (onMeasured != null) gameSummary.UnregisterCallback(onMeasured);

                float measured = gameSummary.resolvedStyle.height;
                float height = measured > 1f && !float.IsNaN(measured)
                    ? Mathf.Min(cap, measured)
                    : cap;

                // Re-cut for the height it turned out to be. The well is trimmed to the panel and
                // the slide's two ends move with it, whichever way this style sends its cards.
                PlacePopupSlide(slide, Metrics.CardExit, Metrics.CenteredPopupWidth, height,
                    Metrics.CardPopupTop, Metrics.CenteredPopupLeft);

                DOTween.Sequence().SetTarget(gameSummary)
                    .Append(DOTween.To(slide.Read, slide.Write, slide.Out, 0.8f).SetEase(Ease.OutCubic))
                    .AppendInterval(10f)
                    .Append(DOTween.To(slide.Read, slide.Write, slide.Rest, 0.6f).SetEase(Ease.InCubic))
                    .OnComplete(() => RetirePanel(well))
                    .OnKill(() => RetirePanel(well));
            };

            onMeasured = evt => begin();
            gameSummary.RegisterCallback(onMeasured);

            // Half a second is long past the frame a visible panel is laid out on, so in the
            // ordinary case this has already been disarmed by the time it comes due.
            DOTween.Sequence().SetTarget(well)
                .AppendInterval(0.5f)
                .OnComplete(() => begin());
        }

        /// <summary>
        /// Takes a finished panel out of the container and lets go of it, whether it left on its
        /// own ten seconds in or was sent away with Tab.
        /// </summary>
        private void RetirePanel(VisualElement well)
        {
            if (well == null) return;
            if (well.parent != null) well.RemoveFromHierarchy();
            if (ReferenceEquals(gameSummaryWell, well)) gameSummaryWell = null;
        }

        /// <summary>
        /// Closes the end-of-game panel if one is open. Killing the slide is what does it: the
        /// sequence's OnKill is the same path the panel takes when it times out, so there is one
        /// way out rather than two.
        /// </summary>
        private void CloseEndOfGameSummary()
        {
            VisualElement well = gameSummaryWell;
            gameSummaryWell = null;
            if (well == null) return;

            // The panel is the well's only child, and the slide's target. The well's own target
            // is the measure fallback, which must not come due after this and tween a panel that
            // is no longer in the container.
            if (well.childCount > 0) DOTween.Kill(well[0]);
            DOTween.Kill(well);
            if (well.parent != null) well.RemoveFromHierarchy();
        }

        /// <summary>
        /// Tab takes the end-of-game panel away.
        ///
        /// It replaced a CLOSE button, which asked people to find a cursor at the one moment the
        /// game has just taken it back, and the panel sits over exactly the scoreboard everyone
        /// reaches for when a game ends - so the key that opens that scoreboard closes the panel
        /// instead, and the panel says so where the button used to be.
        ///
        /// Nothing else is watched here, and nothing runs while no panel is open: the scorebug
        /// deliberately claims no hotkey of its own.
        /// </summary>
        private void Update()
        {
            // Meme mode's bounce, which has nothing to do with the summary panel below and must
            // run whether or not one is open. It early-outs on one bool when meme mode is off.
            TickMemeMode();
            // And the referee's strip, which costs one poll a quarter of a second.
            TickNotices();
            // And the hundredths on the clock, in its last minute.
            TickClock();

            if (gameSummaryWell == null) return;

            // Gone by some other route - the slide timed out, or the scorebug was rebuilt.
            if (gameSummaryWell.parent == null)
            {
                gameSummaryWell = null;
                return;
            }

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.tabKey.wasPressedThisFrame) CloseEndOfGameSummary();
        }

        /// <summary>
        /// How many player rows each team gets, inside the panel's ceiling. The arithmetic lives
        /// on ScorebugMetrics with the rest of the popup geometry, because it is the same row
        /// heights the builders below draw at and one copy of those is enough.
        /// </summary>
        private int RosterRowBudget(float cap, bool hasStars)
        {
            return Metrics != null ? Metrics.GameSummaryRosterRows(cap, hasStars) : 0;
        }

        private VisualElement BuildHeaderRow(UnityEngine.Font uiFont, SummarySizes sizes)
        {
            VisualElement headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = sizes.Px(6);
            headerRow.style.flexShrink = 0;

            Label title = new Label("FINAL");
            title.style.fontSize = sizes.Pt(22);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = Color.white;
            title.style.letterSpacing = sizes.Px(4);
            title.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(title, uiFont);
            headerRow.Add(title);

            // A hint rather than a button. Clicking one meant freeing the cursor, and the key
            // that opens the game's own scoreboard is the one hand people already have on the
            // keyboard at the end of a game - so the panel says which key and CustomBroadcast-
            // Scoreboard.Update watches for it. Same spot the CLOSE button occupied.
            Label closeHint = new Label("TAB TO CLOSE");
            closeHint.style.fontSize = sizes.Pt(11);
            closeHint.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeHint.style.color = new Color(0.55f, 0.55f, 0.55f);
            closeHint.style.letterSpacing = sizes.Px(1);
            closeHint.style.marginLeft = sizes.Px(8);
            closeHint.style.flexShrink = 0;
            closeHint.style.unityTextAlign = TextAnchor.MiddleRight;
            closeHint.style.whiteSpace = WhiteSpace.NoWrap;
            closeHint.pickingMode = PickingMode.Ignore;
            ScorebugFont.ApplyTo(closeHint, uiFont);
            headerRow.Add(closeHint);

            return headerRow;
        }

        /// <summary>The smallest a long team name gets beside the score before it is trimmed.</summary>
        private const float SmallestName = 8f;

        private VisualElement BuildFinalScoreRow(UnityEngine.Font uiFont, SummarySizes sizes)
        {
            VisualElement scoreRow = new VisualElement();
            scoreRow.style.flexDirection = FlexDirection.Row;
            scoreRow.style.justifyContent = Justify.Center;
            scoreRow.style.alignItems = Align.Center;
            scoreRow.style.marginTop = sizes.Px(4);
            scoreRow.style.marginBottom = sizes.Px(4);
            scoreRow.style.flexShrink = 0;
            scoreRow.style.overflow = Overflow.Hidden;

            Color blueColor = GetBlueTeamColor();
            Color redColor = GetRedTeamColor();
            int blueScore = lastBlueScore;
            int redScore = lastRedScore;
            bool blueWon = blueScore > redScore;
            bool redWon = redScore > blueScore;

            Label blueName = new Label(config.blueTeamName.ToUpperInvariant());
            blueName.style.fontSize = sizes.Pt(22);
            blueName.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueName.style.color = blueColor;
            blueName.style.unityTextAlign = TextAnchor.MiddleRight;
            blueName.style.flexGrow = 1;
            blueName.style.flexShrink = 1;
            blueName.style.flexBasis = 0f; // half the room each, whatever the text: see Fit
            // Smaller, then trimmed, rather than wrapped. A long team name used to push the scores
            // apart until one of them was outside the panel, which has no room to spare on a narrow bug.
            ScorebugStyle.Fit(blueName, 0f, SmallestName);
            blueName.style.overflow = Overflow.Hidden;
            blueName.style.textOverflow = TextOverflow.Ellipsis;
            blueName.style.opacity = redWon ? 0.55f : 1f;
            ScorebugFont.ApplyTo(blueName, uiFont);
            scoreRow.Add(blueName);

            Label blueScoreLabel = new Label(blueScore.ToString());
            blueScoreLabel.style.fontSize = sizes.Pt(38);
            blueScoreLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueScoreLabel.style.color = Color.white;
            blueScoreLabel.style.marginLeft = sizes.Px(18);
            blueScoreLabel.style.marginRight = sizes.Px(12);
            blueScoreLabel.style.minWidth = sizes.Px(50);
            blueScoreLabel.style.flexShrink = 0;
            blueScoreLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            ScorebugFont.ApplyTo(blueScoreLabel, uiFont);
            scoreRow.Add(blueScoreLabel);

            Label dash = new Label("–");
            dash.style.fontSize = sizes.Pt(32);
            dash.style.color = new Color(0.6f, 0.6f, 0.6f);
            dash.style.flexShrink = 0;
            dash.style.unityTextAlign = TextAnchor.MiddleCenter;
            ScorebugFont.ApplyTo(dash, uiFont);
            scoreRow.Add(dash);

            Label redScoreLabel = new Label(redScore.ToString());
            redScoreLabel.style.fontSize = sizes.Pt(38);
            redScoreLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            redScoreLabel.style.color = Color.white;
            redScoreLabel.style.marginLeft = sizes.Px(12);
            redScoreLabel.style.marginRight = sizes.Px(18);
            redScoreLabel.style.minWidth = sizes.Px(50);
            redScoreLabel.style.flexShrink = 0;
            redScoreLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            ScorebugFont.ApplyTo(redScoreLabel, uiFont);
            scoreRow.Add(redScoreLabel);

            Label redName = new Label(config.redTeamName.ToUpperInvariant());
            redName.style.fontSize = sizes.Pt(22);
            redName.style.unityFontStyleAndWeight = FontStyle.Bold;
            redName.style.color = redColor;
            redName.style.unityTextAlign = TextAnchor.MiddleLeft;
            redName.style.flexGrow = 1;
            redName.style.flexShrink = 1;
            redName.style.flexBasis = 0f;
            ScorebugStyle.Fit(redName, 0f, SmallestName);
            redName.style.overflow = Overflow.Hidden;
            redName.style.textOverflow = TextOverflow.Ellipsis;
            redName.style.opacity = blueWon ? 0.55f : 1f;
            ScorebugFont.ApplyTo(redName, uiFont);
            scoreRow.Add(redName);

            return scoreRow;
        }

        private VisualElement BuildDivider(float marginTop, float marginBottom)
        {
            VisualElement div = new VisualElement();
            div.style.height = 1;
            div.style.flexShrink = 0;
            div.style.backgroundColor = SummaryDivider;
            div.style.marginTop = marginTop;
            div.style.marginBottom = marginBottom;
            return div;
        }

        private VisualElement BuildThreeStarsSection(UnityEngine.Font uiFont, SummarySizes sizes)
        {
            VisualElement starsBox = new VisualElement();
            starsBox.style.flexDirection = FlexDirection.Column;
            starsBox.style.alignItems = Align.Center;
            starsBox.style.flexShrink = 0;

            Label starsTitle = new Label("★ THREE STARS ★");
            starsTitle.style.fontSize = sizes.Pt(13);
            starsTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            starsTitle.style.color = StarGold;
            starsTitle.style.letterSpacing = sizes.Px(3);
            starsTitle.style.marginBottom = sizes.Px(8);
            starsTitle.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(starsTitle, uiFont);
            starsBox.Add(starsTitle);

            string[] labels = { "1ST", "2ND", "3RD" };
            string[] names = { firstStar, secondStar, thirdStar };
            for (int i = 0; i < 3; i++)
            {
                if (string.IsNullOrEmpty(names[i])) continue;

                VisualElement row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.Center;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = sizes.Px(3);
                row.style.flexShrink = 0;
                row.style.overflow = Overflow.Hidden;
                row.style.width = new StyleLength(new Length(100, LengthUnit.Percent));

                Label pos = new Label(labels[i]);
                pos.style.fontSize = sizes.Pt(12);
                pos.style.unityFontStyleAndWeight = FontStyle.Bold;
                pos.style.color = StarGold;
                pos.style.minWidth = sizes.Px(38);
                pos.style.flexShrink = 0;
                pos.style.unityTextAlign = TextAnchor.MiddleRight;
                pos.style.marginRight = sizes.Px(10);
                ScorebugFont.ApplyTo(pos, uiFont);
                row.Add(pos);

                Label name = new Label(names[i]);
                name.style.fontSize = sizes.Pt(14);
                name.style.color = Color.white;
                name.style.flexShrink = 1;
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.overflow = Overflow.Hidden;
                name.style.textOverflow = TextOverflow.Ellipsis;
                ScorebugFont.ApplyTo(name, uiFont);
                row.Add(name);

                starsBox.Add(row);
            }

            return starsBox;
        }

        /// <summary>
        /// The two teams' stats. Side by side across a bar wide enough for two readable columns,
        /// and one above the other on anything narrower - a 300px bug split in two leaves about
        /// 130px a column, which will not carry "#12 SomeUsername  2G 1A (3P) · 7S" at any size
        /// worth reading.
        /// </summary>
        private VisualElement BuildTeamStatsRow(UnityEngine.Font uiFont, SummarySizes sizes,
            int rosterRows)
        {
            VisualElement statsRow = new VisualElement();
            statsRow.style.flexShrink = 0;

            if (sizes.Compact)
            {
                statsRow.style.flexDirection = FlexDirection.Column;
                statsRow.Add(CreateTeamStatsColumn(PlayerTeam.Blue, uiFont, sizes, rosterRows));

                VisualElement rule = new VisualElement();
                rule.style.height = 1;
                rule.style.flexShrink = 0;
                rule.style.backgroundColor = SummaryDivider;
                rule.style.marginTop = sizes.Px(8);
                rule.style.marginBottom = sizes.Px(8);
                statsRow.Add(rule);

                statsRow.Add(CreateTeamStatsColumn(PlayerTeam.Red, uiFont, sizes, rosterRows));
                return statsRow;
            }

            statsRow.style.flexDirection = FlexDirection.Row;
            statsRow.style.justifyContent = Justify.SpaceAround;

            statsRow.Add(CreateTeamStatsColumn(PlayerTeam.Blue, uiFont, sizes, rosterRows));

            VisualElement divider = new VisualElement();
            divider.style.width = 1;
            divider.style.flexShrink = 0;
            divider.style.backgroundColor = SummaryDivider;
            divider.style.marginLeft = sizes.Px(10);
            divider.style.marginRight = sizes.Px(10);
            statsRow.Add(divider);

            statsRow.Add(CreateTeamStatsColumn(PlayerTeam.Red, uiFont, sizes, rosterRows));

            return statsRow;
        }

        private VisualElement CreateTeamStatsColumn(PlayerTeam team, UnityEngine.Font uiFont,
            SummarySizes sizes, int rosterRows)
        {
            VisualElement column = new VisualElement();
            column.style.flexDirection = FlexDirection.Column;
            column.style.alignItems = Align.Stretch;
            column.style.flexGrow = 1;
            column.style.flexBasis = 0;
            column.style.minWidth = 0;
            column.style.paddingLeft = sizes.Px(6);
            column.style.paddingRight = sizes.Px(6);
            column.style.overflow = Overflow.Hidden;

            string teamName = team == PlayerTeam.Blue ? config.blueTeamName : config.redTeamName;
            Color teamColor = team == PlayerTeam.Blue ? GetBlueTeamColor() : GetRedTeamColor();

            Label nameLabel = new Label(teamName.ToUpperInvariant());
            nameLabel.style.fontSize = sizes.Pt(15);
            nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLabel.style.color = teamColor;
            nameLabel.style.letterSpacing = sizes.Px(2);
            nameLabel.style.marginBottom = sizes.Px(8);
            nameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            nameLabel.style.whiteSpace = WhiteSpace.NoWrap;
            nameLabel.style.overflow = Overflow.Hidden;
            nameLabel.style.textOverflow = TextOverflow.Ellipsis;
            ScorebugFont.ApplyTo(nameLabel, uiFont);
            column.Add(nameLabel);

            int teamShots = team == PlayerTeam.Blue ? blueTeamShots : redTeamShots;
            int teamGoals = team == PlayerTeam.Blue ? lastBlueScore : lastRedScore;
            float shotPercent = teamShots > 0 ? (float)teamGoals / teamShots * 100f : 0f;

            column.Add(BuildStatRow("SHOTS", teamShots.ToString(), uiFont, sizes));
            column.Add(BuildStatRow("SHOT %", $"{shotPercent:0.0}%", uiFont, sizes));

            // Player rosters
            List<(string name, int number, int goals, int assists, int shots, ulong clientId, PlayerRole role, string steamId)> roster = CollectTeamRoster(team);

            if (roster.Count == 0 || rosterRows <= 0)
            {
                return column;
            }

            var skaters = roster.Where(p => p.role == PlayerRole.Attacker).OrderByDescending(p => p.goals + p.assists).ThenByDescending(p => p.goals).ToList();
            var goalies = roster.Where(p => p.role == PlayerRole.Goalie).ToList();

            // The goalie line is the one people look for, so it gets the first of the budget and
            // the skaters share what is left. A roster longer than the budget is cut here rather
            // than clipped at the panel's edge halfway through somebody's name.
            int goalieRows = Mathf.Min(goalies.Count, rosterRows);
            int skaterRows = Mathf.Max(0, rosterRows - goalieRows);

            if (skaters.Count > 0 && skaterRows > 0)
            {
                column.Add(BuildSectionHeader("SKATERS", uiFont, sizes));
                foreach (var p in skaters.Take(skaterRows))
                {
                    int points = p.goals + p.assists;
                    string stats = $"{p.goals}G {p.assists}A ({points}P) · {p.shots}S";
                    column.Add(BuildPlayerRow($"#{p.number}", p.name, stats, uiFont, sizes));
                }
            }

            if (goalies.Count > 0 && goalieRows > 0)
            {
                column.Add(BuildSectionHeader("GOALIES", uiFont, sizes));
                int opponentShots = team == PlayerTeam.Blue ? redTeamShots : blueTeamShots;
                int opponentGoals = team == PlayerTeam.Blue ? lastRedScore : lastBlueScore;
                foreach (var g in goalies.Take(goalieRows))
                {
                    string statText = FormatGoalieLine(g.steamId, opponentShots, opponentGoals);
                    column.Add(BuildPlayerRow($"#{g.number}", g.name, statText, uiFont, sizes));
                }
            }

            return column;
        }

        private List<(string name, int number, int goals, int assists, int shots, ulong clientId, PlayerRole role, string steamId)> CollectTeamRoster(PlayerTeam team)
        {
            var roster = new List<(string, int, int, int, int, ulong, PlayerRole, string)>();

            foreach (var player in GameAccess.Players)
            {
                if (player == null || player.Team != team) continue;

                ulong clientId = player.OwnerClientId;
                CachePlayerStats(player);

                roster.Add((
                    player.Username,
                    player.Number,
                    player.Goals,
                    player.Assists,
                    GetPlayerShotsOnGoal(player),
                    clientId,
                    player.Role,
                    player.SteamId
                ));
            }

            // Disconnected players from cache
            foreach (var kvp in cachedPlayerStats)
            {
                if (kvp.Value.team != team) continue;
                if (roster.Any(p => p.Item6 == kvp.Key)) continue;

                int cachedShots = kvp.Value.shots;
                if (!string.IsNullOrEmpty(kvp.Value.steamId))
                {
                    lock (playerHits)
                    {
                        if (playerSOG.TryGetValue(kvp.Value.steamId, out int sogValue))
                            cachedShots = sogValue;
                    }
                }

                roster.Add((
                    kvp.Value.name,
                    kvp.Value.number,
                    kvp.Value.goals,
                    kvp.Value.assists,
                    cachedShots,
                    kvp.Key,
                    kvp.Value.role,
                    kvp.Value.steamId
                ));
            }

            return roster;
        }

        private string FormatGoalieLine(string steamId, int opponentShots, int opponentGoals)
        {
            if (TryGetGoalieSaveStats(steamId, out int saves, out int shots))
            {
                float pct = shots > 0 ? (float)saves / shots : 0f;
                return $"{saves}/{shots} SV · {pct.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}";
            }

            if (opponentShots > 0)
            {
                int estimatedSaves = Math.Max(0, opponentShots - opponentGoals);
                float pct = (float)estimatedSaves / opponentShots;
                return $"{estimatedSaves}/{opponentShots} SV · {pct.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}";
            }

            return "0/0 SV · .000";
        }

        private VisualElement BuildStatRow(string label, string value, UnityEngine.Font uiFont,
            SummarySizes sizes)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 2;
            row.style.flexShrink = 0;
            row.style.overflow = Overflow.Hidden;

            Label lbl = new Label(label);
            lbl.style.fontSize = sizes.Pt(11);
            lbl.style.color = new Color(0.62f, 0.62f, 0.62f);
            lbl.style.letterSpacing = sizes.Px(1);
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(lbl, uiFont);
            row.Add(lbl);

            Label val = new Label(value);
            val.style.fontSize = sizes.Pt(12);
            val.style.unityFontStyleAndWeight = FontStyle.Bold;
            val.style.color = Color.white;
            val.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(val, uiFont);
            row.Add(val);

            return row;
        }

        private VisualElement BuildSectionHeader(string title, UnityEngine.Font uiFont,
            SummarySizes sizes)
        {
            Label header = new Label(title);
            header.style.fontSize = sizes.Pt(11);
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = new Color(0.75f, 0.75f, 0.75f);
            header.style.letterSpacing = sizes.Px(2);
            header.style.marginTop = sizes.Px(10);
            header.style.marginBottom = sizes.Px(4);
            header.style.borderBottomWidth = 1;
            header.style.borderBottomColor = SummaryDivider;
            header.style.paddingBottom = 2;
            header.style.flexShrink = 0;
            header.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(header, uiFont);
            return header;
        }

        private VisualElement BuildPlayerRow(string number, string name, string stats,
            UnityEngine.Font uiFont, SummarySizes sizes)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 1;
            row.style.flexShrink = 0;
            row.style.overflow = Overflow.Hidden;

            VisualElement left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.overflow = Overflow.Hidden;

            Label num = new Label(number);
            num.style.fontSize = sizes.Pt(11);
            num.style.color = new Color(0.6f, 0.6f, 0.6f);
            num.style.minWidth = sizes.Px(28);
            num.style.flexShrink = 0;
            num.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(num, uiFont);
            left.Add(num);

            Label nm = new Label(name);
            nm.style.fontSize = sizes.Pt(12);
            nm.style.color = new Color(0.95f, 0.95f, 0.95f);
            nm.style.whiteSpace = WhiteSpace.NoWrap;
            nm.style.overflow = Overflow.Hidden;
            nm.style.textOverflow = TextOverflow.Ellipsis;
            nm.style.flexShrink = 1;
            ScorebugFont.ApplyTo(nm, uiFont);
            left.Add(nm);

            row.Add(left);

            Label statsLbl = new Label(stats);
            statsLbl.style.fontSize = sizes.Pt(11);
            statsLbl.style.color = new Color(0.85f, 0.85f, 0.85f);
            statsLbl.style.marginLeft = sizes.Px(8);
            statsLbl.style.flexShrink = 0;
            statsLbl.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(statsLbl, uiFont);
            row.Add(statsLbl);

            return row;
        }
    }
}
