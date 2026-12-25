using System;
using System.Reflection;
using UnityEngine;

namespace CustomScoreboard.Integration
{
    /// <summary>
    /// Pushes the scorebug's team colours, team names and minimap number colours into
    /// ToasterReskinLoader (TRL), so the minimap, the team and position select screens, the Tab
    /// scoreboard, chat and the announcements match the broadcast scorebug. TRL's team colours are
    /// for the game's UI: jerseys and sticks are drawn from its textures and are not touched.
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
    /// THE VALUES ARE PUSHED ONE WAY, DELIBERATELY. While the toggle is on, the scorebug OWNS
    /// these values in TRL: it overwrites them and switches TRL's per-team colour flags on, because
    /// TRL defaults those to false and gates the colours behind them.
    ///
    /// Switching the toggle off releases the FLAGS - ReleaseTeamColors puts them back to false, the
    /// state TRL ships with, so it draws its own colours and minimap icons again - but it does NOT
    /// put TRL's previous colour VALUES back. Those stay in its profile, inert, and TRL's own menu
    /// is where they are set again. Minimap number colours have no flag at all, so they stay as
    /// pushed. See CustomBroadcastScoreboard.SyncToToasterReskinLoader for when the release fires;
    /// it is the on-to-off transition only, never the steady off state.
    ///
    /// Not restoring the values is a deliberate choice, not an oversight. A restore was tried and
    /// removed, because every version of it could hand back values the user never chose:
    ///   - the snapshot only lives in memory, while TRL writes the pushed values to disk on its own
    ///     schedule (SaveProfile / Settings.Save, from dozens of call sites including a preset
    ///     apply this mod itself triggers), so from the second session on it would "restore" the
    ///     scorebug's own colours as if they were TRL's;
    ///   - TRL replaces currentProfile and Settings.Current wholesale on load, on Reload and on
    ///     Reset-to-defaults, so a snapshot can be written back into a different object - in the
    ///     worst case stamping stale values over a reset the user just confirmed;
    ///   - a snapshot goes stale the moment the user edits those values in TRL's own menu while the
    ///     sync is on, and TRL saves on every keystroke.
    /// A restore that lies is worse than no restore. So off hands back the flags, which TRL has a
    /// documented default for, and leaves the values alone, which it does not - and the toggle
    /// defaults to OFF, so the scorebug never touches another mod's settings until it is asked to.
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
        /// The method TRL fills and clears a Tab scoreboard row with, or null on a build that has
        /// none. The team text colours follow it - see Client.Entry.Patches.TeamText.
        /// </summary>
        public static MethodInfo ScoreboardRowStyler
        {
            get
            {
                return _teamColorSwapperType != null
                    ? _teamColorSwapperType.GetMethod("ApplyScoreboardRowStyle", AnyStatic, null,
                        new[] { typeof(UnityEngine.UIElements.VisualElement) }, null)
                    : null;
            }
        }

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

                // One flag per team, and only for a team whose colour actually landed. These two
                // used to be set unconditionally, which is the worst thing this class can do on a
                // TRL build that has moved or retyped the colour fields: SetMember degrades to a
                // silent no-op by design, so the colour would not be written while custom team
                // colours were switched ON anyway - handing TRL a team colour nobody chose,
                // whatever the profile happened to hold. And because this is a one-way push, the
                // scorebug could not take it back; only TRL's own menu could.
                if (wroteBlue) SetMember(profile, "blueTeamColorEnabled", true);
                if (wroteRed) SetMember(profile, "redTeamColorEnabled", true);

                if (!wroteBlue && !wroteRed)
                {
                    Debug.LogWarning("[Scoreboard] TRL has no team colour fields on this build"
                        + " - nothing synced, and its custom team colours left as they were");
                    return;
                }

                Debug.Log("[Scoreboard] Synced team colors to TRL - Blue: " + blueHexColor + ", Red: " + redHexColor);
                NotifyTeamColorsChanged();
            }
            catch (Exception ex)
            {
                Debug.LogError("[Scoreboard] Error syncing colors to ToasterReskinLoader: " + ex);
            }
        }

        /// <summary>
        /// Switches TRL's two per-team custom colour flags back off and asks TRL to save and
        /// repaint. Returns false when TRL is absent or has no such flags.
        ///
        /// This is the one thing the scorebug can honestly hand back, and it is NOT the
        /// snapshot-and-restore the class remarks rule out. Those flags default to FALSE in TRL;
        /// nothing but this mod ever turns them on without the user asking. Putting them back to
        /// false is therefore writing TRL's own shipped default, not replaying a value from a
        /// snapshot that may be stale, may belong to a replaced profile object, or may be the
        /// scorebug's own colours read back a session later. TRL then draws its own team colours
        /// again, and the colour VALUES this mod wrote are left alone - they are inert behind a
        /// flag that is off, and TRL's menu is still where they are set.
        ///
        /// The caveat, which the panel states: somebody who switched TRL's custom team colours on
        /// themselves, before ever using the sync, loses that switch along with ours. There is no
        /// way to tell the two apart - the flag records no provenance.
        /// </summary>
        public static bool ReleaseTeamColors()
        {
            if (!_isToasterLoaded) return false;
            try
            {
                object profile = GetCurrentProfile();
                if (profile == null)
                {
                    Debug.LogWarning("[Scoreboard] ReskinProfileManager.currentProfile is null - cannot release team colors");
                    return false;
                }

                bool blue = SetMember(profile, "blueTeamColorEnabled", false);
                bool red = SetMember(profile, "redTeamColorEnabled", false);
                if (!blue && !red)
                {
                    Debug.LogWarning("[Scoreboard] TRL has no per-team colour flags on this build - nothing to release");
                    return false;
                }

                // Asked to save, because the flags are being cleared ONCE. The push does not need
                // this - it runs again on every rebuild, so TRL picking its own moment to write
                // the profile is good enough - but a single clear that TRL never saves would come
                // back the next time the profile loaded, and the icons with it. Best effort: a
                // build with no no-argument SaveProfile degrades to TRL's own save schedule.
                InvokeStatic(_profileManagerType, "SaveProfile");

                Debug.Log("[Scoreboard] Released TRL team colours - its custom team colours are off again");
                NotifyTeamColorsChanged();
                Scoreboard_ClientMod.ClearTeamFills();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[Scoreboard] Error releasing team colors back to ToasterReskinLoader: " + ex);
                return false;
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
