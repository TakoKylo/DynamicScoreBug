// GameUI.cs - the game's own UI controls (Puck.UI.dll), for the config panel.
//
// The config panel is built the way PlayerQoL builds its panel: a game Window where MATCH HISTORY
// sits, Unity's TabView (what the game's SETTINGS window uses), the game's UniversalButton, Table
// and Badge, and the SETTINGS rows' markup for sliders, checkboxes, text fields and dropdowns. The
// game styles every one of them through its global theme, so the panel looks like one of the
// game's own windows and follows the game when it is restyled.
//
// Nothing here picks a colour or font of its own, except for the two things the game has no
// control for: the colour swatch and the reorder chevrons.
//
// Ported from PlayerQoL's UI.GameKit.cs (PoncePlayerInput). Keep the two in step.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;
using PUI = global::UI;

namespace CustomScoreboard.UI
{
    internal static class GameUI
    {
        // ---------------- the panel's font ----------------

        /// <summary>
        /// The font the game draws its own UI in, for the elements the scorebug builds by hand
        /// rather than from a game control. Falls back to Arial, which is what every caller did
        /// separately before this was one method: the lookup was written out three times - twice
        /// in the scorebug, once more for the preview - and a fallback written three times is one
        /// that differs in two of them sooner or later.
        /// </summary>
        public static UnityEngine.Font PanelFont()
        {
            try
            {
                var panelSettings = GameAccess.PanelSettings;
                if (panelSettings != null && panelSettings.textSettings != null)
                {
                    var fontAsset = panelSettings.textSettings.defaultFontAsset;
                    if (fontAsset != null && fontAsset.sourceFontFile != null)
                        return fontAsset.sourceFontFile;
                }
            }
            catch { }

            return UnityEngine.Font.CreateDynamicFontFromOSFont("Arial", 14);
        }

        /// <summary>
        /// The same font as a TextCore asset: what UI Toolkit actually paints text with in Unity
        /// 6, and what style.unityFontDefinition takes. PanelFont above hands back the legacy
        /// Font inside this asset, which is all the old UI system needed; a label drawn in a font
        /// the panel does not already have needs the asset itself - see UI.ScorebugFont.
        /// Null when the panel has no text settings, in which case callers fall back to the Font.
        /// </summary>
        public static UnityEngine.TextCore.Text.FontAsset PanelFontAsset()
        {
            try
            {
                var panelSettings = GameAccess.PanelSettings;
                if (panelSettings != null && panelSettings.textSettings != null)
                    return panelSettings.textSettings.defaultFontAsset;
            }
            catch { }
            return null;
        }

        // ---------------- buttons ----------------

        // The UniversalButton template the game's context menu builds its items from.
        private static readonly FieldInfo ButtonAssetField =
            typeof(UIContextMenu).GetField("universalButtonAsset", BindingFlags.Instance | BindingFlags.NonPublic);
        private static UITK.VisualTreeAsset _buttonAsset;

        private static UITK.VisualTreeAsset ButtonAsset
        {
            get
            {
                if (_buttonAsset == null && ButtonAssetField != null)
                {
                    try
                    {
                        var menu = GameAccess.View<UIContextMenu>();
                        if (menu != null) _buttonAsset = ButtonAssetField.GetValue(menu) as UITK.VisualTreeAsset;
                    }
                    catch { }
                }
                return _buttonAsset;
            }
        }

