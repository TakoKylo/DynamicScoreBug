// ScoreboardUIManager.Controls.cs - the row builders every tab is made of.
//
// Each returns one of the game's SETTINGS rows (see GameUI.cs): the setting's name as the row's
// label, the game's own control on the right, and the description in the game's "i" tip, shown
// on hover. Every row is tagged for the SEARCH filter.
//
// Text and hex fields commit on focus loss or Enter, not per keystroke: parsing every keystroke
// reformats the text out from under someone halfway through typing, and a rebuild of the
// scorebug per keystroke was the old panel's biggest stutter.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        // ---- number helpers ----

        private static string Fmt(float value, string format)
        {
            return value.ToString(format ?? "0.##", CultureInfo.InvariantCulture);
        }

        // Decimal places a format like "0.##" allows, for rounding a slider's value.
        private static int DecimalsOf(string format)
        {
            if (string.IsNullOrEmpty(format)) return 2;
            int dot = format.IndexOf('.');
            return dot < 0 ? 0 : format.Length - dot - 1;
        }

        // ---- hex helpers ----

        private static string NormalizeHex(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string normalized = value.Trim();
            if (!normalized.StartsWith("#")) normalized = "#" + normalized;
            Color parsed;
            if (!ColorUtility.TryParseHtmlString(normalized, out parsed)) return null;
            return "#" + ColorUtility.ToHtmlStringRGB(parsed);
        }

        private static Color ParseHexOrWhite(string hex)
        {
            string normalized = NormalizeHex(hex);
            Color parsed;
            if (normalized != null && ColorUtility.TryParseHtmlString(normalized, out parsed)) return parsed;
            return Color.white;
        }

        // ========== ROWS ==========

        /// <summary>
        /// The game's checkbox row. Pass enabled:false for a setting that cannot do anything right
        /// now, such as a ToasterReskinLoader toggle with TRL not installed: the row takes the
        /// theme's disabled look and cannot be flipped into a config value that would silently do
        /// nothing.
        /// </summary>
        private UITK.VisualElement MakeToggleRow(string title, string description, bool value, Action<bool> onChange, bool enabled = true)
        {
            UITK.Toggle toggle;
            return MakeToggleRow(title, description, value, onChange, out toggle, enabled);
        }

        /// <summary>
        /// The same row, handing back the checkbox itself, for the few settings something else in
        /// the panel can switch. Write to it with SetValueWithoutNotify and do the save by hand:
        /// assigning value fires the change callback, so the row would run the very handler the
        /// caller has just finished running.
        /// </summary>
        private UITK.VisualElement MakeToggleRow(string title, string description, bool value,
            Action<bool> onChange, out UITK.Toggle toggle, bool enabled = true)
        {
            var row = GameUI.ToggleInput(title, value, onChange, out toggle);
            GameUI.AddInfoTip(row, description);
            MarkSearchable(row, title, description);
            if (!enabled) row.SetEnabled(false);
            return row;
        }

        /// <summary>
        /// The game's slider with its number field. The slider updates live; a typed value is
        /// clamped to the range. Pass enabled:false for a setting the active scorebug style has
        /// no part for: the row takes the theme's disabled look and keeps its stored value, so
        /// switching back to a style that uses it brings the number back untouched.
        /// </summary>
        private UITK.VisualElement MakeSliderRow(string title, string description, float value, float min, float max,
            Action<float> onChange, string format = "0.##", bool enabled = true)
        {
            UITK.Slider slider;
            var row = GameUI.SliderInput(title, min, max, value, DecimalsOf(format), onChange, out slider);
            GameUI.AddInfoTip(row, description);
            MarkSearchable(row, title, description);
            if (!enabled) row.SetEnabled(false);
            return row;
        }

        /// <summary>A free-text field (team names, production staff). Commits on focus loss or
        /// Enter, and only when the text actually changed.</summary>
        private UITK.VisualElement MakeTextRow(string title, string description, string value, Action<string> onCommit,
            bool enabled = true)
        {
            UITK.TextField field;
            return MakeTextRow(title, description, value, onCommit, out field, null, enabled);
        }

        /// <summary>The same row with something to show while it is empty, handing back the field.</summary>
        private UITK.VisualElement MakeTextRow(string title, string description, string value, Action<string> onCommit,
            out UITK.TextField field, string placeholder, bool enabled = true)
        {
            string last = value ?? "";
            var row = GameUI.TextFieldInput(title, last, v =>
            {
                if (v == last) return;
                last = v;
                if (onCommit != null) onCommit(v);
            }, out field, placeholder, true);
            GameUI.AddInfoTip(row, description);
            MarkSearchable(row, title, description);
            if (!enabled) row.SetEnabled(false);
            return row;
        }

        /// <summary>The game's dropdown row.</summary>
        private UITK.VisualElement MakePickerRow(string title, string description, List<string> choices, string current,
            Action<string> onChange, bool enabled = true)
        {
            var opts = choices ?? new List<string>();

            // A configured value that is no longer among the choices (a logo file the user
            // deleted, a pack that was unsubscribed) has to stay visible and selected. Without
            // this the dropdown would show the FIRST entry as if it were the current value, so
            // the row would claim a logo is in use that is not.
            string cur = current ?? "";
            if (cur.Length > 0 && !opts.Contains(cur))
            {
                opts = new List<string>(opts);
                opts.Insert(0, cur);
            }
            string shown = cur.Length > 0 ? cur : (opts.Count > 0 ? opts[0] : "");

            UITK.DropdownField dropdown;
            var row = GameUI.DropdownInput(title, opts, shown, onChange, out dropdown);
            GameUI.AddInfoTip(row, description);
            MarkSearchable(row, title, description, current);
            if (!enabled) row.SetEnabled(false);
            return row;
        }

        /// <summary>
        /// A line of explanatory text that behaves as a row: it is tagged for SEARCH, so a setting
        /// that has moved to another tab can still be found by its old name and point at where it
        /// went, rather than returning nothing.
        /// </summary>
        private static UITK.VisualElement MakeNoteRow(string text, string searchTerms)
        {
            var note = GameUI.Note(text);
            note.style.marginTop = 0;
            MarkSearchable(note, text, searchTerms);
            return note;
        }

        /// <summary>
        /// A row of buttons, left-aligned the way PlayerQoL places its ADD buttons under a table.
        /// The search terms make the row findable even though it has no label of its own.
        /// </summary>
        private static UITK.VisualElement MakeActionsRow(string[] searchTerms, params UITK.Button[] buttons)
        {
            var row = GameUI.Row(wrap: true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                if (i > 0) buttons[i].style.marginLeft = 8;
                row.Add(buttons[i]);
            }
            if (searchTerms != null) MarkSearchable(row, searchTerms);
            return row;
        }

        /// <summary>
        /// A colour: the hex as the game's text field, a swatch, and a PICK button that opens a
        /// picker under the row, made of the game's sliders. The game has no colour control, so
        /// this is the one row built from parts. Hue, saturation and brightness come first because
        /// that is how people think about a colour; red, green and blue under them, on the same
        /// 0 to 255 ToasterReskinLoader's own sliders use, are for copying one across. The
        /// picker starts closed: two open at once would push the rest of the tab off screen.
        ///
        /// With allowEmpty the field may be cleared to mean "no override" (the minimap number
        /// colours fall back to the team text colour); the swatch then shows the bare plate.
        /// </summary>
        private UITK.VisualElement MakeColorRow(string title, string description, string currentHex,
            Action<string> onChanged, bool allowEmpty = false, bool enabled = true)
        {
            bool isEmpty = allowEmpty && string.IsNullOrWhiteSpace(currentHex);
            Color startColor = isEmpty ? Color.white : ParseHexOrWhite(currentHex);

            // The row is a column: the field line, then the picker that opens under it.
            var container = new UITK.VisualElement();
            container.style.flexDirection = UITK.FlexDirection.Column;
            MarkSearchable(container, title, description);

            var line = GameUI.Row();

            UITK.TextField hexField;
            var fieldRow = GameUI.TextFieldInput(title, isEmpty ? "" : (NormalizeHex(currentHex) ?? "#FFFFFF"),
                null, out hexField, allowEmpty ? "NONE" : null, true);
            fieldRow.style.flexGrow = 1;
            fieldRow.style.flexShrink = 1;
            fieldRow.style.minWidth = 0;
            GameUI.AddInfoTip(fieldRow, description);
            line.Add(fieldRow);

            UITK.VisualElement swatchFill;
            var swatch = GameUI.Swatch(out swatchFill);
            swatch.style.marginLeft = 8;
            line.Add(swatch);

            var pickButton = GameUI.Button("PICK", null, small: true);
            pickButton.style.marginLeft = 8;
            line.Add(pickButton);
            container.Add(line);

            var picker = new UITK.VisualElement();
            picker.style.flexDirection = UITK.FlexDirection.Column;
            picker.style.display = UITK.DisplayStyle.None;
            picker.style.marginTop = 8;
            container.Add(picker);

            float h, s, v;
            Color.RGBToHSV(startColor, out h, out s, out v);

            bool syncing = false;
            UITK.Slider hueSlider = null, satSlider = null, valSlider = null;
            UITK.Slider redSlider = null, greenSlider = null, blueSlider = null;

            // Single place that writes the swatch, the hex text and the config, so the two sets of
            // sliders and the typed field can never disagree about what the colour is. The set
            // being dragged is the one left alone: writing back to it would fight the drag.
            Action<Color, bool, bool, bool> apply = (rgb, writeHexField, writeHsv, writeRgb) =>
            {
                string hex = "#" + ColorUtility.ToHtmlStringRGB(rgb);
                syncing = true;
                swatchFill.style.backgroundColor = new Color(rgb.r, rgb.g, rgb.b, 1f);
                if (writeHexField) hexField.SetValueWithoutNotify(hex);
                if (writeHsv)
                {
                    float nh, ns, nv;
                    Color.RGBToHSV(rgb, out nh, out ns, out nv);
                    // A grey has no hue and black has no saturation either. Both read back as 0,
                    // so a red slider crossing a grey would throw HUE to red and leave it there.
                    // Rounded to what a drag gives: the readout prints whatever it is handed, and
                    // 0.1666667 runs out of its box.
                    if (ns > 0f && nv > 0f) hueSlider.SetValueWithoutNotify(Round3(nh));
                    if (nv > 0f) satSlider.SetValueWithoutNotify(Round3(ns));
                    valSlider.SetValueWithoutNotify(Round3(nv));
                }
                if (writeRgb)
                {
                    redSlider.SetValueWithoutNotify(Mathf.Round(rgb.r * 255f));
                    greenSlider.SetValueWithoutNotify(Mathf.Round(rgb.g * 255f));
                    blueSlider.SetValueWithoutNotify(Mathf.Round(rgb.b * 255f));
                }
                syncing = false;
                if (onChanged != null) onChanged(hex);
            };

            Action<float> applyFromHsv = _ =>
            {
                if (syncing) return;
                apply(Color.HSVToRGB(hueSlider.value, satSlider.value, valSlider.value), true, false, true);
            };
            Action<float> applyFromRgb = _ =>
            {
                if (syncing) return;
                apply(new Color(redSlider.value / 255f, greenSlider.value / 255f, blueSlider.value / 255f),
                    true, true, false);
            };
            picker.Add(GameUI.SliderInput("HUE", 0f, 1f, h, 3, applyFromHsv, out hueSlider));
            picker.Add(GameUI.SliderInput("SATURATION", 0f, 1f, s, 3, applyFromHsv, out satSlider));
            picker.Add(GameUI.SliderInput("BRIGHTNESS", 0f, 1f, v, 3, applyFromHsv, out valSlider));
            picker.Add(GameUI.SliderInput("RED", 0f, 255f, startColor.r * 255f, 0, applyFromRgb, out redSlider));
            picker.Add(GameUI.SliderInput("GREEN", 0f, 255f, startColor.g * 255f, 0, applyFromRgb, out greenSlider));
            picker.Add(GameUI.SliderInput("BLUE", 0f, 255f, startColor.b * 255f, 0, applyFromRgb, out blueSlider));
            GameUI.SpaceRows(picker);

            // The field is delayed, so this runs on Enter or when it loses focus.
            hexField.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != hexField || syncing) return;
                string typed = evt.newValue ?? "";

                if (allowEmpty && string.IsNullOrWhiteSpace(typed))
                {
                    hexField.SetValueWithoutNotify("");
                    swatchFill.style.backgroundColor = Color.clear;
                    if (onChanged != null) onChanged("");
                    return;
                }

                string normalized = NormalizeHex(typed);
                if (normalized == null)
                {
                    // Not a colour: put back what the sliders say rather than accept garbage. The
                    // RGB ones, because those are whole steps of the hex itself.
                    hexField.SetValueWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(new Color(
                        redSlider.value / 255f, greenSlider.value / 255f, blueSlider.value / 255f)));
                    return;
                }
                apply(ParseHexOrWhite(normalized), true, true, true);
            });

            pickButton.clicked += () =>
            {
                bool open = picker.style.display == UITK.DisplayStyle.None;
                picker.style.display = open ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
                GameUI.SetText(pickButton, open ? "CLOSE" : "PICK");
            };

            // Paint the initial swatch without reporting a change, so merely opening the panel
            // does not rewrite the config file.
            swatchFill.style.backgroundColor = isEmpty ? Color.clear : new Color(startColor.r, startColor.g, startColor.b, 1f);

            // Disabled covers the whole row including the PICK button and the picker under it, so
            // a colour the active style never draws cannot be edited by mistake. The stored hex is
            // untouched and comes back with the style that uses it.
            if (!enabled) container.SetEnabled(false);

            return container;
        }

        private static float Round3(float value)
        {
            return Mathf.Round(value * 1000f) / 1000f;
        }

        // ========== BUTTON GRID (Tests tab) ==========

        /// <summary>A wrapping grid of game buttons.</summary>
        private static UITK.VisualElement MakeButtonGrid()
        {
            var grid = GameUI.Row(wrap: true);
            grid.style.alignItems = UITK.Align.Stretch;
            return grid;
        }

        /// <summary>A click-to-run game button, sized to wrap four across the window.</summary>
        private UITK.Button MakeTestButton(string label, string detail, Action onClick)
        {
            var button = GameUI.Button(label, () =>
            {
                try { if (onClick != null) onClick(); }
                catch (Exception e) { Debug.LogWarning("[Scoreboard] Test action failed: " + e.Message); }
            });
            button.style.flexGrow = 1;
            button.style.flexBasis = 176;
            button.style.marginRight = 8;
            button.style.marginBottom = 8;
            MarkSearchable(button, label, detail);
            return button;
        }

        // ========== LOGO FILES ==========

        private List<string> GetLogoFiles()
        {
            var logoFiles = new List<string>();
            try
            {
                string logoDir = ScoreboardPaths.LogosDir;
                if (Directory.Exists(logoDir))
                {
                    foreach (var file in Directory.GetFiles(logoDir, "*.png"))
                        logoFiles.Add(Path.GetFileName(file));
                }
                logoFiles.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to scan logo directory: " + e);
            }

            if (logoFiles.Count == 0)
            {
                logoFiles.Add("leaguelogo.png");
                logoFiles.Add("blueteamlogo.png");
                logoFiles.Add("redteamlogo.png");
            }
            return logoFiles;
        }
    }
}
