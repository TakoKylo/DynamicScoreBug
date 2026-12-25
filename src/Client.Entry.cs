using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class Scoreboard_ClientMod : global::IPuckPlugin
{
    private GameObject _host;
    private Harmony _harmony;

    // Typed subscriptions on the game's EventManager; disposed in OnDisable.
    private EventListener _gameEvents;
    
    // Static references for the Harmony callbacks, which have no instance to reach them through
    private static GameObject _staticHost = null;
    private static CustomScoreboard.UI.CustomBroadcastScoreboard _staticScoreboard = null;
    
    // For patches put on after OnEnable has run - see EnsureScoreboardRowPatch.
    private static Harmony _activeHarmony = null;

    // Track if mod is enabled
    public static bool IsModEnabled { get; private set; } = false;

    public bool OnEnable()
    {
        try
        {
            // Initialize Harmony for chat command patching
            _harmony = new Harmony("net.scoreboard.chatcommands");
            _activeHarmony = _harmony;
            
            // Headless or no TMP? Skip UI.
            var hasTMP = HarmonyLib.AccessTools.TypeByName("TMPro.TMP_Text") != null;
            var isHeadless = Application.isBatchMode || !hasTMP;

            if (!isHeadless)
            {
                _gameEvents = new EventListener();

                _host = new GameObject("[Scoreboard Host]");
                UnityEngine.Object.DontDestroyOnLoad(_host);
                _staticHost = _host;

                // Add custom broadcast scoreboard
                var scoreboard = _host.AddComponent<CustomScoreboard.UI.CustomBroadcastScoreboard>();
                if (scoreboard == null)
                {
                    Debug.LogError("[Scoreboard] Failed to add CustomBroadcastScoreboard component!");
                    return false;
                }
                _staticScoreboard = scoreboard;
                Debug.Log("[Scoreboard] Custom broadcast scoreboard added.");

                // Add scoreboard UI manager
                var uiManager = _host.AddComponent<CustomScoreboard.UI.ScoreboardUIManager>();
                if (uiManager == null)
                {
                    Debug.LogError("[Scoreboard] Failed to add ScoreboardUIManager component!");
                    return false;
                }
                uiManager.SetScoreboardReference(scoreboard);
                Debug.Log("[Scoreboard] UI Manager added.");

                // Patch chat for /scoreboard command and message monitoring
                PatchChatCommands();

                // SCOREBUG button in the main and pause menus (replaces the shared ModMenuHub).
                var menuButton = _host.AddComponent<CustomScoreboard.UI.ScorebugMenuButton>();
                menuButton.SetUIManager(uiManager);
                Debug.Log("[Scoreboard] Menu button added.");

                // Suppress native scorebug show calls while custom scoreboard is enabled.
                PatchNativeScorebugSuppression();

                // Team text colours on the game screens ToasterReskinLoader paints in team colours.
                PatchTeamText();

                // Register for star data from oomtm450_stats mod. Named-message handlers live on
                // the network session, so they are registered again on every connection.
                RegisterStarDataListener(scoreboard);
                _gameEvents.Subscribe<ClientConnected>(_ => RegisterStarDataListener(scoreboard));
            }

            IsModEnabled = true;
            Debug.Log("[Scoreboard] Enabled.");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[Scoreboard] Failed to enable: " + e);
            try { _gameEvents?.Dispose(); } catch { }
            try { _harmony?.UnpatchSelf(); } catch { }
            try { if (_host != null) UnityEngine.Object.Destroy(_host); } catch { }
            _gameEvents = null;
            _harmony = null;
            _activeHarmony = null;
            _rowPatchTried = false;
            _host = null;
            _staticHost = null;
            _staticScoreboard = null;
            return false;
        }
    }

    public bool OnDisable()
    {
        IsModEnabled = false;

        // Nothing will be keeping the team text colours in step after this, so they go now.
        RefreshTeamText();
        
        // Unregister stats network handlers so they don't fire against a destroyed scoreboard
        // after the mod is disabled (they capture the scoreboard instance).
        try
        {
            var messagingManager = Unity.Netcode.NetworkManager.Singleton?.CustomMessagingManager;
            if (messagingManager != null)
            {
                messagingManager.UnregisterNamedMessageHandler("oomtm450_statsSTAR");
                messagingManager.UnregisterNamedMessageHandler("oomtm450_statsBATCHSOG");
                messagingManager.UnregisterNamedMessageHandler("oomtm450_statsBATCHSAVEPERC");
            }
        }
        catch { }

        try { _gameEvents?.Dispose(); } catch { }
        try { _harmony?.UnpatchSelf(); } catch { }
        try { if (_host != null) UnityEngine.Object.Destroy(_host); } catch { }
        _gameEvents = null;
        _harmony = null;
        _activeHarmony = null;
        _rowPatchTried = false;
        _host = null;
        _staticHost = null;
        _staticScoreboard = null;
        Debug.Log("[Scoreboard] Disabled.");
        return true;
    }

    private void PatchChatCommands()
    {
        try
        {
            // Intercept slash commands on send.
            TryPatchChatSend();
            // Monitor incoming chat messages for game events (shot speed, shootout, stars, etc.)
            TryPatchChatReceive();
            Debug.Log("[Scoreboard] Chat command patch applied.");
        }
        catch (Exception e)
        {
            Debug.LogError("[Scoreboard] Failed to patch chat commands: " + e);
        }
    }

    private void TryPatchChatSend()
    {
        try
        {
            // Outgoing chat goes through ChatManager.Client_SendChatMessage; a prefix there can swallow it.
            var method = AccessTools.Method(typeof(ChatManager), "Client_SendChatMessage", new[] { typeof(string), typeof(bool), typeof(bool) });
            
            if (method != null)
            {
                _harmony.Patch(method, prefix: new HarmonyMethod(typeof(Scoreboard_ClientMod), nameof(Chat_ScoreboardCommand_Prefix)));
                Debug.Log("[Scoreboard] Patched ChatManager.Client_SendChatMessage for /scoreboard command");
            }
            else
            {
                Debug.LogError("[Scoreboard] Could not find ChatManager.Client_SendChatMessage method");
            }
        }
        catch (Exception e) 
        { 
            Debug.LogError("[Scoreboard] Chat patch failed: " + e); 
        }
    }

    private void TryPatchChatReceive()
    {
        try
        {
            // The game announces every message added to the chat log (shootout, star, reset and
            // shot-speed announcements are all detected from these).
            _gameEvents.Subscribe<ChatMessageAdded>(message => HandleChatMessage(message.ChatMessage));

            // The Ruleset mod keeps its delayed and waved-off calls out of the chat, so those are
            // never announced. They are heard on the way in, ahead of its own filter.
            var arriving = AccessTools.Method(typeof(ChatManager), "AddChatMessage", new[] { typeof(ChatMessage) });
            if (arriving != null)
                _harmony.Patch(arriving, prefix: new HarmonyMethod(typeof(Scoreboard_ClientMod), nameof(Chat_Arriving_Prefix))
                    { priority = Priority.First });
            else
                Debug.LogWarning("[Scoreboard] ChatManager.AddChatMessage not found: no Ruleset calls on the scorebug");
            Debug.Log("[Scoreboard] Listening for chat messages");
        }
        catch (Exception e)
        {
            Debug.LogError("[Scoreboard] Chat receive hook failed: " + e);
        }
    }

    private void RegisterStarDataListener(CustomScoreboard.UI.CustomBroadcastScoreboard scoreboard)
    {
        try
        {
            // Use Unity's CustomMessagingManager to listen for star data
            var messagingManager = Unity.Netcode.NetworkManager.Singleton?.CustomMessagingManager;
            if (messagingManager != null)
            {
                messagingManager.RegisterNamedMessageHandler("oomtm450_statsSTAR", (senderId, reader) =>
                {
                    try
                    {
                        // Read the data: SteamID;StarNumber
                        var bytes = new byte[reader.Length];
                        reader.ReadBytes(ref bytes, (int)reader.Length);
                        string data = System.Text.Encoding.UTF8.GetString(bytes);
                        
                        Debug.Log($"[Scoreboard] Star data received: {data}");
                        
                        var parts = data.Split(';');
                        if (parts.Length >= 2 && int.TryParse(parts[1], out int starNumber))
                        {
                            string steamId = parts[0];

                            // Get player name from Steam ID
                            {
                                var player = CustomScoreboard.GameAccess.PlayerBySteamId(steamId);
                                if (player != null)
                                {
                                    string playerName = player.Username;
                                    Debug.Log($"[Scoreboard] Star {starNumber} = {playerName} (Steam ID: {steamId})");
                                    
                                    // Set the star
                                    if (starNumber == 1)
                                        scoreboard.OnFirstStarAnnounced(playerName);
                                    else if (starNumber == 2)
                                        scoreboard.OnSecondStarAnnounced(playerName);
                                    else if (starNumber == 3)
                                        scoreboard.OnThirdStarAnnounced(playerName);
                                }
                                else
                                {
                                    Debug.LogWarning($"[Scoreboard] Could not find player with Steam ID: {steamId}");
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[Scoreboard] Error processing star data: {ex}");
                    }
                });
                
                Debug.Log("[Scoreboard] Registered listener for oomtm450_statsSTAR messages");
                
                // Register listener for shot data (BATCHSOG)
                messagingManager.RegisterNamedMessageHandler("oomtm450_statsBATCHSOG", (senderId, reader) =>
                {
                    try
                    {
                        // Read the data: SteamID;ShotCount;SteamID;ShotCount;...
                        var bytes = new byte[reader.Length];
                        reader.ReadBytes(ref bytes, (int)reader.Length);
                        string data = System.Text.Encoding.UTF8.GetString(bytes);
                        
                        Debug.Log($"[Scoreboard] Received BATCHSOG data: {data}");
                        
                        // Parse the batch data
                        string[] entries = data.Split(';');
                        for (int i = 0; i < entries.Length - 1; i += 2)
                        {
                            if (ulong.TryParse(entries[i], out ulong steamId) && 
                                int.TryParse(entries[i + 1], out int shotCount))
                            {
                                // Update the scoreboard with shot data
                                scoreboard.UpdatePlayerShots(steamId, shotCount);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[Scoreboard] Error processing shot data: {ex}");
                    }
                });
                
                Debug.Log("[Scoreboard] Registered listener for oomtm450_statsBATCHSOG messages");
                
                // Register listener for save percentage data (BATCHSAVEPERC)
                messagingManager.RegisterNamedMessageHandler("oomtm450_statsBATCHSAVEPERC", (senderId, reader) =>
                {
                    try
                    {
                        // Read the data: SteamID;(shots, saves);SteamID;(shots, saves);...
                        var bytes = new byte[reader.Length];
                        reader.ReadBytes(ref bytes, (int)reader.Length);
                        string data = System.Text.Encoding.UTF8.GetString(bytes);
                        
                        Debug.Log($"[Scoreboard] Received BATCHSAVEPERC data: {data}");
                        
                        // Parse the batch data
                        string[] entries = data.Split(';');
                        for (int i = 0; i < entries.Length - 1; i += 2)
                        {
                            if (ulong.TryParse(entries[i], out ulong steamId))
                            {
                                // Parse tuple format: (shots, saves)
                                string tuple = entries[i + 1].Trim('(', ')');
                                string[] values = tuple.Split(',');
                                if (values.Length == 2 && 
                                    int.TryParse(values[0].Trim(), out int shots) &&
                                    int.TryParse(values[1].Trim(), out int saves))
                                {
                                    // Update the scoreboard with save data
                                    scoreboard.UpdateGoalieSaves(steamId, shots, saves);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[Scoreboard] Error processing save percentage data: {ex}");
                    }
                });
                
                Debug.Log("[Scoreboard] Registered listener for oomtm450_statsBATCHSAVEPERC messages");
            }
            else
            {
                // Normal in the main menu: there is no network session yet. Registered again on connect.
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[Scoreboard] Failed to register star data listener: {e}");
        }
    }



}
