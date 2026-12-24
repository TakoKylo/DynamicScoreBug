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

                // Nothing can be in a shootout during warm-up, and a shootout flag left standing
                // is expensive: it silently suppresses the goal animation and the scoring summary
                // for the rest of the session. It used to clear only at an intermission or at
                // game over, so a flag raised in warm-up - which the old START SHOOTOUT test
                // button did - never cleared at all.
                if (isShootoutActive || shootoutLabelOverride)
                {
                    DebugLog("[CustomScoreboard] Warmup - clearing a stale shootout flag");
                    isShootoutActive = false;
                    shootoutLabelOverride = false;
                }
                
                // Hide win animation when warmup starts (new game)
                HideWinAnimation();
                
                // Show scoreboard in warmup if custom scoreboard is enabled
                isInMainMenu = false;
                if (config != null && config.enableCustomScoreboard)
                {
                    TurnOn();
                }
                // Reset shot counters and stats at start of warmup
                ResetShotTotals();
                lastBlueScore = 0;
                lastRedScore = 0;
                // Zeroed from here rather than read off a state, so the next state the scorebug
                // sees is a baseline again: if the server has not reset yet, its score is where
                // this game stands and not a goal that was just scored.
                _gameStateSynced = false;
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
                            ResetShotTotals();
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
            // Only while it has not been done since the last time the native bug came back.
            // Hiding is a style write on a view found through the scene, and this method runs on
            // every replicated state: re-asserting a style that is already set, once a second for
            // a whole match, bought nothing. Every route that puts the native bug back - leaving
            // a server, a UI rebuild, the custom bug being switched off - clears the flag, and
            // the ShouldBeVisible patch keeps the game itself from showing it in between.
            if (config != null && config.enableCustomScoreboard && !_originalScoreboardHidden)
            {
                HideOriginalScoreboard();
                _originalScoreboardHidden = true;
            }

            // A catch-up read, or the first state of a game: either way the score on it is where
            // this game already stood and not something that just happened, so it is adopted
            // without being compared. Joining a game 2-1 used to reach the goal fallback below as
            // "0-0 just became 2-1" and play an animation for goals scored before the player
            // connected; so did any live state that arrived before the catch-up poll did.
            if (isSync || !_gameStateSynced)
            {
                lastBlueScore = gameState.BlueScore;
                lastRedScore = gameState.RedScore;
            }
            _gameStateSynced = true;

            int previousBlueScore = lastBlueScore;
            int previousRedScore = lastRedScore;
            
            // Is the PoncePuck.Shootout mod running a shootout? Resolved through the cache below
            // rather than by scanning for the type here: this method runs on every replicated
            // game state, which is at least once a second for a whole match.
            PollShootoutMod();
            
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
                // New game starting mid-game - reset all stats.
                //
                // This is the fallback for a new game the phase change was never seen for: the
                // period-1 block in Event_OnGamePhaseChanged does the same job when the server
                // announces the transition, and the warmup block does it before that. Reaching
                // here means neither fired, so this has to clear everything they would have -
                // it used to stop after the three below and leave three kinds of stale state:
                //
                //  - playerGoals, which is the hat-trick count, so a player who scored twice last
                //    game needed one goal in this one to set off HAT TRICK;
                //  - the Stats-mod dictionaries, whose keep-higher ratchet then froze per-player
                //    SOG at last game's figures and snapped the live team totals back to them
                //    (the same failure ResetStatsOnCommand documents);
                //  - hasShownWinAnimation, which is latched by the previous game's win banner and
                //    suppresses this game's if nothing lowers it.
                ResetShotTotals();
                playerShots.Clear();
                playerGoals.Clear();
                cachedPlayerStats.Clear();
                nativeGoalieStats.Clear();
                hasShownWinAnimation = false;

                // playerHits is the shared monitor for all of these, as it is at the other two
                // reset sites.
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

                // The panel has a size by now, which is what turning a pre-v8 config's anchor and
                // offset into a real position needs. Does nothing once that has happened, and
                // nothing at all for a config that already holds a position.
                EnsureAbsolutePosition(config);

                // Only when it changes. This runs on every state poll, so logging it
                // unconditionally wrote the same line once a second for the whole match and
                // buried everything else in the log that a debug session was opened to read.
                if (gameState.Phase != _loggedPhase)
                {
                    _loggedPhase = gameState.Phase;
                    DebugLog($"[CustomScoreboard] Showing scoreboard for phase: {gameState.Phase}");
                }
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
        
        // ---- PoncePuck.Shootout integration, resolved once rather than per game state ----
        //
        // HandleGameState runs on every replicated GameState, which during a match is at least
        // once a second and on a busy server a good deal more often. It used to answer "is the
        // Shootout mod running a shootout?" from scratch each time: an AppDomain.GetAssemblies()
        // sweep looking the type up in every loaded assembly, then FindAnyObjectByType - a scan
        // over every object in the scene - then a GetField by name on the result. All three are
        // expensive, all three return the same answer for the whole session, and together they
        // were the scorebug's largest per-frame cost by a wide margin: a hitch once a second on
        // a machine that has anything else to do.
        //
        // Now the type and the field are resolved once and kept, and the instance is kept until
        // Unity reports it destroyed (a destroyed object compares equal to null, so the next look
        // finds it again). Nothing here is ever given up on permanently: a mod can load after
        // this one does, and a shootout can start long after the player joined, so "not there"
        // only ever means "look again in ShootoutScanInterval" - the expensive part is that the
        // looking used to happen on every single game state, not that it happens at all.
        private static System.Type _shootoutUIType;
        private static System.Reflection.FieldInfo _shootoutActiveField;

        /// <summary>
        /// The AppDomain sweep is the one thing that really is once per process: it exists only
        /// to cover the assembly being renamed, and an assembly does not rename itself mid-game.
        /// The by-name lookup above it is cheap and is retried for as long as it comes back null.
        /// </summary>
        private static bool _shootoutAssembliesSwept;

        private UnityEngine.Object _shootoutUI;
        private float _nextShootoutScan;

        /// <summary>How long to wait before looking for a Shootout mod that was not there.</summary>
        private const float ShootoutScanInterval = 5f;

        private void PollShootoutMod()
        {
            try
            {
                // An instance in hand is polled on every state - that is one field read, and it
                // is the answer the scorebug actually wants. Everything else waits for the timer.
                if (_shootoutUI == null)
                {
                    if (Time.unscaledTime < _nextShootoutScan) return;
                    _nextShootoutScan = Time.unscaledTime + ShootoutScanInterval;
                }

                if (_shootoutUIType == null)
                {
                    _shootoutUIType = System.Type.GetType("PoncePuck.Shootout.ShootoutUI, PoncePuck.Shootout");

                    if (_shootoutUIType == null && !_shootoutAssembliesSwept)
                    {
                        _shootoutAssembliesSwept = true;
                        foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                        {
                            _shootoutUIType = assembly.GetType("PoncePuck.Shootout.ShootoutUI");
                            if (_shootoutUIType != null) break;
                        }
                    }
                }

                if (_shootoutUIType == null) return; // mod not loaded; try again next interval

                if (_shootoutActiveField == null)
                {
                    _shootoutActiveField = _shootoutUIType.GetField("isShootoutActive",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.Public);
                    if (_shootoutActiveField == null) return; // shape changed; nothing to read
                }

                if (_shootoutUI == null)
                {
                    _shootoutUI = FindAnyObjectByType(_shootoutUIType);
                    if (_shootoutUI == null) return;
                }

                bool shootoutActive = (bool)_shootoutActiveField.GetValue(_shootoutUI);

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
            catch (Exception ex)
            {
                // A shape change in the other mod must not cost a reflection failure per state.
                _shootoutUI = null;
                _nextShootoutScan = Time.unscaledTime + ShootoutScanInterval;
                DebugWarning($"[CustomScoreboard] Error checking ShootoutUI: {ex.Message}");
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

        // Live team-total producer: sums what each player on the roster has done for the team
        // they are on, plus the shots banked from everyone who is no longer counted for it. The
        // game now tracks shots natively (Player.ShotsOnGoal); a stats mod's figure is preferred
        // when one is present for that player - playerSOG (by SteamId, from the Stats-mod
        // reflection in UpdateStatsFromStatsMod), then playerShots (by clientId, from BATCHSOG) -
        // so servers running their own shot rules still show their numbers.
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
                    BankShotsOfDepartedPlayersUnlocked(players);

                    foreach (var player in players)
                    {
                        if (player == null) continue;

                        int shots = GetPlayerShotsOnGoalUnlocked(player);
                        string steamId = player.SteamId;

                        // Nothing to track them by, so there is nothing to bank later either:
                        // count the raw figure, which is what the totals always used to do.
                        if (string.IsNullOrEmpty(steamId))
                        {
                            if (player.Team == PlayerTeam.Blue) blue += shots;
                            else if (player.Team == PlayerTeam.Red) red += shots;
                            continue;
                        }

                        ShotTally tally;
                        if (shotTallies.TryGetValue(steamId, out tally))
                        {
                            if (tally.Team != player.Team)
                            {
                                // Off to another team, or to spectate. What they did for the
                                // team they were on stays with it, and the team they are going
                                // to starts counting them from here - the game does not restart
                                // the figure at a team change, so without a new baseline the
                                // same shots would land on both teams.
                                BankUnlocked(tally.Team, tally.ForTeam);
                                tally.Team = player.Team;
                                tally.Baseline = shots;
                            }

                            // Below their own baseline means the game has started the count
                            // again underneath us. Follow it down rather than reading negative.
                            if (shots < tally.Baseline) tally.Baseline = 0;
                        }
                        else
                        {
                            tally = new ShotTally { Team = player.Team, Baseline = 0 };
                        }

                        tally.Shots = shots;
                        shotTallies[steamId] = tally;

                        if (tally.Team == PlayerTeam.Blue) blue += tally.ForTeam;
                        else if (tally.Team == PlayerTeam.Red) red += tally.ForTeam;
                    }
                }

                blue += departedBlueShots;
                red += departedRedShots;

                // Direct assignment (NOT a max ratchet) so totals self-heal on roster changes.
                // The label's own value is checked as well as the total's: they come apart
                // whenever the scorebug is rebuilt, and a total that is already correct would
                // otherwise never be pushed to the new label.
                if (blue != blueTeamShots || blue != blueShotsDrawn) { blueTeamShots = blue; SetBlueShots(blue); }
                if (red != redTeamShots || red != redShotsDrawn) { redTeamShots = red; SetRedShots(red); }
                return true;
            }
            catch (System.Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in UpdateTeamShotsFromPlayerSOG: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Adds shots to a team's bank, where they stay for the rest of the game.
        /// The caller must hold the playerHits lock.
        /// </summary>
        private void BankUnlocked(PlayerTeam team, int shots)
        {
            if (shots <= 0) return;
            if (team == PlayerTeam.Blue) departedBlueShots += shots;
            else if (team == PlayerTeam.Red) departedRedShots += shots;
        }

        /// <summary>
        /// Banks the shots of anyone no longer on the roster.
        ///
        /// A team's shots on goal are a fact about the team, not about who happens to still be
        /// connected: a player who takes four shots and then leaves does not take the team's four
        /// shots with them. Summing the live roster did exactly that, and the count went down
        /// mid-game.
        ///
        /// Banking and forgetting, rather than keeping a high-water mark, is what makes a rejoin
        /// behave: they come back with a count of zero and build it up again on top of what they
        /// left behind, instead of having to beat their old total to be counted at all.
        ///
        /// The caller must hold the playerHits lock.
        /// </summary>
        // Scratch space for the sweep below, held rather than allocated per call. Only ever
        // touched under the playerHits lock, like everything else that sweep reads.
        private readonly HashSet<string> _presentSteamIds = new HashSet<string>();
        private readonly List<string> _departedSteamIds = new List<string>();

        private void BankShotsOfDepartedPlayersUnlocked(System.Collections.Generic.IReadOnlyList<Player> players)
        {
            if (shotTallies.Count == 0) return;

            // Both collections are reused rather than built fresh. This runs from
            // UpdateTeamShotsFromPlayerSOG, which runs on every replicated game state and on
            // every native shot change, so a roster-sized HashSet allocated per call was a
            // steady drip of garbage for an answer that is almost always "nobody left".
            _presentSteamIds.Clear();
            foreach (var player in players)
            {
                if (player == null) continue;
                string steamId = player.SteamId;
                if (!string.IsNullOrEmpty(steamId)) _presentSteamIds.Add(steamId);
            }

            _departedSteamIds.Clear();
            foreach (var entry in shotTallies)
            {
                if (_presentSteamIds.Contains(entry.Key)) continue;
                _departedSteamIds.Add(entry.Key);
            }
            if (_departedSteamIds.Count == 0) return;

            foreach (string steamId in _departedSteamIds)
            {
                ShotTally tally = shotTallies[steamId];
                if (tally.ForTeam > 0)
                {
                    BankUnlocked(tally.Team, tally.ForTeam);
                    DebugLog($"[CustomScoreboard] {steamId} left with {tally.ForTeam} shots - banked to {tally.Team}");
                }
                shotTallies.Remove(steamId);
            }
        }

        /// <summary>
        /// One player's shots on goal, from the game.
        ///
        /// Shots used to be something only a stats mod counted, so a mod's figure was taken over
        /// the game's and the game's was the fallback. The game keeps the count itself now -
        /// Player.ShotsOnGoal, with PlayerShotsOnGoalChanged to say when it moves - so that
        /// order is backwards: a scraped number that stopped updating would sit on top of a live
        /// one. The game is the source; the scraped figures are only reached for when it has
        /// nothing to say, which is a player it has never seen take a shot.
        ///
        /// The caller must hold the playerHits lock.
        /// </summary>
        private int GetPlayerShotsOnGoalUnlocked(Player player)
        {
            int native = player.ShotsOnGoal;
            if (native > 0) return native;

            string steamId = player.SteamId;
            if (!string.IsNullOrEmpty(steamId) && playerSOG.TryGetValue(steamId, out int sogValue)) return sogValue;
            if (playerShots.TryGetValue(player.OwnerClientId, out int shotsValue)) return shotsValue;
            return native;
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
