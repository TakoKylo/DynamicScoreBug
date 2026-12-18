// ScoreboardUIManager.PresetRows.cs - the rows on the PRESETS tab.
//
// Built-in presets are listed directly; presets from workshop packs are grouped under a
// collapsible header per pack (a pack can hold thirty teams). Every edit writes the presets
// file and rebuilds the tab, since reordering and removing shift the indices the rows hold.
//
// One structural thing to know: presets live in ONE flat list but are DISPLAYED grouped by pack,
// and a row carries its index into that flat list. The workshop scanner appends pack presets
// after the user's own, and a newly saved preset is appended after THOSE, so a group's indices
// are not contiguous. Reordering therefore has to step to the previous/next index within the
// same group, never index +/- 1, or the arrows swap a preset with one from another pack.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private const string BuiltInPackName = "Built-in";
        private const string NoTrlPresetLabel = "(none)";

        // Marks a pack group the user opened by hand, so clearing the search box restores it
        // instead of collapsing everything.
        private const string PackGroupOpenClass = "cfg-group-user-open";

        // Names of TRL presets, refreshed each time the preset rows are (re)built.
        private List<string> _trlPresetNames = new List<string>();

        private static bool IsBuiltIn(string packName)
        {
            return string.IsNullOrEmpty(packName) || packName == BuiltInPackName;
        }

        // ========== TEAM PRESETS ==========

        private void BuildTeamPresetRows(UITK.VisualElement root)
        {
            root.Clear();
            if (_presetsConfig == null) _presetsConfig = LoadPresetsConfig();

            // Cache the list of TRL presets once per rebuild (each call reads from disk).
            _trlPresetNames = Integration.ToasterReskinLoaderPresetSync.GetPresetNames();

            var groups = GroupByPack(_presetsConfig.teamPresets.Select(p => p.packName).ToList());

            if (_presetsConfig.teamPresets.Count == 0)
                root.Add(ScorebugTheme.MakeNote("No team presets yet. Set up a side under ADVANCED, then save it below.", ScorebugTheme.TextDim));

            foreach (var group in groups)
            {
                UITK.VisualElement target = root;
                if (!IsBuiltIn(group.Key))
                    target = MakePackGroup(root, group.Key, group.Value.Count);

                foreach (int index in group.Value)
                    target.Add(MakeTeamPresetRow(_presetsConfig.teamPresets[index], index, group.Value, IsBuiltIn(group.Key)));
            }
        }

        private UITK.VisualElement MakeTeamPresetRow(TeamPreset preset, int index, List<int> siblings, bool editable)
        {
            var row = ScorebugTheme.MakeRow(false);
            MarkSearchable(row, preset.presetName, preset.teamName, preset.packName);

            // Name: editable for the user's own presets, read-only for pack presets.
            var nameField = new UITK.TextField { value = preset.presetName ?? "" };
            ScorebugTheme.StyleTextField(nameField, editable ? ScorebugTheme.TextPrimary : ScorebugTheme.TextMuted);
            nameField.style.flexGrow = 1;
            nameField.style.flexShrink = 1;
            nameField.style.minWidth = 120;
            nameField.style.height = 32;
            nameField.style.marginRight = ScorebugTheme.GAP;
            nameField.isReadOnly = !editable;
            if (editable)
            {
                Action commit = () =>
                {
                    if (index >= _presetsConfig.teamPresets.Count) return;
                    string v = nameField.value ?? "";
                    if (v == _presetsConfig.teamPresets[index].presetName) return;
                    _presetsConfig.teamPresets[index].presetName = v;
                    row.userData = v + " " + preset.teamName;
                    SavePresetsConfig(_presetsConfig);
                };
                nameField.RegisterCallback<UITK.FocusOutEvent>(_ => commit());
                nameField.RegisterCallback<UITK.KeyDownEvent>(e => { if (IsEnter(e)) { commit(); e.StopPropagation(); } });
            }
            row.Add(nameField);

            // A small swatch of the preset's colours so a list of names is scannable.
            row.Add(MakePresetSwatch(preset.teamColorHex, preset.teamTextColorHex));

            bool hasTrlControl = AddTrlLinkControl(row, preset, index, editable);

            // The actions go into one cluster rather than straight onto the row. If the row has to
            // wrap, the whole group moves to the second line together. Wrapping the raw children
            // instead broke the line between LEFT and RIGHT, stranding RIGHT alone at the far left
            // under the name field, at the opposite end of the row from LEFT - which is an easy way
            // to apply a team to the wrong side. flexGrow plus FlexEnd keeps the cluster hard right
            // on whichever line it lands.
            var actions = new UITK.VisualElement();
            actions.style.flexDirection = UITK.FlexDirection.Row;
            actions.style.alignItems = UITK.Align.Center;
            actions.style.flexShrink = 0;
            actions.style.justifyContent = UITK.Justify.FlexEnd;

            // Grow only on the row that can wrap. There the cluster lands alone on line two and
            // growing is what lets FlexEnd push it right. On a single line it buys nothing - the
            // cluster is the last child, so it is already hard right - and it would split the free
            // space with the name field, which also grows, truncating long names for no reason.
            actions.style.flexGrow = hasTrlControl ? 1 : 0;

            if (editable)
            {
                AddReorderButtons(actions, index, siblings, (a, b) =>
                {
                    var tmp = _presetsConfig.teamPresets[a];
                    _presetsConfig.teamPresets[a] = _presetsConfig.teamPresets[b];
                    _presetsConfig.teamPresets[b] = tmp;
                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                });

                var removeBtn = new UITK.Button(() =>
                {
                    if (index >= _presetsConfig.teamPresets.Count) return;
                    _presetsConfig.teamPresets.RemoveAt(index);
                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                }) { text = "Remove" };
                ScorebugTheme.StyleCompactButton(removeBtn);
                ScorebugTheme.AddDangerHover(removeBtn, ScorebugTheme.ButtonBg);
                actions.Add(removeBtn);
            }

            var applyLeft = new UITK.Button(() => ApplyTeamPreset(preset, true)) { text = "Left" };
            ScorebugTheme.StyleCompactButton(applyLeft);
            applyLeft.style.minWidth = 72;
            ScorebugTheme.AddButtonFlash(applyLeft);
            actions.Add(applyLeft);

            var applyRight = new UITK.Button(() => ApplyTeamPreset(preset, false)) { text = "Right" };
            ScorebugTheme.StyleCompactButton(applyRight);
            applyRight.style.minWidth = 72;
            ScorebugTheme.AddButtonFlash(applyRight);
            actions.Add(applyRight);

            row.Add(actions);

            // Only the ToasterReskinLoader build of this row is too wide for the panel at its
            // 720px floor. The common case stays NoWrap, which keeps the name field's flexShrink
            // doing its job: wrapping picks lines from each child's content size, so a long preset
            // name would otherwise claim a whole line instead of simply shortening.
            if (hasTrlControl) row.style.flexWrap = UITK.Wrap.Wrap;

            return row;
        }

        /// <summary>
        /// The optional link to a ToasterReskinLoader preset, applied to whichever side this team
        /// preset is applied to. Only the user's own presets get an editable picker: a workshop
        /// pack's presets are re-read from the pack folder on every launch and never written to
        /// the user's file, so a link set on one would silently vanish on restart. A pack preset
        /// that ships with a link shows it as plain text instead.
        /// </summary>
        /// <returns>True when it actually added controls, so the caller knows the row got wider.</returns>
        private bool AddTrlLinkControl(UITK.VisualElement row, TeamPreset preset, int index, bool editable)
        {
            string storedTrl = preset.trlPresetName ?? "";
            bool available = Integration.ToasterReskinLoaderPresetSync.IsPresetSystemAvailable;
            if (!available && storedTrl.Length == 0) return false;

            var trlLabel = ScorebugTheme.MakeLabel("TRL", 11, ScorebugTheme.TextMuted);
            trlLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            trlLabel.style.letterSpacing = 2;
            trlLabel.style.marginLeft = 4;
            trlLabel.style.flexShrink = 0;
            row.Add(trlLabel);

            if (!editable)
            {
                var shown = ScorebugTheme.MakeLabel(storedTrl.Length > 0 ? storedTrl : NoTrlPresetLabel, 12, ScorebugTheme.TextDim);
                shown.style.marginLeft = ScorebugTheme.GAP;
                shown.style.marginRight = 0;
                shown.style.flexShrink = 0;
                shown.style.whiteSpace = UITK.WhiteSpace.NoWrap;
                row.Add(shown);
                return true;
            }

            var trlChoices = new List<string> { NoTrlPresetLabel };
            trlChoices.AddRange(_trlPresetNames);
            // Keep an orphaned saved value selectable so it isn't silently dropped.
            if (storedTrl.Length > 0 && !trlChoices.Contains(storedTrl))
                trlChoices.Add(storedTrl);

            int trlIndex = storedTrl.Length == 0 ? 0 : Math.Max(0, trlChoices.IndexOf(storedTrl));
            var trlPicker = ScorebugTheme.MakePicker(trlChoices, trlIndex, value =>
            {
                if (index >= _presetsConfig.teamPresets.Count) return;
                _presetsConfig.teamPresets[index].trlPresetName = value == NoTrlPresetLabel ? "" : value;
                SavePresetsConfig(_presetsConfig);
            }, 150f);
            trlPicker.style.height = 32;
            row.Add(trlPicker);
            return true;
        }

        private void ApplyTeamPreset(TeamPreset preset, bool blueSide)
        {
            FlushDebounced();
            if (blueSide) _config.ApplyTeamPresetToBlue(preset);
            else _config.ApplyTeamPresetToRed(preset);
            SaveScoreboardConfig(_config);
            if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI();

            // Apply the linked ToasterReskinLoader preset to the same side, if any.
            Integration.ToasterReskinLoaderPresetSync.ApplyPresetByName(preset.trlPresetName, blueSide);

            // The ADVANCED rows show the new values.
            RefreshUI();
        }

        private void AddPresetRow(bool isBlue, string defaultName)
        {
            FlushDebounced();
            if (_presetsConfig == null) _presetsConfig = LoadPresetsConfig();

            TeamPreset newPreset = isBlue
                ? _config.CreateBluePresetFromCurrent(defaultName)
                : _config.CreateRedPresetFromCurrent(defaultName);

            InsertOwnPreset(_presetsConfig.teamPresets, newPreset, p => p.packName);
            SavePresetsConfig(_presetsConfig);
            RefreshUI();
        }

        // ========== SIZE PRESETS ==========

        private void BuildSizePresetRows(UITK.VisualElement root)
        {
            root.Clear();
            if (_presetsConfig == null) _presetsConfig = LoadPresetsConfig();

            var groups = GroupByPack(_presetsConfig.sizePresets.Select(p => p.packName).ToList());

            if (_presetsConfig.sizePresets.Count == 0)
                root.Add(ScorebugTheme.MakeNote("No size presets yet. Lay the scorebug out under ADVANCED, then save it below.", ScorebugTheme.TextDim));

            foreach (var group in groups)
            {
                UITK.VisualElement target = root;
                if (!IsBuiltIn(group.Key))
                    target = MakePackGroup(root, group.Key, group.Value.Count);

                foreach (int index in group.Value)
                    target.Add(MakeSizePresetRow(_presetsConfig.sizePresets[index], index, group.Value, IsBuiltIn(group.Key)));
            }
        }

        private UITK.VisualElement MakeSizePresetRow(SizePreset preset, int index, List<int> siblings, bool editable)
        {
            var row = ScorebugTheme.MakeRow(false);
            MarkSearchable(row, preset.presetName, preset.packName);

            var nameField = new UITK.TextField { value = preset.presetName ?? "" };
            ScorebugTheme.StyleTextField(nameField, editable ? ScorebugTheme.TextPrimary : ScorebugTheme.TextMuted);
            nameField.style.flexGrow = 1;
            nameField.style.flexShrink = 1;
            nameField.style.minWidth = 120;
            nameField.style.height = 32;
            nameField.style.marginRight = ScorebugTheme.GAP;
            nameField.isReadOnly = !editable;
            if (editable)
            {
                Action commit = () =>
                {
                    if (index >= _presetsConfig.sizePresets.Count) return;
                    string v = nameField.value ?? "";
                    string old = _presetsConfig.sizePresets[index].presetName;
                    if (v == old) return;
                    _presetsConfig.sizePresets[index].presetName = v;
                    row.userData = v;
                    SavePresetsConfig(_presetsConfig);

                    // selectedSizePreset tracks the applied preset BY NAME, so renaming the one
                    // that is currently applied has to carry the name across or the ACTIVE pill
                    // silently moves to nothing.
                    //
                    // Only when no OTHER preset still holds the old name, for the same reason the
                    // remove path below checks: duplicate names are easy to make, and carrying the
                    // name to THIS row would otherwise hand the pill to a preset that was never
                    // applied while the scorebug keeps drawing the one that was. The line above has
                    // already renamed this entry, so any remaining match is a genuine other preset.
                    if (!string.IsNullOrEmpty(old) && _config.selectedSizePreset == old
                        && !_presetsConfig.sizePresets.Any(p => p.presetName == old))
                    {
                        _config.selectedSizePreset = v;
                        SaveScoreboardConfig(_config);
                    }
                };
                nameField.RegisterCallback<UITK.FocusOutEvent>(_ => commit());
                nameField.RegisterCallback<UITK.KeyDownEvent>(e => { if (IsEnter(e)) { commit(); e.StopPropagation(); } });
            }
            row.Add(nameField);

            // A one-line readout of what the preset does, so the list is scannable.
            var summary = ScorebugTheme.MakeLabel(
                "x " + Fmt(preset.scoreboardX, "0") + "  y " + Fmt(preset.scoreboardY, "0") + "  scale " + Fmt(preset.scoreboardScale, "0.##"),
                11, ScorebugTheme.TextMuted);
            summary.style.marginRight = ScorebugTheme.GAP;
            summary.style.flexShrink = 0;
            summary.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            row.Add(summary);

            bool active = !string.IsNullOrEmpty(_config.selectedSizePreset) && _config.selectedSizePreset == preset.presetName;
            if (active) row.Add(ScorebugTheme.MakeStatePill("ACTIVE", true));

            if (editable)
            {
                AddReorderButtons(row, index, siblings, (a, b) =>
                {
                    var tmp = _presetsConfig.sizePresets[a];
                    _presetsConfig.sizePresets[a] = _presetsConfig.sizePresets[b];
                    _presetsConfig.sizePresets[b] = tmp;
                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                });

                var removeBtn = new UITK.Button(() =>
                {
                    if (index >= _presetsConfig.sizePresets.Count) return;

                    // selectedSizePreset names the applied preset, and the ACTIVE pill is driven
                    // off that name. Deleting the applied preset without clearing it leaves a dead
                    // name behind, so a later preset saved under the same name would wear the pill
                    // while the scorebug is still drawing the old layout.
                    string gone = _presetsConfig.sizePresets[index].presetName;
                    _presetsConfig.sizePresets.RemoveAt(index);

                    // Only when no preset of that name is left. Duplicate names are easy to make -
                    // saving the current layout twice both times seeds "New Size Preset", and a
                    // workshop pack can ship one matching the applied name - and clearing on a
                    // name match alone would strip the ACTIVE pill off a preset that is still live.
                    if (!string.IsNullOrEmpty(gone) && _config.selectedSizePreset == gone
                        && !_presetsConfig.sizePresets.Any(p => p.presetName == gone))
                    {
                        _config.selectedSizePreset = "";
                        SaveScoreboardConfig(_config);
                    }

                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                }) { text = "Remove" };
                ScorebugTheme.StyleCompactButton(removeBtn);
                ScorebugTheme.AddDangerHover(removeBtn, ScorebugTheme.ButtonBg);
                row.Add(removeBtn);
            }

            var applyBtn = new UITK.Button(() =>
            {
                FlushDebounced();
                _config.ApplySizePreset(preset);
                SaveScoreboardConfig(_config);
                if (_scoreboardReference != null && _config.enableCustomScoreboard)
                    _scoreboardReference.RefreshScoreboardUI();
                Debug.Log("[Scoreboard] Applied size preset: " + preset.presetName);
                RefreshUI();
            }) { text = "Apply" };
            ScorebugTheme.StyleCompactButton(applyBtn);
            ScorebugTheme.AddButtonFlash(applyBtn);
            row.Add(applyBtn);

            return row;
        }

        private void AddSizePresetRow(string defaultName)
        {
            FlushDebounced();
            if (_presetsConfig == null) _presetsConfig = LoadPresetsConfig();

            InsertOwnPreset(_presetsConfig.sizePresets, _config.CreateSizePresetFromCurrent(defaultName), p => p.packName);
            SavePresetsConfig(_presetsConfig);
            RefreshUI();
        }

        // ========== SHARED PIECES ==========

        /// <summary>
        /// Adds one of the user's own presets at the end of the user's own block, BEFORE any
        /// workshop-pack presets the scanner appended. Plain Add would drop it after the pack
        /// presets, where it still renders under "Built-in" but its neighbours in the flat list
        /// belong to another pack.
        /// </summary>
        private static void InsertOwnPreset<T>(List<T> list, T item, Func<T, string> packOf)
        {
            int insertAt = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsBuiltIn(packOf(list[i]))) { insertAt = i; break; }
            }
            list.Insert(insertAt, item);
        }

        // Indices grouped by pack, built-in first then packs alphabetically, order preserved
        // within a group.
        private static List<KeyValuePair<string, List<int>>> GroupByPack(List<string> packNames)
        {
            var map = new Dictionary<string, List<int>>();
            for (int i = 0; i < packNames.Count; i++)
            {
                string key = IsBuiltIn(packNames[i]) ? BuiltInPackName : packNames[i];
                List<int> list;
                if (!map.TryGetValue(key, out list))
                {
                    list = new List<int>();
                    map[key] = list;
                }
                list.Add(i);
            }
            return map
                .OrderBy(kvp => kvp.Key == BuiltInPackName ? 0 : 1)
                .ThenBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // The colour chip on a team preset row: team colour with a bar of the text colour.
        private static UITK.VisualElement MakePresetSwatch(string teamHex, string textHex)
        {
            var plate = new UITK.VisualElement();
            plate.style.width = 40;
            plate.style.height = 28;
            plate.style.flexShrink = 0;
            plate.style.marginRight = ScorebugTheme.GAP;
            plate.style.backgroundColor = ParseHexOrWhite(teamHex);
            plate.style.alignItems = UITK.Align.Center;
            plate.style.justifyContent = UITK.Justify.Center;
            ScorebugTheme.SetUniformRadius(plate, 4f);
            ScorebugTheme.SetUniformBorder(plate, 1f, ScorebugTheme.PanelBorder);

            var bar = new UITK.VisualElement();
            bar.style.width = 18;
            bar.style.height = 4;
            bar.style.backgroundColor = ParseHexOrWhite(textHex);
            ScorebugTheme.SetUniformRadius(bar, 2f);
            plate.Add(bar);
            return plate;
        }

        /// <summary>
        /// Up/down steppers, drawn with border chevrons rather than the triangle glyphs the game's
        /// font may not carry.
        ///
        /// <paramref name="siblings"/> is the flat-list indices of the rows DISPLAYED in this
        /// group, in display order. A move steps to the adjacent entry in that list, so a preset
        /// can only ever swap with another preset from its own group, and the arrow is omitted at
        /// the group's ends. Using index +/- 1 here would reach into whatever happened to sit next
        /// in the flat list, which for the last of the user's own presets is a workshop pack's.
        /// </summary>
        private static void AddReorderButtons(UITK.VisualElement row, int index, List<int> siblings, Action<int, int> swap)
        {
            int pos = siblings != null ? siblings.IndexOf(index) : -1;
            if (pos < 0) return;

            if (pos > 0)
            {
                int target = siblings[pos - 1];
                var up = new UITK.Button(() => swap(index, target));
                ScorebugTheme.StyleStepButton(up);
                var caret = ScorebugTheme.MakeCaret(ScorebugTheme.TextPrimary, 6f);
                ScorebugTheme.SetCaretDirection(caret, false);
                caret.style.marginTop = 3;
                up.Add(caret);
                ScorebugTheme.AddButtonFlash(up);
                row.Add(up);
            }
            if (pos < siblings.Count - 1)
            {
                int target = siblings[pos + 1];
                var down = new UITK.Button(() => swap(index, target));
                ScorebugTheme.StyleStepButton(down);
                var caret = ScorebugTheme.MakeCaret(ScorebugTheme.TextPrimary, 6f);
                caret.style.marginTop = -3;
                down.Add(caret);
                ScorebugTheme.AddButtonFlash(down);
                row.Add(down);
            }
        }

        /// <summary>
        /// A collapsible group for one workshop pack: a header row with the pack name, a preset
        /// count pill and a SHOW/HIDE button, then the body the rows go into. Starts collapsed.
        ///
        /// The header and body share a wrapper tagged "cfg-group-wrap" so the search filter can
        /// hide the heading along with its rows; the body is tagged "cfg-group" so the filter can
        /// force it open while a query is active.
        /// </summary>
        private UITK.VisualElement MakePackGroup(UITK.VisualElement parent, string packName, int count)
        {
            var wrap = new UITK.VisualElement();
            wrap.style.flexDirection = UITK.FlexDirection.Column;
            wrap.AddToClassList("cfg-group-wrap");

            var header = ScorebugTheme.MakeRow(false);
            header.style.backgroundColor = ScorebugTheme.SectionBg;
            header.style.marginTop = 4;
            ScorebugTheme.SetUniformBorder(header, 1f, ScorebugTheme.SectionBorder);
            header.Add(ScorebugTheme.MakeRowText(packName, "Workshop pack"));
            header.Add(ScorebugTheme.MakeStatePill(count + (count == 1 ? " PRESET" : " PRESETS"), true));

            var body = new UITK.VisualElement();
            body.style.display = UITK.DisplayStyle.None;
            body.style.paddingLeft = 8;
            body.AddToClassList("cfg-group");

            var toggle = new UITK.Button { text = "Show" };
            ScorebugTheme.StyleCompactButton(toggle);
            toggle.style.minWidth = 76;
            ScorebugTheme.AddButtonFlash(toggle);
            body.userData = toggle;
            toggle.clicked += () =>
            {
                bool open = body.style.display == UITK.DisplayStyle.None;
                SetPackGroupExpanded(body, open);
                // Remember the manual choice so clearing the search box restores it.
                if (open) body.AddToClassList(PackGroupOpenClass);
                else body.RemoveFromClassList(PackGroupOpenClass);
            };
            header.Add(toggle);

            wrap.Add(header);
            wrap.Add(body);
            parent.Add(wrap);
            return body;
        }

        /// <summary>
        /// Opens or closes a pack group. Pass null to restore the user's own last choice, which is
        /// what clearing the search box does.
        /// </summary>
        private static void SetPackGroupExpanded(UITK.VisualElement body, bool? expanded)
        {
            if (body == null) return;
            bool open = expanded ?? body.ClassListContains(PackGroupOpenClass);
            body.style.display = open ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            var toggle = body.userData as UITK.Button;
            if (toggle != null) toggle.text = open ? "HIDE" : "SHOW";
        }
    }
}
