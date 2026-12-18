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
        // PLAYER STATS RETRIEVAL METHODS
        // ============================================
        
        private (int goals, int assists, int points) GetPlayerStats(Player player)
        {
            try
            {
                if (player != null)
                {
                    int goals = player.Goals;
                    int assists = player.Assists;
                    return (goals, assists, goals + assists);
                }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error getting player stats: {ex.Message}");
            }
            
            return (0, 0, 0);
        }

        /// <summary>
        /// A goalie's saves and shots faced. A stats mod's figures win when it has reported any
        /// for that Steam ID; otherwise the game's own Saves / GoalsAgainst are used, falling back
        /// to the numbers remembered for a goalie who has since left.
        /// </summary>
        private bool TryGetGoalieSaveStats(string steamId, out int saves, out int shotsAgainst)
        {
            saves = 0;
            shotsAgainst = 0;
            if (string.IsNullOrEmpty(steamId)) return false;

            lock (playerHits)
            {
                if (goalieSaveStats.TryGetValue(steamId, out var modStats))
                {
                    (saves, shotsAgainst) = modStats;
                    return true;
                }
            }

            try
            {
                Player player = GameAccess.PlayerBySteamId(steamId);
                if (player != null)
                {
                    int nativeSaves = player.Saves;
                    int nativeShots = nativeSaves + player.GoalsAgainst;
                    if (nativeShots > 0)
                    {
                        saves = nativeSaves;
                        shotsAgainst = nativeShots;
                        return true;
                    }
                }
            }
            catch { }

            if (nativeGoalieStats.TryGetValue(steamId, out var cached))
            {
                (saves, shotsAgainst) = cached;
                return true;
            }

            return false;
        }

        private float GetGoalieSavePercentage(Player goalie)
        {
            try
            {
                if (goalie != null && TryGetGoalieSaveStats(goalie.SteamId, out int saves, out int shotsAgainst) && shotsAgainst > 0)
                {
                    return (float)saves / shotsAgainst;
                }
            }
            catch { }
            
            return 0f;
        }

        /// <summary>
        /// Remembers a player's line (name, number, points, shots and goalie numbers) so they still
        /// appear in the summaries after they leave the server.
        /// </summary>
        private void CachePlayerStats(Player player)
        {
            try
            {
                if (player == null || player.IsReplay) return;
                if (player.Team != PlayerTeam.Blue && player.Team != PlayerTeam.Red) return;

                ulong clientId = player.OwnerClientId;
                string steamId = player.SteamId;

                cachedPlayerStats[clientId] = (
                    player.Username,
                    player.Number,
                    player.Team,
                    player.Role,
                    player.Goals,
                    player.Assists,
                    GetPlayerShotsOnGoal(player),
                    steamId,
                    GetPlayerPositionName(player)
                );

                int saves = player.Saves;
                int shotsAgainst = saves + player.GoalsAgainst;
                if (!string.IsNullOrEmpty(steamId) && shotsAgainst > 0)
                {
                    nativeGoalieStats[steamId] = (saves, shotsAgainst);
                }
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error caching player stats: {ex.Message}");
            }
        }

        // ============================================
        // THREE STARS TRACKING METHODS
        // ============================================
        
        // Extract player name from either a bare name ("PuckistaniSniper") or a chat-formatted
        // announcement like "The first star is... #67 PuckistaniSniper !" / "1st star: PlayerName".
        private static string ExtractStarName(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return null;

            string cleanMsg = System.Text.RegularExpressions.Regex.Replace(message, "<.*?>", string.Empty).Trim();

            if (cleanMsg.Contains("is..."))
            {
                int isIndex = cleanMsg.IndexOf("is...");
                return cleanMsg.Substring(isIndex + 5).TrimEnd('!', ' ', '.').Trim();
            }

            int colonIndex = cleanMsg.IndexOf(':');
            if (colonIndex >= 0 && colonIndex < cleanMsg.Length - 1)
            {
                return cleanMsg.Substring(colonIndex + 1).Trim();
            }

            // Bare name (e.g. from oomtm450_statsSTAR network handler)
            return cleanMsg;
        }

        public void OnFirstStarAnnounced(string message)
        {
            try
            {
                string name = ExtractStarName(message);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    firstStar = name;
                    DebugLog($"[CustomScoreboard] First star set to: {firstStar}");
                }
            }
            catch (Exception e)
            {
                DebugWarning($"[CustomScoreboard] Error parsing first star: {e}");
            }
        }

        public void OnSecondStarAnnounced(string message)
        {
            try
            {
                string name = ExtractStarName(message);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    secondStar = name;
                    DebugLog($"[CustomScoreboard] Second star set to: {secondStar}");
                }
            }
            catch (Exception e)
            {
                DebugWarning($"[CustomScoreboard] Error parsing second star: {e}");
            }
        }

        public void OnThirdStarAnnounced(string message)
        {
            try
            {
                string name = ExtractStarName(message);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    thirdStar = name;
                    DebugLog($"[CustomScoreboard] Third star set to: {thirdStar}");
                }
            }
            catch (Exception e)
            {
                DebugWarning($"[CustomScoreboard] Error parsing third star: {e}");
            }
        }
        
        // ============================================
        // PLAYER STAT UPDATE METHODS
        // ============================================
        
        public void UpdatePlayerShots(ulong steamId, int shotCount)
        {
            try
            {
                // Find the player by Steam ID (stored as a string on the player)
                var player = GameAccess.PlayerBySteamId(steamId.ToString());
                if (player != null)
                {
                    ulong clientId = player.OwnerClientId;
                    playerShots[clientId] = shotCount;
                    CachePlayerStats(player);

                    DebugLog($"[CustomScoreboard] Updated shots for player {player.Username} (ClientId: {clientId}): {shotCount}");
                }
            }
            catch (Exception e)
            {
                DebugWarning($"[CustomScoreboard] Error updating player shots: {e}");
            }
        }
        
        public void UpdateGoalieSaves(ulong steamId, int shots, int saves)
        {
            try
            {
                string steamIdStr = steamId.ToString();
                lock (playerHits)
                {
                    goalieSaveStats[steamIdStr] = (saves, shots);
                }
                DebugLog($"[CustomScoreboard] Updated goalie saves for Steam ID {steamId}: {saves}/{shots}");
            }
            catch (Exception e)
            {
                DebugWarning($"[CustomScoreboard] Error updating goalie saves: {e}");
            }
        }

        // ============================================
        // SHOOTOUT TRACKING METHODS
        // ============================================
        
        private void OnShootoutAttempt(PlayerTeam team, bool scored)
        {
            if (team == PlayerTeam.Blue)
            {
                blueShootoutResults.Add(scored);
                blueShootoutAttempts++;
                if (scored) blueShootoutGoals++;
            }
            else if (team == PlayerTeam.Red)
            {
                redShootoutResults.Add(scored);
                redShootoutAttempts++;
                if (scored) redShootoutGoals++;
            }
            
            UpdateShootoutScoreboard();
        }
        
        private void UpdateShootoutScoreboard()
        {
            // Shootout tracking still active - just logging for now
            // The shootout mod will handle the UI
            DebugLog($"[CustomScoreboard] Shootout update: Blue {blueShootoutGoals}/{blueShootoutAttempts}, Red {redShootoutGoals}/{redShootoutAttempts}");
        }

        private void CheckShootoutWinner()
        {
            // Just update the UI - don't show win animation here
            // The game will naturally end and trigger GamePhase.GameOver when someone wins
            // At that point, we'll show the shootout win animation
            
            DebugLog($"[CustomScoreboard] Shootout update: Blue {blueShootoutGoals}/{blueShootoutAttempts}, Red {redShootoutGoals}/{redShootoutAttempts}");
        }

        public void OnShootoutWin(PlayerTeam winningTeam)
        {
            DebugLog($"[CustomScoreboard] Shootout win detected for {winningTeam}!");
            
            // Hide the shootout popup
            if (isShootoutActive)
            {
                isShootoutActive = false;
            }
            
            // Show the shootout win animation immediately
            DOTween.Sequence()
                .SetTarget(this)
                .AppendInterval(1f)
                .OnComplete(() => {
                    ShowShootoutWinAnimation(winningTeam);
                });
        }
    }
}
