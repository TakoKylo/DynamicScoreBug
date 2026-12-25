// RulesetPenalties.cs - reads the Ruleset mod's penalty clocks.
//
// A server running Ruleset has every player on it running Ruleset too, and the client half keeps
// the clocks of the penalties being served: PenLabelUI.PenaltyTimers, which it draws as plain text
// along the bottom of the screen. That list is read here by reflection, so nothing is referenced
// and nothing breaks when the mod is not there or has moved on - the scorebug just has no clocks to
// show.
//
// Read only, with one exception that the user has to ask for: RULESET'S OWN CLOCKS can be hidden
// while the scorebug is showing the same ones, and is put back when that is switched off.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.Integration
{
    /// <summary>One penalty being served, or waiting to be.</summary>
    internal struct RulesetPenalty
    {
        public PlayerTeam Team;
        public string Position;
        public int Number;
        public float SecondsLeft;
    }

    internal static class RulesetPenalties
    {
        private const string AssemblyName = "oomtm450PuckMod_Ruleset";
        private const string LabelsType = "oomtm450PuckMod_Ruleset.UI.PenLabelUI";
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // How long to leave it before looking for the mod again. It is loaded with the game or when
        // a server asks for it, and walking every loaded assembly is not something to do per tick.
        private const float LookAgainAfter = 5f;

        private static float _nextLook;
        private static PropertyInfo _timers;
        private static PropertyInfo _labels;

        // The pieces of one entry, a (string, PausableTimer) tuple.
        private static FieldInfo _who, _timer;
        private static PropertyInfo _msLeft;

        private static bool _hidLabels;

        /// <summary>Whether the Ruleset mod has been found in this game.</summary>
        public static bool Installed
        {
            get { return Find(); }
        }

        private static bool Find()
        {
            if (_timers != null) return true;
            if (Time.unscaledTime < _nextLook) return false;
            _nextLook = Time.unscaledTime + LookAgainAfter;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name != AssemblyName) continue;
                Type labels = assembly.GetType(LabelsType, false);
                if (labels == null) continue;
                _timers = labels.GetProperty("PenaltyTimers", Any);
                _labels = labels.GetProperty("GameObject", Any);
            }
            return _timers != null;
        }

        /// <summary>
        /// The penalties on the clock now, in the order Ruleset lists them. False when they could
        /// not be read this time, which leaves the caller with the ones it had: the list is changed
        /// from a timer thread, and can be caught halfway.
        /// </summary>
        public static bool TryRead(List<RulesetPenalty> into)
        {
            into.Clear();
            if (!Find()) return true;

            try
            {
                var list = _timers.GetValue(null, null) as IEnumerable;
                if (list == null) return true;

                foreach (object entry in list)
                {
                    if (entry == null) continue;
                    if (_who == null)
                    {
                        _who = entry.GetType().GetField("Item1");
                        _timer = entry.GetType().GetField("Item2");
                        _msLeft = _timer.FieldType.GetProperty("MillisecondsLeft");
                    }

                    RulesetPenalty penalty;
                    if (!TryParseWho(_who.GetValue(entry) as string, out penalty)) continue;
                    object timer = _timer.GetValue(entry);
                    if (timer == null) continue;
                    penalty.SecondsLeft = (long)_msLeft.GetValue(timer, null) / 1000f;
                    if (penalty.SecondsLeft > 0f) into.Add(penalty);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>"B LW #11": the team, the position and the number.</summary>
        internal static bool TryParseWho(string who, out RulesetPenalty penalty)
        {
            penalty = new RulesetPenalty();
            if (string.IsNullOrEmpty(who)) return false;

            penalty.Team = who[0] == 'B' ? PlayerTeam.Blue : who[0] == 'R' ? PlayerTeam.Red : PlayerTeam.None;
            int hash = who.LastIndexOf('#');
            if (penalty.Team == PlayerTeam.None || hash < 1) return false;

            penalty.Position = who.Substring(1, hash - 1).Trim();
            return int.TryParse(who.Substring(hash + 1).Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out penalty.Number);
        }

        /// <summary>
        /// Hides Ruleset's own penalty clocks, or puts them back if this is what hid them. Called
        /// on every poll: Ruleset makes the labels afresh each time a server is joined.
        /// </summary>
        public static void HideLabels(bool hide)
        {
            if (!hide && !_hidLabels) return;
            try
            {
                if (!Find() || _labels == null) return;
                var holder = _labels.GetValue(null, null) as GameObject;
                if (holder == null) return;
                var document = holder.GetComponent<UIDocument>();
                if (document == null || document.rootVisualElement == null) return;

                document.rootVisualElement.style.display =
                    hide ? new StyleEnum<DisplayStyle>(DisplayStyle.None) : new StyleEnum<DisplayStyle>(StyleKeyword.Null);
                _hidLabels = hide;
            }
            catch (Exception)
            {
                // Another mod's window: leave it as it is.
            }
        }
    }
}
