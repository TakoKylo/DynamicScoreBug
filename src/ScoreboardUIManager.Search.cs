// ScoreboardUIManager.Search.cs - the SEARCH box, the sections, and the tagging that lets the
// search filter rows.
//
// Rows built by the Make*Row helpers tag themselves via MarkSearchable. Sections made by
// AddCfgSection carry "cfg-section", and their heading and note carry "cfg-header".
// ApplySearchFilter shows and hides those on the active tab as the query changes, so the
// results read as one flat list of matching rows.

using System;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private UITK.VisualElement ActiveTabContainer()
        {
            return ContainerFor(_activeTab);
        }

        // Tags a row so the SEARCH box can show/hide it by its text. The searchable text is
        // stored in userData; the "cfg-row" class lets ApplySearchFilter collect every row
        // regardless of which builder made it. Extra terms (a description, a pack name) make a
        // row findable by more than its title.
        private static void MarkSearchable(UITK.VisualElement row, params string[] terms)
        {
            if (row == null) return;
            var sb = new StringBuilder();
            if (terms != null)
            {
                foreach (var t in terms)
                {
                    if (string.IsNullOrEmpty(t)) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(StripRichText(t));
                }
            }
            row.userData = sb.ToString();
            row.AddToClassList("cfg-row");
        }

        private static string StripRichText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Regex.Replace(s, "<[^>]+>", "");
        }

        /// <summary>
        /// A settings group the way the game's SETTINGS lists are made: a heading, an optional
        /// note under it, then the block the rows go in, which is what this returns.
        /// </summary>
        private UITK.VisualElement AddCfgSection(UITK.VisualElement parent, string title, string subtitle = null)
        {
            var wrap = new UITK.VisualElement();
            wrap.AddToClassList("cfg-section");
            wrap.style.marginBottom = 16;

            if (!string.IsNullOrEmpty(title))
            {
                var heading = GameUI.Heading(title.ToUpperInvariant());
                heading.AddToClassList("cfg-header");
                wrap.Add(heading);
            }
            if (!string.IsNullOrEmpty(subtitle))
            {
                var note = GameUI.Note(subtitle);
                note.style.marginTop = 0;
                note.AddToClassList("cfg-header");
                wrap.Add(note);
            }

            var section = GameUI.SettingsSection();
            wrap.Add(section);
            parent.Add(wrap);
            return section;
        }

        // Filters the active tab's rows by the SEARCH query. An empty query shows everything; a
        // non-empty query hides non-matching rows and the section headings. A section whose every
        // row was filtered out goes with its rows, so no empty stubs are left behind. Collapsed
        // workshop pack groups are opened while searching so their hits are visible.
        private void ApplySearchFilter()
        {
            var container = ActiveTabContainer();
            if (container == null) return;

            string q = (_searchQuery ?? "").Trim().ToLowerInvariant();
            bool searching = q.Length > 0;

            foreach (var row in container.Query(className: "cfg-row").ToList())
            {
                string text = (row.userData as string ?? "").ToLowerInvariant();
                bool match = !searching || text.Contains(q);
                row.style.display = match ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            }

            // Searching force-opens every pack group so its hits are visible; clearing the query
            // passes null, which restores whatever the user had each group set to by hand rather
            // than slamming them all shut again.
            foreach (var group in container.Query(className: "cfg-group").ToList())
            {
                SetPackGroupExpanded(group, searching ? true : (bool?)null);
            }

            // A workshop pack whose presets all filtered out hides its header with them, so a
            // search does not leave a column of empty pack headings behind.
            foreach (var wrap in container.Query(className: "cfg-group-wrap").ToList())
            {
                wrap.style.display = (!searching || AnyRowShown(wrap)) ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            }

            foreach (var section in container.Query(className: "cfg-section").ToList())
            {
                foreach (var header in section.Query(className: "cfg-header").ToList())
                    header.style.display = searching ? UITK.DisplayStyle.None : UITK.DisplayStyle.Flex;

                section.style.display = (!searching || AnyRowShown(section)) ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            }
        }

        private static bool AnyRowShown(UITK.VisualElement parent)
        {
            foreach (var row in parent.Query(className: "cfg-row").ToList())
            {
                if (row.style.display.value == UITK.DisplayStyle.Flex) return true;
            }
            return false;
        }

        // The SEARCH box above the tabs: the game's text field, full width, filtering as you type.
        private UITK.VisualElement MakeSearchRow()
        {
            UITK.TextField field;
            var row = GameUI.TextFieldInput(null, _searchQuery, value =>
            {
                _searchQuery = value ?? "";
                ApplySearchFilter();
            }, out field, "SEARCH", false, "full");
            row.style.marginBottom = 8;
            _searchField = field;
            return row;
        }

        /// <summary>
        /// Rebuilds the tab bodies from the live config without tearing the panel down, keeping
        /// the active tab and the scroll position, so applying a preset from the PRESETS tab does
        /// not snap the user back to GENERAL or to the top of the list.
        /// </summary>
        private void RefreshUI()
        {
            if (_layer == null) return;
            var container = ActiveTabContainer();
            var scroll = container != null ? container.GetFirstAncestorOfType<UITK.ScrollView>() : null;
            float scrollY = scroll != null ? scroll.scrollOffset.y : 0f;

            RebuildTabs();

            if (scroll != null && scrollY > 0f)
            {
                // The new rows have no layout yet; restore once they have been measured.
                scroll.schedule.Execute(() => scroll.scrollOffset = new Vector2(0, scrollY));
            }
        }
    }
}
