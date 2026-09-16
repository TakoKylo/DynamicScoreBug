// ScoreboardUIManager.Controls.cs - the row builders every tab is made of.
//
// Each returns a themed row (ScorebugTheme.MakeRow) with a title/description column on the left
// and the control on the right, tagged for the SEARCH filter. Text and numeric fields commit on
// focus loss or Enter, not per keystroke: parsing every keystroke reformats the text out from
// under someone halfway through typing "-12", and a rebuild of the scorebug per keystroke was
// the old panel's biggest stutter.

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
        private const float CONTROL_CLUSTER_W = 340f;

        // ---- number helpers ----

        private static string Fmt(float value, string format)
        {
            return value.ToString(format ?? "0.##", CultureInfo.InvariantCulture);
        }

        private static bool TryParseFloat(string text, out float value)
        {
            if (!string.IsNullOrEmpty(text)) text = text.Trim().Replace(',', '.');
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static bool IsEnter(UITK.KeyDownEvent e)
        {
            return e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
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
        /// Pass enabled:false for a setting that cannot do anything right now, such as a
        /// ToasterReskinLoader toggle with TRL not installed. The row sinks to the disabled fill
        /// and its hover lift is left off, because a row that lights up under the cursor reads as
        /// clickable. The toggle itself is also disabled, so it cannot be flipped into a config
        /// value that would silently do nothing.
        /// </summary>
        private UITK.VisualElement MakeToggleRow(string title, string description, bool value, Action<bool> onChange, bool enabled = true)
        {
            var row = ScorebugTheme.MakeRow(enabled);
            MarkSearchable(row, title, description);
            row.Add(ScorebugTheme.MakeRowText(title, description));

            var toggle = new UITK.Toggle { value = value };
            ScorebugTheme.StyleToggle(toggle);
            toggle.RegisterValueChangedCallback(evt => { if (onChange != null) onChange(evt.newValue); });
            row.Add(toggle);

            if (!enabled)
            {
                ScorebugTheme.SetRowEnabledLook(row, false);
                toggle.SetEnabled(false);
            }
            return row;
        }

        /// <summary>
        /// Title on the left, then a fixed-width cluster of an editable value field and a slider,
        /// so the tracks line up down the tab whatever the titles measure. The slider updates
        /// live; the field commits on focus loss or Enter and clamps to the range.
        /// </summary>
        private UITK.VisualElement MakeSliderRow(string title, string description, float value, float min, float max,
            Action<float> onChange, string format = "0.##")
        {
            var row = ScorebugTheme.MakeRow();
            MarkSearchable(row, title, description);
            row.Add(ScorebugTheme.MakeRowText(title, description));

            var controls = new UITK.VisualElement();
            controls.style.flexDirection = UITK.FlexDirection.Row;
            controls.style.alignItems = UITK.Align.Center;
            controls.style.flexShrink = 0;
            controls.style.width = CONTROL_CLUSTER_W;

            var field = new UITK.TextField();
            field.value = Fmt(value, format);
            ScorebugTheme.StyleValueField(field, 64f, true);

            var slider = new UITK.Slider(min, max) { value = Mathf.Clamp(value, min, max) };
            slider.style.flexGrow = 1;
            slider.style.flexBasis = 0;
            ScorebugTheme.StyleSlider(slider);

            bool syncing = false;

            slider.RegisterValueChangedCallback(evt =>
            {
                if (syncing) return;
                float v = Mathf.Clamp(evt.newValue, min, max);
                syncing = true;
                field.SetValueWithoutNotify(Fmt(v, format));
                syncing = false;
                if (onChange != null) onChange(v);
            });

            Action commitField = () =>
            {
                if (syncing) return;
                float parsed;
                if (!TryParseFloat(field.value, out parsed))
                {
                    field.SetValueWithoutNotify(Fmt(slider.value, format));
                    return;
                }
                parsed = Mathf.Clamp(parsed, min, max);
                syncing = true;
                slider.SetValueWithoutNotify(parsed);
                field.SetValueWithoutNotify(Fmt(parsed, format));
                syncing = false;
                if (onChange != null) onChange(parsed);
            };
            field.RegisterCallback<UITK.FocusOutEvent>(_ => commitField());
            field.RegisterCallback<UITK.KeyDownEvent>(e =>
            {
                if (!IsEnter(e)) return;
                commitField();
                e.StopPropagation();
            });

            controls.Add(field);
            controls.Add(slider);
            row.Add(controls);
            return row;
        }

        /// <summary>A free-text field (team names, production staff). Commits on focus loss or
        /// Enter, and only when the text actually changed.</summary>
        private UITK.VisualElement MakeTextRow(string title, string description, string value, Action<string> onCommit, float width = 240f)
        {
            var row = ScorebugTheme.MakeRow();
            MarkSearchable(row, title, description);
            row.Add(ScorebugTheme.MakeRowText(title, description));

            var field = new UITK.TextField { value = value ?? "" };
            ScorebugTheme.StyleTextField(field);
            field.style.width = width;
            field.style.height = 32;
            field.style.flexShrink = 0;
            field.style.marginLeft = ScorebugTheme.GAP;
            field.style.marginRight = 0;

            string last = value ?? "";
            Action commit = () =>
            {
                string v = field.value ?? "";
                if (v == last) return;
                last = v;
                if (onCommit != null) onCommit(v);
            };
            field.RegisterCallback<UITK.FocusOutEvent>(_ => commit());
            field.RegisterCallback<UITK.KeyDownEvent>(e =>
            {
                if (!IsEnter(e)) return;
                commit();
                e.StopPropagation();
            });

            row.Add(field);
            return row;
        }

        /// <summary>A hand-built dropdown (ScorebugTheme.MakePicker) on the right of the row.</summary>
        private UITK.VisualElement MakePickerRow(string title, string description, List<string> choices, string current, Action<string> onChange, float minWidth = 260f)
        {
            var row = ScorebugTheme.MakeRow();
            MarkSearchable(row, title, description, current);
            row.Add(ScorebugTheme.MakeRowText(title, description));

            var opts = choices ?? new List<string>();

            // A configured value that is no longer among the choices (a logo file the user
            // deleted, a pack that was unsubscribed) has to stay visible and selected. Without
            // this the picker silently displays the FIRST entry as if it were the current value,
            // so the row claims a logo is in use that is not.
            string cur = current ?? "";
            if (cur.Length > 0 && !opts.Contains(cur))
            {
                opts = new List<string>(opts);
                opts.Insert(0, cur);
            }

            int index = Math.Max(0, opts.IndexOf(cur));
            var picker = ScorebugTheme.MakePicker(opts, index, onChange, minWidth);
            row.Add(picker);
            return row;
        }

        /// <summary>A label/description row with a single action button on the right.</summary>
        private UITK.VisualElement MakeButtonRow(string title, string description, string buttonText, Action onClick)
        {
            var row = ScorebugTheme.MakeRow();
            MarkSearchable(row, title, description);
            row.Add(ScorebugTheme.MakeRowText(title, description));

            var btn = new UITK.Button(() => { if (onClick != null) onClick(); }) { text = buttonText };
            ScorebugTheme.StyleCompactButton(btn);
            ScorebugTheme.AddButtonFlash(btn);
            row.Add(btn);
            return row;
        }

        /// <summary>
        /// A colour swatch, its hex field, and a PICK button that expands an inline HSV picker
        /// under the row. Hue-then-shade rather than three RGB sliders because that is how people
        /// think about a colour. The picker starts collapsed: two of these open at once would push
        /// the rest of the tab off screen.
        ///
        /// With allowEmpty the field may be cleared to mean "no override" (the minimap number
        /// colours fall back to the team text colour); the swatch then shows the bare plate.
        /// </summary>
        private UITK.VisualElement MakeColorRow(string title, string description, string currentHex, Action<string> onChanged, bool allowEmpty = false)
        {
            bool isEmpty = allowEmpty && string.IsNullOrWhiteSpace(currentHex);
            Color startColor = isEmpty ? Color.white : ParseHexOrWhite(currentHex);

            // The row is a column: the header line, then the picker that expands under it. The
            // hover swap is left off; a row that grows a panel under it is signposted by PICK.
            var container = ScorebugTheme.MakeRow(false);
            container.style.flexDirection = UITK.FlexDirection.Column;
            container.style.alignItems = UITK.Align.Stretch;
            MarkSearchable(container, title, description);

            var header = new UITK.VisualElement();
            header.style.flexDirection = UITK.FlexDirection.Row;
            header.style.alignItems = UITK.Align.Center;
            header.Add(ScorebugTheme.MakeRowText(title, description));

            // The colour sits on a light plate so a dark colour still reads as a swatch and an
            // empty override reads as "nothing here".
            var swatchPlate = new UITK.VisualElement();
            swatchPlate.style.width = 48;
            swatchPlate.style.height = 28;
            swatchPlate.style.flexShrink = 0;
            swatchPlate.style.backgroundColor = ScorebugTheme.TextMuted;
            ScorebugTheme.SetUniformRadius(swatchPlate, 4f);
            ScorebugTheme.SetUniformBorder(swatchPlate, 1f, ScorebugTheme.PanelBorder);

            var swatchFill = new UITK.VisualElement();
            swatchFill.style.flexGrow = 1;
            swatchPlate.Add(swatchFill);

            var hexField = new UITK.TextField();
            hexField.value = isEmpty ? "" : (NormalizeHex(currentHex) ?? "#FFFFFF");
            ScorebugTheme.StyleValueField(hexField, 88f, true);
            hexField.style.whiteSpace = UITK.WhiteSpace.NoWrap;

            var toggleButton = new UITK.Button { text = "Pick" };
            ScorebugTheme.StyleCompactButton(toggleButton);
            toggleButton.style.minWidth = 76;
            ScorebugTheme.AddButtonFlash(toggleButton);

            header.Add(swatchPlate);
            header.Add(hexField);
            header.Add(toggleButton);
            container.Add(header);

            var picker = new UITK.VisualElement();
            picker.style.flexDirection = UITK.FlexDirection.Column;
            picker.style.display = UITK.DisplayStyle.None;
            picker.style.marginTop = 8;
            container.Add(picker);

            float h, s, v;
            Color.RGBToHSV(startColor, out h, out s, out v);

            var hueSlider = MakePickerSlider("HUE", h, picker);
            var satSlider = MakePickerSlider("SATURATION", s, picker);
            var valSlider = MakePickerSlider("BRIGHTNESS", v, picker);

            bool syncing = false;

            // Single place that writes the swatch, the hex text and the config, so the sliders
            // and the typed field can never disagree about what the colour is.
            Action<Color, bool, bool> apply = (rgb, writeHexField, writeSliders) =>
            {
                string hex = "#" + ColorUtility.ToHtmlStringRGB(rgb);
                syncing = true;
                swatchFill.style.backgroundColor = new Color(rgb.r, rgb.g, rgb.b, 1f);
                if (writeHexField) hexField.SetValueWithoutNotify(hex);
                if (writeSliders)
                {
                    float nh, ns, nv;
                    Color.RGBToHSV(rgb, out nh, out ns, out nv);
                    hueSlider.SetValueWithoutNotify(nh);
                    satSlider.SetValueWithoutNotify(ns);
                    valSlider.SetValueWithoutNotify(nv);
                }
                syncing = false;
                if (onChanged != null) onChanged(hex);
            };

            Action applyFromSliders = () =>
            {
                if (syncing) return;
                apply(Color.HSVToRGB(hueSlider.value, satSlider.value, valSlider.value), true, false);
            };
            hueSlider.RegisterValueChangedCallback(_ => applyFromSliders());
            satSlider.RegisterValueChangedCallback(_ => applyFromSliders());
            valSlider.RegisterValueChangedCallback(_ => applyFromSliders());

            Action commitHex = () =>
            {
                if (syncing) return;
                string typed = hexField.value ?? "";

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
                    // Not a colour: put back what the sliders say rather than accept garbage.
                    hexField.SetValueWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(
                        Color.HSVToRGB(hueSlider.value, satSlider.value, valSlider.value)));
                    return;
                }
                apply(ParseHexOrWhite(normalized), true, true);
            };
            hexField.RegisterCallback<UITK.FocusOutEvent>(_ => commitHex());
            hexField.RegisterCallback<UITK.KeyDownEvent>(e =>
            {
                if (!IsEnter(e)) return;
                commitHex();
                e.StopPropagation();
            });

            toggleButton.clicked += () =>
            {
                bool open = picker.style.display == UITK.DisplayStyle.None;
                picker.style.display = open ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
                toggleButton.text = open ? "CLOSE" : "PICK";
            };

            // Paint the initial swatch without reporting a change, so merely opening the panel
            // does not rewrite the config file.
            swatchFill.style.backgroundColor = isEmpty ? Color.clear : new Color(startColor.r, startColor.g, startColor.b, 1f);

            return container;
        }

        /// <summary>One labelled channel slider inside an expanded colour picker.</summary>
        private UITK.Slider MakePickerSlider(string caption, float value, UITK.VisualElement parent)
        {
            var line = new UITK.VisualElement();
            line.style.flexDirection = UITK.FlexDirection.Row;
            line.style.alignItems = UITK.Align.Center;
            line.style.height = 30;

            var caLabel = ScorebugTheme.MakeLabel(caption, 11, ScorebugTheme.TextMuted);
            caLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            caLabel.style.letterSpacing = 1;
            caLabel.style.minWidth = 96;
            caLabel.style.maxWidth = 96;
            line.Add(caLabel);

            var slider = new UITK.Slider(0f, 1f);
            slider.style.flexGrow = 1;
            slider.style.flexBasis = 0;
            slider.value = Mathf.Clamp01(value);
            ScorebugTheme.StyleSlider(slider);
            line.Add(slider);

            parent.Add(line);
            return slider;
        }

        // ========== TILES (Tests tab) ==========

        /// <summary>A wrapping grid for action tiles.</summary>
        private static UITK.VisualElement MakeTileGrid()
        {
            var grid = new UITK.VisualElement();
            grid.style.flexDirection = UITK.FlexDirection.Row;
            grid.style.flexWrap = UITK.Wrap.Wrap;
            grid.style.marginBottom = 8;
            return grid;
        }

        /// <summary>
        /// A click-to-run tile, the MaxPractice recipe: a name over a small accent detail line,
        /// sized to wrap three or four across the panel.
        /// </summary>
        private UITK.Button MakeTile(string title, string detail, Action onClick)
        {
            var button = new UITK.Button();
            button.style.height = 52;
            button.style.minWidth = 158;
            button.style.flexGrow = 1;
            button.style.flexBasis = 158;
            button.style.marginLeft = 0;
            button.style.marginTop = 0;
            button.style.marginRight = 8;
            button.style.marginBottom = 8;
            button.style.paddingLeft = 12;
            button.style.paddingRight = 12;
            button.style.paddingTop = 6;
            button.style.paddingBottom = 6;
            button.style.backgroundColor = ScorebugTheme.RowBg;
            button.style.alignItems = UITK.Align.FlexStart;
            button.style.justifyContent = UITK.Justify.Center;
            ScorebugTheme.SetUniformRadius(button, ScorebugTheme.ROW_RADIUS);
            ScorebugTheme.SetUniformBorder(button, 1f, ScorebugTheme.SectionBorder);
            button.focusable = false;
            ScorebugTheme.ForceUIFont(button);
            MarkSearchable(button, title, detail);

            var name = new UITK.Label(title);
            name.style.fontSize = 14;
            name.style.color = ScorebugTheme.TextPrimary;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.whiteSpace = UITK.WhiteSpace.Normal;
            name.pickingMode = UITK.PickingMode.Ignore;
            ScorebugTheme.ForceUIFont(name);
            button.Add(name);

            if (!string.IsNullOrEmpty(detail))
            {
                var sub = new UITK.Label(detail);
                sub.style.fontSize = 11;
                sub.style.color = ScorebugTheme.Accent;
                sub.style.marginTop = 2;
                sub.pickingMode = UITK.PickingMode.Ignore;
                ScorebugTheme.ForceUIFont(sub);
                button.Add(sub);
            }

            button.clicked += () =>
            {
                try { if (onClick != null) onClick(); }
                catch (Exception e) { Debug.LogWarning("[Scoreboard] Test action failed: " + e.Message); }
            };
            ScorebugTheme.AddButtonFlash(button, ScorebugTheme.RowBg);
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
