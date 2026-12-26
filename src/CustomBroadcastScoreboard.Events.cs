using System;
using UnityEngine;
using DG.Tweening;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Connection, menu and level event handlers. The game publishes these as typed messages
    /// on its EventManager; the subscriptions are made in Start().
    /// </summary>
    public partial class CustomBroadcastScoreboard
    {
        private void OnClientConnected(ClientConnected message)
        {
            try
            {
                DebugLog("Client connected to server - ensuring scoreboard is restored");

                _originalScoreboardHidden = false; // Reset so we hide the original scoreboard again

                // Reset state and stats when connecting to server
                isInMainMenu = false;
                hasShownWinAnimation = false;
                // Whatever game is already in progress here, its score is the starting point and
                // not something that just happened - see _gameStateSynced. Cleared before the
                // poll below rather than relying on it, because a live state can land first.
                _gameStateSynced = false;
                ResetShotTotals();
                playerShots.Clear();
                cachedPlayerStats.Clear();
                nativeGoalieStats.Clear();
                // Keyed by Steam ID, so anyone met on both servers would bring their figures along.
                ClearModStats();

                // Reset shootout state in case we join mid-shootout
                isShootoutActive = false;
                shootoutLabelOverride = false;
                blueShooters.Clear();
                redShooters.Clear();
                blueShootoutResults.Clear();
                redShootoutResults.Clear();

                DebugLog("[CustomScoreboard] Reset all stats on server connect");

                // Force a poll of game state to update period display
                DOTween.Sequence()
                    .SetTarget(this)
                    .AppendInterval(0.5f)
                    .OnComplete(() => PollGameState());
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in OnClientConnected: {ex.Message}");
            }
        }

        private void OnMainMenuShown(MainMenuShown message)
        {
            EnterMainMenu();
        }

        // The locker room scene is the main menu; the rink scene is "Playing".
        private void OnUIPhaseChanged(UIPhaseChanged message)
        {
            try
            {
                if (message.NewUIPhase == UIPhase.Playing)
                {
                    isInMainMenu = false;
                }
                else
                {
                    EnterMainMenu();
                }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in OnUIPhaseChanged: {ex.Message}");
            }
        }

        private void EnterMainMenu()
        {
            try
            {
                isInMainMenu = true;
                TurnOff();
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error entering main menu: {ex.Message}");
            }
        }

        private void OnClientStopped(ClientStopped message)
        {
            HandleLeftServer();
        }

        private void OnDisconnected(Disconnected message)
        {
            HandleLeftServer();
        }

        private void HandleLeftServer()
        {
            try
            {
                DebugLog("[CustomScoreboard] Left the server");
                TurnOff();
                ClearNotices();
                _originalScoreboardHidden = false; // Reset so we re-hide on next connect

                // The game resets its own GameState on despawn without telling listeners, so
                // forget the phase here; otherwise the next server's first state looks unchanged.
                currentPhase = GamePhase.None;
                previousPhase = GamePhase.None;
                StopClock();
                // And forget the score, so the next server's first state is read as a baseline.
                // Carried over, a 3-0 here against a 4-2 there is two goals the scorebug never
                // saw scored and animates on arrival.
                _gameStateSynced = false;
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in HandleLeftServer: {ex.Message}");
            }
        }

        // The game has (re)built its UI panel. Anything we parented to the old root is gone.
        private void OnUIReady(UIReady message)
        {
            try
            {
                _originalScoreboardHidden = false;
                if (!isInitialized) return; // InitializationCoroutine is still waiting and will build it

                var root = GetRootVisualElement();
                if (root == null) return;
                // Lent to the PREVIEW window, so its parent is deliberately not the root. Without
                // this the check below reads that as a UI reload and rebuilds on every call.
                if (IsLentOut) return;
                // Anywhere under it: straight in the root, or in ScorebugLayer's place among the
                // game's views.
                if (scoreboardContainer != null && root.Contains(scoreboardContainer)) return;

                DebugLog("[CustomScoreboard] UI root changed - rebuilding scorebug");
                RefreshScoreboardUI();
                PollGameState();
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in OnUIReady: {ex.Message}");
            }
        }

        private void OnLevelSpawned(LevelSpawned message)
        {
            try
            {
                DebugLog("[CustomScoreboard] Level spawned event received");
                isInMainMenu = false;

                // Delay scoreboard creation to ensure everything is initialized
                DOTween.Sequence()
                    .SetTarget(this)
                    .AppendInterval(0.5f)
                    .OnComplete(() =>
                    {
                        if (!_originalScoreboardHidden && config != null && config.enableCustomScoreboard)
                        {
                            HideOriginalScoreboard();
                            _originalScoreboardHidden = true;
                        }
                        RefreshScoreboardUI();
                        PollGameState();
                    });
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in OnLevelSpawned: {ex.Message}");
            }
        }

        private void OnLevelDespawned(LevelDespawned message)
        {
            try
            {
                DebugLog("[CustomScoreboard] Level despawned event received");
                TurnOff();
                _originalScoreboardHidden = false;
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in OnLevelDespawned: {ex.Message}");
            }
        }
    }
}
