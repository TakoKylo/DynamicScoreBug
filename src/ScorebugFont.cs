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
//
// WHERE THE NAMES COME FROM
//
// TextCore opens a system font by family and style ("Calibri", "Bold Italic"), and both have to
// match what the font file itself says. Font.GetOSInstalledFontNames gives one flat name, and
// taking that apart by guessing lost two kinds of font: every "X Bold Italic" (split at the last
// space it asks for the italic of a family called "X Bold") and any whose upright face is not
// called Regular (Cascadia Code's is "Roman"). So the list is read from TextCore's own table of
// installed faces, which has the two halves apart already, and a name is matched against that.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.TextCore.LowLevel;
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

        /// <summary>One installed face, named the way TextCore looks it up.</summary>
        private struct Face
        {
            public string Family;
            public string Style;
        }

        // The styles a family's ordinary upright face goes by, best first. Nearly all say
        // Regular; the rest are what the fonts that do not say it use instead.
        private static readonly string[] UprightStyles = { "Regular", "Roman", "Normal", "Book", "Text" };

        // Fonts Windows ships that cannot draw a scorebug: the ones whose letters are missing or
        // are pictures instead (Symbol's are Greek), and the colour emoji font, which TextCore
        // cannot build this kind of asset from. Only kept out of the picker - a config that names
        // one still gets it.
        private static readonly HashSet<string> NotForText = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Marlett", "Segoe MDL2 Assets", "Segoe Fluent Icons", "Segoe UI Emoji",
            "Symbol", "Webdings", "Wingdings", "Wingdings 2", "Wingdings 3"
        };

        // Read once: the table only changes when a font is installed, and Unity does not see
        // that until the game is reopened either.
        private static List<Face> installedFaces;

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
        /// The names for the picker: the game font first, then every installed font that can draw
        /// text, sorted and with duplicates dropped. A family is listed once per style it has
        /// installed, and the list runs to a hundred and more, so the order is the only thing
        /// that makes a name findable in it.
        /// </summary>
        public static List<string> AvailableNames()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sorted = new List<string>();

            List<Face> faces = InstalledFaces();
            for (int i = 0; i < faces.Count; i++)
            {
                if (NotForText.Contains(faces[i].Family)) continue;
                string name = NameOf(faces[i]);
                if (seen.Add(name)) sorted.Add(name);
            }

            // Only when TextCore's table could not be read: the OS names are a worse list, since
            // some of them will not resolve, but better than offering nothing.
            if (faces.Count == 0)
            {
                try
                {
                    string[] installed = Font.GetOSInstalledFontNames();
                    for (int i = 0; installed != null && i < installed.Length; i++)
                    {
                        string name = installed[i];
                        if (string.IsNullOrEmpty(name) || NotForText.Contains(name)) continue;
                        if (seen.Add(name)) sorted.Add(name);
                    }
                }
                catch (Exception e)
                {
                    // No list is not no font: the game font is still there to pick, and a config
                    // that already names one still resolves.
                    Debug.LogWarning("[Scoreboard] Could not read the installed fonts: " + e.Message);
                }
            }

            sorted.Sort(StringComparer.OrdinalIgnoreCase);
            sorted.Insert(0, GameFontLabel);
            return sorted;
        }

        /// <summary>
        /// Every face TextCore can open on this PC. FontEngine keeps the table to itself, so it is
        /// read by reflection; empty when a Unity update has moved it, which every caller takes
        /// as "go by the OS names instead".
        /// </summary>
        private static List<Face> InstalledFaces()
        {
            if (installedFaces != null) return installedFaces;

            var faces = new List<Face>();
            try
            {
                const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.Static | BindingFlags.Instance;
                MethodInfo read = typeof(FontEngine).GetMethod("GetSystemFontReferences", any, null, Type.EmptyTypes, null);
                var table = read != null ? read.Invoke(null, null) as Array : null;
                if (table != null)
                {
                    Type entry = table.GetType().GetElementType();
                    FieldInfo family = entry.GetField("familyName", any);
                    FieldInfo style = entry.GetField("styleName", any);
                    if (family != null && style != null)
                    {
                        foreach (object item in table)
                        {
                            var face = new Face
                            {
                                Family = family.GetValue(item) as string,
                                Style = style.GetValue(item) as string ?? ""
                            };
                            if (!string.IsNullOrEmpty(face.Family)) faces.Add(face);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not read the font table: " + e.Message);
                faces.Clear();
            }

            installedFaces = faces;
            return faces;
        }

        /// <summary>What a face is called in the picker: the family alone for its ordinary face,
        /// which is what a config has always held for one, and family and style for the rest.</summary>
        private static string NameOf(Face face)
        {
            return face.Style.Length == 0 || Same(face.Style, "Regular") || Same(face.Style, "Roman")
                ? face.Family
                : face.Family + " " + face.Style;
        }

        /// <summary>
        /// The installed face a name means. The exact name first, then the bare family (its
        /// upright face, or its first one when it has none), then a family with a shortened
        /// style: the OS calls Sitka's "Text Italic" just "Sitka Italic", and a config may too.
        /// </summary>
        private static bool FindFace(string name, out Face found)
        {
            List<Face> faces = InstalledFaces();
            for (int i = 0; i < faces.Count; i++)
            {
                if (!Same(NameOf(faces[i]), name) && !Same(faces[i].Family + " " + faces[i].Style, name)) continue;
                found = faces[i];
                return true;
            }

            int best = -1, bestRank = int.MaxValue;
            for (int i = 0; i < faces.Count; i++)
            {
                if (!Same(faces[i].Family, name)) continue;
                int rank = Array.FindIndex(UprightStyles, s => Same(s, faces[i].Style));
                if (rank < 0) rank = UprightStyles.Length;
                if (rank >= bestRank) continue;
                best = i;
                bestRank = rank;
            }

            for (int i = 0; best < 0 && i < faces.Count; i++)
            {
                string family = faces[i].Family + " ";
                if (!name.StartsWith(family, StringComparison.OrdinalIgnoreCase)) continue;
                if (faces[i].Style.EndsWith(" " + name.Substring(family.Length), StringComparison.OrdinalIgnoreCase)) best = i;
            }

            found = best >= 0 ? faces[best] : default(Face);
            return best >= 0;
        }

        /// <summary>Whether this computer has a font for a name, without building anything.</summary>
        public static bool IsInstalled(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;

            Face face;
            if (FindFace(name, out face)) return true;
            if (InstalledFaces().Count > 0) return false;

            // No table to look in, so the OS names, which are what CreateAsset would go by too.
            try { return Array.Exists(Font.GetOSInstalledFontNames() ?? new string[0], n => Same(n, name)); }
            catch { return false; }
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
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
        /// A font asset for an installed font, by the face the name matches in TextCore's table.
        /// Without a table the name is taken apart by guessing instead: whole as a family, then
        /// split at each space from the right, which places "Segoe UI Semibold" on the first try
        /// and "Calibri Bold Italic" on the second. Last, the legacy route, for a font neither
        /// can place.
        /// </summary>
        private static FontAsset CreateAsset(string name)
        {
            FontAsset asset = null;
            Face face;
            if (FindFace(name, out face))
            {
                asset = FromFamily(face.Family, face.Style);
                if (asset != null) return asset;
            }
            else if (InstalledFaces().Count == 0)
            {
                asset = FromFamily(name, "Regular");
                for (int space = name.LastIndexOf(' '); asset == null && space > 0; space = name.LastIndexOf(' ', space - 1))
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
