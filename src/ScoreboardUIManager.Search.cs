// ScoreboardUIManager.Search.cs - the SEARCH box and the tagging that lets it filter rows.
//
// Rows built by the Make*Row helpers tag themselves via MarkSearchable; section cards made by
// AddCfgSection carry "cfg-section" and their header block "cfg-header". ApplySearchFilter
// shows and hides those on the active tab as the query changes, so the results read as one flat
// list of matching rows.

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
            switch (_activeTab)
            {
                case ScoreboardTab.General: return _generalContent;
                case ScoreboardTab.Presets: return _presetsContent;
                case ScoreboardTab.Advanced: return _advancedContent;
                case ScoreboardTab.Tests: return _testsContent;
                default: return null;
            }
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

        // A themed section card that the search filter understands.
        private UITK.VisualElement AddCfgSection(UITK.VisualElement parent, string title, string subtitle = null)
        {
            var card = ScorebugTheme.AddSection(parent, title, subtitle);
            card.AddToClassList("cfg-section");
            if (card.childCount > 0) card[0].AddToClassList("cfg-header");
            return card;
        }

        // Filters the active tab's rows by the SEARCH query. An empty query shows everything; a
        // non-empty query hides non-matching rows and the section headers. A card whose every
        // row was filtered out goes with its rows, so no empty stubs of padding are left behind.
        // Collapsed workshop pack groups are opened while searching so their hits are visible.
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
                bool anyInPack = false;
                foreach (var row in wrap.Query(className: "cfg-row").ToList())
                {
                    if (row.style.display.value == UITK.DisplayStyle.Flex) { anyInPack = true; break; }
                }
                wrap.style.display = (!searching || anyInPack) ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            }

            foreach (var card in container.Query(className: "cfg-section").ToList())
            {
                var header = card.childCount > 0 ? card[0] : null;
                if (header != null && header.ClassListContains("cfg-header"))
                    header.style.display = searching ? UITK.DisplayStyle.None : UITK.DisplayStyle.Flex;

                bool anyVisible = false;
                foreach (var row in card.Query(className: "cfg-row").ToList())
                {
                    if (row.style.display.value == UITK.DisplayStyle.Flex) { anyVisible = true; break; }
                }
                card.style.display = (!searching || anyVisible) ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            }
        }

        // The SEARCH box parked in the header's dead space to the right of the title.
        private UITK.VisualElement MakeSearchAside()
        {
            var aside = new UITK.VisualElement();
            aside.style.flexDirection = UITK.FlexDirection.Row;
            aside.style.alignItems = UITK.Align.Center;

            var label = ScorebugTheme.MakeLabel("SEARCH", 11, ScorebugTheme.TextMuted);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.letterSpacing = 3;
            label.style.marginRight = 8;
            label.style.flexShrink = 0;
            aside.Add(label);

            _searchField = new UITK.TextField { value = _searchQuery };
            _searchField.style.width = 200;
            _searchField.style.height = 28;
            _searchField.style.marginLeft = 0;
            _searchField.style.marginRight = 0;
            ScorebugTheme.StyleTextField(_searchField);
            _searchField.RegisterValueChangedCallback(e =>
            {
                _searchQuery = e.newValue ?? "";
                ApplySearchFilter();
            });
            aside.Add(_searchField);
            return aside;
        }

        /// <summary>
        /// Rebuilds the tab bodies from the live config without tearing the panel down, keeping
        /// the active tab and the scroll position, so applying a preset from the PRESETS tab does
        /// not snap the user back to GENERAL or to the top of the list.
        /// </summary>
        private void RefreshUI()
        {
            if (_panel == null) return;
            float scrollY = _scrollView != null ? _scrollView.scrollOffset.y : 0f;

            RebuildTabs();

            if (_scrollView != null && scrollY > 0f)
            {
                var sv = _scrollView;
                // The new rows have no layout yet; restore once they have been measured.
                sv.schedule.Execute(() => sv.scrollOffset = new Vector2(0, scrollY));
            }
        }
    }
}