        /// <summary>
        /// A game button: a UniversalButton from the game's own template, so it has the game's
        /// fill, hover and sizes. Without the template it is put together from the same parts.
        /// </summary>
        public static UITK.Button Button(string text, Action onClick, bool primary = false, bool small = false)
        {
            PUI.UniversalButton button = null;
            var asset = ButtonAsset;
            if (asset != null)
            {
                try
                {
                    button = asset.Instantiate().Q<PUI.UniversalButton>();
                    if (button != null) button.RemoveFromHierarchy();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Scoreboard] Game button template failed: " + e.Message);
                    button = null;
                }
            }
            if (button == null)
            {
                // The template's parts: an icon slot, and the "TextLabel" the button writes LabelText into.
                button = new PUI.UniversalButton();
                button.Add(new PUI.Icon { pickingMode = UITK.PickingMode.Ignore });
                button.Add(new UITK.Label { name = "TextLabel", pickingMode = UITK.PickingMode.Ignore });
            }
            button.LabelText = text ?? "";
            button.Size = small ? PUI.UniversalButtonSize.Small : PUI.UniversalButtonSize.Medium;
            button.ButtonStyle = primary ? PUI.UniversalButtonStyle.Primary : PUI.UniversalButtonStyle.Default;
            if (onClick != null) button.clicked += onClick;
            return button;
        }

        /// <summary>Change a button's text. A UniversalButton shows its LabelText, not Button.text.</summary>
        public static void SetText(UITK.Button button, string text)
        {
            var universal = button as PUI.UniversalButton;
            if (universal != null) universal.LabelText = text ?? "";
            else if (button != null) button.text = text ?? "";
        }

        /// <summary>The primary (white) look the game gives a window's main action.</summary>
        public static void SetPrimary(UITK.Button button, bool primary)
        {
            var universal = button as PUI.UniversalButton;
            if (universal != null)
                universal.ButtonStyle = primary ? PUI.UniversalButtonStyle.Primary : PUI.UniversalButtonStyle.Default;
        }

        // The theme's shade for controls that sit on a table row (the key boxes in its keybind
        // settings rows); the default button grey is the row's own colour.
        private static readonly Color RowControlColor = new Color(0.176f, 0.176f, 0.176f, 1f);

        /// <summary>
        /// A small game button for inside a table row: the darker in-row shade at rest, and the
        /// theme's own white hover fill (the inline colour is lifted while hovered).
        /// </summary>
        public static UITK.Button RowButton(string text, Action onClick)
        {
            var button = Button(text, onClick, small: true);
            button.style.backgroundColor = RowControlColor;
            button.RegisterCallback<PointerEnterEvent>(_ => button.style.backgroundColor = StyleKeyword.Null);
            button.RegisterCallback<PointerLeaveEvent>(_ => button.style.backgroundColor = RowControlColor);
            return button;
        }

        /// <summary>
        /// An in-row button with an up or down chevron, drawn with two borders rather than a
        /// triangle glyph the game's font may not have. The chevron follows the button's text:
        /// white at rest, black on the theme's white hover fill.
        /// </summary>
        public static UITK.Button ChevronButton(bool up, Action onClick)
        {
            var button = RowButton("", onClick);
            button.style.minWidth = 32;

            var chevron = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            chevron.style.width = 8;
            chevron.style.height = 8;
            chevron.style.alignSelf = Align.Center;
            chevron.style.marginTop = up ? 4 : -4;
            if (up)
            {
                chevron.style.borderTopWidth = 2;
                chevron.style.borderLeftWidth = 2;
            }
            else
            {
                chevron.style.borderBottomWidth = 2;
                chevron.style.borderRightWidth = 2;
            }
            chevron.style.rotate = new UITK.Rotate(new UITK.Angle(45f, UITK.AngleUnit.Degree));
            SetBorderColor(chevron, Color.white);
            button.RegisterCallback<PointerEnterEvent>(_ => SetBorderColor(chevron, Color.black));
            button.RegisterCallback<PointerLeaveEvent>(_ => SetBorderColor(chevron, Color.white));
            button.Add(chevron);
            return button;
        }

        private static void SetBorderColor(UITK.VisualElement element, Color color)
        {
            element.style.borderTopColor = color;
            element.style.borderRightColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
        }

        // ---------------- tables (the game's Table, as in MATCH HISTORY) ----------------

