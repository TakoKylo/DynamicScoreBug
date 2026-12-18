using System;
using System.Reflection;
using UnityEngine;

namespace CustomScoreboard.Integration
{
    /// <summary>
    /// Pushes the scorebug's team colours, team names and minimap number colours into
    /// ToasterReskinLoader (TRL), so jerseys, sticks, minimap icons and announcements match the
    /// broadcast scorebug.
    ///
    /// Everything goes through reflection: there is no compile-time reference to TRL, so the mod
    /// keeps working when TRL is absent or on a different build. Where TRL keeps a setting has
    /// moved over time and both homes are tried:
    ///
    ///   Team colours and names   ReskinProfileManager.currentProfile (blueTeamColor, redTeamColor,
    ///                            blueTeamColorEnabled, redTeamColorEnabled, blueTeamName, ...)
    ///   Minimap number colours   ToasterReskinLoader.core.Settings.Current (TRL 2.4+, the "QoL"
    ///                            settings) and, on older builds, the profile.
    ///
    /// After writing, TRL is told to repaint through ToasterReskinLoaderAPI.NotifyTeamColorsChanged /
    /// NotifyMinimapSettingsChanged (internal statics), falling back to the swappers' RefreshAll.
    ///
    /// THIS IS A ONE-WAY PUSH, DELIBERATELY. While the matching toggle is on, the scorebug OWNS
    /// these values in TRL: it overwrites them and switches TRL's per-team colour flags on, because
    /// TRL defaults those to false and gates the colours behind them. Switching the toggle off
    /// stops the scorebug pushing; it does NOT put TRL's previous values back, and TRL's own menu
    /// is where they are set again.
    ///
    /// That is a deliberate choice, not an oversight. A restore was tried and removed, because
    /// every version of it could hand back values the user never chose:
    ///   - the snapshot only lives in memory, while TRL writes the pushed values to disk on its own
    ///     schedule (SaveProfile / Settings.Save, from dozens of call sites including a preset
    ///     apply this mod itself triggers), so from the second session on it would "restore" the
    ///     scorebug's own colours as if they were TRL's;
    ///   - TRL replaces currentProfile and Settings.Current wholesale on load, on Reload and on
    ///     Reset-to-defaults, so a snapshot can be written back into a different object - in the
    ///     worst case stamping stale values over a reset the user just confirmed;
    ///   - a snapshot goes stale the moment the user edits those values in TRL's own menu while the
    ///     sync is on, and TRL saves on every keystroke.
    /// A restore that lies is worse than no restore. Instead the toggles default to OFF, so the
    /// scorebug never touches another mod's settings until it is asked to.
    /// </summary>
    public static class ToasterReskinLoaderColorSync
    {
        private const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

        private static readonly Type _apiType;
        private static readonly Type _profileManagerType;
        private static readonly Type _settingsType;
        private static readonly Type _teamColorSwapperType;
        private static readonly Type _minimapSwapperType;
        private static readonly bool _isToasterLoaded;

        static ToasterReskinLoaderColorSync()
        {
            try
            {
                _apiType = Type.GetType("ToasterReskinLoader.ToasterReskinLoaderAPI, ToasterReskinLoader");
                _profileManagerType = Type.GetType("ToasterReskinLoader.ReskinProfileManager, ToasterReskinLoader");
                _settingsType = Type.GetType("ToasterReskinLoader.core.Settings, ToasterReskinLoader");
                _teamColorSwapperType = Type.GetType("ToasterReskinLoader.swappers.TeamColorSwapper, ToasterReskinLoader");
                _minimapSwapperType = Type.GetType("ToasterReskinLoader.display.MinimapSwapper, ToasterReskinLoader");

                _isToasterLoaded = _profileManagerType != null;
                if (_isToasterLoaded)
                {
                    Debug.Log("[Scoreboard] ToasterReskinLoader detected - color sync available"
                        + (_settingsType != null ? " (minimap settings via Settings.Current)" : " (legacy profile-based minimap settings)"));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Scoreboard] ToasterReskinLoader not found or error initializing: " + ex.Message);
                _isToasterLoaded = false;
            }
        }

        /// <summary>True when ToasterReskinLoader is loaded.</summary>
        public static bool IsToasterLoaderAvailable => _isToasterLoaded;

        /// <summary>
        /// Writes the scorebug team colours into TRL's profile and switches TRL's custom team
        /// colours on for both teams. The flags are not optional: TRL gates the colours behind
        /// per-team enable flags that default to off, so without them the pushed colours would be
        /// invisible and the feature would appear broken. See the class remarks for why there is
        /// no matching restore.
        /// </summary>
        public static void SyncTeamColors(string blueHexColor, string redHexColor)
        {
            if (!_isToasterLoaded) return;
            try
            {
                object profile = GetCurrentProfile();
                if (profile == null)
                {
                    Debug.LogWarning("[Scoreboard] ReskinProfileManager.currentProfile is null - cannot sync team colors");
                    return;
                }

                Color blueColor = ParseHexColor(blueHexColor, new Color(0.231f, 0.51f, 0.965f, 1f));
                Color redColor = ParseHexColor(redHexColor, new Color(0.82f, 0.2f, 0.2f, 1f));

                bool wroteBlue = SetMember(profile, "blueTeamColor", blueColor);
                bool wroteRed = SetMember(profile, "redTeamColor", redColor);
                SetMember(profile, "blueTeamColorEnabled", true);
                SetMember(profile, "redTeamColorEnabled", true);

                if (wroteBlue || wroteRed)
                    Debug.Log("[Scoreboard] Synced team colors to TRL - Blue: " + blueHexColor + ", Red: " + redHexColor);

                NotifyTeamColorsChanged();
            }
            catch (Exception ex)
            {
                Debug.LogError("[Scoreboard] Error syncing colors to ToasterReskinLoader: " + ex);
            }
        }

