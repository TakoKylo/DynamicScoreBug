using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using DG.Tweening;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Partial class containing game event handlers.
    /// Handles game phase changes, state updates, goals, and stats triggers.
    /// </summary>
    public partial class CustomBroadcastScoreboard
    {
        private void HandleGamePhaseChanged(GamePhase phase)
        {
            try
            {
                if (config != null && config.enableCustomScoreboard)
                {
                    HideOriginalScoreboard();
                    _originalScoreboardHidden = true;
                }

            string phaseName = phase.ToString().ToLowerInvariant();
            string previousPhaseName = previousPhase.ToString().ToLowerInvariant();
            bool isIntermissionPhase = phase == GamePhase.Intermission || phaseName.Contains("intermission") || phaseName.Contains("periodend");
            bool isGameOverPhase = phase == GamePhase.GameOver || phaseName.Contains("gameover") || phaseName.Contains("postgame") || phaseName.Contains("postmatch");
            bool isFaceOffPhase = phase == GamePhase.FaceOff || phaseName.Contains("faceoff") || phaseName.Contains("face-off");
            bool isPlayPhase = phase == GamePhase.Play || phaseName == "play" || phaseName.Contains("ingame");
            bool wasWarmupOrIntermission = previousPhase == GamePhase.Warmup ||
                                           previousPhase == GamePhase.Intermission ||
                                           previousPhaseName.Contains("warmup") ||
                                           previousPhaseName.Contains("intermission") ||
                                           previousPhaseName.Contains("periodend");

            previousPhase = currentPhase;
            currentPhase = phase;
            
            // IMMEDIATELY update phase display for responsive UI
            UpdatePhaseDisplay();
            
            // Hide shootout popup when period ends or game ends
            if (isIntermissionPhase || isGameOverPhase)
            {
                if (isShootoutActive)
                {
                    DebugLog("[CustomScoreboard] Period ended - ending shootout");
                    isShootoutActive = false;
                    shootoutLabelOverride = false;
                }
            }
            
            if (phase == GamePhase.Warmup)
            {
                DebugLog("Warmup phase started");
                
                // Hide win animation when warmup starts (new game)
                HideWinAnimation();
                
                // Show scoreboard in warmup if custom scoreboard is enabled
                isInMainMenu = false;
                if (config != null && config.enableCustomScoreboard)
                {
                    TurnOn();
                }
                // Reset shot counters and stats at start of warmup
                blueTeamShots = 0;
                redTeamShots = 0;
                blueSaves = 0;
                redSaves = 0;
                SetBlueShots(0);
                SetRedShots(0);
                lastBlueScore = 0;
                lastRedScore = 0;
                playerShots.Clear();
                cachedPlayerStats.Clear();
                nativeGoalieStats.Clear();
                
                // Clear Stats mod dictionaries for new game
                lock (playerHits)
                {
                    playerHits.Clear();
                    playerPasses.Clear();
                    playerTakeaways.Clear();
                    playerTurnovers.Clear();
                    playerBlocks.Clear();
                    goalieSaveStats.Clear();
                    playerSOG.Clear();
                    playerStickSaves.Clear();
                    playerBodySaves.Clear();
                    playerPlusMinus.Clear();
                    playerPuckBattleWins.Clear();
                    playerPuckBattleLosses.Clear();
                    playerTimeOnIce.Clear();
                }
                
                // Reset win animation flag so summary shows in next game
                hasShownWinAnimation = false;
                
                DebugLog("[CustomScoreboard] Reset all stats on warmup");
            }
            else if (phase == GamePhase.None)
            {
                // None phase means we're not in a game - might be main menu
                if (isInMainMenu)
                {
                    TurnOff();
                }
            }
            else if (isIntermissionPhase)
            {
                // Period just ended - show period summary after a delay
                DOTween.Sequence()
                    .SetTarget(this)
                    .AppendInterval(3f) // Wait 3 seconds after period ends
                    .OnComplete(() => ShowPeriodSummary(false)); // false = not end of game
            }
            else if (isGameOverPhase)
            {
                DebugLog($"[CustomScoreboard] GameOver phase - hasShownWinAnimation: {hasShownWinAnimation}, isShootoutActive: {isShootoutActive}");
                
                // CRITICAL: Update Stats mod data IMMEDIATELY before dictionaries are cleared
                UpdateStatsFromStatsMod();
                UpdateStatsFromToastersRink();
                DebugLog("*** CRITICAL: Stats captured at GameOver phase start ***");
                
                // Priority: Shootout win > Shutout > Regular win
                // Only show one win animation
                if (hasShownWinAnimation)
                {
                    DebugLog("[CustomScoreboard] Win animation already shown, skipping duplicate");
                    return;
                }
                
                // Determine winner and if shutout occurred
                PlayerTeam? winner = null;
                bool isShutout = false;
                
                if (lastBlueScore > lastRedScore)
                {
                    winner = PlayerTeam.Blue;
                    // Shutout only counts if game ended in regulation AND opponent has 0 goals
                    isShutout = (lastRedScore == 0 && !IsOvertimeNow());
                }
                else if (lastRedScore > lastBlueScore)
                {
                    winner = PlayerTeam.Red;
                    // Shutout only counts if game ended in regulation AND opponent has 0 goals
                    isShutout = (lastBlueScore == 0 && !IsOvertimeNow());
                }
                
                // Show win animation if there's a winner
                if (winner.HasValue)
                {
                    hasShownWinAnimation = true;

                    DOTween.Sequence()
                        .SetTarget(this)
                        .AppendInterval(1f)
                        .OnComplete(() => {
                            // Priority 1: Shootout win (highest priority)
                            if (isShootoutActive)
                            {
                                isShootoutActive = false;
                                ShowShootoutWinAnimation(winner.Value);
                                DebugLog($"[CustomScoreboard] Showing SHOOTOUT win for {winner.Value}");
                            }
                            // Priority 2: Shutout win
                            else if (isShutout)
                            {
                                ShowWinAnimation(winner.Value, true);
                                DebugLog($"[CustomScoreboard] Showing SHUTOUT win for {winner.Value}");
                            }
                            // Priority 3: Regular win
                            else
                            {
                                ShowWinAnimation(winner.Value, false);
                                DebugLog($"[CustomScoreboard] Showing REGULAR win for {winner.Value}");
                            }
                            
                            // Make sure the shot totals are current before showing the summary
                            UpdateTeamShotsFromPlayerSOG();
                            
                            // Update Stats mod data IMMEDIATELY before it gets cleared
                            UpdateStatsFromStatsMod();
                            UpdateStatsFromToastersRink();
                            DebugLog("[CustomScoreboard] Updated Stats mod data before game end");
                            
                            DebugLog("[CustomScoreboard] About to call ShowEndOfGameSummary");

                            // Show end-of-game summary immediately
                            ShowEndOfGameSummary();

                            // Reset shots after showing summary
                            blueTeamShots = 0;
                            redTeamShots = 0;
                            SetBlueShots(0);
                            SetRedShots(0);
                            DebugLog("[CustomScoreboard] Reset shot counters on game end");
                        });
                }
            }
            else if ((isFaceOffPhase || isPlayPhase) && wasWarmupOrIntermission)
            {
                // Period is starting
                isInMainMenu = false;
                TurnOn();
                
                if (currentPeriod == 1)
                {
                    // Clear player stats at start of game (period 1)
                    playerGoals.Clear();
                    playerShots.Clear();
                    cachedPlayerStats.Clear();
                    hasShownWinAnimation = false; // Reset win animation flag for new game
                    DebugLog("[CustomScoreboard] Cleared player stats for new game");
                    
                    // Show player lineup for period 1
                    ShowPlayerLineup();
                }
                else if (currentPeriod >= 2)
                {
                    // Show save percentages for periods 2, 3, and OT
                    ShowSavePercentages();
                }
            }
            else
            {
                // Any other phase means we're in a game
                isInMainMenu = false;
                TurnOn();
            }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in HandleGamePhaseChanged: {ex.Message}");
            }
        }

        private void OnGameStateChanged(GameStateChanged message)
        {
            HandleGameState(message.NewGameState, false);
        }

        /// <summary>
        /// Applies a game state to the scorebug. <paramref name="isSync"/> marks a catch-up read
        /// of the current state (joining mid-game, UI rebuild) rather than a live change, so a
        /// score that is already on the board is not mistaken for a goal that was just scored.
        /// </summary>
        private void HandleGameState(GameState gameState, bool isSync)
        {
            try
            {
            if (config != null && config.enableCustomScoreboard)
            {
                HideOriginalScoreboard();
                _originalScoreboardHidden = true;
            }

            if (isSync)
            {
                lastBlueScore = gameState.BlueScore;
                lastRedScore = gameState.RedScore;
            }

            int previousBlueScore = lastBlueScore;
            int previousRedScore = lastRedScore;
            
            // Check if ShootoutUI exists and is active (PoncePuck.Shootout mod integration)
            try
            {
                System.Type shootoutUIType = null;
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    shootoutUIType = assembly.GetType("PoncePuck.Shootout.ShootoutUI");
                    if (shootoutUIType != null) break;
                }
                
                if (shootoutUIType != null)
                {
                    var shootoutUI = FindAnyObjectByType(shootoutUIType);
                    if (shootoutUI != null)
                    {
                        var activeField = shootoutUI.GetType().GetField("isShootoutActive", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                        if (activeField != null)
                        {
                            bool shootoutActive = (bool)activeField.GetValue(shootoutUI);
                            
                            if (shootoutActive && !isShootoutActive)
                            {
                                DebugLog("[CustomScoreboard] Shootout started - changing period label to SHOOTOUT");
                                isShootoutActive = true;
                                shootoutLabelOverride = true;
                                if (periodLabel != null)
                                {
                                    periodLabel.text = "SHOOTOUT";
                                }
                            }
                            else if (!shootoutActive && isShootoutActive)
                            {
                                DebugLog("[CustomScoreboard] Shootout ended");
                                isShootoutActive = false;
                                shootoutLabelOverride = false;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error checking ShootoutUI: {ex.Message}");
            }
            
            SetTime(gameState.Tick);

            // The game only publishes whole GameStates, so phase changes are detected here.
            if (gameState.Phase != currentPhase)
            {
                HandleGamePhaseChanged(gameState.Phase);
            }

            // Update the game state values
            currentPeriod = gameState.Period;
            currentIsOvertime = gameState.IsOvertime;
            
            // Check if score went to 0-0 (new game starting mid-game)
            bool scoresWereNonZero = (lastBlueScore > 0 || lastRedScore > 0);
            bool scoresNowZero = (gameState.BlueScore == 0 && gameState.RedScore == 0);
            if (scoresWereNonZero && scoresNowZero && gameState.Period == 1)
            {
                // New game starting mid-game - reset all stats
                blueTeamShots = 0;
                redTeamShots = 0;
                blueSaves = 0;
                redSaves = 0;
                SetBlueShots(0);
                SetRedShots(0);
                playerShots.Clear();
                cachedPlayerStats.Clear();
                nativeGoalieStats.Clear();
                DebugLog("[CustomScoreboard] New game detected (0-0 score, period 1) - reset all stats");
            }
            
            // Set period AFTER checking phase, so warmup can override
            if (gameState.Phase == GamePhase.Warmup)
            {
                currentPhase = GamePhase.Warmup;
                if (periodLabel != null && !shootoutLabelOverride)
                {
                    periodLabel.text = "WARM-UP";
                }
            }
            else if (gameState.Phase == GamePhase.Play)
            {
                // Only update to Play if not in shootout
                if (!isShootoutActive)
                {
                    currentPhase = GamePhase.Play;
                }
                SetPeriod(gameState.Period);
            }
            else
            {
                // Update phase for other states
                if (!shootoutLabelOverride)
                {
                    currentPhase = gameState.Phase;
                }
                SetPeriod(gameState.Period);
            }
            
            SetBlueScore(gameState.BlueScore);
            SetRedScore(gameState.RedScore);
            
            // Show scoreboard if we're in a game phase and custom scoreboard is enabled
            if (config != null && config.enableCustomScoreboard && 
                !isInMainMenu && gameState.Phase != GamePhase.None)
            {
                TurnOn();
                DebugLog($"[CustomScoreboard] Showing scoreboard for phase: {gameState.Phase}");
            }

            if (gameState.BlueScore > lastBlueScore)
            {
                TriggerGoalFallbackFromGameState(PlayerTeam.Blue, gameState.BlueScore, previousBlueScore);
            }
            if (gameState.RedScore > lastRedScore)
            {
                TriggerGoalFallbackFromGameState(PlayerTeam.Red, gameState.RedScore, previousRedScore);
            }

            lastBlueScore = gameState.BlueScore;
            lastRedScore = gameState.RedScore;

            // Recompute team shot totals from the per-player shots on goal.
            UpdateTeamShotsFromPlayerSOG();
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in HandleGameState: {ex.Message}");
            }
        }

        // The score went up. Normally the GoalScored event drives the goal animation, but the
        // score (a replicated variable) and the event (an RPC) are not ordered relative to each
        // other, so give the event a moment to arrive and only animate from here if it never does.
        private void TriggerGoalFallbackFromGameState(PlayerTeam team, int newScore, int oldScore)
        {
            try
            {
                if (newScore <= oldScore)
                {
                    return;
                }

                if (Time.time - _lastGoalAnimationTriggerTime < 0.8f)
                {
                    return;
                }

                float detectedAt = Time.time;

                DOTween.Sequence()
                    .SetTarget(this)
                    .AppendInterval(0.5f)
                    .OnComplete(() =>
                    {
                        try
                        {
                            // GoalScored arrived in the meantime and has handled this goal.
                            if (_lastGoalAnimationTriggerTime >= detectedAt - 0.8f)
                            {
                                return;
                            }

                            _lastGoalAnimationTriggerTime = Time.time;

                            string unitLabel = GetSpeedUnitLabel();

                            DebugLog($"[CustomScoreboard] Fallback goal trigger from GameState for {team}");

                            if (isShootoutActive)
                            {
                                ShowShotSpeedPopup(0f, team, unitLabel);
                                return;
                            }

                            ShowGoalAnimation(team, () =>
                            {
                                ShowShotSpeedPopup(0f, team, unitLabel);
                            }, false);
                        }
                        catch (Exception ex)
                        {
                            DebugWarning($"[CustomScoreboard] Error in fallback goal trigger: {ex.Message}");
                        }
                    });
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in fallback goal trigger: {ex.Message}");
            }
        }
        
        // Force a sync from the game's replicated GameState (important when joining mid-game
        // or after the scorebug has been rebuilt).
        private void PollGameState()
        {
            try
            {
                if (!GameAccess.IsPlaying) return;
                HandleGameState(GameAccess.GameState, true);
            }
            catch (Exception e)
            {
                DebugWarning($"[CustomScoreboard] PollGameState error: {e.Message}");
            }
        }

        private void OnGoalScored(GoalScored message)
        {
            try
            {
                PlayerTeam team = message.ByTeam;
                DebugLog($"[CustomScoreboard] GoalScored fired for {team}");

                _lastGoalAnimationTriggerTime = Time.time;

                // Store the scoring team so the shot speed chat message handler knows which team to credit
                _pendingShotSpeedTeam = team;

                // Prevent multiple animations from playing at once
                if (isAnimationPlaying)
                {
                    DebugLog("[CustomScoreboard] Animation already in progress - skipping this goal animation");
                    return;
                }

                // Cache the last goal for /summaryS command
                lastGoalMessage = message;
                DebugLog($"[CustomScoreboard] Cached lastGoalMessage for team {team}");

                // Track player goals for HAT TRICK detection
                bool isHatTrick = false;
                Player goalPlayer = message.GoalPlayer;
                if (goalPlayer != null)
                {
                    ulong goalPlayerClientId = goalPlayer.OwnerClientId;
                    if (!playerGoals.ContainsKey(goalPlayerClientId))
                        playerGoals[goalPlayerClientId] = 0;
                    playerGoals[goalPlayerClientId]++;

                    if (playerGoals[goalPlayerClientId] == 3)
                    {
                        isHatTrick = true;
                        DebugLog($"[CustomScoreboard] HAT TRICK! Player {goalPlayer.Username} has scored 3 goals!");
                    }
                }

                // During shootouts, skip goal animation (shot speed popup comes from chat message handler)
                if (isShootoutActive)
                {
                    DebugLog($"[CustomScoreboard] Shootout goal scored by {team}");
                    return;
                }

                bool isOvertime = IsOvertimeNow();

                ShowGoalAnimation(team, () => {
                    if (isOvertime)
                    {
                        ShowOTWinAnimation(team, () => {
                            ShowScoringSummary(lastGoalMessage);
                        });
                    }
                    else
                    {
                        // Shot speed popup is shown by OnShotSpeedChatMessage when the server
                        // sends "Goal scored! X KPH from the stick." via UIAnnouncements.
                        // Fall back to a no-speed popup after 3s if the announcement never arrives.
                        DOTween.Sequence()
                            .SetTarget(this)
                            .AppendInterval(3f)
                            .OnComplete(() => {
                                // Only show fallback if shot speed popup hasn't already been shown
                                // (OnShotSpeedChatMessage clears _pendingShotSpeedTeam when it fires)
                                if (_pendingShotSpeedTeam.HasValue)
                                {
                                    string unitLabel = GetSpeedUnitLabel();
                                    ShowShotSpeedPopup(0f, team, unitLabel);
                                    _pendingShotSpeedTeam = null;
                                }
                            });

                        DOTween.Sequence()
                            .SetTarget(this)
                            .AppendInterval(15f)
                            .OnComplete(() => ShowScoringSummary(lastGoalMessage));
                    }
                }, isHatTrick);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Scoreboard] Error in OnGoalScored: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Called when the server sends the goal speed chat message.
        /// 310 format: "Goal scored! &lt;b&gt;&lt;united&gt;X&lt;/united&gt; &amp;units&lt;/b&gt; across the line, &lt;b&gt;&lt;united&gt;Y&lt;/united&gt; &amp;units&lt;/b&gt; from the stick."
        /// The numeric value is in game units (m/s) and must be converted to the player's preferred unit.
        /// </summary>
        public void OnShotSpeedChatMessage(string chatMessage)
        {
            try
            {
                // Grab the LAST <united>...</united> before "from the stick".
                // The format puts "</b> " (and possibly other rich-text tags) between the value and the phrase,
                // so we can't restrict to [^<]* — match any chars non-greedily up to "from the stick".
                var match = System.Text.RegularExpressions.Regex.Match(
                    chatMessage,
                    @"<united>(\d+(?:\.\d+)?)</united>(?:(?!<united>).)*?from the stick",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

                if (!match.Success)
                {
                    DebugLog($"[CustomScoreboard] OnShotSpeedChatMessage: no speed match in: {chatMessage}");
                    return;
                }

                if (!float.TryParse(match.Groups[1].Value,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out float rawMs) || rawMs <= 0f)
                    return;

                // GameUnitsToMetric multiplies by 3.6, GameUnitsToImperial by 2.2369363.
                bool useMetric = SettingsManager.Units == Units.Metric;
                float speed = useMetric ? rawMs * 3.6f : rawMs * 2.2369363f;
                string unitLabel = useMetric ? "KPH" : "MPH";

                PlayerTeam team = _pendingShotSpeedTeam ?? PlayerTeam.Blue;
                _pendingShotSpeedTeam = null;

                if (team == PlayerTeam.Blue) lastBlueShotSpeed = speed;
                else lastRedShotSpeed = speed;

                DebugLog($"[CustomScoreboard] Shot speed: {rawMs:F2} m/s → {speed:F0} {unitLabel} for {team}");
                ShowShotSpeedPopup(speed, team, unitLabel);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Scoreboard] Error in OnShotSpeedChatMessage: {ex.Message}");
            }
        }

        // Live team-total producer: sums each current player's shots on goal. The game now
        // tracks shots natively (Player.ShotsOnGoal); a stats mod's figure is preferred when one
        // is present for that player - playerSOG (by SteamId, from the Stats-mod reflection in
        // UpdateStatsFromStatsMod), then playerShots (by clientId, from BATCHSOG) - so servers
        // running their own shot rules still show their numbers.
        // Returns true when the totals were refreshed.
        private bool UpdateTeamShotsFromPlayerSOG()
        {
            try
            {
                var players = GameAccess.Players;
                if (players.Count == 0) return false;

                int blue = 0, red = 0;

                // playerHits is the shared monitor guarding playerSOG against the log-monitor thread.
                lock (playerHits)
                {
                    foreach (var player in players)
                    {
                        if (player == null) continue;

                        int shots = GetPlayerShotsOnGoalUnlocked(player);

                        if (player.Team == PlayerTeam.Blue) blue += shots;
                        else if (player.Team == PlayerTeam.Red) red += shots;
                    }
                }

                // Direct assignment (NOT a max ratchet) so totals self-heal on roster changes,
                // and only touch the label when the value actually changed (avoids log spam).
                if (blue != blueTeamShots) { blueTeamShots = blue; SetBlueShots(blue); }
                if (red != redTeamShots) { redTeamShots = red; SetRedShots(red); }
                return true;
            }
            catch (System.Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in UpdateTeamShotsFromPlayerSOG: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// One player's shots on goal: a stats mod's count when it has one, otherwise the game's
        /// own. The caller must hold the playerHits lock.
        /// </summary>
        private int GetPlayerShotsOnGoalUnlocked(Player player)
        {
            string steamId = player.SteamId;
            if (!string.IsNullOrEmpty(steamId) && playerSOG.TryGetValue(steamId, out int sogValue)) return sogValue;
            if (playerShots.TryGetValue(player.OwnerClientId, out int shotsValue)) return shotsValue;
            return player.ShotsOnGoal;
        }

        private int GetPlayerShotsOnGoal(Player player)
        {
            if (player == null) return 0;
            lock (playerHits)
            {
                return GetPlayerShotsOnGoalUnlocked(player);
            }
        }

        // The native per-player shot statistics changed: refresh the totals straight away
        // instead of waiting for the next clock tick.
        private void OnPlayerShotsOnGoalChanged(PlayerShotsOnGoalChanged message)
        {
            UpdateTeamShotsFromPlayerSOG();
            CachePlayerStats(message.Player);
        }

        private void OnPlayerSavesChanged(PlayerSavesChanged message)
        {
            CachePlayerStats(message.Player);
        }

        private void OnPlayerGoalsAgainstChanged(PlayerGoalsAgainstChanged message)
        {
            CachePlayerStats(message.Player);
        }

        // Last chance to remember a player's line before they leave, so they still appear in
        // the end-of-game summary.
        private void OnPlayerDespawned(PlayerDespawned message)
        {
            CachePlayerStats(message.Player);
        }

        /// <summary>True once the game has gone past regulation.</summary>
        private bool IsOvertimeNow()
        {
            return currentIsOvertime || currentPeriod > GetRegulationPeriods();
        }

        /// <summary>How many periods regulation has on this server (3 unless the game mode says otherwise).</summary>
        private static int GetRegulationPeriods()
        {
            try
            {
                int maxPeriods = GlobalStateManager.GameModeClientConfig.MaxPeriods;
                return maxPeriods > 0 ? maxPeriods : 3;
            }
            catch
            {
                return 3;
            }
        }
    }
}