        public static PUI.TableColumn Column(string name, string title, float width = 0f, float grow = 0f,
                                             bool fit = false, float minWidth = 0f)
        {
            var column = new PUI.TableColumn { name = name };
            column.Title = title ?? "";
            if (width > 0f) column.Width = width;
            if (grow > 0f)
            {
                column.Grow = grow;
                // Grow from zero, not from the title's width, so the columns split the row by
                // their grow alone and a longer title doesn't push the next column along.
                column.style.flexBasis = 0;
            }
            if (fit) column.Fit = true;

            // A floor under a growing column, so a column that only ever gets what the rigid
            // columns leave over cannot be squeezed down to nothing. Set last: TableColumn's
            // Width, Grow and Fit setters each re-run ApplyLayout, which writes minWidth itself.
            // Kept on the column as well, because AddRow has to put the same floor on each cell.
            if (minWidth > 0f)
            {
                column.style.minWidth = minWidth;
                column.userData = minWidth;
            }
            return column;
        }

        public static PUI.Table Table(bool interactive, params PUI.TableColumn[] columns)
        {
            var table = new PUI.Table { Interactive = interactive };
            for (int i = 0; i < columns.Length; i++) table.Add(columns[i]); // Table.Add puts columns in its header
            return table;
        }

        /// <summary>
        /// Add a hand-built row to a game Table: one cell per column, laid out by the column the
        /// same way TableRows does it. Used for rows that hold editable controls.
        /// </summary>
        public static UITK.VisualElement AddRow(PUI.Table table, params UITK.VisualElement[] contents)
        {
            var row = new UITK.VisualElement();
            row.AddToClassList("table-row");
            var columns = table.GetColumns();
            for (int i = 0; i < columns.Count; i++)
            {
                var cell = new PUI.ChildClassifier { name = columns[i].name };
                cell.AddToClassList("table-cell");
                cell.style.flexDirection = FlexDirection.Row;
                cell.style.alignItems = Align.Center;
                columns[i].ApplyLayout(cell);
                if (columns[i].Grow > 0f) cell.style.flexBasis = 0;   // same as the header (see Column)
                // ApplyLayout has just written minWidth, so the column's floor goes on after it.
                if (columns[i].userData is float columnMin && columnMin > 0f) cell.style.minWidth = columnMin;
                if (i < contents.Length && contents[i] != null) cell.Add(contents[i]);
                row.Add(cell);
            }
            table.RowContainer.Add(row);
            // "fit" columns size to their widest cell, so they need to know about this row's cells
            for (int i = 0; i < columns.Count; i++)
                if (columns[i].Fit) columns[i].RegisterCell(row[i]);
            return row;
        }

        // ---------------- inputs: the game's SETTINGS row markup ----------------
        //
        // The game's SETTINGS rows are template instances:
        //   TemplateContainer (.small etc.) > #SliderInput.slider-input > Slider#Slider.input-panel
        //   TemplateContainer               > #ToggleInput.toggle-input > Toggle#Toggle.input-panel
        //   TemplateContainer               > #TextFieldInput.text-field-input > TextField#TextField.input-panel
        //   TemplateContainer               > #DropdownInput.dropdown-input > DropdownField#Dropdown.input-panel
        // and the theme styles them through those classes. Building the same tree gives the game's
        // own slider, checkbox, text field and dropdown. Look classes the theme knows, set on the
        // outer element: "small" narrow input, "full" input fills the row (no label), "bare" no
        // panel background or padding (for rows that already sit on a panel, like table cells).
        // "boxed" is ours: the theme's own input box, kept, with only the row plate around it
        // taken off - a table cell's field then looks like the one on a SETTINGS row.

