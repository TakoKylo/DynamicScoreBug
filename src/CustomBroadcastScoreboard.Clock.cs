// CustomBroadcastScoreboard.Clock.cs - hundredths of a second on the clock in the last minute.
//
// The game has no fraction of a second to give. GameState.Tick is a whole number the server
// lowers once a second, and the ticker that knows how far through the second it is runs on the
// server alone. So the fraction is counted here, from the moment each tick arrives, and every
// tick starts it over - it can never drift more than one tick's network jitter from the server.
//
// Tick is also not "seconds left" but "whole seconds left after this one": a period sits on 0
// for a full second before the horn. Tick 45 is therefore 45.99 down to 45.00, and the clock
// reaches 00.00 as the period ends rather than a second early.

using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        private const int FinalMinuteSeconds = 60;

        // The last clock the game published, and when it arrived. Unscaled time, because the
        // server's ticker ignores the goal slow motion.
        private GamePhase _clockPhase = GamePhase.None;
        private int _clockTick;
        private float _clockTickAt;

        /// <summary>The hundredths last written, or -1 while the clock is showing mm:ss.</summary>
        private int _hundredthsDrawn = -1;

        // The tag that gives every digit the same width, and the label it was measured on.
        private string _digitCell = "";
        private Label _digitCellLabel;

        /// <summary>"00" to "99", so a clock that changes every frame does not format numbers.</summary>
        private static readonly string[] _twoDigits = BuildTwoDigits();

        private static string[] BuildTwoDigits()
        {
            var pairs = new string[100];
            for (int i = 0; i < pairs.Length; i++) pairs[i] = i.ToString("00", CultureInfo.InvariantCulture);
            return pairs;
        }

        /// <summary>Takes the clock from a game state and draws it.</summary>
        private void SetClock(GameState state)
        {
            // Only a tick that moved starts a new second. States are republished for scores and
            // re-read after a rebuild, and neither says anything about the clock.
            if (state.Tick != _clockTick || state.Phase != _clockPhase)
            {
                _clockTick = state.Tick;
                _clockPhase = state.Phase;
                _clockTickAt = Time.unscaledTime;
            }
            DrawClock();
        }

        /// <summary>Stops the count when the server is left, so it does not run on in the menu.</summary>
        private void StopClock()
        {
            _clockPhase = GamePhase.None;
            DrawClock();
        }

        /// <summary>
        /// One frame of the clock. Two tests and out for all but the last minute; the second one
        /// is what puts mm:ss back when the setting is switched off with the clock stopped.
        /// </summary>
        private void TickClock()
        {
            if (ShowsHundredths() || _hundredthsDrawn >= 0) DrawClock();
        }

        private void DrawClock()
        {
            if (ShowsHundredths()) SetTimeHundredths(HundredthsLeft(_clockTick, Time.unscaledTime - _clockTickAt));
            else SetTime(_clockTick);
        }

        /// <summary>
        /// Only in a period or the warm-up. Tick counts down whatever phase the game is in, and a
        /// face-off's four seconds written as 04.53 read as most of a period. A shootout is left
        /// out because its mod stops the game's ticker and writes its own seconds, rounded up, so
        /// there is no second here to count through.
        /// </summary>
        private bool ShowsHundredths()
        {
            return config != null && config.hundredthsInFinalMinute
                && (_clockPhase == GamePhase.Play || _clockPhase == GamePhase.Warmup)
                && _clockTick >= 0 && _clockTick < FinalMinuteSeconds
                && !isShootoutActive && !shootoutLabelOverride;
        }

        /// <summary>
        /// Hundredths left on the clock. Held at the bottom of the second when the next tick is
        /// late, which is also what a paused game looks like from here.
        /// </summary>
        private static int HundredthsLeft(int tick, float sinceTick)
        {
            return tick * 100 + Mathf.Clamp(Mathf.FloorToInt((1f - sinceTick) * 100f), 0, 99);
        }

        /// <summary>ss.hh, the final minute's answer to <see cref="SetTime"/>.</summary>
        private void SetTimeHundredths(int hundredths)
        {
            if (timeLabel == null)
            {
                _timeLabelDrawn = null;
                _hundredthsDrawn = -1;
                return;
            }

            if (hundredths == _hundredthsDrawn && ReferenceEquals(timeLabel, _timeLabelDrawn)) return;
            _hundredthsDrawn = hundredths;
            _timeLabelDrawn = timeLabel;
            _timeDrawn = int.MinValue; // so SetTime writes when mm:ss comes back

            timeLabel.text = FormatHundredths(hundredths, DigitCell());
        }

        private static string FormatHundredths(int hundredths, string digitCell)
        {
            string seconds = _twoDigits[hundredths / 100];
            string rest = _twoDigits[hundredths % 100];
            if (digitCell.Length == 0) return seconds + "." + rest;
            return digitCell + seconds + "</mspace>." + digitCell + rest + "</mspace>";
        }

        /// <summary>
        /// The opening tag that sets digits in cells as wide as the font's widest one, or nothing
        /// for a font whose digits already match. The clock is centred, so in a font with a
        /// narrow 1 the whole of it would shake from side to side as the hundredths ran.
        ///
        /// Measured rather than assumed because FONT can be anything installed in Windows, and
        /// once per label because a new font always comes with a new label.
        /// </summary>
        private string DigitCell()
        {
            if (ReferenceEquals(timeLabel, _digitCellLabel)) return _digitCell;

            float size = timeLabel.resolvedStyle.fontSize;
            if (timeLabel.panel == null || !(size > 0f)) return ""; // not laid out yet, ask again

            float widest = 0f, narrowest = float.MaxValue;
            for (char digit = '0'; digit <= '9'; digit++)
            {
                // Ten at a time: a measurement is rounded up to a whole pixel, which is most of
                // the difference being looked for on a single digit.
                float width = timeLabel.MeasureTextSize(new string(digit, 10),
                    0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x / 10f;
                if (!(width > 0f)) return ""; // no font on it yet
                widest = Mathf.Max(widest, width);
                narrowest = Mathf.Min(narrowest, width);
            }

            _digitCellLabel = timeLabel;
            _digitCell = widest - narrowest < size * 0.02f
                ? ""
                : "<mspace=" + (widest / size).ToString("0.###", CultureInfo.InvariantCulture) + "em>";
            return _digitCell;
        }
    }
}
