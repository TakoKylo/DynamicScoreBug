// ScorebugFont.cs - the font every piece of scorebug text is drawn in.
//
// One lookup, so FONT under ADVANCED reaches all of it: the bar, the stat popups, the lineup and
// summary cards, the goal and win overlays and the end-of-game summary each ask for their font
// here. The config panel is NOT one of them - it is built from the game's own controls and stays
// in the game's font, so the window still looks like one of the game's own whatever the
// broadcast is set to.
//
// WHY THIS IS NOT JUST style.unityFont
//
// The first version of this set style.unityFont to a Font from
// Font.CreateDynamicFontFromOSFont, which is how you picked a font in the old UI system, and
// nothing changed on screen. UI Toolkit in Unity 6 draws text through TextCore, not through the
// legacy Font: a Font set on a label is turned into a TextCore FontAsset behind the scenes, and
// that conversion needs the font's actual face data. An OS font made that way carries a name and
// no face, the conversion comes back empty, and UI Toolkit falls back to the panel's default
// font - silently, which is exactly what "the setting does nothing" looks like.
//
// So a font is resolved to a FontAsset built from the installed family (the supported route for
// system fonts) and applied through style.unityFontDefinition, which takes precedence over
// unityFont. ApplyTo is what every label goes through; it falls back to unityFont for the game's
// own font, whose asset the panel already has.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.TextCore.Text;

namespace CustomScoreboard.UI
{
    internal static class ScorebugFont
    {
        /// <summary>What the picker calls the default, and what an empty config field means.</summary>
        public const string GameFontLabel = "Game font";

        // The size the atlas is built at. Not the size anything is drawn at - every label sets
        // its own and the atlas is populated on demand - but glyphs rasterised small and drawn
        // large come out soft, and 90 is what Unity's own font asset creation defaults to.
        private const int BuildSize = 90;

        /// <summary>A resolved font: the TextCore asset that actually draws, and the legacy Font
        /// object the scorebug's builders pass around to name it.</summary>
        private class Typeface
        {
            public Font Font;
            public FontAsset Asset;
        }

        // One entry per name asked for. Building a font asset reads the font off the system and
        // rasterises an atlas; the scorebug asks for its font on every rebuild and every popup.
        private static readonly Dictionary<string, Typeface> ByName =
            new Dictionary<string, Typeface>(StringComparer.OrdinalIgnoreCase);

        // The asset to draw a given Font object with, for ApplyTo. The builders carry a Font
        // from one end of a rebuild to the other (ScorebugBuildContext.Font, the uiFont local in
        // the popups), so that object is the handle a label has when it comes to be painted.
        private static readonly Dictionary<Font, FontAsset> ByFont = new Dictionary<Font, FontAsset>();

        /// <summary>
        /// The font a config names. Empty (what an older config and a fresh one both hold), the
        /// label itself, or a name this machine has no font for all give the game's own UI font:
        /// a config written on one PC can name a font another has never had, and falling back to
        /// the game font draws a scorebug that reads, where a missing font draws nothing.
        /// </summary>
        public static Font Resolve(string name)
        {
            string wanted = ValueFor(name);
            if (wanted.Length == 0) return GameFont();

            Typeface cached;
            // The null checks are not redundant: both are runtime assets, and an unload between
            // scenes can destroy them out from under the dictionary.
            if (ByName.TryGetValue(wanted, out cached) && cached.Font != null && cached.Asset != null)
            {
                ByFont[cached.Font] = cached.Asset;
                return cached.Font;
            }

            FontAsset asset = CreateAsset(wanted);
            if (asset == null)
            {
                Debug.LogWarning("[Scoreboard] Font '" + wanted + "' could not be loaded on this PC; "
                    + "drawing in the game's font instead.");
                return GameFont();
            }

            // A handle for the builders to carry. The dynamic font is the real one where the OS
            // gives us one; where it does not, an empty Font named after the family does the same
            // job, since nothing draws from it - the asset above is what paints.
            Font handle = null;
            try { handle = Font.CreateDynamicFontFromOSFont(wanted, 48); }
            catch { }
            if (handle == null) handle = new Font(wanted);

            ByName[wanted] = new Typeface { Font = handle, Asset = asset };
            ByFont[handle] = asset;
            Debug.Log("[Scoreboard] Scorebug font: " + wanted);
            return handle;
        }

