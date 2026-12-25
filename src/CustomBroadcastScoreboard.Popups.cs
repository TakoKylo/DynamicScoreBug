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
        // ============================================
        // POPUP CONTAINMENT
        // ============================================

        /// <summary>
        /// The name every clipping well carries, so one can be recognised again later: the stat
        /// popups keep theirs for the life of the scorebug and have to be able to find it.
        /// </summary>
        private const string PopupWellName = "popupWell";

        /// <summary>
        /// Puts a popup's well into the container at the right depth: behind the scorebug, but in
        /// front of anything the style has asked popups to cover. Recomputed per call, so wells
        /// added later stack in front of earlier ones and all of them stay under the bug.
        /// </summary>
        private void InsertPopupWell(VisualElement well)
        {
            if (scoreboardContainer == null || well == null) return;

            int at = 0;
            if (popupsInFrontOf != null && popupsInFrontOf.parent == scoreboardContainer)
                at = scoreboardContainer.IndexOf(popupsInFrontOf) + 1;

            scoreboardContainer.Insert(Mathf.Clamp(at, 0, scoreboardContainer.childCount), well);

            // A side popup's seam is put on when the popup is shaped, which is before its content
            // is filled in, and UI Toolkit paints children in order - so a card's own first column
            // would paint over the 1px rule marking where the card joins the bug. Every well
            // arrives here with the popup inside it finished, so this is the one place that can
            // lift the seam back to the top without each caller remembering to.
            var seam = well.Q<VisualElement>(ScorebugStyle.PopupSeamName);
            if (seam != null) seam.BringToFront();
        }

        /// <summary>
        /// A popup parked in its well, with everything its slide needs.
        ///
        /// The axis lives here rather than at the five places that animate a popup. A popup
        /// leaving by the side travels along style.left and one leaving by the top or bottom along
        /// style.top, and every one of those five would otherwise have to branch on which - five
        /// chances to read the well off one axis and tween the other, which is a popup that slides
        /// out of a strip it was never cut for and gets clipped to nothing.
        /// </summary>
        private sealed class PopupSlide
        {
            public VisualElement Well;
            public VisualElement Popup;
            public bool Horizontal;

            /// <summary>Hidden: outside the well, so none of the popup is drawn.</summary>
            public float Rest;

            /// <summary>Shown: flush with the well, which is flush with the scorebug.</summary>
            public float Out;

            /// <summary>The driven coordinate, for DOTween's getter.</summary>
            public float Read()
            {
                if (Popup == null) return 0f;
                return Horizontal ? Popup.style.left.value.value : Popup.style.top.value.value;
            }

            /// <summary>The driven coordinate, for DOTween's setter.</summary>
            public void Write(float v)
            {
                if (Popup == null) return;
                if (Horizontal) Popup.style.left = v;
                else Popup.style.top = v;
            }
        }

        /// <summary>
        /// Parks a popup inside a clipping well and hands back the slide, ready to insert and tween.
        ///
        /// The well is what makes a popup bigger than the scorebug look contained: it covers
        /// exactly the strip the popup slides into, clips everything outside that, and goes in
        /// behind the scorebug so the bug itself still paints over anything tucked under it.
        /// Without one, a card taller than the bug sat with its overhang permanently on show and
        /// then nudged itself down by the height of the bar instead of sliding out from under it -
        /// the end-of-game panel and the stacked lineup both did exactly that. See the popup
        /// containment notes on <see cref="ScorebugMetrics"/>.
        ///
        /// The popup is left at its resting place.
        /// </summary>
        /// <param name="sideTop">
        /// Where a sideways popup's well sits down the side of the bug, or NaN to centre it on the
        /// bug. Ignored by a popup that travels vertically, whose well spans the whole bug.
        /// </param>
        /// <param name="verticalLeft">
        /// Where a vertically travelling popup sits across its well, which spans the whole bug:
        /// under its own team's column for a stat popup, centred for a card. Ignored by a sideways
        /// popup, whose well is cut to the popup itself.
        /// </param>
        private PopupSlide BuildPopupWell(VisualElement popup, ScorebugPopupExit exit,
            float popupWidth, float popupHeight, float sideTop = float.NaN, float verticalLeft = 0f)
        {
            var well = new VisualElement();
            well.name = PopupWellName;
            well.style.position = Position.Absolute;
            well.style.overflow = Overflow.Hidden;
            // Ignore applies to the well itself and not to what is inside it, so anything
            // interactive inside a popup is still reachable through one.
            well.pickingMode = PickingMode.Ignore;

            var slide = new PopupSlide { Well = well, Popup = popup };
            if (popup != null) well.Add(popup);

            PlacePopupSlide(slide, exit, popupWidth, popupHeight, sideTop, verticalLeft);
            return slide;
        }

        /// <summary>
        /// Cuts a slide's well to the geometry it is being given and parks the popup in it.
        ///
        /// Separate from <see cref="BuildPopupWell"/> because two popups are placed more than
        /// once: the stat popups outlive a metrics change, and the end-of-game panel is placed
        /// twice on purpose - once for its cap and again for the height it turned out to be.
        /// </summary>
        private void PlacePopupSlide(PopupSlide slide, ScorebugPopupExit exit,
            float popupWidth, float popupHeight, float sideTop = float.NaN, float verticalLeft = 0f)
        {
            if (slide == null) return;

            PopupPlacement place = Metrics.PlacePopup(exit, popupWidth, popupHeight, sideTop);

            if (slide.Well != null)
            {
                slide.Well.style.left = place.WellLeft;
                slide.Well.style.top = place.WellTop;
                slide.Well.style.width = place.WellWidth;
                slide.Well.style.height = place.WellHeight;
                // Out from under the referee's strip when that is out: see ShiftWells.
                slide.Well.EnableInClassList(SidewaysWellClass, place.Horizontal);
                ShiftWell(slide.Well);
            }

            slide.Horizontal = place.Horizontal;
            slide.Rest = place.Rest;
            slide.Out = place.Out;

            if (slide.Popup != null)
            {
                // The popup is placed by the well on the travel axis; across it a sideways popup
                // sits at the well's own origin, since the well is cut to its size there, and a
                // vertical one wherever the caller puts it under the bug.
                if (place.Horizontal) slide.Popup.style.top = 0f;
                else slide.Popup.style.left = verticalLeft;
                slide.Write(place.Rest);
            }
        }

        /// <summary>
        /// Re-places the two stat popups and the wells they sit in, for a metrics change that does
        /// not rebuild the scorebug.
        ///
        /// Every other popup builds its well at the moment it is shown, so it is cut for the
        /// geometry of the day. These two are built once with the scorebug and kept, because they
        /// fire several times a period and rebuilding a well per shot would be churn - which means
        /// they are the only ones that can be left describing a scorebug that has since moved.
        /// Dragging Y past <see cref="ScorebugAnchorLayout.SlideUpBelow"/>, or switching POPUPS
        /// SLIDE UP, flips the direction a popup leaves the bar in; the well is the piece that
        /// holds that direction (the popup's own rest and slide tops are well-local, and come out
        /// the same either way), so without this the popup went on emerging from the strip below
        /// the bar - off the bottom of the screen, which is the one thing sliding up is for - with
        /// its rounded corner on the end that stays buried.
        /// </summary>
        /// <param name="liveConfig">
        /// The config the metrics were just resolved from. Two of the callers work from a config
        /// handed in by the panel without adopting it as <c>config</c>, and the popup is shaped
        /// from the colours and opacity on it - so it has to be the same object the geometry came
        /// from, or a preset would be half applied. The sizes come off the metrics, which is where
        /// a style gets to have its say about them.
        /// </param>
        private void RefreshStatPopupWells(ScoreboardConfig liveConfig = null)
        {
            var c = liveConfig ?? config;
            _blueStatSlide = RefreshStatPopupWell(blueStatPopup, true, c);
            _redStatSlide = RefreshStatPopupWell(redStatPopup, false, c);
            PlaceStrips();
        }

        private PopupSlide RefreshStatPopupWell(VisualElement popup, bool blue, ScoreboardConfig c)
        {
            if (popup == null || c == null) return null;

            float height = Metrics.StatPopupHeight;
            float width = Metrics.StatPopupWidth;
            ScorebugPopupExit exit = blue ? Metrics.BlueStatExit : Metrics.RedStatExit;
            float sideTop = blue ? Metrics.BlueStatPopupTop : Metrics.RedStatPopupTop;

            // A slide in flight was aimed at the old geometry, so it would finish somewhere that
            // no longer exists. Killing it parks the popup (the sequence's OnKill hides it) and
            // the next shot shows it where the new numbers say.
            DOTween.Kill(popup);

            popup.style.width = width;
            popup.style.height = height;
            // Rounded on the edge that comes out of the bar, square on the edge that stays in it,
            // which swaps over with the direction.
            Style.ShapePopup(popup, c, exit);

            // The well the popup was built in, unless something has taken it out of one: then the
            // slide still carries the right numbers and the popup is simply placed without a well.
            VisualElement well = popup.parent != null && popup.parent.name == PopupWellName
                ? popup.parent
                : null;

            var slide = new PopupSlide { Well = well, Popup = popup };
            PlacePopupSlide(slide, exit, width, height, sideTop,
                blue ? Metrics.BlueStatPopupLeft : Metrics.RedStatPopupLeft);
            return slide;
        }

        // ============================================
        // STAT POPUP METHODS
        // ============================================

        private void ShowShotSpeedPopup(float speed, PlayerTeam team, string unitLabel)
        {
            try
            {
                ShowStatPopup($"{speed:F0}", team, unitLabel);
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing shot speed popup: {ex.Message}");
            }
        }
        
        private string GetSpeedUnitLabel()
        {
            bool useMetric = SettingsManager.Units == Units.Metric;
            return useMetric ? "KPH" : "MPH";
        }
        
        private float ConvertSpeedToDisplayUnits(float speedMps)
        {
            bool useMetric = SettingsManager.Units == Units.Metric;
            return useMetric ? speedMps * 3.6f : speedMps * 2.23694f;
        }

        private void ShowSavePercentages()
        {
            DebugLog("[CustomScoreboard] Showing save percentages for goalies");
            
            try
            {
                string blueSavePercent = null;
                string redSavePercent = null;

                foreach (var player in GameAccess.Players)
                {
                    if (player == null) continue;

                    bool isGoalie = player.Role == PlayerRole.Goalie ||
                                    (player.PlayerPosition != null && player.PlayerPosition.Role == PlayerRole.Goalie);
                    if (!isGoalie) continue;

                    if (!TryGetGoalieSaveStats(player.SteamId, out int saves, out int shotsAgainst) || shotsAgainst <= 0)
                        continue;

                    string text = ((float)saves / shotsAgainst).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

                    if (player.Team == PlayerTeam.Blue)
                    {
                        blueSavePercent = text;
                        DebugLog($"[CustomScoreboard] Blue goalie {player.Username} SV%: {text}");
                    }
                    else if (player.Team == PlayerTeam.Red)
                    {
                        redSavePercent = text;
                        DebugLog($"[CustomScoreboard] Red goalie {player.Username} SV%: {text}");
                    }
                }

                // Show the save percentages
                if (blueSavePercent != null)
                {
                    ShowStatPopup(blueSavePercent, PlayerTeam.Blue, "SV%");
                }

                if (redSavePercent != null)
                {
                    ShowStatPopup(redSavePercent, PlayerTeam.Red, "SV%");
                }

                if (blueSavePercent == null && redSavePercent == null)
                {
                    DebugWarning("[CustomScoreboard] No goalie save percentages available yet");
                }
            }
            catch (System.Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error reading save percentages: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private void ShowStatPopup(string text, PlayerTeam team, string suffix = "")
        {
            try
            {
                if (config == null || !config.enablePopups)
                {
                    DebugWarning("[CustomScoreboard] Popups disabled or config null");
                    return;
                }

                VisualElement popup = team == PlayerTeam.Blue ? blueStatPopup : redStatPopup;
                Label label = team == PlayerTeam.Blue ? blueStatLabel : redStatLabel;

                if (popup == null || label == null)
                {
                    DebugWarning($"[CustomScoreboard] Popup or label is null for team {team}");
                    return;
                }

                // Kill any in-flight animation on this popup so back-to-back calls don't race.
                DOTween.Kill(popup);

                label.text = suffix != "" ? $"{text} {suffix}" : text;
                popup.style.backgroundColor = GetTeamColor(team);
                label.style.color = GetTeamTextColor(team);
                // Both colours are the user's, and nothing stops them being the same tone. The
                // fill is handed in rather than looked up: this label is re-coloured per show,
                // and the colour above is the one it is about to be drawn against.
                ScorebugTextOutline.Apply(label, GetTeamColor(team), config);

                // The slide this popup's well was cut for: out of the bottom of the bug, out of the
                // top at a bottom-of-screen anchor where down would take it off the screen, or out
                // of one side on a style that sends them that way. Both ends are well-local - the
                // popup lives in a clipping well - so a statPopupHeight bigger than the bug is
                // clipped back to nothing at rest rather than left standing out of the bar.
                PopupSlide slide = team == PlayerTeam.Blue ? _blueStatSlide : _redStatSlide;
                if (slide == null) return;

                slide.Write(slide.Rest);
                popup.style.display = DisplayStyle.Flex;

                DOTween.Sequence()
                    .SetTarget(popup)
                    .Append(DOTween.To(slide.Read, slide.Write, slide.Out, 0.3f).SetEase(Ease.OutCubic))
                    .AppendInterval(3f)
                    .Append(DOTween.To(slide.Read, slide.Write, slide.Rest, 0.4f).SetEase(Ease.InCubic))
                    .OnComplete(() => popup.style.display = DisplayStyle.None)
                    .OnKill(() => popup.style.display = DisplayStyle.None);
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing stat popup: {ex.Message}");
            }
        }

        // ============================================
        // LINEUP POPUP METHODS
        // ============================================
        
        /// <summary>
        /// One name on the lineup card, already reduced to the two things the card draws. The
        /// builders used to take the game's own Player objects and pull the position and the
        /// username out themselves, which tied the card to there being a game: the TESTS button
        /// could not show it in the menu, and a card nobody can look at is a card nobody can set
        /// the size of. A struct, so an unfilled position is a blank entry rather than a null to
        /// guard at every use.
        /// </summary>
        private struct LineupEntry
        {
            public string Position;
            public string Name;

            public LineupEntry(string position, string name)
            {
                Position = position;
                Name = name;
            }

            public bool HasName { get { return !string.IsNullOrEmpty(Name); } }
        }

        /// <summary>The roster as it stands, one team's worth, ready for the card.</summary>
        private List<LineupEntry> RosterFor(PlayerTeam team)
        {
            var roster = new List<LineupEntry>();
            foreach (var player in GameAccess.Players)
            {
                if (player == null || player.Team != team) continue;
                roster.Add(new LineupEntry(GetPlayerPosition(player), player.Username));
            }
            return roster;
        }

        /// <summary>
        /// A full six for each side, for the TESTS button when there is nobody to list - in the
        /// main menu, or alone on a server. The card is one of the things the panel sets a height
        /// for, so it has to be showable without a game to show it in.
        /// </summary>
        private static List<LineupEntry> SampleRoster(bool blue)
        {
            string tag = blue ? "BLUE" : "RED";
            return new List<LineupEntry>
            {
                new LineupEntry("LW", tag + " WINGER"),
                new LineupEntry("C", tag + " CENTRE"),
                new LineupEntry("RW", tag + " WINGER 2"),
                new LineupEntry("LD", tag + " DEFENCE"),
                new LineupEntry("RD", tag + " DEFENCE 2"),
                new LineupEntry("G", tag + " GOALIE")
            };
        }

        private void ShowPlayerLineup()
        {
            var blue = RosterFor(PlayerTeam.Blue);
            var red = RosterFor(PlayerTeam.Red);
            if (blue.Count == 0 && red.Count == 0)
            {
                DebugWarning("[CustomScoreboard] No players on either team");
                return;
            }
            ShowPlayerLineup(blue, red);
        }

        private void ShowPlayerLineup(List<LineupEntry> bluePlayers, List<LineupEntry> redPlayers)
        {
            try
            {
                if (config == null || !config.enablePopups)
                {
                    DebugWarning("[CustomScoreboard] Config is null or popups disabled, cannot show lineup");
                    return;
                }
            
            DebugLog($"[CustomScoreboard] Showing lineup - blue {bluePlayers.Count}, red {redPlayers.Count}");
            
            // Lineup popup is anchored to scoreboardContainer so it follows the scorebug
            // automatically (no scoreboardX/Y/scale math needed).
            if (scoreboardContainer == null) return;

            float lineupHeight = Metrics.LineupHeight(config.lineupPopupHeight);

            VisualElement lineupPopup = new VisualElement();
            lineupPopup.style.position = Position.Absolute;
            lineupPopup.style.width = Metrics.CenteredPopupWidth;
            lineupPopup.style.height = lineupHeight;
            lineupPopup.style.backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.95f);
            // No horizontal padding: child sections are absolutely positioned in scorebug-local
            // pixels so they sit exactly under the matching scorebug sections.
            lineupPopup.style.paddingTop = 5;
            lineupPopup.style.paddingBottom = 5;
            // The card keeps its own content inside it, so a long username can never paint over
            // the scorebug or out past the edge of the card it belongs to.
            lineupPopup.style.overflow = Overflow.Hidden;
            lineupPopup.pickingMode = PickingMode.Ignore;

            Style.ShapePopup(lineupPopup, config, Metrics.CardExit);

            // Parked in a clipping well. It leaves downwards, upwards at a bottom anchor where
            // down would take it off the screen, or out of the side on a style that sends its
            // cards that way; whichever it is, the part of a card bigger than the bug is clipped
            // at rest rather than left hanging out of the bar.
            PopupSlide lineupSlide = BuildPopupWell(lineupPopup, Metrics.CardExit,
                Metrics.CenteredPopupWidth, lineupHeight, Metrics.CardPopupTop,
                Metrics.CenteredPopupLeft);
            VisualElement lineupWell = lineupSlide.Well;

            UnityEngine.Font uiFont = GetUIFont();

            // Two layouts, chosen by how much room the scorebug actually has. The wide one is
            // three columns side by side; the narrow one stacks the teams and drops the
            // production credits onto a row of their own. They used to be the same layout with
            // the narrow case scaled down, which took 7px type to about 4px under a 440px
            // capsule.
            VisualElement mainRow = Metrics.StackedLineup
                ? BuildStackedLineup(bluePlayers, redPlayers, uiFont)
                : BuildColumnLineup(bluePlayers, redPlayers, uiFont);
            lineupPopup.Add(mainRow);

            // Once the whole card is assembled, so every label can see the dark fill it is
            // drawn on. The team names here are drawn in the TEAM colour, not the text colour,
            // and a dark team colour on this card is the case that started all this.
            ScorebugTextOutline.ApplyToTree(lineupPopup, config);

            // Insert at index 0 so the well renders BEHIND the scorebug's flex children,
            // giving the slide-from-behind look as it animates downward.
            InsertPopupWell(lineupWell);

            // Animate slide down, stay visible, then slide back up and remove. The well is what
            // gets removed: taking the popup out would leave an empty clip box in the container.
            // SetTarget+OnKill ensures it goes even if the tween is killed mid-flight
            // (mod disable, scene change, etc.) — otherwise it would leak in the DOM.
            DOTween.Sequence()
                .SetTarget(lineupPopup)
                .Append(DOTween.To(lineupSlide.Read, lineupSlide.Write, lineupSlide.Out, 0.9f))
                .AppendInterval(5f) // Show longer for roster
                .Append(DOTween.To(lineupSlide.Read, lineupSlide.Write, lineupSlide.Rest, 0.9f))
                .OnComplete(() => { if (lineupWell.parent != null) lineupWell.RemoveFromHierarchy(); })
                .OnKill(() => { if (lineupWell.parent != null) lineupWell.RemoveFromHierarchy(); });
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in ShowPlayerLineup: {ex.Message}");
            }
        }
        
        private string GetPlayerPosition(Player player)
        {
            try
            {
                // Access the PlayerPosition property which contains Name (LD, RD, LW, RW, C, G, etc.)
                if (player.PlayerPosition != null)
                {
                    string positionName = player.PlayerPosition.Name;
                    if (!string.IsNullOrEmpty(positionName))
                    {
                        return positionName.ToUpper();
                    }
                    
                    // Fallback to Role if Name is empty
                    if (player.PlayerPosition.Role == PlayerRole.Goalie)
                    {
                        return "G";
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error getting player position: {ex.Message}");
            }
            
            // Default fallback
            return "F"; // Forward
        }
        
        private string GetPlayerPositionName(Player player)
        {
            try
            {
                if (player != null && player.PlayerPosition != null)
                {
                    string positionName = player.PlayerPosition.Name;
                    if (!string.IsNullOrEmpty(positionName))
                    {
                        // Map abbreviations to full names
                        switch (positionName.ToUpper())
                        {
                            case "LW": return "LeftWing";
                            case "C": return "Center";
                            case "RW": return "RightWing";
                            case "LD": return "LeftDefense";
                            case "RD": return "RightDefense";
                            case "G": return "Goalie";
                            default: return positionName;
                        }
                    }
                    
                    // Fallback to Role if Name is empty
                    if (player.PlayerPosition.Role == PlayerRole.Goalie)
                    {
                        return "Goalie";
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error getting player position name: {ex.Message}");
            }
            
            // Default fallback
            return "Forward";
        }
        
        /// <summary>
        /// The lineup for a scorebug wide enough to read three columns across: the away
        /// lineup, the home lineup and the production credits, each absolutely positioned so
        /// that on the classic bar it sits exactly under the matching scorebug section -
        /// widen a section and the column moves with it.
        /// </summary>
        private VisualElement BuildColumnLineup(List<LineupEntry> bluePlayers, List<LineupEntry> redPlayers,
            UnityEngine.Font uiFont)
        {
            // Three absolutely positioned columns: the away lineup, the home lineup and the
            // production credits. On the classic bar those sit exactly under the matching scorebug
            // sections - widen a section and the column moves with it - and on a style whose teams
            // are stacked, or that is narrower than the popup, they are a split of the popup in
            // the same proportions. Either way the numbers come from the metrics the scorebug was
            // built from. They are relative to the popup, which may itself overhang the bug, so
            // the popup's own left is subtracted back off.
            VisualElement mainRow = new VisualElement();
            mainRow.style.position = Position.Absolute;
            mainRow.style.left = 0;
            mainRow.style.right = 0;
            mainRow.style.top = 5;
            mainRow.style.bottom = 5;

            VisualElement blueSection = new VisualElement();
            blueSection.style.position = Position.Absolute;
            blueSection.style.left = Metrics.LineupBlueLeft - Metrics.CenteredPopupLeft;
            blueSection.style.width = Metrics.LineupBlueWidth;
            blueSection.style.top = 0;
            blueSection.style.bottom = 0;
            blueSection.style.flexDirection = FlexDirection.Column;
            
            // Blue team name
            Label blueTeamName = new Label(config.blueTeamName);
            blueTeamName.style.fontSize = 10;
            blueTeamName.style.unityFontStyleAndWeight = FontStyle.Bold;
            blueTeamName.style.color = GetBlueTeamColor();
            blueTeamName.style.unityTextAlign = TextAnchor.MiddleCenter;
            blueTeamName.style.marginBottom = 3;
            ScorebugFont.ApplyTo(blueTeamName, uiFont);
            blueSection.Add(blueTeamName);
            
            // Blue players in formation: LW/C/RW, LD/RD, G
            AddPlayerFormation(blueSection, bluePlayers, uiFont);
            
            mainRow.Add(blueSection);
            
            VisualElement redSection = new VisualElement();
            redSection.style.position = Position.Absolute;
            redSection.style.left = Metrics.LineupRedLeft - Metrics.CenteredPopupLeft;
            redSection.style.width = Metrics.LineupRedWidth;
            redSection.style.top = 0;
            redSection.style.bottom = 0;
            redSection.style.flexDirection = FlexDirection.Column;
            
            // Red team name
            Label redTeamName = new Label(config.redTeamName);
            redTeamName.style.fontSize = 10;
            redTeamName.style.unityFontStyleAndWeight = FontStyle.Bold;
            redTeamName.style.color = GetRedTeamColor();
            redTeamName.style.unityTextAlign = TextAnchor.MiddleCenter;
            redTeamName.style.marginBottom = 3;
            ScorebugFont.ApplyTo(redTeamName, uiFont);
            redSection.Add(redTeamName);
            
            // Red players in formation: LW/C/RW, LD/RD, G
            AddPlayerFormation(redSection, redPlayers, uiFont);
            
            mainRow.Add(redSection);
            
            VisualElement productionSection = new VisualElement();
            productionSection.style.position = Position.Absolute;
            productionSection.style.left = Metrics.LineupProductionLeft - Metrics.CenteredPopupLeft;
            productionSection.style.width = Metrics.LineupProductionWidth;
            productionSection.style.top = 0;
            productionSection.style.bottom = 0;
            productionSection.style.flexDirection = FlexDirection.Column;
            productionSection.style.justifyContent = Justify.Center;
            // The rule and its air go on whichever side the teams are: the credits hang under
            // the clock, and FLIP LAYOUT puts the clock first.
            var rule = new Color(0.3f, 0.3f, 0.3f);
            if (Metrics.LineupProductionLeft < Metrics.LineupBlueLeft)
            {
                productionSection.style.paddingLeft = 6;
                productionSection.style.paddingRight = 10;
                productionSection.style.borderRightWidth = 1;
                productionSection.style.borderRightColor = rule;
            }
            else
            {
                productionSection.style.paddingLeft = 10;
                productionSection.style.borderLeftWidth = 1;
                productionSection.style.borderLeftColor = rule;
            }
            
            // Play-by-Play (title LEFT, name RIGHT)
            VisualElement pbpRow = new VisualElement();
            pbpRow.style.flexDirection = FlexDirection.Row;
            pbpRow.style.marginBottom = 2;
            pbpRow.style.justifyContent = Justify.SpaceBetween;
            
            Label pbpLabel = new Label("Play-by-Play");
            pbpLabel.style.fontSize = 7;
            pbpLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
            ScorebugFont.ApplyTo(pbpLabel, uiFont);
            pbpRow.Add(pbpLabel);
            
            Label pbpName = new Label(config.playByPlayName);
            pbpName.style.fontSize = 8;
            pbpName.style.color = Color.white;
            pbpName.style.marginLeft = 5;
            ScorebugFont.ApplyTo(pbpName, uiFont);
            pbpRow.Add(pbpName);
            
            productionSection.Add(pbpRow);
            
            // Color Commentator (title LEFT, name RIGHT)
            VisualElement colorRow = new VisualElement();
            colorRow.style.flexDirection = FlexDirection.Row;
            colorRow.style.marginBottom = 2;
            colorRow.style.justifyContent = Justify.SpaceBetween;
            
            Label colorLabel = new Label("Color");
            colorLabel.style.fontSize = 7;
            colorLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
            ScorebugFont.ApplyTo(colorLabel, uiFont);
            colorRow.Add(colorLabel);
            
            Label colorName = new Label(config.colorCommentatorName);
            colorName.style.fontSize = 8;
            colorName.style.color = Color.white;
            colorName.style.marginLeft = 5;
            ScorebugFont.ApplyTo(colorName, uiFont);
            colorRow.Add(colorName);
            
            productionSection.Add(colorRow);
            
            // Producer (title LEFT, name RIGHT)
            VisualElement producerRow = new VisualElement();
            producerRow.style.flexDirection = FlexDirection.Row;
            producerRow.style.justifyContent = Justify.SpaceBetween;
            
            Label producerLabel = new Label("Production");
            producerLabel.style.fontSize = 7;
            producerLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
            ScorebugFont.ApplyTo(producerLabel, uiFont);
            producerRow.Add(producerLabel);
            
            Label producerName = new Label(config.producerName);
            producerName.style.fontSize = 8;
            producerName.style.color = Color.white;
            producerName.style.marginLeft = 5;
            ScorebugFont.ApplyTo(producerName, uiFont);
            producerRow.Add(producerName);
            
            productionSection.Add(producerRow);
            
            mainRow.Add(productionSection);
            return mainRow;
        }

        /// <summary>
        /// The lineup for a scorebug too narrow to read three columns across - everything but the
        /// classic bar. The two teams go one above the other across the full width, each with its
        /// own coloured header, and the production credits sit on a single row underneath.
        ///
        /// Full-size type throughout. The wide layout squeezed into a 300px bug is the thing this
        /// exists to avoid: the point of a narrow style is a small scorebug, not a small popup.
        ///
        /// Every row is laid out at an explicit height, and those heights are the same constants
        /// ScorebugMetrics.StackedLineupHeight adds up, so the card is exactly as tall as what is
        /// in it. It used to be a 196px guess around content that came to about 122, which left
        /// the card both short of its own last row at small configured heights and carrying a band
        /// of empty dark grey at the bottom.
        /// </summary>
        private VisualElement BuildStackedLineup(List<LineupEntry> bluePlayers, List<LineupEntry> redPlayers,
            UnityEngine.Font uiFont)
        {
            var stack = new VisualElement();
            stack.style.position = Position.Absolute;
            stack.style.left = 0;
            stack.style.right = 0;
            stack.style.top = 5;
            stack.style.bottom = 5;
            stack.style.flexDirection = FlexDirection.Column;
            stack.style.justifyContent = Justify.SpaceAround;
            stack.style.paddingLeft = 8;
            stack.style.paddingRight = 8;

            stack.Add(StackedTeamBlock(config.blueTeamName, GetBlueTeamColor(), bluePlayers, uiFont));
            stack.Add(StackedTeamBlock(config.redTeamName, GetRedTeamColor(), redPlayers, uiFont));

            // One row, three credits, each a dimmed role over the name. Across the top of a
            // divider so it reads as a footer rather than a third team.
            var credits = new VisualElement();
            credits.style.flexDirection = FlexDirection.Row;
            credits.style.justifyContent = Justify.SpaceBetween;
            credits.style.marginTop = 4;
            credits.style.paddingTop = 4;
            credits.style.borderTopWidth = 1;
            credits.style.borderTopColor = new Color(0.3f, 0.3f, 0.3f);
            credits.style.height = ScorebugMetrics.StackedCreditsHeight - 4f;
            credits.style.flexShrink = 0;

            credits.Add(StackedCredit("PLAY-BY-PLAY", config.playByPlayName, uiFont, TextAnchor.MiddleLeft));
            credits.Add(StackedCredit("COLOR", config.colorCommentatorName, uiFont, TextAnchor.MiddleCenter));
            credits.Add(StackedCredit("PRODUCTION", config.producerName, uiFont, TextAnchor.MiddleRight));

            stack.Add(credits);
            return stack;
        }

        /// <summary>One team in the stacked lineup: a coloured header over the formation.</summary>
        private VisualElement StackedTeamBlock(string teamName, Color teamColor, List<LineupEntry> players,
            UnityEngine.Font uiFont)
        {
            var block = new VisualElement();
            block.style.flexDirection = FlexDirection.Column;
            block.style.height = ScorebugMetrics.StackedTeamBlockHeight;
            block.style.flexShrink = 0;

            var header = new Label(teamName);
            header.style.fontSize = 10;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = teamColor;
            header.style.unityTextAlign = TextAnchor.MiddleLeft;
            header.style.marginBottom = ScorebugMetrics.StackedRowGap;
            header.style.height = ScorebugMetrics.StackedRowHeight;
            header.style.flexShrink = 0;
            header.style.overflow = Overflow.Hidden;
            header.style.whiteSpace = WhiteSpace.NoWrap;
            header.style.textOverflow = TextOverflow.Ellipsis;
            ScorebugFont.ApplyTo(header, uiFont);
            block.Add(header);

            // Forwards on one row, then defence and the goalie together on the next: six names
            // over two rows rather than the wide layout's three, which is what the extra width
            // buys at the cost of the extra height.
            block.Add(StackedPlayerRow(players, uiFont, "LW", "C", "RW"));
            block.Add(StackedPlayerRow(players, uiFont, "LD", "RD", "G"));
            return block;
        }

        /// <summary>Three positions evenly spread across the full width of the popup.</summary>
        private VisualElement StackedPlayerRow(List<LineupEntry> players, UnityEngine.Font uiFont,
            params string[] positions)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = ScorebugMetrics.StackedRowGap;
            row.style.height = ScorebugMetrics.StackedRowHeight;
            row.style.flexShrink = 0;
            row.style.overflow = Overflow.Hidden;

            foreach (string position in positions)
            {
                LineupEntry player = players.FirstOrDefault(p => p.Position == position);

                // Each cell takes an equal share and clips rather than pushing its neighbours
                // along, so a long username cannot shove the goalie off the end of the row.
                var cell = new VisualElement();
                cell.style.flexGrow = 1;
                cell.style.flexShrink = 1;
                cell.style.flexBasis = 0;
                cell.style.flexDirection = FlexDirection.Row;
                cell.style.overflow = Overflow.Hidden;

                var tag = new Label(position);
                tag.style.fontSize = 8;
                tag.style.unityFontStyleAndWeight = FontStyle.Bold;
                tag.style.color = new Color(0.55f, 0.55f, 0.55f);
                tag.style.marginRight = 4;
                tag.style.flexShrink = 0;
                ScorebugFont.ApplyTo(tag, uiFont);
                cell.Add(tag);

                var name = new Label(player.HasName ? player.Name : "--");
                name.style.fontSize = 9;
                name.style.color = player.HasName ? Color.white : new Color(0.45f, 0.45f, 0.45f);
                name.style.overflow = Overflow.Hidden;
                // Trimmed with an ellipsis rather than wrapped: a wrapped name is a second line
                // the row has no height for, so it used to spill out through the bottom of the
                // card and over whatever the scorebug was sitting on.
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.textOverflow = TextOverflow.Ellipsis;
                name.style.flexShrink = 1;
                ScorebugFont.ApplyTo(name, uiFont);
                cell.Add(name);

                row.Add(cell);
            }

            return row;
        }

        /// <summary>One production credit in the stacked lineup: role above name.</summary>
        private VisualElement StackedCredit(string role, string name, UnityEngine.Font uiFont,
            TextAnchor align)
        {
            var cell = new VisualElement();
            cell.style.flexGrow = 1;
            cell.style.flexShrink = 1;
            cell.style.flexBasis = 0;
            cell.style.flexDirection = FlexDirection.Column;
            cell.style.overflow = Overflow.Hidden;

            var roleLabel = new Label(role);
            roleLabel.style.fontSize = 7;
            roleLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
            roleLabel.style.unityTextAlign = align;
            roleLabel.style.height = 9f;
            roleLabel.style.flexShrink = 0;
            roleLabel.style.whiteSpace = WhiteSpace.NoWrap;
            roleLabel.style.overflow = Overflow.Hidden;
            ScorebugFont.ApplyTo(roleLabel, uiFont);
            cell.Add(roleLabel);

            var nameLabel = new Label(string.IsNullOrEmpty(name) ? "--" : name);
            nameLabel.style.fontSize = 8;
            nameLabel.style.color = Color.white;
            nameLabel.style.unityTextAlign = align;
            nameLabel.style.overflow = Overflow.Hidden;
            nameLabel.style.height = 10f;
            nameLabel.style.flexShrink = 0;
            nameLabel.style.whiteSpace = WhiteSpace.NoWrap;
            nameLabel.style.textOverflow = TextOverflow.Ellipsis;
            ScorebugFont.ApplyTo(nameLabel, uiFont);
            cell.Add(nameLabel);

            return cell;
        }

        private void AddPlayerFormation(VisualElement container, List<LineupEntry> players, UnityEngine.Font uiFont)
        {
            // Group players by position
            var forwards = new Dictionary<string, LineupEntry>
            {
                { "LW", players.FirstOrDefault(p => p.Position == "LW") },
                { "C", players.FirstOrDefault(p => p.Position == "C") },
                { "RW", players.FirstOrDefault(p => p.Position == "RW") }
            };
            
            var defense = new Dictionary<string, LineupEntry>
            {
                { "LD", players.FirstOrDefault(p => p.Position == "LD") },
                { "RD", players.FirstOrDefault(p => p.Position == "RD") }
            };
            
            LineupEntry goalie = players.FirstOrDefault(p => p.Position == "G");
            
            // Forwards row (LW, C, RW)
            VisualElement forwardRow = new VisualElement();
            forwardRow.style.flexDirection = FlexDirection.Row;
            forwardRow.style.justifyContent = Justify.SpaceAround;
            forwardRow.style.marginBottom = 2;
            forwardRow.style.alignSelf = Align.Center;
            forwardRow.style.width = new StyleLength(new Length(80, LengthUnit.Percent));
            
            foreach (var kvp in forwards)
            {
                Label playerLabel = new Label(kvp.Value.HasName ? $"{kvp.Key}: {kvp.Value.Name}" : $"{kvp.Key}: --");
                playerLabel.style.fontSize = 7;
                playerLabel.style.color = kvp.Value.HasName ? Color.white : new Color(0.5f, 0.5f, 0.5f);
                ScorebugFont.ApplyTo(playerLabel, uiFont);
                forwardRow.Add(playerLabel);
            }
            container.Add(forwardRow);
            
            // Defense row (LD, RD)
            VisualElement defenseRow = new VisualElement();
            defenseRow.style.flexDirection = FlexDirection.Row;
            defenseRow.style.justifyContent = Justify.SpaceAround;
            defenseRow.style.marginBottom = 2;
            defenseRow.style.alignSelf = Align.Center;
            defenseRow.style.width = new StyleLength(new Length(60, LengthUnit.Percent));
            
            foreach (var kvp in defense)
            {
                Label playerLabel = new Label(kvp.Value.HasName ? $"{kvp.Key}: {kvp.Value.Name}" : $"{kvp.Key}: --");
                playerLabel.style.fontSize = 7;
                playerLabel.style.color = kvp.Value.HasName ? Color.white : new Color(0.5f, 0.5f, 0.5f);
                ScorebugFont.ApplyTo(playerLabel, uiFont);
                defenseRow.Add(playerLabel);
            }
            container.Add(defenseRow);
            
            // Goalie row
            VisualElement goalieRow = new VisualElement();
            goalieRow.style.flexDirection = FlexDirection.Row;
            goalieRow.style.justifyContent = Justify.SpaceAround;
            goalieRow.style.alignSelf = Align.Center;
            goalieRow.style.width = new StyleLength(new Length(40, LengthUnit.Percent));
            
            Label goalieLabel = new Label(goalie.HasName ? $"G: {goalie.Name}" : "G: --");
            goalieLabel.style.fontSize = 7;
            goalieLabel.style.color = goalie.HasName ? Color.white : new Color(0.5f, 0.5f, 0.5f);
            ScorebugFont.ApplyTo(goalieLabel, uiFont);
            goalieRow.Add(goalieLabel);
            container.Add(goalieRow);
        }
        
        /// <summary>
        /// The font the scorebug draws in: FONT under ADVANCED, or the game's own UI font when
        /// that is left at its default - see UI.ScorebugFont. Read per popup rather than cached
        /// on the scorebug, so a card shown after the setting changed is in the new font without
        /// waiting for a rebuild.
        /// </summary>
        private UnityEngine.Font GetUIFont()
        {
            return MemeText.Override(config)
                ?? ScorebugFont.Resolve(config != null ? config.scorebugFontName : null);
        }
    }
}