        /// <summary>The game's slider with its number field. decimals &lt; 0 leaves the value unrounded.</summary>
        public static UITK.VisualElement SliderInput(string label, float low, float high, float value, int decimals,
                                                     Action<float> onChange, out UITK.Slider slider, params string[] looks)
        {
            var holder = Holder(looks);
            var input = new UITK.VisualElement { name = "SliderInput" };
            input.AddToClassList("slider-input");
            holder.Add(input);

            var s = new UITK.Slider(string.IsNullOrEmpty(label) ? null : label, low, high) { name = "Slider" };
            s.AddToClassList("input-panel");
            s.showInputField = true;
            s.SetValueWithoutNotify(Round(Mathf.Clamp(value, Mathf.Min(low, high), Mathf.Max(low, high)), decimals));
            s.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != s) return;
                // Dragging gives long fractions, which the number field would show as typed.
                float v = Round(evt.newValue, decimals);
                if (v != evt.newValue) s.SetValueWithoutNotify(v);
                onChange?.Invoke(v);
            });
            input.Add(s);
            slider = s;
            return holder;
        }

        /// <summary>The game's checkbox row.</summary>
        public static UITK.VisualElement ToggleInput(string label, bool value, Action<bool> onChange,
                                                     out UITK.Toggle toggle, params string[] looks)
        {
            var holder = Holder(looks);
            var input = new UITK.VisualElement { name = "ToggleInput" };
            input.AddToClassList("toggle-input");
            holder.Add(input);

            var t = new UITK.Toggle(string.IsNullOrEmpty(label) ? null : label) { name = "Toggle" };
            t.AddToClassList("input-panel");
            t.SetValueWithoutNotify(value);
            if (onChange != null) t.RegisterValueChangedCallback(evt => { if (evt.target == t) onChange(evt.newValue); });
            input.Add(t);
            toggle = t;
            return holder;
        }

        /// <summary>
        /// The game's text field row, with Unity's placeholder. A delayed field reports its value
        /// only on Enter or when it loses focus, not on every keystroke.
        /// </summary>
        public static UITK.VisualElement TextFieldInput(string label, string value, Action<string> onChange,
                                                        out UITK.TextField field, string placeholder,
                                                        bool delayed, params string[] looks)
        {
            var holder = Holder(looks);
            var input = new UITK.VisualElement { name = "TextFieldInput" };
            input.AddToClassList("text-field-input");
            holder.Add(input);

            var f = new UITK.TextField(string.IsNullOrEmpty(label) ? null : label) { name = "TextField" };
            f.AddToClassList("input-panel");
            f.isDelayed = delayed;
            f.SetValueWithoutNotify(value ?? "");
            if (!string.IsNullOrEmpty(placeholder))
            {
                f.textEdition.placeholder = placeholder;
                f.textEdition.hidePlaceholderOnFocus = false;
            }
            if (onChange != null) f.RegisterValueChangedCallback(evt => { if (evt.target == f) onChange(evt.newValue ?? ""); });
            input.Add(f);
            FitTextField(holder, input, f, looks);
            field = f;
            return holder;
        }

        /// <summary>
        /// Makes a text field one surface that fills the room it is given.
        ///
        /// The game's theme draws a settings row as a panel with an input box sitting on it, which
        /// is right when there is a label beside the box and wrong in a table cell, where the row
        /// is already a panel: there the backgrounds showed as a box inside a box inside the row,
        /// each a shade apart - 64, then 45, then 34. "bare" asks for no box at all: every level
        /// of the field is cleared, so the name sits straight on the row the way the other cells'
        /// text does, and the field paints a faint fill only while it has focus, so you can still
        /// see which one you are typing in.
        ///
        /// Cleared outright rather than measured first. An earlier version read the laid-out
        /// chain and kept the outermost fill, which depended on the theme having resolved before
        /// the field's first GeometryChangedEvent; when it had not, every level read as
        /// transparent, nothing was cleared, and the box-in-a-box survived. Inline styles beat
        /// the theme's whatever the order, so there is nothing left to time.
        ///
        /// "boxed" keeps the theme's input box instead of replacing it. A settings row is a plate
        /// with the box sitting on it, and only the plate is wrong in a table cell, where the row
        /// is the plate: so the holder and the input wrapper are stripped and the field is left
        /// exactly as the theme paints it. The field in the cell is then the same box as the one
        /// on a SETTINGS row - same fill, same inset, same height - rather than a flat stand-in
        /// of ours that has to be kept looking like it.
        ///
        /// The same theme sizes that box for a settings row - a fixed width with a label's worth
        /// of room beside it - and it kept that width in a table cell that was three times wider,
        /// so a preset name longer than the box was cut off mid-word with empty cell to its right.
        /// "full" says the field is the whole cell, so every level of the field is stretched: the
        /// holder, the input wrapper, the field, and the editable box inside it.
        /// </summary>
        private static void FitTextField(UITK.VisualElement holder, UITK.VisualElement input,
                                         UITK.TextField field, string[] looks)
        {
            bool bare = Has(looks, "bare");
            bool boxed = !bare && Has(looks, "boxed");
            bool full = Has(looks, "full");
            if (!bare && !boxed && !full) return;

            // Named by UI Toolkit itself; it is the element that carries the editable text.
            var box = field.Q(className: "unity-base-field__input")
                      ?? field.Q("unity-text-input");

            if (bare)
            {
                // One surface carries the field: the editable box when UI Toolkit gives us one,
                // the field itself when the query misses. Everything below paints and pads that
                // single element, so the fill and the inset can never land on different ones.
                UITK.VisualElement surface = box ?? (UITK.VisualElement)field;

                MakeBare(field, surface, holder, input, field, box);

                // The panel that came off was also the text's left margin: the theme insets the
                // text with the nine-sliced background rather than with padding, so stripping the
                // background left the first letter hard against the edge of the cell. The inset
                // goes back as real padding, on the surface that is painted, so the gap either
                // side of the text belongs to the field and not to the row behind it - and the
                // caret and the selection highlight are inset with it.
                surface.style.paddingLeft = 8;
                surface.style.paddingRight = 8;
                surface.style.borderTopLeftRadius = 3;
                surface.style.borderTopRightRadius = 3;
                surface.style.borderBottomLeftRadius = 3;
                surface.style.borderBottomRightRadius = 3;
            }

            if (boxed)
            {
                // Only the two wrappers. The field and the editable box keep the theme's paint
                // between them, which together are the box you see on a SETTINGS row; the plate
                // they sat on is the one thing a table row already provides.
                Unpaint(holder);
                Unpaint(input);
                Collapse(holder);
                Collapse(input);

                // The theme sizes that box for a SETTINGS row, where it is the tallest thing on
                // the line and sets the row's height by itself. A table row is shorter - every
                // other control on it, the buttons and the colour chip, is RowControlHeight - so
                // the box left at its own size stood taller than the row around it and taller
                // than the same field one tab over. Its height is the row's here; the left and
                // right inset is the theme's, since that is the text's margin inside the box.
                //
                // Every level of the field is held to that height, not just the painted one. The
                // theme spreads a settings row's vertical room across the chain - some of it the
                // wrapper's padding, some the field's own minimum - so clamping one level only
                // moves the slack into the next one up and the row stays tall. Four heights and
                // no minimums leave nothing to be tall with.
                foreach (var level in new[] { holder, input, (UITK.VisualElement)field, box })
                {
                    if (level == null) continue;
                    CollapseVertical(level);
                    level.style.minHeight = 0;
                    level.style.maxHeight = RowControlHeight;
                    level.style.height = RowControlHeight;
                }

                // With the room above and below the text taken away, the line itself has to be
                // what is centred in the box, or it sits against the top edge.
                field.style.unityTextAlign = TextAnchor.MiddleLeft;
            }

            if (full)
            {
                Stretch(holder);
                Stretch(input);
                Stretch(field);
                if (box != null) Stretch(box);
            }
        }

        private static bool Has(string[] looks, string look)
        {
            if (looks == null) return false;
            for (int i = 0; i < looks.Length; i++) if (looks[i] == look) return true;
            return false;
        }

        /// <summary>The recessed plate a bare text field is drawn on, and the same plate in focus.</summary>
        private static readonly UnityEngine.Color BareFieldRest = new UnityEngine.Color(0f, 0f, 0f, 0.25f);
        private static readonly UnityEngine.Color BareFieldFocus = new UnityEngine.Color(1f, 1f, 1f, 0.10f);

        /// <summary>
        /// Clears every painted surface of a text field, then paints one of them back: a single
        /// recessed plate, darker in focus's absence than the row it sits on and brightening when
        /// you type into it.
        ///
        /// A text field is four elements deep - holder, input wrapper, TextField, editable box -
        /// and the theme fills more than one of them. On a settings row the outer fill reads as
        /// the row and you never notice; in a table cell the row is already a panel, so each
        /// extra fill reads as another box inside the last one, which is exactly what it is. But
        /// stripping all four leaves text lying on the row with nothing to say it can be typed
        /// into, and the padding that keeps the first letter off the edge then belongs to the row
        /// rather than to the field. One plate on <paramref name="surface"/> settles both: the
        /// field is visibly a field, and the inset either side of the text is its own colour.
        /// </summary>
        private static void MakeBare(UITK.TextField field, UITK.VisualElement surface,
                                     params UITK.VisualElement[] chain)
        {
            if (chain != null)
                for (int i = 0; i < chain.Length; i++) Unpaint(chain[i]);

            if (surface == null) surface = field;
            if (surface == null) return;

            surface.style.backgroundColor = BareFieldRest;
            if (field == null) return;

            field.RegisterCallback<UITK.FocusInEvent>(_ =>
                surface.style.backgroundColor = BareFieldFocus);
            field.RegisterCallback<UITK.FocusOutEvent>(_ =>
                surface.style.backgroundColor = BareFieldRest);
        }

        /// <summary>
        /// How tall a control that shares a table row is: the colour chip is this, and so is the
        /// game's small button the rows' REMOVE / LEFT / RIGHT are made of. A boxed text field
        /// takes it too, so one row's controls line up and the row is no taller for having a
        /// field on it.
        /// </summary>
        private const float RowControlHeight = 28f;

        /// <summary>Takes the padding and the margin off one element, all four sides.</summary>
        private static void Collapse(UITK.VisualElement element)
        {
            if (element == null) return;
            element.style.paddingLeft = 0;
            element.style.paddingRight = 0;
            CollapseVertical(element);
            element.style.marginLeft = 0;
            element.style.marginRight = 0;
        }

        /// <summary>Takes the padding and the margin off the top and bottom of one element, so
        /// its height is its content's and nothing else.</summary>
        private static void CollapseVertical(UITK.VisualElement element)
        {
            if (element == null) return;
            element.style.paddingTop = 0;
            element.style.paddingBottom = 0;
            element.style.marginTop = 0;
            element.style.marginBottom = 0;
        }

        /// <summary>
        /// Takes the fill, the background image and the outline off one element. The image too:
        /// a nine-sliced panel texture is a background the colour alone would not clear.
        /// </summary>
        private static void Unpaint(UITK.VisualElement element)
        {
            if (element == null) return;
            element.style.backgroundColor = UnityEngine.Color.clear;
            element.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            element.style.borderTopWidth = 0;
            element.style.borderBottomWidth = 0;
            element.style.borderLeftWidth = 0;
            element.style.borderRightWidth = 0;
        }

        /// <summary>
        /// Takes whatever width is going and gives up none of it. minWidth 0 is the part that
        /// matters: a flex item will not shrink below its content without it, and the theme's
        /// fixed width counts as content.
        /// </summary>
        private static void Stretch(UITK.VisualElement element)
        {
            element.style.flexGrow = 1;
            element.style.flexShrink = 1;
            element.style.flexBasis = new UITK.StyleLength(UITK.StyleKeyword.Auto);
            element.style.minWidth = 0;
            element.style.width = new UITK.StyleLength(UITK.StyleKeyword.Auto);
            element.style.maxWidth = new UITK.StyleLength(UITK.StyleKeyword.None);
        }

        /// <summary>The game's dropdown row, as in its SETTINGS (handedness, resolution).</summary>
        public static UITK.VisualElement DropdownInput(string label, List<string> choices, string value,
                                                       Action<string> onChange, out UITK.DropdownField dropdown,
                                                       params string[] looks)
        {
            var holder = Holder(looks);
            var input = new UITK.VisualElement { name = "DropdownInput" };
            input.AddToClassList("dropdown-input");
            holder.Add(input);

            var d = new UITK.DropdownField(string.IsNullOrEmpty(label) ? null : label) { name = "Dropdown" };
            d.AddToClassList("input-panel");
            d.choices = choices ?? new List<string>();
            d.SetValueWithoutNotify(value ?? "");
            if (onChange != null) d.RegisterValueChangedCallback(evt => { if (evt.target == d) onChange(evt.newValue); });
            input.Add(d);
            dropdown = d;
            return holder;
        }

        private static UITK.VisualElement Holder(string[] looks)
        {
            var holder = new UITK.VisualElement();
            if (looks != null) foreach (var c in looks) if (!string.IsNullOrEmpty(c)) holder.AddToClassList(c);
            return holder;
        }

        private static float Round(float value, int decimals)
        {
            return decimals < 0 ? value : (float)Math.Round(value, decimals);
        }

        /// <summary>
        /// The game's "i" on a settings row: hovering it opens the game's tooltip with the text.
        /// Add it to the row; once attached it moves itself in beside the row's label.
        /// </summary>
        public static void AddInfoTip(UITK.VisualElement row, string text)
        {
            if (row == null || string.IsNullOrEmpty(text)) return;
            row.Add(new PUI.InfoTip { Summary = text });
        }

        /// <summary>
        /// Takes down a game tooltip opened from one of root's tips. A tip only does that itself
        /// when the pointer leaves it or it is detached, and hiding the window does neither.
        /// </summary>
        public static void HideInfoTips(UITK.VisualElement root)
        {
            if (root == null) return;
            foreach (var tip in root.Query<PUI.InfoTip>().ToList())
                EventManager.Trigger(new TooltipHideRequested(tip));
        }

        // ---------------- layout ----------------

        /// <summary>A settings group heading, like the game's SETTINGS lists.</summary>
        public static UITK.Label Heading(string title)
        {
            var heading = new UITK.Label(title ?? "");
            heading.style.marginBottom = 8;
            return heading;
        }

        /// <summary>The block a group's rows go in (the game's ".settings-section").</summary>
        public static UITK.VisualElement SettingsSection()
        {
            var section = new PUI.ChildClassifier();
            section.AddToClassList("settings-section");
            return section;
        }

        /// <summary>
        /// 8px between the rows of every settings section under root and none after the last,
        /// the way the game spaces its SETTINGS lists.
        /// </summary>
        public static void SpaceSectionRows(UITK.VisualElement root)
        {
            if (root == null) return;
            foreach (var section in root.Query(className: "settings-section").ToList()) SpaceRows(section);
        }

        /// <summary>8px between a column of rows, none after the last.</summary>
        public static void SpaceRows(UITK.VisualElement parent)
        {
            if (parent == null) return;
            int count = parent.childCount;
            for (int i = 0; i < count; i++) parent[i].style.marginBottom = i < count - 1 ? 8 : 0;
        }

        /// <summary>Small grey explanatory line.</summary>
        public static UITK.Label Note(string text)
        {
            var label = new UITK.Label(text);
            label.style.fontSize = 12;   // half the theme's 24px text
            label.style.opacity = 0.7f;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 4;
            label.style.marginBottom = 8;
            return label;
        }

        /// <summary>A horizontal row that lays its children out left to right.</summary>
        public static UITK.VisualElement Row(float marginTop = 0f, bool wrap = false)
        {
            var row = new UITK.VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            if (wrap) row.style.flexWrap = Wrap.Wrap;
            if (marginTop > 0f) row.style.marginTop = marginTop;
            return row;
        }

        public static PUI.Badge Badge(string text)
        {
            return new PUI.Badge { text = text ?? "" };
        }

        /// <summary>
        /// A colour chip: a faint plate with a 1px edge so a dark colour still reads as a chip and
        /// a cleared colour reads as empty. Paint <paramref name="fill"/>.
        /// </summary>
        public static UITK.VisualElement Swatch(out UITK.VisualElement fill)
        {
            var plate = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            plate.style.width = 40;
            plate.style.height = RowControlHeight;
            plate.style.flexShrink = 0;
            plate.style.backgroundColor = new Color(1f, 1f, 1f, 0.12f);
            plate.style.borderTopWidth = 1;
            plate.style.borderRightWidth = 1;
            plate.style.borderBottomWidth = 1;
            plate.style.borderLeftWidth = 1;
            SetBorderColor(plate, new Color(1f, 1f, 1f, 0.35f));
            plate.style.borderTopLeftRadius = 4;
            plate.style.borderTopRightRadius = 4;
            plate.style.borderBottomLeftRadius = 4;
            plate.style.borderBottomRightRadius = 4;
            plate.style.alignItems = Align.Center;
            plate.style.justifyContent = Justify.Center;

            fill = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = 1;
            fill.style.top = 1;
            fill.style.right = 1;
            fill.style.bottom = 1;
            fill.style.borderTopLeftRadius = 3;
            fill.style.borderTopRightRadius = 3;
            fill.style.borderBottomLeftRadius = 3;
            fill.style.borderBottomRightRadius = 3;
            plate.Add(fill);
            return plate;
        }

        // ---------------- layering ----------------

        // The game's views a mod window paints above (it sits over them) ...
        private static readonly Type[] WindowViews =
        {
            typeof(UIMainMenu), typeof(UIPauseMenu), typeof(UIMatchHistory), typeof(UISettings),
            typeof(UIScoreboard), typeof(UIChat),
        };

        // ... and the ones it stays under: the tooltip its InfoTips open, the context menu, popups.
        private static readonly Type[] OverlayViews = { typeof(UITooltip), typeof(UIContextMenu), typeof(UIPopups) };

        /// <summary>
        /// Where a mod's full-screen layer goes among root's children: after every game window and
        /// menu, before the game's tooltip, context menu and popups. -1 when the game's layout has
        /// no such slot; the layer then goes on top of everything and its tooltips paint under it.
        /// </summary>
        public static int LayerIndex(UITK.VisualElement root)
        {
            if (root == null) return -1;

            int below = int.MaxValue;
            foreach (var type in OverlayViews)
            {
                int i = TopLevelIndex(root, type);
                if (i >= 0 && i < below) below = i;
            }
            if (below == int.MaxValue) return -1;

            int above = -1;
            foreach (var type in WindowViews)
            {
                int i = TopLevelIndex(root, type);
                if (i > above) above = i;
            }
            return below > above ? below : -1;
        }

        // Index in root of the child of root that holds the view's element, or -1.
        private static int TopLevelIndex(UITK.VisualElement root, Type viewType)
        {
            var view = GameAccess.View(viewType);
            var element = view != null ? view.View : null;
            for (var e = element; e != null; e = e.hierarchy.parent)
            {
                if (e.hierarchy.parent == root) return root.hierarchy.IndexOf(e);
            }
            return -1;
        }

        /// <summary>
        /// Closes a dropdown list left open. Unity puts the list at the top of the panel, outside
        /// the window, so hiding the window leaves it on screen. Returns true if one was open.
        /// </summary>
        public static bool CloseOpenDropdowns(UITK.VisualElement anyElementInPanel)
        {
            var tree = anyElementInPanel != null && anyElementInPanel.panel != null ? anyElementInPanel.panel.visualTree : null;
            if (tree == null) return false;

            bool closed = false;
            foreach (var menu in tree.Query(className: UITK.GenericDropdownMenu.ussClassName).ToList())
            {
                menu.RemoveFromHierarchy();
                closed = true;
            }
            return closed;
        }
    }
}