        /// <summary>
        /// Writes the minimap player-number colours into TRL. An empty hex falls back to the
        /// matching team text colour, so by default the number on the minimap icon matches the
        /// number on the jersey.
        /// </summary>
        public static void SyncMinimapNumberColors(string blueNumberHex, string redNumberHex,
            string blueFallbackHex, string redFallbackHex)
        {
            if (!_isToasterLoaded) return;
            try
            {
                if (string.IsNullOrEmpty(blueNumberHex)) blueNumberHex = blueFallbackHex;
                if (string.IsNullOrEmpty(redNumberHex)) redNumberHex = redFallbackHex;

                Color blueNumberColor = ParseHexColor(blueNumberHex, Color.white);
                Color redNumberColor = ParseHexColor(redNumberHex, Color.white);

                // TRL 2.4+ keeps minimap settings in the QoL config; older builds kept them on
                // the reskin profile. Write to every home that has the fields.
                bool wrote = false;
                object settings = GetSettingsCurrent();
                if (settings != null)
                {
                    wrote |= SetMember(settings, "blueMinimapNumberColor", blueNumberColor);
                    wrote |= SetMember(settings, "redMinimapNumberColor", redNumberColor);
                }
                object profile = GetCurrentProfile();
                if (profile != null)
                {
                    wrote |= SetMember(profile, "blueMinimapNumberColor", blueNumberColor);
                    wrote |= SetMember(profile, "redMinimapNumberColor", redNumberColor);
                }

                if (!wrote)
                {
                    Debug.LogWarning("[Scoreboard] TRL has no minimap number color fields on this build - skipping");
                    return;
                }

                Debug.Log("[Scoreboard] Synced minimap number colors to TRL - Blue: " + blueNumberHex + ", Red: " + redNumberHex);
                NotifyMinimapSettingsChanged();
            }
            catch (Exception ex)
            {
                Debug.LogError("[Scoreboard] Error syncing minimap colors: " + ex);
            }
        }

        /// <summary>
        /// Writes the scorebug's team names into TRL, which uses them in goal announcements and
        /// team select buttons. Gated by the same toggle as the colours, because it overwrites the
        /// same kind of persisted profile state: TRL reads an empty name as "use the default", so
        /// a name pushed here replaces whatever the user set in TRL's own menu.
        /// </summary>
        public static void SyncTeamNames(string blueTeamName, string redTeamName)
        {
            if (!_isToasterLoaded) return;
            try
            {
                object profile = GetCurrentProfile();
                if (profile == null) return;

                bool wrote = SetMember(profile, "blueTeamName", blueTeamName ?? "");
                wrote |= SetMember(profile, "redTeamName", redTeamName ?? "");
                if (!wrote) return;

                Debug.Log("[Scoreboard] Synced team names to TRL - Blue: '" + blueTeamName + "', Red: '" + redTeamName + "'");
                NotifyTeamColorsChanged();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Scoreboard] Error syncing team names to ToasterReskinLoader: " + ex.Message);
            }
        }

        // ---- reflection helpers ----

        private static object GetCurrentProfile()
        {
            var prop = _profileManagerType != null
                ? _profileManagerType.GetProperty("currentProfile", BindingFlags.Public | BindingFlags.Static)
                : null;
            return prop != null ? prop.GetValue(null) : null;
        }

        private static object GetSettingsCurrent()
        {
            var prop = _settingsType != null
                ? _settingsType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static)
                : null;
            return prop != null ? prop.GetValue(null) : null;
        }

        // Sets a public field or writable property if the target has one of that name and a
        // compatible type. Returns false (silently) when it does not, which is how a build that
        // has moved or renamed a setting degrades to a no-op instead of an exception.
        private static bool SetMember(object target, string name, object value)
        {
            if (target == null) return false;
            var type = target.GetType();

            var field = type.GetField(name, PublicInstance);
            if (field != null)
            {
                if (value == null || field.FieldType.IsInstanceOfType(value))
                {
                    field.SetValue(target, value);
                    return true;
                }
                return false;
            }

            var prop = type.GetProperty(name, PublicInstance);
            if (prop != null && prop.CanWrite)
            {
                if (value == null || prop.PropertyType.IsInstanceOfType(value))
                {
                    prop.SetValue(target, value, null);
                    return true;
                }
            }
            return false;
        }

        private static bool InvokeStatic(Type type, string methodName)
        {
            if (type == null) return false;
            var method = type.GetMethod(methodName, AnyStatic, null, Type.EmptyTypes, null);
            if (method == null) return false;
            method.Invoke(null, null);
            return true;
        }

        private static void NotifyTeamColorsChanged()
        {
            try
            {
                if (!InvokeStatic(_apiType, "NotifyTeamColorsChanged"))
                    InvokeStatic(_teamColorSwapperType, "RefreshAll");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Scoreboard] Could not notify ToasterReskinLoader of color change: " + ex.Message);
            }
        }

        private static void NotifyMinimapSettingsChanged()
        {
            try
            {
                if (!InvokeStatic(_apiType, "NotifyMinimapSettingsChanged"))
                    InvokeStatic(_minimapSwapperType, "RefreshAll");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Scoreboard] Could not notify ToasterReskinLoader of minimap change: " + ex.Message);
            }
        }

        private static Color ParseHexColor(string hexColor, Color fallback)
        {
            if (string.IsNullOrEmpty(hexColor)) return fallback;
            hexColor = hexColor.Trim();
            if (!hexColor.StartsWith("#")) hexColor = "#" + hexColor;
            Color color;
            return ColorUtility.TryParseHtmlString(hexColor, out color) ? color : fallback;
        }
    }
}
