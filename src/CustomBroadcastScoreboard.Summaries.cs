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
        // SCORING SUMMARY METHODS
        // ============================================
        
        private void ShowScoringSummary(GoalScored? lastGoal)
        {
            // Don't show goal summaries during shootouts. Said out loud, because a shootout flag
            // left standing suppresses this silently, and a silent suppression is indistinguishable
            // from the card being broken - which is exactly how it looked for a whole session.
            if (isShootoutActive)
            {
                DebugWarning("[CustomScoreboard] Scoring summary suppressed: a shootout is active");
                return;
            }
            
            if (config == null || !config.enablePopups)
            {
                DebugWarning("[CustomScoreboard] Config is null or popups disabled");
                return;
            }

            if (!lastGoal.HasValue)
            {
                DebugWarning("[CustomScoreboard] No goal to summarise");
                return;
            }
            
            DebugLog("[CustomScoreboard] Showing scoring summary");
            
            try
            {
                GoalScored goalMessage = lastGoal.Value;
                Player scorer = goalMessage.GoalPlayer;
                
                // The scorer can be missing (own goal with no credited player) or may have left since.
                if (scorer == null)
                {
                    DebugWarning("[CustomScoreboard] Could not find scorer player - summary not showing");
                    return;
                }
                
                var stats = GetPlayerStats(scorer);
                DebugLog($"[CustomScoreboard] Scorer: {scorer.Username} - Stats: {stats.goals}G {stats.assists}A {stats.points}P");
                
                // Try to get assist player(s) with stats
                string assistText = "Unassisted";
                List<string> assistNames = new List<string>();
                // Bare usernames as well: a narrow card has no room to carry each assister's
                // season line next to the scorer's, so it names them and leaves the numbers out.
                List<string> assistPlain = new List<string>();

                Player assistPlayerObj = goalMessage.AssistPlayer;
                if (assistPlayerObj != null)
                {
                    var assistStats = GetPlayerStats(assistPlayerObj);
                    assistNames.Add($"{assistPlayerObj.Username} ({assistStats.goals}G {assistStats.assists}A {assistStats.points}P)");
                    assistPlain.Add(assistPlayerObj.Username);
                }

                Player secondAssistPlayerObj = goalMessage.SecondAssistPlayer;
                if (secondAssistPlayerObj != null)
                {
                    var assistStats = GetPlayerStats(secondAssistPlayerObj);
                    assistNames.Add($"{secondAssistPlayerObj.Username} ({assistStats.goals}G {assistStats.assists}A {assistStats.points}P)");
                    assistPlain.Add(secondAssistPlayerObj.Username);
                }

                // Format assist text
                if (assistNames.Count == 2)
                {
                    assistText = $"Assists: {assistNames[0]}, {assistNames[1]}";
                }
                else if (assistNames.Count == 1)
                {
                    assistText = $"Assist: {assistNames[0]}";
                }

                string compactAssists = assistPlain.Count > 0
                    ? "A " + string.Join(", ", assistPlain.ToArray())
                    : "Unassisted";

                DrawScoringSummary(scorer.Username, stats.goals, stats.assists, stats.points,
                    assistText, compactAssists);
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing scoring summary: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Draws and slides the goal card from text alone.
        ///
        /// Split off from the message-reading half so it can be shown without a goal to read.
        /// The card is one of the things the panel sets a height and a slide direction for, and
        /// the TESTS button used to warn and do nothing until somebody had actually scored - so
        /// the one card you could not check was the one with the most to check.
        /// </summary>
        private void DrawScoringSummary(string scorerName, int goals, int assists, int points,
            string assistText, string compactAssists)
        {
            try
            {
                if (config == null || !config.enablePopups) return;

                // Anchored to scoreboardContainer so it follows scorebug position/scale.
                if (scoreboardContainer == null) return;

                bool compact = Metrics.CompactPopups;
                float cardHeight = Metrics.ScoringSummaryHeight(config.scoringSummaryHeight);

                VisualElement summaryPopup = new VisualElement();
                summaryPopup.style.position = Position.Absolute;
                summaryPopup.style.width = Metrics.CenteredPopupWidth;
                summaryPopup.style.height = cardHeight;
                summaryPopup.style.backgroundColor = new Color(0.15f, 0.15f, 0.15f, 0.95f);
                summaryPopup.style.flexDirection = compact ? FlexDirection.Column : FlexDirection.Row;
                summaryPopup.style.justifyContent = Justify.Center;
                summaryPopup.style.alignItems = compact ? Align.Stretch : Align.Center;
                summaryPopup.style.paddingLeft = 10;
                summaryPopup.style.paddingRight = 10;
                // The wide card's single line runs to about fifty characters with two assists,
                // which 780px carries and a 300px bug does not: centred in a row with nothing
                // clipping it, the ends of it painted out past both edges of the card. Clipped
                // here so no username can put text outside the box it belongs to.
                summaryPopup.style.overflow = Overflow.Hidden;
                summaryPopup.pickingMode = PickingMode.Ignore;

                Style.ShapePopup(summaryPopup, config, Metrics.CardExit);

                PopupSlide summarySlide = BuildPopupWell(summaryPopup, Metrics.CardExit,
                    Metrics.CenteredPopupWidth, cardHeight, Metrics.CardPopupTop,
                    Metrics.CenteredPopupLeft);
                VisualElement summaryWell = summarySlide.Well;

                UnityEngine.Font uiFont = GetUIFont();

                if (compact)
                {
                    // Two lines - who scored, then the numbers and who set it up - because one
                    // line small enough to fit a narrow bug is not a line anyone can read.
                    summaryPopup.Add(GoalCardLine("GOAL  " + scorerName,
                        10, FontStyle.Bold, Color.white, uiFont));
                    summaryPopup.Add(GoalCardLine(
                        $"{goals}G {assists}A {points}P  ·  {compactAssists}",
                        8, FontStyle.Normal, new Color(0.78f, 0.78f, 0.78f), uiFont));
                }
                else
                {
                    // Use white color for all text
                    Label goalLabel = new Label($"GOAL: {scorerName} ({goals}G {assists}A {points}P) - {assistText}");
                    goalLabel.style.fontSize = 10;
                    goalLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                    goalLabel.style.color = Color.white;
                    ScorebugFont.ApplyTo(goalLabel, uiFont);
                    summaryPopup.Add(goalLabel);
                }

                // Same contrast outline as the bar, against this card's own fill.
                ScorebugTextOutline.ApplyToTree(summaryPopup, config);

                // Insert at index 0 so the well renders behind the scorebug (slide-from-behind).
                InsertPopupWell(summaryWell);

                // Animate: slide down, hold, slide up and remove
                DOTween.Sequence()
                    .SetTarget(summaryPopup)
                    .Append(DOTween.To(summarySlide.Read, summarySlide.Write, summarySlide.Out, 0.5f))
                    .AppendInterval(5f)
                    .Append(DOTween.To(summarySlide.Read, summarySlide.Write, summarySlide.Rest, 0.5f))
                    .OnComplete(() => { if (summaryWell.parent != null) summaryWell.RemoveFromHierarchy(); })
                    .OnKill(() => { if (summaryWell.parent != null) summaryWell.RemoveFromHierarchy(); });
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing scoring summary: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// One line of the narrow goal card, at an explicit height so two of them add up to
        /// exactly what ScorebugMetrics.ScoringSummaryHeight reserved, and trimmed with an
        /// ellipsis rather than wrapped - a wrapped line is a third line the card has no room for.
        /// </summary>
        private Label GoalCardLine(string text, int fontSize, FontStyle weight, Color color,
            UnityEngine.Font uiFont)
        {
            var line = new Label(text);
            line.style.fontSize = fontSize;
            line.style.unityFontStyleAndWeight = weight;
            line.style.color = color;
            line.style.height = ScorebugMetrics.GoalCardLineHeight;
            line.style.flexShrink = 0;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.whiteSpace = WhiteSpace.NoWrap;
            line.style.overflow = Overflow.Hidden;
            line.style.textOverflow = TextOverflow.Ellipsis;
            ScorebugFont.ApplyTo(line, uiFont);
            return line;
        }

        // ============================================
        // PERIOD SUMMARY METHODS
        // ============================================

        private void ShowPeriodSummary(bool isEndOfGame = false)
        {
            if (config == null || !config.enablePopups)
            {
                DebugWarning("[CustomScoreboard] Config is null or popups disabled");
                return;
            }
            
            DebugLog($"[CustomScoreboard] Showing {(isEndOfGame ? "game" : "period")} summary");
            
            try
            {
                var players = GameAccess.Players;
                
                // Get stats for all players with shooting percentage
                var playerStats = new List<(Player player, int goals, int assists, int points, float shootPct)>();
                
                foreach (var player in players)
                {
                    var stats = GetPlayerStats(player);
                    // A stats mod's count when present, otherwise the game's own shots on goal.
                    int shots = GetPlayerShotsOnGoal(player);
                    
                    // Calculate shooting percentage (only if we have shot data)
                    float shootPct = 0f;
                    if (shots > 0)
                    {
                        shootPct = (stats.goals / (float)shots) * 100f;
                    }
                    // If we don't have shot data, shootPct stays 0 and won't be displayed
                    
                    playerStats.Add((player, stats.goals, stats.assists, stats.points, shootPct));
                }
                
                // Find top 3 in each category
                var pointLeaders = playerStats.OrderByDescending(p => p.points).ThenByDescending(p => p.goals).Take(3).ToList();
                var goalLeaders = playerStats.OrderByDescending(p => p.goals).ThenByDescending(p => p.points).Take(3).ToList();
                var assistLeaders = playerStats.OrderByDescending(p => p.assists).ThenByDescending(p => p.points).Take(3).ToList();
                
                // Anchored to scoreboardContainer.
                if (scoreboardContainer == null) return;

                if (periodSummaryPopup != null)
                {
                    DOTween.Kill(periodSummaryPopup);
                    if (periodSummaryWell != null && periodSummaryWell.parent != null)
                    {
                        periodSummaryWell.RemoveFromHierarchy();
                    }
                    else if (periodSummaryPopup.parent != null)
                    {
                        periodSummaryPopup.RemoveFromHierarchy();
                    }
                }

                // The goalie block is worked out before the card is built, not while it is being
                // filled, because the card has to be as tall as what it is going to hold. End of
                // game adds a second block under the leaders, and sizing the card from the
                // config's figure alone is what used to push that block out through the bottom of
                // its own box and leave it painting over the ice.
                List<string> goalieStats = new List<string>();
                if (isEndOfGame)
                {
                    foreach (var goalie in players.Where(p => p.Role == PlayerRole.Goalie))
                    {
                        float savePct = GetGoalieSavePercentage(goalie);
                        if (savePct > 0)
                        {
                            goalieStats.Add($"{goalie.Username} ({savePct:F3} SV%)");
                        }
                    }
                }
                bool withGoalies = goalieStats.Count > 0;

                float cardHeight = Metrics.PeriodSummaryHeight(config.periodSummaryHeight, withGoalies);

                periodSummaryPopup = new VisualElement();
                periodSummaryPopup.style.position = Position.Absolute;
                periodSummaryPopup.style.width = Metrics.CenteredPopupWidth;
                periodSummaryPopup.style.height = cardHeight;
                periodSummaryPopup.style.backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.95f);
                periodSummaryPopup.style.flexDirection = FlexDirection.Column;
                periodSummaryPopup.style.paddingTop = 4;
                periodSummaryPopup.style.paddingBottom = 4;
                periodSummaryPopup.style.paddingLeft = 8;
                periodSummaryPopup.style.paddingRight = 8;
                periodSummaryPopup.style.overflow = Overflow.Hidden;
                Style.ShapePopup(periodSummaryPopup, config, Metrics.CardExit);
                periodSummaryPopup.pickingMode = PickingMode.Ignore;

                PopupSlide periodSlide = BuildPopupWell(periodSummaryPopup, Metrics.CardExit,
                    Metrics.CenteredPopupWidth, cardHeight, Metrics.CardPopupTop,
                    Metrics.CenteredPopupLeft);
                periodSummaryWell = periodSlide.Well;
                
                UnityEngine.Font uiFont = GetUIFont();
                
                // Categories row (no title - just GOALS, ASSISTS, POINTS as headers)
                VisualElement categoriesRow = new VisualElement();
                categoriesRow.style.flexDirection = FlexDirection.Row;
                categoriesRow.style.justifyContent = Justify.SpaceAround;
                categoriesRow.style.width = new StyleLength(new Length(100, LengthUnit.Percent));
                categoriesRow.style.height = Metrics.LeaderBlockHeight;
                categoriesRow.style.flexShrink = 0;
                
                // Points leaders
                AddLeaderCategory(categoriesRow, "POINTS", pointLeaders.Select(p => $"{p.player.Username} ({p.points}P)").ToList(), uiFont);
                
                // Goals leaders
                AddLeaderCategory(categoriesRow, "GOALS", goalLeaders.Select(p => {
                    string shootPctStr = p.shootPct > 0 ? $" {p.shootPct:F0}%" : "";
                    return $"{p.player.Username} ({p.goals}G{shootPctStr})";
                }).ToList(), uiFont);
                
                // Assists leaders
                AddLeaderCategory(categoriesRow, "ASSISTS", assistLeaders.Select(p => $"{p.player.Username} ({p.assists}A)").ToList(), uiFont);
                
                periodSummaryPopup.Add(categoriesRow);
                
                // End of game: the goalies, in a block the card was already sized for.
                if (withGoalies)
                {
                    VisualElement goalieRow = new VisualElement();
                    goalieRow.style.flexDirection = FlexDirection.Row;
                    goalieRow.style.justifyContent = Justify.SpaceAround;
                    goalieRow.style.width = new StyleLength(new Length(100, LengthUnit.Percent));
                    goalieRow.style.marginTop = ScorebugMetrics.SummaryGoalieGap;
                    goalieRow.style.height = Metrics.LeaderBlockHeight;
                    goalieRow.style.flexShrink = 0;

                    AddLeaderCategory(goalieRow, "GOALIES", goalieStats, uiFont);
                    periodSummaryPopup.Add(goalieRow);
                }

                // Same contrast outline as the bar, against this card's own fill.
                ScorebugTextOutline.ApplyToTree(periodSummaryPopup, config);

                // Insert behind scorebug for slide-from-behind effect.
                InsertPopupWell(periodSummaryWell);

                // Animate: slide down, hold 10 seconds, slide up and remove
                DOTween.Sequence()
                    .SetTarget(periodSummaryPopup) // Set target for proper cleanup
                    .Append(DOTween.To(periodSlide.Read, periodSlide.Write, periodSlide.Out, 0.7f))
                    .AppendInterval(10f)
                    .Append(DOTween.To(periodSlide.Read, periodSlide.Write, periodSlide.Rest, 0.7f))
                    .OnComplete(() => {
                        if (periodSummaryPopup != null)
                        {
                            DOTween.Kill(periodSummaryPopup); // Ensure all animations are killed
                        }
                        // The well is what came out of the container, so the well is what goes
                        // back: removing the card alone would leave an empty clip box behind.
                        if (periodSummaryWell != null && periodSummaryWell.parent != null)
                        {
                            periodSummaryWell.RemoveFromHierarchy();
                        }
                    })
                    // Killed mid-slide - the mod disabled, the scene changed - the card still has
                    // to go, or it is left parked behind the bug for the next game to inherit.
                    .OnKill(() => {
                        if (periodSummaryWell != null && periodSummaryWell.parent != null)
                        {
                            periodSummaryWell.RemoveFromHierarchy();
                        }
                    });
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing period summary: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// One column of the period summary: a heading over the leaders in that category.
        ///
        /// Takes no more leaders than the card was sized for - three across classic's 780px bar,
        /// two on a narrow bug, where a third row of six-pixel type is more than the card can
        /// carry and less than anyone reads. Each name is trimmed with an ellipsis rather than
        /// wrapped: wrapping was what turned one long username into three lines and pushed the
        /// whole block out through the bottom of the card.
        /// </summary>
        private void AddLeaderCategory(VisualElement parent, string title, List<string> leaders, UnityEngine.Font uiFont)
        {
            VisualElement category = new VisualElement();
            category.style.flexDirection = FlexDirection.Column;
            category.style.alignItems = Align.Center;
            category.style.flexGrow = 1;
            category.style.flexBasis = 0;
            category.style.minWidth = 0;
            category.style.overflow = Overflow.Hidden;

            Label categoryTitle = new Label(title);
            categoryTitle.style.fontSize = 8;
            categoryTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            categoryTitle.style.color = new Color(0.7f, 0.7f, 0.7f);
            categoryTitle.style.marginBottom = 2;
            categoryTitle.style.height = ScorebugMetrics.SummaryCategoryTitleHeight - 2f;
            categoryTitle.style.flexShrink = 0;
            categoryTitle.style.whiteSpace = WhiteSpace.NoWrap;
            ScorebugFont.ApplyTo(categoryTitle, uiFont);
            category.Add(categoryTitle);

            int shown = 0;
            foreach (var leader in leaders)
            {
                if (shown >= Metrics.SummaryLeadersPerCategory) break;
                if (string.IsNullOrEmpty(leader) || leader.Contains("(0")) continue; // Skip empty or 0 stats

                Label leaderLabel = new Label(leader);
                leaderLabel.style.fontSize = 6;
                leaderLabel.style.color = Color.white;
                leaderLabel.style.width = new StyleLength(new Length(100, LengthUnit.Percent));
                leaderLabel.style.height = ScorebugMetrics.SummaryLeaderRowHeight;
                leaderLabel.style.flexShrink = 0;
                leaderLabel.style.whiteSpace = WhiteSpace.NoWrap;
                leaderLabel.style.overflow = Overflow.Hidden;
                leaderLabel.style.textOverflow = TextOverflow.Ellipsis;
                leaderLabel.style.unityTextAlign = TextAnchor.UpperCenter;
                ScorebugFont.ApplyTo(leaderLabel, uiFont);
                category.Add(leaderLabel);
                shown++;
            }

            parent.Add(category);
        }
    }
}
