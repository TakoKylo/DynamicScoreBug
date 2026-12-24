// GameAccess.cs - the one place the mod reaches into the game for its managers.
//
// The game's MonoBehaviourSingleton<T>/NetworkBehaviourSingleton<T> no longer expose a public
// Instance, and player lookups moved off PlayerManager onto the static PlayerRegistry. Everything
// here resolves the live object once and caches it; a destroyed object compares equal to null in
// Unity, so the cache refills itself after a teardown.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard
{
    internal static class GameAccess
    {
        private static UIManager _uiManager;
        private static UIGameState _uiGameState;

        private static readonly IReadOnlyList<Player> NoPlayers = new List<Player>();

        /// <summary>
        /// How long a failed lookup is remembered for.
        ///
        /// FindAnyObjectByType walks the scene, and these are asked for from paths that run on
        /// every replicated game state. A HIT costs nothing to repeat - the field holds it - but
        /// a MISS used to re-scan on every single call, which is exactly the situation in the
        /// main menu and between games, where the objects genuinely are not there. Short enough
        /// that nothing waits noticeably for an object that has just appeared (the init coroutine
        /// polls at the same cadence), long enough that a miss is not a per-frame scene scan.
        /// </summary>
        private const float MissRetryInterval = 0.5f;

        private static float _nextUiManagerScan;
        private static float _nextGameStateScan;

        /// <summary>The game's UIManager, or null before it exists.</summary>
        public static UIManager UI
        {
            get
            {
                if (_uiManager == null)
                {
                    if (Time.unscaledTime < _nextUiManagerScan) return null;
                    _nextUiManagerScan = Time.unscaledTime + MissRetryInterval;
                    _uiManager = Object.FindAnyObjectByType<UIManager>();
                }
                return _uiManager;
            }
        }

        /// <summary>The root of the game's UI panel, or null until the panel has loaded.</summary>
        public static VisualElement Root
        {
            get
            {
                var ui = UI;
                return ui != null ? ui.RootVisualElement : null;
            }
        }

        /// <summary>The game's panel settings (font, scale), or null before the UI exists.</summary>
        public static PanelSettings PanelSettings
        {
            get
            {
                var ui = UI;
                return ui != null && ui.PanelRenderer != null ? ui.PanelSettings : null;
            }
        }

        private static readonly Dictionary<System.Type, UIView> _views = new Dictionary<System.Type, UIView>();

        // When a view that was not found may be looked for again - one timer per type, for the
        // same reason as the two above.
        private static readonly Dictionary<System.Type, float> _viewMisses = new Dictionary<System.Type, float>();

        /// <summary>One of the game's UI views (they are components on the UIManager object).</summary>
        public static T View<T>() where T : UIView
        {
            return View(typeof(T)) as T;
        }

        public static UIView View(System.Type type)
        {
            UIView cached;
            if (_views.TryGetValue(type, out cached) && cached != null) return cached;

            float retryAt;
            if (_viewMisses.TryGetValue(type, out retryAt) && Time.unscaledTime < retryAt) return null;

            UIView found = null;
            var ui = UI;
            if (ui != null) found = ui.GetComponent(type) as UIView;
            if (found == null) found = Object.FindAnyObjectByType(type, FindObjectsInactive.Include) as UIView;
            if (found != null)
            {
                _views[type] = found;
                _viewMisses.Remove(type);
            }
            else
            {
                _views.Remove(type);
                _viewMisses[type] = Time.unscaledTime + MissRetryInterval;
            }
            return found;
        }

        /// <summary>The native scorebug view (score, clock and period at the top of the screen).</summary>
        public static UIGameState NativeScorebug
        {
            get
            {
                if (_uiGameState == null)
                {
                    if (Time.unscaledTime < _nextGameStateScan) return null;
                    _nextGameStateScan = Time.unscaledTime + MissRetryInterval;
                    _uiGameState = Object.FindAnyObjectByType<UIGameState>();
                }
                return _uiGameState;
            }
        }

        /// <summary>Everyone currently on the server, replay ghosts excluded. Never null.</summary>
        public static IReadOnlyList<Player> Players
        {
            get
            {
                try { return PlayerRegistry.GetPlayers(false) ?? NoPlayers; }
                catch { return NoPlayers; }
            }
        }

        public static Player PlayerBySteamId(string steamId)
        {
            if (string.IsNullOrEmpty(steamId)) return null;
            try { return PlayerRegistry.GetPlayerBySteamId(steamId); }
            catch { return null; }
        }

        /// <summary>The replicated game state (phase, clock, period, score).</summary>
        public static GameState GameState => GlobalStateManager.GameState;

        /// <summary>True while the local client is on a server with the rink loaded.</summary>
        public static bool IsPlaying => GlobalStateManager.UIPhase == UIPhase.Playing;
    }
}
