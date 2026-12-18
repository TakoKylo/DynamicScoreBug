// ScorebugTheme.cs - the Ponce shared design system, ported for the Scorebug config panel.
//
// OWP (OpenWorldPracticeMod/src/UI/OWPUI.cs), MaxPractice (MaxPractice/src/MaxPracticeUI.cs) and
// CompetitiveAdjustments (ComptitiveAdjustments-B310/src/DashFall.Theme.cs) are one design system.
// The neutrals are byte identical in all of them; only the accent hue differs, and that hue is
// what tells the player which mod they are looking at. OWP is green, ArenaTweaks is blue,
// MaxPractice is red, CompAdjust is orange, so the Scorebug is GOLD. There is exactly one accent
// field below, deliberately.
//
// Every number in this file is copied from DashFall.Theme.cs rather than re-derived, because the
// point of a shared system is that a row in this panel is the same height as a row in theirs.
// When restyling, change DashFall.Theme.cs first and port the change here.
//
// Two things you must know before styling anything with this:
//
//   Fonts are not inherited in UI Toolkit. Every Label, Button and text-bearing element needs the
//   font pushed onto it or it renders with no glyphs at all. Every factory here ends with a
//   ForceUIFont call; if you build an element by hand, call ForceUIFont on it yourself.
//
//   Toggle and Slider are fine to use as real controls: their parts live inside the control, so
//   StyleToggle/StyleSlider reach them and recolor them successfully. DropdownField is NOT fine:
//   its arrow has no layout without the missing stylesheet and its open list is built as a
//   separate hierarchy under the panel root where styling cannot reach it. Use MakePicker, which
//   builds the control from raw elements the way the reference mods do.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Palette, geometry and widget factories for the Scorebug config panel. Static and stateless
    /// apart from the cached font and the open-picker registry.
    /// </summary>
    public static class ScorebugTheme
    {
        // ========== PALETTE ==========
        //
        // Stored as Color, not Color32: Color has an implicit conversion to StyleColor and Color32
        // does not, so every assignment below reads as a plain style write.

        /// <summary>Panel fill. Three tones deep on purpose: panel 20 &lt; section 26 &lt; row 34.
        /// The section card only reads as a group because it sits between the two it separates.</summary>
        public static readonly Color PanelBg       = new Color32(20, 20, 24, 245);
        public static readonly Color PanelBorder   = new Color32(48, 48, 56, 255);
        public static readonly Color SectionBg     = new Color32(26, 26, 32, 255);
        public static readonly Color SectionBorder = new Color32(38, 38, 46, 255);
        public static readonly Color RowBg         = new Color32(34, 34, 40, 255);
        public static readonly Color RowBgHover    = new Color32(44, 44, 52, 255);
        public static readonly Color TextFieldBg   = new Color32(28, 28, 34, 255);
        public static readonly Color ButtonBg      = new Color32(48, 48, 56, 255);
        public static readonly Color TabActiveBg   = new Color32(34, 34, 40, 255);
        public static readonly Color TabInactiveBg = new Color32(24, 24, 30, 255);
        public static readonly Color Backdrop      = new Color32(0, 0, 0, 140);
        public static readonly Color Danger        = new Color32(220, 80, 80, 255);
        public static readonly Color TextPrimary   = new Color32(240, 240, 245, 255);
        public static readonly Color TextMuted     = new Color32(155, 155, 165, 255);
        public static readonly Color TextDim       = new Color32(110, 110, 120, 255);

        /// <summary>THE accent, and the only one. Gold is this mod's identity in the Ponce family
        /// the way orange is CompAdjust's and green is OWP's. AccentDim keeps the relationship the
        /// reference pairs have, roughly two thirds of Accent per channel, which is what makes a
        /// filled slider track read as the same colour as its thumb.</summary>
        public static readonly Color Accent    = new Color32(234, 190, 60, 255);
        public static readonly Color AccentDim = new Color32(156, 126, 40, 255);

        /// <summary>A disabled row. Borrows SectionBg, one step darker than RowBg, so a row that
        /// cannot be used sinks instead of standing out.</summary>
        public static readonly Color DisabledRowBg = new Color32(26, 26, 32, 255);

        /// <summary>Backdrop for a modal dialog, deliberately heavier than Backdrop. The config
        /// panel and a dialog can be on screen together, and the dialog has to out-dim the panel.</summary>
        public static readonly Color ModalBackdrop = new Color32(0, 0, 0, 190);

        /// <summary>Armed state for a two-click destructive button. Darker than Danger so
        /// "CONFIRM?" reads as a held breath rather than as an error.</summary>
        public static readonly Color DangerArmed = new Color(0.55f, 0.16f, 0.16f, 1f);

        // ========== GEOMETRY ==========

        public const float PANEL_RADIUS   = 12f;
        public const float SECTION_RADIUS = 8f;
        public const float ROW_RADIUS     = 6f;
        public const float BTN_RADIUS     = 5f;
        public const float PILL_RADIUS    = 16f;

        /// <summary>Standard button height and the gap between siblings.</summary>
        public const float BTN_H = 38f;
        public const float GAP   = 8f;

        /// <summary>Default width for an in-row button.</summary>
        public const float BTN_W = 124f;

        // Slider geometry. The rail, thumb and radii are the family's 6px track with a 14px thumb,
        // and the offsets are derived from them rather than hand-tuned.
        public const float SLIDER_ROW_H     = 26f;
        public const float SLIDER_RAIL_H    = 6f;
        public const float SLIDER_THUMB     = 14f;
        public const float SLIDER_RAIL_TOP  = (SLIDER_ROW_H - SLIDER_RAIL_H) / 2f;      // 10
        public const float SLIDER_THUMB_TOP = -(SLIDER_THUMB - SLIDER_RAIL_H) / 2f;     // -4

        /// <summary>Which recipe StyleButton should apply.</summary>
        public enum ButtonVariant
        {
            /// <summary>Neutral footer or dialog button, 38 tall and 124 wide minimum.</summary>
            Secondary,
            /// <summary>The one affirmative action on a surface: AccentDim fill, Accent border.</summary>
            Primary,
            /// <summary>Destructive. Neutral at rest, Danger on hover only.</summary>
            Danger,
            /// <summary>In-row verb button, a 32 tall pill so it lines up with the toggle pills.</summary>
            Compact,
            /// <summary>Same recipe as Secondary; the name says where it lives.</summary>
            Footer,
            /// <summary>Fixed-width button inside a row, 38 tall with no border.</summary>
            Row,
            /// <summary>Square 32x32 stepper.</summary>
            Step
        }

        // ========== FONT ==========

        private static Font _uiFont;

        /// <summary>
        /// The game's own font, so the panel does not read as a foreign window bolted onto Puck.
        /// The UIManager's PanelSettings text settings first (exactly what the game renders with),
        /// then the PanelSettings fallback list, then any loaded font named Puck or Montserrat,
        /// then Arial as a last resort so text at least appears.
        /// </summary>
        public static Font GetUIFont()
        {
            if (_uiFont != null) return _uiFont;
            try
            {
                var uiManager = MonoBehaviourSingleton<UIManager>.Instance;
                var textSettings = uiManager != null && uiManager.PanelSettings != null ? uiManager.PanelSettings.textSettings : null;
                if (textSettings != null && textSettings.defaultFontAsset != null)
                    _uiFont = textSettings.defaultFontAsset.sourceFontFile;

                if (_uiFont == null)
                {
                    var ps = UnityEngine.Object.FindFirstObjectByType<UITK.PanelSettings>(FindObjectsInactive.Include);
                    if (ps != null)
                    {
                        var fi = typeof(UITK.PanelSettings).GetField("m_FallbackDynamicFonts",
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        if (fi != null && fi.GetValue(ps) is System.Collections.IList list && list.Count > 0)
                            _uiFont = list[0] as Font;
                    }
                }
                if (_uiFont == null)
                {
                    _uiFont = Resources.FindObjectsOfTypeAll<Font>()
                        .FirstOrDefault(f => f != null && f.name != null
                                          && (f.name.Contains("Puck") || f.name.Contains("Montserrat")));
                }
                if (_uiFont == null)
                {
                    try { _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
                }
                if (_uiFont == null)
                    _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 16);
            }
            catch { }
            return _uiFont;
        }

        /// <summary>Pushes the resolved font onto one element. Not inherited, so this has to
        /// happen on every text-bearing element individually.</summary>
        public static void ForceUIFont(UITK.VisualElement ve)
        {
            if (ve == null) return;
            var f = GetUIFont();
            if (f != null) ve.style.unityFont = f;
        }

        // ========== BORDER AND RADIUS HELPERS ==========

        public static void SetUniformRadius(UITK.VisualElement ve, float radius)
        {
            if (ve == null) return;
            ve.style.borderTopLeftRadius = radius;
            ve.style.borderTopRightRadius = radius;
            ve.style.borderBottomLeftRadius = radius;
            ve.style.borderBottomRightRadius = radius;
        }

        public static void SetBorderWidth(UITK.VisualElement ve, float w)
        {
            if (ve == null) return;
            ve.style.borderTopWidth = w;
            ve.style.borderBottomWidth = w;
            ve.style.borderLeftWidth = w;
            ve.style.borderRightWidth = w;
        }

        public static void SetBorderColor(UITK.VisualElement ve, Color c)
        {
            if (ve == null) return;
            ve.style.borderTopColor = c;
            ve.style.borderBottomColor = c;
            ve.style.borderLeftColor = c;
            ve.style.borderRightColor = c;
        }

        public static void SetUniformBorder(UITK.VisualElement ve, float w, Color c)
        {
            SetBorderWidth(ve, w);
            SetBorderColor(ve, c);
        }

        /// <summary>Strips the runtime theme's own border off a control part.</summary>
        public static void SetNoBorder(UITK.VisualElement ve)
        {
            SetBorderWidth(ve, 0f);
        }

        public static void SetPadding(UITK.VisualElement ve, float left, float right, float top, float bottom)
        {
            if (ve == null) return;
            ve.style.paddingLeft = left;
            ve.style.paddingRight = right;
            ve.style.paddingTop = top;
            ve.style.paddingBottom = bottom;
        }

        // ========== SHELL ==========

        /// <summary>
        /// The click-catching dim behind the panel. Add it to the UIDocument root BEFORE the panel
        /// so the panel paints on top, and register your own PointerUpEvent on it to close.
        /// Starts hidden.
        /// </summary>
        public static UITK.VisualElement MakeBackdrop(string name = "Scorebug_Backdrop")
        {
            var backdrop = new UITK.VisualElement { name = name };
            var s = backdrop.style;
            s.position = UITK.Position.Absolute;
            s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
            s.backgroundColor = Backdrop;
            s.display = UITK.DisplayStyle.None;
            backdrop.pickingMode = UITK.PickingMode.Position;
            return backdrop;
        }

        /// <summary>
        /// The panel shell: centred, clipped, flex column, starting hidden. Height 84 percent is
        /// dead because maxHeight clamps it to 78; all reference mods ship it that way. A
        /// PointerUpEvent that stops propagation is registered here so a click inside the panel
        /// cannot reach the backdrop's close handler.
        /// </summary>
        public static UITK.VisualElement MakePanelRoot(string name = "Scorebug_Panel")
        {
            var panel = new UITK.VisualElement { name = name };
            var s = panel.style;
            s.position = UITK.Position.Absolute;
            s.left = new UITK.Length(50, UITK.LengthUnit.Percent);
            s.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            s.translate = new UITK.Translate(
                new UITK.Length(-50, UITK.LengthUnit.Percent),
                new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
            s.width = Mathf.Clamp(Mathf.RoundToInt(Screen.width * 0.58f), 720, 1040);
            s.height = new UITK.Length(84, UITK.LengthUnit.Percent);
            s.minHeight = new UITK.Length(60, UITK.LengthUnit.Percent);
            s.maxHeight = new UITK.Length(78, UITK.LengthUnit.Percent);
            s.overflow = UITK.Overflow.Hidden;
            s.flexDirection = UITK.FlexDirection.Column;
            s.backgroundColor = PanelBg;
            SetPadding(panel, 18, 18, 16, 14);
            SetUniformRadius(panel, PANEL_RADIUS);
            SetUniformBorder(panel, 1f, PanelBorder);
            s.display = UITK.DisplayStyle.None;
            panel.pickingMode = UITK.PickingMode.Position;
            panel.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());
            ForceUIFont(panel);
            return panel;
        }

        /// <summary>
        /// Two-tone title, subtitle and the accent rule under them, with something parked in the
        /// dead space to the right of the title (the search box). The aside is bottom-aligned so it
        /// sits on the subtitle's baseline, and the separator spans the full width underneath both.
        /// Pass accent as null for a single-tone title; the accent half needs its own leading space
        /// if one is wanted, because the two halves are separate Labels with no gap between them.
        /// </summary>
        public static UITK.VisualElement MakeHeader(string titlePrimary, string titleAccent,
            string subtitle, UITK.VisualElement aside)
        {
            if (aside == null) return MakeHeaderColumn(titlePrimary, titleAccent, subtitle, true);

            var outer = new UITK.VisualElement();
            outer.style.flexDirection = UITK.FlexDirection.Column;
            outer.style.flexShrink = 0;

            var top = new UITK.VisualElement();
            top.style.flexDirection = UITK.FlexDirection.Row;
            top.style.alignItems = UITK.Align.FlexEnd;
            top.style.flexShrink = 0;

            var titleCol = MakeHeaderColumn(titlePrimary, titleAccent, subtitle, false);
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;
            top.Add(titleCol);

            aside.style.flexShrink = 0;
            aside.style.marginBottom = 12;
            top.Add(aside);

            outer.Add(top);
            outer.Add(MakeSeparator());
            return outer;
        }

        private static UITK.VisualElement MakeHeaderColumn(string titlePrimary, string titleAccent,
            string subtitle, bool withSeparator)
        {
            var wrap = new UITK.VisualElement();
            wrap.style.flexDirection = UITK.FlexDirection.Column;
            wrap.style.flexShrink = 0;

            var titleRow = new UITK.VisualElement();
            titleRow.style.flexDirection = UITK.FlexDirection.Row;
            titleRow.style.alignItems = UITK.Align.Center;
            titleRow.style.marginBottom = 4;
            titleRow.Add(MakeTitleLabel(titlePrimary ?? "", TextPrimary));
            if (!string.IsNullOrEmpty(titleAccent)) titleRow.Add(MakeTitleLabel(titleAccent, Accent));
            wrap.Add(titleRow);

            if (!string.IsNullOrEmpty(subtitle))
            {
                var sub = new UITK.Label(subtitle);
                sub.style.fontSize = 12;
                sub.style.color = TextMuted;
                sub.style.marginBottom = 12;
                ForceUIFont(sub);
                wrap.Add(sub);
            }

            if (withSeparator) wrap.Add(MakeSeparator());
            return wrap;
        }

        /// <summary>One half of the two-tone title. 42px is the size in all the reference mods.</summary>
        public static UITK.Label MakeTitleLabel(string text, Color color)
        {
            var l = new UITK.Label(text);
            l.style.fontSize = 42;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.letterSpacing = 2;
            ForceUIFont(l);
            return l;
        }

        /// <summary>The family's subtitle separator glyph (U+00B7 with two spaces either side).</summary>
        public const string SubtitleSeparator = "  ·  ";

        /// <summary>
        /// The 2px rule under the header, the one place the accent appears as a full-width band.
        /// Bottom corners stay square so it reads as a rule rather than a floating pill.
        /// </summary>
        public static UITK.VisualElement MakeSeparator()
        {
            var bar = new UITK.VisualElement();
            bar.style.height = 2;
            bar.style.backgroundColor = AccentDim;
            bar.style.marginBottom = 14;
            bar.style.borderTopLeftRadius = 1;
            bar.style.borderTopRightRadius = 1;
            return bar;
        }

        // ========== TABS ==========

        /// <summary>The container for the tab buttons. Wraps, because a tab that will not fit on
        /// one line is silently clipped mid-word otherwise.</summary>
        public static UITK.VisualElement MakeTabStrip()
        {
            var strip = new UITK.VisualElement();
            strip.style.flexDirection = UITK.FlexDirection.Row;
            strip.style.flexWrap = UITK.Wrap.Wrap;
            strip.style.flexShrink = 0;
            return strip;
        }

        /// <summary>
        /// A tab button, painted for its active state immediately. The whole active signal is a
        /// one-step-lighter background, brighter text, and a 3px accent underline. The last tab in
        /// a strip should have its marginRight zeroed by the caller so the row sits flush.
        /// </summary>
        public static UITK.Button MakeTab(string text, bool isActive, Action onClick)
        {
            var b = onClick != null ? new UITK.Button(onClick) : new UITK.Button();
            b.text = (text ?? "").ToUpperInvariant();
            var s = b.style;
            s.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            s.height = 44;
            s.flexGrow = 1;
            s.flexShrink = 1;
            s.minWidth = 0;
            s.paddingLeft = 14; s.paddingRight = 14;
            s.marginRight = 6;
            s.marginBottom = 14;
            s.fontSize = 17;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.letterSpacing = 2;
            s.whiteSpace = UITK.WhiteSpace.NoWrap;
            s.borderTopLeftRadius = 8; s.borderTopRightRadius = 8;
            s.borderBottomLeftRadius = 0; s.borderBottomRightRadius = 0;
            SetBorderWidth(b, 0f);
            b.focusable = false;
            ForceUIFont(b);
            SetTabVisual(b, isActive);
            return b;
        }

        /// <summary>Repaints a tab for its active state. Safe to call on every rebuild.</summary>
        public static void SetTabVisual(UITK.Button b, bool active)
        {
            if (b == null) return;
            b.style.backgroundColor = active ? TabActiveBg : TabInactiveBg;
            b.style.color = active ? TextPrimary : TextMuted;
            b.style.borderBottomWidth = active ? 3 : 0;
            b.style.borderBottomColor = Accent;
        }

        /// <summary>
        /// Hover lift for an inactive tab: a subtle background raise and brighter text, never a
        /// full invert, re-applied on leave, attach and geometry change so it cannot drift out of
        /// sync with the real active tab.
        /// </summary>
        public static void AddTabHover(UITK.Button b, Func<bool> isActive)
        {
            if (b == null || isActive == null) return;
            b.focusable = false;
            Action apply = () => SetTabVisual(b, isActive());
            apply();
            b.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                if (isActive()) return;
                b.style.backgroundColor = RowBgHover;
                b.style.color = TextPrimary;
            });
            b.RegisterCallback<UITK.PointerLeaveEvent>(_ => apply());
            b.RegisterCallback<UITK.AttachToPanelEvent>(_ => apply());
            b.RegisterCallback<UITK.GeometryChangedEvent>(_ => apply());
        }

        // ========== SECTIONS ==========

        /// <summary>
        /// A titled card. Sections are containers rather than free-standing headers because a
        /// header alone does not survive a long tab. Bottom padding is 4 rather than 12 on purpose,
        /// because rows each carry 8 of their own below, so the visual gap reads as 12.
        /// </summary>
        public static UITK.VisualElement MakeSection(string title, string subtitle)
        {
            var card = new UITK.VisualElement();
            var s = card.style;
            s.flexDirection = UITK.FlexDirection.Column;
            s.marginBottom = 14;
            SetPadding(card, 12, 12, 12, 4);
            s.backgroundColor = SectionBg;
            SetUniformRadius(card, SECTION_RADIUS);
            SetUniformBorder(card, 1f, SectionBorder);
            card.Add(MakeSectionHeader(title, subtitle));
            return card;
        }

        /// <summary>MakeSection plus the parenting, returned so rows can go straight into it.</summary>
        public static UITK.VisualElement AddSection(UITK.VisualElement parent, string title, string subtitle = null)
        {
            var card = MakeSection(title, subtitle);
            if (parent != null) parent.Add(card);
            return card;
        }

        /// <summary>
        /// The accent bar plus heading that opens a section. The 4x18 bar repeated once per
        /// section is the highest-frequency accent surface on the panel.
        /// </summary>
        public static UITK.VisualElement MakeSectionHeader(string label, string subtitle = null)
        {
            var wrap = new UITK.VisualElement();
            wrap.style.flexDirection = UITK.FlexDirection.Column;
            wrap.style.marginBottom = 12;

            var row = new UITK.VisualElement();
            row.style.flexDirection = UITK.FlexDirection.Row;
            row.style.alignItems = UITK.Align.Center;
            row.style.marginBottom = 4;
            row.Add(MakeAccentBar(Accent));

            var head = new UITK.Label((label ?? "").ToUpperInvariant());
            head.style.color = TextPrimary;
            head.style.fontSize = 16;
            head.style.unityFontStyleAndWeight = FontStyle.Bold;
            head.style.letterSpacing = 3;
            head.style.flexGrow = 1;
            ForceUIFont(head);
            row.Add(head);
            wrap.Add(row);

            if (!string.IsNullOrEmpty(subtitle))
            {
                var sub = new UITK.Label(subtitle);
                sub.style.color = TextMuted;
                sub.style.fontSize = 12;
                sub.style.marginLeft = 14;
                sub.style.whiteSpace = UITK.WhiteSpace.Normal;
                ForceUIFont(sub);
                wrap.Add(sub);
            }
            return wrap;
        }

        /// <summary>The 4x18 bar on its own, colour passed in. Painted Accent it is an ordinary
        /// section header; painted Danger it is a severity band.</summary>
        public static UITK.VisualElement MakeAccentBar(Color color)
        {
            var bar = new UITK.VisualElement();
            bar.style.width = 4;
            bar.style.height = 18;
            bar.style.backgroundColor = color;
            bar.style.marginRight = 10;
            bar.style.flexShrink = 0;
            SetUniformRadius(bar, 2f);
            return bar;
        }

        // ========== ROWS ==========

        /// <summary>
        /// One setting. No border and no fixed height, so the row grows to fit a wrapped
        /// description instead of clipping it. Hover is a plain colour swap with no easing.
        /// </summary>
        public static UITK.VisualElement MakeRow()
        {
            return MakeRow(true);
        }

        public static UITK.VisualElement MakeRow(bool withHover)
        {
            var row = new UITK.VisualElement();
            var s = row.style;
            s.flexDirection = UITK.FlexDirection.Row;
            s.alignItems = UITK.Align.Center;
            s.marginBottom = 8;
            s.backgroundColor = RowBg;
            SetPadding(row, 14, 10, 10, 10);
            SetUniformRadius(row, ROW_RADIUS);
            if (withHover) AddRowHover(row);
            return row;
        }

        /// <summary>Hover swap for a row. Applied by MakeRow already.</summary>
        public static void AddRowHover(UITK.VisualElement row)
        {
            if (row == null) return;
            row.RegisterCallback<UITK.PointerEnterEvent>(_ => row.style.backgroundColor = RowBgHover);
            row.RegisterCallback<UITK.PointerLeaveEvent>(_ => row.style.backgroundColor = RowBg);
        }

        /// <summary>Sinks a row that cannot be used right now: darker fill, muted widgets.</summary>
        public static void SetRowEnabledLook(UITK.VisualElement row, bool enabled)
        {
            if (row == null) return;
            row.style.backgroundColor = enabled ? RowBg : DisabledRowBg;
            row.style.opacity = enabled ? 1f : 0.7f;
        }

        /// <summary>
        /// The text column that opens almost every row: a bold 14px title over an optional 11px
        /// muted description. minWidth 0 is the load-bearing line, it is what lets the description
        /// wrap instead of forcing the row wider than the panel.
        /// </summary>
        public static UITK.VisualElement MakeRowText(string title, string description)
        {
            var col = new UITK.VisualElement();
            col.style.flexDirection = UITK.FlexDirection.Column;
            col.style.flexGrow = 1;
            col.style.flexShrink = 1;
            col.style.minWidth = 0;
            col.style.marginRight = 12;
            col.Add(MakeRowTitle(title));
            if (!string.IsNullOrEmpty(description)) col.Add(MakeRowDescription(description));
            return col;
        }

        public static UITK.Label MakeRowTitle(string text)
        {
            var l = new UITK.Label(text ?? "");
            l.style.fontSize = 14;
            l.style.color = TextPrimary;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.letterSpacing = 1;
            ForceUIFont(l);
            return l;
        }

        public static UITK.Label MakeRowDescription(string text)
        {
            var l = new UITK.Label(text ?? "");
            l.style.fontSize = 11;
            l.style.color = TextMuted;
            l.style.marginTop = 2;
            l.style.whiteSpace = UITK.WhiteSpace.Normal;
            ForceUIFont(l);
            return l;
        }

        /// <summary>An inline message. Danger for a hard fault, TextDim for a neutral empty state,
        /// TextMuted for an explanatory preamble.</summary>
        public static UITK.Label MakeNote(string text, Color color)
        {
            var l = new UITK.Label(text ?? "");
            l.style.fontSize = 12;
            l.style.color = color;
            l.style.whiteSpace = UITK.WhiteSpace.Normal;
            l.style.marginBottom = 8;
            ForceUIFont(l);
            return l;
        }

        /// <summary>A plain label at an arbitrary size, for the odd one-off.</summary>
        public static UITK.Label MakeLabel(string text, float fontSize, Color color)
        {
            var l = new UITK.Label(text ?? "");
            l.style.fontSize = fontSize;
            l.style.color = color;
            ForceUIFont(l);
            return l;
        }

        /// <summary>The read-only state pill, accent at 15 percent alpha behind accent text.</summary>
        public static UITK.Label MakeStatePill(string text, bool on)
        {
            var l = new UITK.Label(text ?? "");
            l.style.fontSize = 11;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.letterSpacing = 1;
            l.style.color = on ? Accent : TextDim;
            l.style.minWidth = 42;
            l.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            l.style.paddingTop = 4;
            l.style.paddingBottom = 4;
            l.style.paddingLeft = 8;
            l.style.paddingRight = 8;
            l.style.flexShrink = 0;
            SetUniformRadius(l, 4f);
            l.style.backgroundColor = on
                ? new Color(Accent.r, Accent.g, Accent.b, 0.15f)
                : new Color(1f, 1f, 1f, 0.05f);
            ForceUIFont(l);
            return l;
        }

        // ========== BUTTONS ==========

        /// <summary>Applies one of the named recipes.</summary>
        public static void StyleButton(UITK.Button b, ButtonVariant variant)
        {
            if (b == null) return;
            switch (variant)
            {
                case ButtonVariant.Primary:  StylePrimaryButton(b); break;
                case ButtonVariant.Danger:   StyleDangerButton(b); break;
                case ButtonVariant.Compact:  StyleCompactButton(b); break;
                case ButtonVariant.Row:      StyleRowButton(b, BTN_W); break;
                case ButtonVariant.Step:     StyleStepButton(b); break;
                case ButtonVariant.Footer:
                case ButtonVariant.Secondary:
                default:                     StyleSecondaryButton(b); break;
            }
        }

        /// <summary>The neutral workhorse. Text is upper-cased in place because the whole system
        /// shouts its button labels.</summary>
        public static void StyleSecondaryButton(UITK.Button b)
        {
            if (b == null) return;
            b.text = (b.text ?? "").ToUpperInvariant();
            var s = b.style;
            s.height = BTN_H;
            s.minWidth = 124;
            s.marginLeft = GAP;
            s.fontSize = 13;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.letterSpacing = 1;
            s.backgroundColor = ButtonBg;
            s.color = TextPrimary;
            s.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            s.whiteSpace = UITK.WhiteSpace.NoWrap;
            SetUniformRadius(b, BTN_RADIUS);
            SetUniformBorder(b, 1f, PanelBorder);
            b.focusable = false;
            ForceUIFont(b);
        }

        /// <summary>Alias for the secondary recipe, so call sites can say what they mean.</summary>
        public static void StyleFooterButton(UITK.Button b)
        {
            StyleSecondaryButton(b);
        }

        /// <summary>The one affirmative action on a surface. AccentDim fill inside an Accent
        /// border, with the accent flash.</summary>
        public static void StylePrimaryButton(UITK.Button b)
        {
            if (b == null) return;
            StyleSecondaryButton(b);
            b.style.backgroundColor = AccentDim;
            SetBorderColor(b, Accent);
            AddButtonFlash(b);
        }

        /// <summary>Destructive. Never red at rest, only under the cursor. No accent flash, so the
        /// only colour it can ever show is Danger.</summary>
        public static void StyleDangerButton(UITK.Button b)
        {
            if (b == null) return;
            StyleSecondaryButton(b);
            AddDangerHover(b, ButtonBg);
        }

        /// <summary>Red-on-hover for any button whose base fill is known to the caller.</summary>
        public static void AddDangerHover(UITK.Button b, Color baseBg)
        {
            if (b == null) return;
            b.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                b.style.backgroundColor = Danger;
                b.style.color = TextPrimary;
            });
            b.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
            {
                b.style.backgroundColor = baseBg;
                b.style.color = TextPrimary;
            });
        }

        /// <summary>Paints a two-click destructive button for its armed half. The caller owns the
        /// text and the auto-disarm timer; this is only the fill.</summary>
        public static void SetArmedLook(UITK.Button b, bool armed)
        {
            if (b == null) return;
            b.style.backgroundColor = armed ? DangerArmed : ButtonBg;
            b.style.color = TextPrimary;
            SetBorderColor(b, armed ? Danger : PanelBorder);
        }

        /// <summary>An in-row verb button (APPLY, REMOVE, PICK). A 32px pill on purpose, matching
        /// the toggle pill's shape, so the right-hand column of a section stays aligned.</summary>
        public static void StyleCompactButton(UITK.Button b)
        {
            if (b == null) return;
            b.text = (b.text ?? "").ToUpperInvariant();
            var s = b.style;
            s.height = 32;
            s.minWidth = 96;
            s.marginLeft = GAP;
            s.marginRight = 0;
            s.marginTop = 0;
            s.marginBottom = 0;
            s.fontSize = 12;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.letterSpacing = 2;
            s.backgroundColor = ButtonBg;
            s.color = TextPrimary;
            s.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            s.whiteSpace = UITK.WhiteSpace.NoWrap;
            s.flexShrink = 0;
            SetUniformRadius(b, PILL_RADIUS);
            SetUniformBorder(b, 1f, PanelBorder);
            b.focusable = false;
            ForceUIFont(b);
        }

        /// <summary>A fixed-width button living inside a row. Both minWidth and maxWidth are set
        /// so it cannot stretch when the row's text column is short.</summary>
        public static void StyleRowButton(UITK.Button b, float width, string label = null)
        {
            if (b == null) return;
            if (!string.IsNullOrEmpty(label)) b.text = label;
            var s = b.style;
            s.height = BTN_H;
            s.minWidth = width;
            s.maxWidth = width;
            s.fontSize = 12;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.letterSpacing = 2;
            s.whiteSpace = UITK.WhiteSpace.NoWrap;
            s.flexShrink = 0;
            s.marginLeft = GAP;
            s.paddingLeft = 10; s.paddingRight = 10;
            s.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            SetUniformRadius(b, BTN_RADIUS);
            SetBorderWidth(b, 0f);
            s.backgroundColor = ButtonBg;
            s.color = TextPrimary;
            ForceUIFont(b);
            AddButtonFlash(b);
        }

        /// <summary>The square 32x32 stepper (reorder arrows, prev/next).</summary>
        public static void StyleStepButton(UITK.Button b)
        {
            if (b == null) return;
            var s = b.style;
            s.width = 32;
            s.height = 32;
            s.minWidth = 32;
            s.maxWidth = 32;
            s.paddingLeft = 0; s.paddingRight = 0;
            s.paddingTop = 0; s.paddingBottom = 0;
            s.marginLeft = 4; s.marginRight = 0;
            s.marginTop = 0; s.marginBottom = 0;
            s.fontSize = 14;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.backgroundColor = ButtonBg;
            s.color = TextPrimary;
            s.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            s.alignItems = UITK.Align.Center;
            s.justifyContent = UITK.Justify.Center;
            s.flexShrink = 0;
            SetUniformRadius(b, BTN_RADIUS);
            SetUniformBorder(b, 1f, PanelBorder);
            b.focusable = false;
            ForceUIFont(b);
        }

        /// <summary>
        /// Hover and click feedback that brightens toward the accent instead of washing to white.
        /// The base colour is read off the button as it currently stands, so call this LAST, after
        /// the fill is set. Do not use it on a button whose fill changes with state (an armed
        /// destructive button): the handlers restore the cached base on leave and on every
        /// geometry change, which would undo the state paint.
        /// </summary>
        public static void AddButtonFlash(UITK.Button b, int flashMs = 120)
        {
            if (b == null) return;
            Color baseBg = b.style.backgroundColor.keyword != UITK.StyleKeyword.Null
                ? b.style.backgroundColor.value
                : b.resolvedStyle.backgroundColor;
            AddButtonFlash(b, baseBg, flashMs);
        }

        public static void AddButtonFlash(UITK.Button b, Color baseBg, int flashMs = 120)
        {
            if (b == null) return;
            Color hoverBg = Color.Lerp(baseBg, Accent, 0.35f);
            Color flashBg = Color.Lerp(baseBg, Accent, 0.6f);

            Action setBase = () =>
            {
                b.style.backgroundColor = baseBg;
                b.style.color = TextPrimary;
            };
            setBase();

            bool hover = false, flashing = false;
            b.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                hover = true;
                b.style.backgroundColor = hoverBg;
                b.style.color = TextPrimary;
            });
            b.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
            {
                hover = false;
                if (!flashing) setBase();
            });
            b.RegisterCallback<UITK.GeometryChangedEvent>(_ => setBase());
            b.RegisterCallback<UITK.PointerUpEvent>(_ =>
            {
                flashing = true;
                b.style.backgroundColor = flashBg;
                b.style.color = TextPrimary;
                b.schedule.Execute(() =>
                {
                    flashing = false;
                    if (!hover) setBase();
                }).StartingIn(flashMs);
            });
        }

        // ========== REAL UITK CONTROLS ==========

        /// <summary>
        /// Recolors a real UITK.Toggle to the palette: a dark well with a neutral outline and an
        /// accent tick. Applied on AttachToPanel as well as immediately, because the inner parts
        /// only exist once the toggle is parented.
        /// </summary>
        public static void StyleToggle(UITK.Toggle t)
        {
            if (t == null) return;
            t.style.marginLeft = GAP;
            t.style.marginRight = 0;
            t.style.flexShrink = 0;
            ForceUIFont(t);

            Action apply = () =>
            {
                var input = t.Q(className: "unity-toggle__input");
                if (input != null)
                {
                    input.style.backgroundColor = TextFieldBg;
                    SetUniformRadius(input, 4f);
                    SetUniformBorder(input, 1f, PanelBorder);
                }
                // The tick is a background image, so the accent has to arrive as a tint.
                var check = t.Q(className: "unity-toggle__checkmark");
                if (check != null) check.style.unityBackgroundImageTintColor = Accent;
            };
            apply();
            t.RegisterCallback<UITK.AttachToPanelEvent>(_ => apply());
        }

        /// <summary>
        /// A real UITK.Slider on the family's rail: a 6px TextFieldBg track with a 14px Accent
        /// thumb. Both parts are looked up across three USS class-name generations because Unity
        /// renames them between versions and only one will match per build.
        /// </summary>
        public static void StyleSlider(UITK.Slider s)
        {
            if (s == null) return;
            s.style.height = SLIDER_ROW_H;
            s.style.marginLeft = 6;
            s.style.marginRight = 6;

            var tracker = s.Q<UITK.VisualElement>(className: "unity-base-slider__tracker")
                       ?? s.Q<UITK.VisualElement>(className: "unity-slider__tracker")
                       ?? s.Q<UITK.VisualElement>(className: "unity-tracker");
            if (tracker != null)
            {
                tracker.style.height = SLIDER_RAIL_H;
                tracker.style.marginTop = SLIDER_RAIL_TOP;
                tracker.style.backgroundColor = TextFieldBg;
                SetUniformRadius(tracker, SLIDER_RAIL_H / 2f);
                SetNoBorder(tracker);
            }

            var dragger = s.Q<UITK.VisualElement>(className: "unity-base-slider__dragger")
                       ?? s.Q<UITK.VisualElement>(className: "unity-slider__dragger")
                       ?? s.Q<UITK.VisualElement>(className: "unity-dragger");
            if (dragger != null)
            {
                dragger.style.width = SLIDER_THUMB;
                dragger.style.height = SLIDER_THUMB;
                dragger.style.marginTop = (SLIDER_ROW_H - SLIDER_THUMB) / 2f;
                dragger.style.backgroundColor = Accent;
                SetUniformRadius(dragger, SLIDER_THUMB / 2f);
                SetNoBorder(dragger);
            }
        }

        /// <summary>
        /// Paint only, no geometry, because the panel's text fields range from a full-width search
        /// box to a 58px value field and each one owns its own size. The inner TextElement is the
        /// load-bearing part: it holds the actual glyph colour and alignment.
        /// </summary>
        public static void StyleTextField(UITK.TextField tf)
        {
            StyleTextField(tf, TextPrimary);
        }

        public static void StyleTextField(UITK.TextField tf, Color ink)
        {
            if (tf == null) return;
            tf.style.backgroundColor = TextFieldBg;
            tf.style.color = ink;
            tf.style.justifyContent = UITK.Justify.Center;
            SetUniformRadius(tf, BTN_RADIUS);
            SetUniformBorder(tf, 1f, PanelBorder);
            ForceUIFont(tf);

            // A TextField is three nested elements; without the default USS the input row and the
            // text element inside it get no padding, no height and no vertical alignment.
            // "unity-base-text-field__input" is TextInputBaseField.inputUssClassName.
            var input = tf.Q(className: "unity-base-text-field__input");
            if (input != null)
            {
                var ins = input.style;
                ins.backgroundColor = TextFieldBg;
                ins.paddingLeft = 8; ins.paddingRight = 8;
                ins.paddingTop = 0; ins.paddingBottom = 0;
                ins.marginTop = 0; ins.marginBottom = 0;
                ins.marginLeft = 0; ins.marginRight = 0;
                ins.justifyContent = UITK.Justify.Center;
                ins.overflow = UITK.Overflow.Hidden;
                SetNoBorder(input);
                SetUniformRadius(input, BTN_RADIUS);
                ForceUIFont(input);
            }

            // Queried by TYPE, not by class: the inner renderer carries a generated modifier class
            // whose exact spelling varies by Unity version, and the type is stable.
            var inner = tf.Q<UITK.TextElement>();
            if (inner != null)
            {
                var innerStyle = inner.style;
                innerStyle.color = ink;
                innerStyle.backgroundColor = Color.clear;
                innerStyle.fontSize = 13;
                innerStyle.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                innerStyle.whiteSpace = UITK.WhiteSpace.NoWrap;
                innerStyle.overflow = UITK.Overflow.Hidden;
                innerStyle.paddingTop = 0; innerStyle.paddingBottom = 0;
                innerStyle.marginTop = 0; innerStyle.marginBottom = 0;
                innerStyle.flexGrow = 1;
                ForceUIFont(inner);
            }
        }

        /// <summary>
        /// The numeric value field: a fixed-width centred field whose text is Accent while it is
        /// editable and TextDim when it is not, so a locked value looks locked rather than merely
        /// unresponsive.
        /// </summary>
        public static void StyleValueField(UITK.TextField tf, float width, bool editable)
        {
            if (tf == null) return;
            Color ink = editable ? Accent : TextDim;
            StyleTextField(tf, ink);
            var s = tf.style;
            s.minWidth = width;
            s.maxWidth = width;
            s.height = 28;
            s.fontSize = 12;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.letterSpacing = 1;
            s.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            s.marginLeft = 6;
            s.marginRight = 6;
            s.flexShrink = 0;
            tf.isReadOnly = !editable;
            tf.selectAllOnFocus = true;

            var inner = tf.Q<UITK.TextElement>();
            if (inner != null)
                inner.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
        }

        // ========== PICKER (dropdown replacement) ==========

        /// <summary>
        /// Every picker list currently open, as its own close delegate. A picker parents its list
        /// to the UIDocument root so the list can paint outside the panel's clip, which means the
        /// list is NOT a descendant of the panel and does not go away when the panel is hidden.
        /// Every close path in this mod is display-only, so without this registry an open list
        /// survives the panel and keeps a full-rect invisible click catcher over the whole game.
        /// </summary>
        private static readonly List<Action> _openPickers = new List<Action>();

        /// <summary>
        /// True while at least one picker list is open. Lets a panel's Esc handler close just the
        /// list, the way it closes a dialog first, instead of tearing down the whole panel under
        /// someone who only wanted to back out of a dropdown.
        /// </summary>
        public static bool AnyPickerOpen => _openPickers.Count > 0;

        /// <summary>Dismisses every open picker list. Call from any path that hides or tears down
        /// a surface containing pickers. Safe to call when nothing is open.</summary>
        public static void CloseAllPickers()
        {
            if (_openPickers.Count == 0) return;
            var pending = _openPickers.ToArray();
            for (int i = 0; i < pending.Length; i++)
            {
                try { pending[i](); } catch { }
            }
            _openPickers.Clear();
        }

        /// <summary>
        /// A chevron drawn out of borders instead of a text glyph, because the game's font
        /// (Montserrat) may omit the Geometric Shapes block and a missing glyph renders as nothing.
        /// A square given two adjacent borders and rotated 45 degrees turns its corner into a point.
        /// </summary>
        public static UITK.VisualElement MakeCaret(Color color, float size = 7f, float thickness = 1.5f)
        {
            var box = new UITK.VisualElement { name = "Scorebug_Caret" };
            box.style.width = size * 2f;
            box.style.height = size * 2f;
            box.style.flexShrink = 0;
            box.style.alignItems = UITK.Align.Center;
            box.style.justifyContent = UITK.Justify.Center;
            box.pickingMode = UITK.PickingMode.Ignore;

            var tick = new UITK.VisualElement { name = "Scorebug_CaretTick" };
            tick.style.width = size;
            tick.style.height = size;
            tick.style.borderTopWidth = 0;
            tick.style.borderLeftWidth = 0;
            tick.style.borderRightWidth = thickness;
            tick.style.borderBottomWidth = thickness;
            tick.style.borderRightColor = color;
            tick.style.borderBottomColor = color;
            tick.style.rotate = new UITK.StyleRotate(new UITK.Rotate(45f));
            tick.pickingMode = UITK.PickingMode.Ignore;
            box.Add(tick);
            return box;
        }

        /// <summary>Flips a MakeCaret between pointing down (closed) and up (open).</summary>
        public static void SetCaretDirection(UITK.VisualElement caret, bool pointingDown)
        {
            if (caret == null) return;
            var tick = caret.Q<UITK.VisualElement>("Scorebug_CaretTick");
            if (tick == null) return;
            tick.style.rotate = new UITK.StyleRotate(new UITK.Rotate(pointingDown ? 45f : -135f));
        }

        /// <summary>Recolors a MakeCaret, for hover and disabled states.</summary>
        public static void SetCaretColor(UITK.VisualElement caret, Color color)
        {
            if (caret == null) return;
            var tick = caret.Q<UITK.VisualElement>("Scorebug_CaretTick");
            if (tick == null) return;
            tick.style.borderRightColor = color;
            tick.style.borderBottomColor = color;
        }

        /// <summary>
        /// A hand-built replacement for UITK.DropdownField, and the control you should reach for.
        /// The closed state is a flex row of value plus chevron, so the two can never overlap
        /// however long the value is. The open list is our own element parented to the UIDocument
        /// root, which puts it outside the panel's overflow clip and lets it paint over the rows
        /// below it.
        /// </summary>
        /// <param name="choices">Option labels, shown verbatim.</param>
        /// <param name="currentIndex">Index selected on build. Out-of-range falls back to 0.</param>
        /// <param name="onChanged">Fired on user selection only, never on build.</param>
        /// <param name="minWidth">Closed width floor. The open list matches the button's real width.</param>
        public static UITK.Button MakePicker(List<string> choices, int currentIndex,
            Action<string> onChanged, float minWidth = 150f)
        {
            const float ITEM_H = 30f;
            const float LIST_PAD = 4f;
            const float LIST_MAX_H = 320f;

            var opts = choices ?? new List<string>();
            int index = (currentIndex >= 0 && currentIndex < opts.Count) ? currentIndex : 0;

            var btn = new UITK.Button();
            btn.text = "";
            var s = btn.style;
            s.height = BTN_H;
            s.minWidth = minWidth;
            s.flexGrow = 0;
            s.flexShrink = 1;
            s.marginLeft = GAP;
            s.marginRight = 0;
            s.marginTop = 0;
            s.marginBottom = 0;
            s.paddingLeft = 12; s.paddingRight = 10;
            s.paddingTop = 0; s.paddingBottom = 0;
            s.flexDirection = UITK.FlexDirection.Row;
            s.alignItems = UITK.Align.Center;
            s.backgroundColor = TextFieldBg;
            SetUniformRadius(btn, BTN_RADIUS);
            SetUniformBorder(btn, 1f, PanelBorder);
            btn.focusable = false;
            ForceUIFont(btn);

            var value = new UITK.Label(index < opts.Count ? opts[index] : "");
            value.style.flexGrow = 1;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            value.style.overflow = UITK.Overflow.Hidden;
            value.style.color = TextPrimary;
            value.style.fontSize = 13;
            value.style.unityFontStyleAndWeight = FontStyle.Bold;
            value.style.letterSpacing = 1;
            value.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            value.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
            value.pickingMode = UITK.PickingMode.Ignore;
            ForceUIFont(value);
            btn.Add(value);

            var chevron = MakeCaret(Accent);
            chevron.style.marginLeft = 8;
            btn.Add(chevron);

            btn.RegisterCallback<UITK.MouseEnterEvent>(_ =>
            {
                btn.style.backgroundColor = RowBgHover;
                SetCaretColor(chevron, TextPrimary);
            });
            btn.RegisterCallback<UITK.MouseLeaveEvent>(_ =>
            {
                btn.style.backgroundColor = TextFieldBg;
                SetCaretColor(chevron, Accent);
            });

            UITK.VisualElement overlay = null;
            Action closeSelf = null;

            void Close()
            {
                if (overlay != null) { overlay.RemoveFromHierarchy(); overlay = null; }
                if (closeSelf != null) _openPickers.Remove(closeSelf);
                SetCaretDirection(chevron, true);
            }
            closeSelf = Close;

            void Open()
            {
                var root = btn.panel != null ? btn.panel.visualTree : null;
                if (root == null || opts.Count == 0) return;

                overlay = new UITK.VisualElement { name = "Scorebug_PickerOverlay" };
                var os = overlay.style;
                os.position = UITK.Position.Absolute;
                os.left = 0; os.top = 0; os.right = 0; os.bottom = 0;
                overlay.pickingMode = UITK.PickingMode.Position;

                // The down edge is swallowed but does not dismiss, and the up edge dismisses.
                // Dismissing on the down edge would let the matching up edge be re-picked against
                // whatever is underneath (the panel backdrop), closing the whole panel.
                overlay.RegisterCallback<UITK.PointerDownEvent>(e => e.StopPropagation());
                overlay.RegisterCallback<UITK.PointerUpEvent>(e => { Close(); e.StopPropagation(); });

                // Long lists (a logo folder with fifty PNGs) scroll instead of running off screen.
                var list = new UITK.ScrollView();
                list.verticalScrollerVisibility = UITK.ScrollerVisibility.Auto;
                list.horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden;
                var ls = list.style;
                ls.position = UITK.Position.Absolute;
                ls.flexDirection = UITK.FlexDirection.Column;
                ls.backgroundColor = SectionBg;
                ls.paddingTop = LIST_PAD; ls.paddingBottom = LIST_PAD;
                SetUniformRadius(list, BTN_RADIUS);
                SetUniformBorder(list, 1f, PanelBorder);
                list.RegisterCallback<UITK.PointerDownEvent>(e => e.StopPropagation());
                list.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());

                var wb = btn.worldBound;
                float listH = Mathf.Min(opts.Count * ITEM_H + LIST_PAD * 2f + 2f, LIST_MAX_H);
                ls.width = Mathf.Max(wb.width, minWidth);
                ls.height = listH;
                ls.left = wb.xMin;

                // Drop down if there is room, otherwise drop up.
                float rootH = root.worldBound.height > 1f ? root.worldBound.height : Screen.height;
                float below = wb.yMax + 4f;
                ls.top = (below + listH <= rootH) ? below : Mathf.Max(4f, wb.yMin - listH - 4f);

                for (int i = 0; i < opts.Count; i++)
                {
                    int pick = i;
                    bool selected = (i == index);

                    var item = new UITK.Button(() =>
                    {
                        index = pick;
                        value.text = opts[pick];
                        Close();
                        if (onChanged != null) onChanged(opts[pick]);
                    }) { text = opts[i] };

                    var its = item.style;
                    its.height = ITEM_H;
                    its.flexShrink = 0;
                    its.marginTop = 0; its.marginBottom = 0;
                    its.marginLeft = 0; its.marginRight = 0;
                    its.paddingLeft = 12; its.paddingRight = 12;
                    its.backgroundColor = selected ? AccentDim : Color.clear;
                    its.color = selected ? TextPrimary : TextMuted;
                    its.fontSize = 13;
                    its.unityFontStyleAndWeight = FontStyle.Bold;
                    its.letterSpacing = 1;
                    its.whiteSpace = UITK.WhiteSpace.NoWrap;
                    its.overflow = UITK.Overflow.Hidden;
                    its.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                    SetUniformRadius(item, 3f);
                    SetNoBorder(item);
                    item.focusable = false;
                    ForceUIFont(item);

                    if (!selected)
                    {
                        item.RegisterCallback<UITK.MouseEnterEvent>(_ =>
                        {
                            item.style.backgroundColor = RowBgHover;
                            item.style.color = TextPrimary;
                        });
                        item.RegisterCallback<UITK.MouseLeaveEvent>(_ =>
                        {
                            item.style.backgroundColor = Color.clear;
                            item.style.color = TextMuted;
                        });
                    }

                    list.Add(item);
                }

                overlay.Add(list);
                root.Add(overlay);
                overlay.BringToFront();
                if (!_openPickers.Contains(closeSelf)) _openPickers.Add(closeSelf);
                SetCaretDirection(chevron, false);

                // Scroll the current selection into view when the list is longer than its box.
                if (index > 0 && index < list.childCount)
                {
                    var target = list[index];
                    list.schedule.Execute(() => list.ScrollTo(target));
                }
            }

            btn.clicked += () =>
            {
                if (overlay != null) Close(); else Open();
            };

            // A picker left open while its row is torn down would strand the overlay on the root.
            btn.RegisterCallback<UITK.DetachFromPanelEvent>(_ => Close());

            return btn;
        }

        /// <summary>
        /// The scrolling body. minHeight 0 is not cosmetic: without it a flex child refuses to
        /// shrink below its content, and inside a clipped panel that pushes the footer off the
        /// bottom edge.
        /// </summary>
        public static void StyleScrollView(UITK.ScrollView sv)
        {
            if (sv == null) return;
            sv.verticalScrollerVisibility = UITK.ScrollerVisibility.Auto;
            sv.horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden;
            sv.style.flexGrow = 1;
            sv.style.flexShrink = 1;
            sv.style.minHeight = 0;
        }

        // ========== MODAL ==========

        /// <summary>The full-rect wash behind a dialog. Added to the UIDocument ROOT rather than
        /// to the panel so it covers everything. The caller decides whether a backdrop click
        /// dismisses.</summary>
        public static UITK.VisualElement MakeModalBackdrop(string name = "Scorebug_ModalBackdrop")
        {
            var overlay = new UITK.VisualElement { name = name };
            var s = overlay.style;
            s.position = UITK.Position.Absolute;
            s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
            s.backgroundColor = ModalBackdrop;
            s.alignItems = UITK.Align.Center;
            s.justifyContent = UITK.Justify.Center;
            overlay.pickingMode = UITK.PickingMode.Position;
            ForceUIFont(overlay);
            return overlay;
        }

        /// <summary>The centred card inside a modal backdrop.</summary>
        public static UITK.VisualElement MakeModalCard(float width)
        {
            var card = new UITK.VisualElement();
            var s = card.style;
            s.width = width;
            s.maxHeight = new UITK.Length(80, UITK.LengthUnit.Percent);
            s.flexDirection = UITK.FlexDirection.Column;
            s.backgroundColor = PanelBg;
            SetPadding(card, 18, 18, 16, 14);
            SetUniformRadius(card, PANEL_RADIUS);
            SetUniformBorder(card, 1f, PanelBorder);
            card.pickingMode = UITK.PickingMode.Position;
            card.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());
            ForceUIFont(card);
            return card;
        }

        // ========== FOOTER ==========

        /// <summary>The footer strip under the scrolling body. Right-aligned, because the footer
        /// holds closing actions. Anything that belongs on the left goes in with a spacer after it.</summary>
        public static UITK.VisualElement MakeFooter()
        {
            var footer = new UITK.VisualElement();
            footer.style.flexDirection = UITK.FlexDirection.Row;
            footer.style.alignItems = UITK.Align.Center;
            footer.style.justifyContent = UITK.Justify.FlexEnd;
            footer.style.marginTop = 12;
            footer.style.flexShrink = 0;
            return footer;
        }

        /// <summary>A flexGrow 1 gap, for pushing one cluster of buttons away from another.</summary>
        public static UITK.VisualElement MakeSpacer()
        {
            var sp = new UITK.VisualElement();
            sp.style.flexGrow = 1;
            return sp;
        }
    }
}