        /// <summary>
        /// Draws one element in the resolved font. Every label the scorebug builds goes through
        /// this rather than setting style.unityFont itself - see the header for why that property
        /// alone does nothing for an OS font in Unity 6.
        /// </summary>
        public static void ApplyTo(VisualElement element, Font font)
        {
            if (element == null || font == null) return;

            FontAsset asset;
            if (ByFont.TryGetValue(font, out asset) && asset != null)
            {
                element.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
                return;
            }

            // The game's own font, or anything else handed in by a caller we do not know about:
            // the panel already has an asset for it, so the legacy property resolves.
            element.style.unityFont = font;
        }

        /// <summary>
        /// The names for the picker: the game font first, then every font the OS reports, sorted
        /// and with duplicates dropped. Windows lists a family once per style it has installed,
        /// and the list runs to a hundred and more either way, so the order is the only thing
        /// that makes a name findable in it.
        /// </summary>
        public static List<string> AvailableNames()
        {
            var names = new List<string> { GameFontLabel };
            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                if (installed != null)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var sorted = new List<string>();
                    for (int i = 0; i < installed.Length; i++)
                    {
                        string name = installed[i];
                        if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                        sorted.Add(name);
                    }
                    sorted.Sort(StringComparer.OrdinalIgnoreCase);
                    names.AddRange(sorted);
                }
            }
            catch (Exception e)
            {
                // No list is not no font: the game font is still there to pick, and a config that
                // already names one still resolves.
                Debug.LogWarning("[Scoreboard] Could not read the installed fonts: " + e.Message);
            }
            return names;
        }

        /// <summary>The name to show for what a config holds, so an empty field reads as the default.</summary>
        public static string LabelFor(string configured)
        {
            return string.IsNullOrEmpty(configured) ? GameFontLabel : configured;
        }

        /// <summary>The value to store for what the picker shows: the default is stored empty, so
        /// a config carries "no choice made" rather than the label's own text.</summary>
        public static string ValueFor(string picked)
        {
            return string.IsNullOrEmpty(picked) || picked == GameFontLabel ? "" : picked.Trim();
        }

        /// <summary>The game's own UI font, with its asset registered so ApplyTo can paint with it.</summary>
        private static Font GameFont()
        {
            Font font = GameUI.PanelFont();
            FontAsset asset = GameUI.PanelFontAsset();
            if (font != null && asset != null) ByFont[font] = asset;
            return font;
        }

        /// <summary>
        /// A font asset for an installed family. The name the OS reports is a full name - "Arial",
        /// "Arial Black", "Segoe UI Semibold" - and TextCore wants the family and the style apart,
        /// so the whole name is tried as a family first (which is right for "Arial Black", a
        /// family of its own) and then split at its last space (which is right for "Segoe UI
        /// Semibold"). Last, the legacy route, for a font the family lookup cannot place.
        /// </summary>
        private static FontAsset CreateAsset(string name)
        {
            FontAsset asset = FromFamily(name, "Regular");
            if (asset != null) return asset;

            int space = name.LastIndexOf(' ');
            if (space > 0)
            {
                asset = FromFamily(name.Substring(0, space), name.Substring(space + 1));
                if (asset != null) return asset;
            }

            try
            {
                Font legacy = Font.CreateDynamicFontFromOSFont(name, BuildSize);
                if (legacy != null) asset = FontAsset.CreateFontAsset(legacy);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Font '" + name + "' could not be built: " + e.Message);
            }
            return asset;
        }

        private static FontAsset FromFamily(string family, string style)
        {
            try { return FontAsset.CreateFontAsset(family, style, BuildSize); }
            catch { return null; }
        }
    }
}
