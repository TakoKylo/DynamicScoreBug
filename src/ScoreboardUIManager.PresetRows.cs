// ScoreboardUIManager.PresetRows.cs - the rows on the PRESETS tab.
//
// Presets are listed in the game's Table, the control MATCH HISTORY is made of: one table for
// the user's own (built-in) presets, and one per workshop pack under a collapsible header (a pack
// can hold thirty teams). Every edit writes the presets file and rebuilds the tab, since
// reordering and removing shift the indices the rows hold.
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
using PUI = global::UI;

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

            // The TRL column is there when TRL is, or when a preset still carries a link from a
            // time it was, so the link is not silently hidden.
            bool trlColumn = Integration.ToasterReskinLoaderPresetSync.IsPresetSystemAvailable
                || _presetsConfig.teamPresets.Any(p => !string.IsNullOrEmpty(p.trlPresetName));

            if (_presetsConfig.teamPresets.Count == 0)
                root.Add(GameUI.Note("No team presets yet. Set up a side under ADVANCED, then save it below."));

            var groups = GroupByPack(_presetsConfig.teamPresets.Select(p => p.packName).ToList());
            foreach (var group in groups)
            {
                UITK.VisualElement target = root;
                if (!IsBuiltIn(group.Key))
                    target = MakePackGroup(root, group.Key, group.Value.Count);

                var table = trlColumn
                    ? GameUI.Table(false,
                        GameUI.Column("Preset", "TEAM PRESET", grow: 1f),
                        GameUI.Column("Trl", "TRL", grow: 1f),
                        GameUI.Column("Actions", "", fit: true))
                    : GameUI.Table(false,
                        GameUI.Column("Preset", "TEAM PRESET", grow: 1f),
                        GameUI.Column("Actions", "", fit: true));
                target.Add(table);

                foreach (int index in group.Value)
                    AddTeamPresetRow(table, _presetsConfig.teamPresets[index], index, group.Value, IsBuiltIn(group.Key), trlColumn);
            }
        }

        private void AddTeamPresetRow(PUI.Table table, TeamPreset preset, int index, List<int> siblings, bool editable, bool trlColumn)
        {
            UITK.VisualElement row = null;

            // Name, after a chip of the preset's colours so a list of names is scannable.
            // Editable for the user's own presets, plain text for a pack's.
            var nameCell = GameUI.Row();
            nameCell.style.flexGrow = 1;
            nameCell.style.flexShrink = 1;
            nameCell.style.minWidth = 0;
            nameCell.Add(MakePresetSwatch(preset.teamColorHex, preset.teamTextColorHex));
            if (editable)
            {
                UITK.TextField nameField;
                var nameHolder = GameUI.TextFieldInput(null, preset.presetName ?? "", v =>
                {
                    if (index >= _presetsConfig.teamPresets.Count) return;
                    if (v == _presetsConfig.teamPresets[index].presetName) return;
                    _presetsConfig.teamPresets[index].presetName = v;
                    if (row != null) row.userData = v + " " + preset.teamName;
                    SavePresetsConfig(_presetsConfig);
                }, out nameField, null, true, "bare", "full");
                nameHolder.style.flexGrow = 1;
                nameHolder.style.flexShrink = 1;
                nameHolder.style.minWidth = 0;
                nameCell.Add(nameHolder);
            }
            else
            {
                nameCell.Add(CellText(preset.presetName));
            }

            var cells = new List<UITK.VisualElement> { nameCell };
            if (trlColumn) cells.Add(MakeTrlLinkCell(preset, index, editable));

            var actions = GameUI.Row();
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

                AddAction(actions, GameUI.RowButton("REMOVE", () =>
                {
                    if (index >= _presetsConfig.teamPresets.Count) return;
                    _presetsConfig.teamPresets.RemoveAt(index);
                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                }));
            }
            AddAction(actions, GameUI.RowButton("LEFT", () => ApplyTeamPreset(preset, true)));
            AddAction(actions, GameUI.RowButton("RIGHT", () => ApplyTeamPreset(preset, false)));
            cells.Add(actions);

            row = GameUI.AddRow(table, cells.ToArray());
            MarkSearchable(row, preset.presetName, preset.teamName, preset.packName);
        }

        /// <summary>
        /// The optional link to a ToasterReskinLoader preset, applied to whichever side this team
        /// preset is applied to. Only the user's own presets get an editable dropdown: a workshop
        /// pack's presets are re-read from the pack folder on every launch and never written to
        /// the user's file, so a link set on one would silently vanish on restart. A pack preset
        /// that ships with a link shows it as plain text instead.
        /// </summary>
        private UITK.VisualElement MakeTrlLinkCell(TeamPreset preset, int index, bool editable)
        {
            // Without TRL installed the list holds only (none) and the stored link, which is still
            // enough to clear a link left over from when it was.
            string storedTrl = preset.trlPresetName ?? "";
            if (!editable)
                return CellText(storedTrl.Length > 0 ? storedTrl : NoTrlPresetLabel);

            var trlChoices = new List<string> { NoTrlPresetLabel };
            trlChoices.AddRange(_trlPresetNames);
            // Keep an orphaned saved value selectable so it isn't silently dropped.
            if (storedTrl.Length > 0 && !trlChoices.Contains(storedTrl))
                trlChoices.Add(storedTrl);

            var dropdown = new UITK.DropdownField { choices = trlChoices };
            dropdown.SetValueWithoutNotify(storedTrl.Length > 0 ? storedTrl : NoTrlPresetLabel);
            dropdown.style.flexGrow = 1;
            dropdown.style.flexShrink = 1;
            dropdown.style.minWidth = 0;
            dropdown.style.marginRight = 8;
            dropdown.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != dropdown) return;
                if (index >= _presetsConfig.teamPresets.Count) return;
                _presetsConfig.teamPresets[index].trlPresetName = evt.newValue == NoTrlPresetLabel ? "" : evt.newValue;
                SavePresetsConfig(_presetsConfig);
            });
            return dropdown;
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

            if (_presetsConfig.sizePresets.Count == 0)
                root.Add(GameUI.Note("No size presets yet. Lay the scorebug out under ADVANCED, then save it below."));

            var groups = GroupByPack(_presetsConfig.sizePresets.Select(p => p.packName).ToList());
            foreach (var group in groups)
            {
                UITK.VisualElement target = root;
                if (!IsBuiltIn(group.Key))
                    target = MakePackGroup(root, group.Key, group.Value.Count);

                var table = GameUI.Table(false,
                    GameUI.Column("Preset", "SIZE PRESET", grow: 1f),
                    GameUI.Column("Layout", "LAYOUT", fit: true),
                    GameUI.Column("Actions", "", fit: true));
                target.Add(table);

                foreach (int index in group.Value)
                    AddSizePresetRow(table, _presetsConfig.sizePresets[index], index, group.Value, IsBuiltIn(group.Key));
            }
        }

        private void AddSizePresetRow(PUI.Table table, SizePreset preset, int index, List<int> siblings, bool editable)
        {
            UITK.VisualElement row = null;

            UITK.VisualElement nameCell;
            if (editable)
            {
                UITK.TextField nameField;
                nameCell = GameUI.TextFieldInput(null, preset.presetName ?? "", v =>
                {
                    if (index >= _presetsConfig.sizePresets.Count) return;
                    string old = _presetsConfig.sizePresets[index].presetName;
                    if (v == old) return;
                    _presetsConfig.sizePresets[index].presetName = v;
                    if (row != null) row.userData = v;
                    SavePresetsConfig(_presetsConfig);

                    // selectedSizePreset tracks the applied preset BY NAME, so renaming the one
                    // that is currently applied has to carry the name across or the ACTIVE badge
                    // silently moves to nothing.
                    //
                    // Only when no OTHER preset still holds the old name, for the same reason the
                    // remove path below checks: duplicate names are easy to make, and carrying the
                    // name to THIS row would otherwise hand the badge to a preset that was never
                    // applied while the scorebug keeps drawing the one that was. The line above has
                    // already renamed this entry, so any remaining match is a genuine other preset.
                    if (!string.IsNullOrEmpty(old) && _config.selectedSizePreset == old
                        && !_presetsConfig.sizePresets.Any(p => p.presetName == old))
                    {
                        _config.selectedSizePreset = v;
                        SaveScoreboardConfig(_config);
                    }
                }, out nameField, null, true, "bare", "full");
                nameCell.style.flexGrow = 1;
                nameCell.style.flexShrink = 1;
                nameCell.style.minWidth = 0;
            }
            else
            {
                nameCell = CellText(preset.presetName);
            }

            // A one-line readout of what the preset does, so the list is scannable.
            var layout = CellText("X " + Fmt(preset.scoreboardX, "0") + "  Y " + Fmt(preset.scoreboardY, "0")
                + "  x" + Fmt(preset.scoreboardScale, "0.##"));
            layout.style.marginRight = 8;

            var actions = GameUI.Row();
            bool active = !string.IsNullOrEmpty(_config.selectedSizePreset) && _config.selectedSizePreset == preset.presetName;
            if (active) AddAction(actions, GameUI.Badge("ACTIVE"));

            if (editable)
            {
                AddReorderButtons(actions, index, siblings, (a, b) =>
                {
                    var tmp = _presetsConfig.sizePresets[a];
                    _presetsConfig.sizePresets[a] = _presetsConfig.sizePresets[b];
                    _presetsConfig.sizePresets[b] = tmp;
                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                });

                AddAction(actions, GameUI.RowButton("REMOVE", () =>
                {
                    if (index >= _presetsConfig.sizePresets.Count) return;

                    // selectedSizePreset names the applied preset, and the ACTIVE badge is driven
                    // off that name. Deleting the applied preset without clearing it leaves a dead
                    // name behind, so a later preset saved under the same name would wear the badge
                    // while the scorebug is still drawing the old layout.
                    string gone = _presetsConfig.sizePresets[index].presetName;
                    _presetsConfig.sizePresets.RemoveAt(index);

                    // Only when no preset of that name is left. Duplicate names are easy to make -
                    // saving the current layout twice both times seeds "New Size Preset", and a
                    // workshop pack can ship one matching the applied name - and clearing on a
                    // name match alone would strip the ACTIVE badge off a preset that is still live.
                    if (!string.IsNullOrEmpty(gone) && _config.selectedSizePreset == gone
                        && !_presetsConfig.sizePresets.Any(p => p.presetName == gone))
                    {
                        _config.selectedSizePreset = "";
                        SaveScoreboardConfig(_config);
                    }

                    SavePresetsConfig(_presetsConfig);
                    RefreshUI();
                }));
            }

            AddAction(actions, GameUI.RowButton("APPLY", () =>
            {
                FlushDebounced();
                _config.ApplySizePreset(preset);
                SaveScoreboardConfig(_config);
                if (_scoreboardReference != null && _config.enableCustomScoreboard)
                    _scoreboardReference.RefreshScoreboardUI();
                Debug.Log("[Scoreboard] Applied size preset: " + preset.presetName);
                RefreshUI();
            }));

            row = GameUI.AddRow(table, nameCell, layout, actions);
            MarkSearchable(row, preset.presetName, preset.packName);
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

        // Plain text in a table cell, cut short rather than wrapped when the column is narrow.
        private static UITK.Label CellText(string text)
        {
            var label = new UITK.Label(text ?? "");
            label.style.flexShrink = 1;
            label.style.minWidth = 0;
            label.style.overflow = UITK.Overflow.Hidden;
            label.style.textOverflow = UITK.TextOverflow.Ellipsis;
            label.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            return label;
        }

        // Buttons in a row's action cell sit 8px apart, as in PlayerQoL's tables.
        private static void AddAction(UITK.VisualElement actions, UITK.VisualElement item)
        {
            if (actions.childCount > 0) item.style.marginLeft = 8;
            actions.Add(item);
        }

        // The colour chip on a team preset row: team colour with a bar of the text colour.
        private static UITK.VisualElement MakePresetSwatch(string teamHex, string textHex)
        {
            UITK.VisualElement fill;
            var plate = GameUI.Swatch(out fill);
            plate.style.marginRight = 8;
            fill.style.backgroundColor = ParseHexOrWhite(teamHex);

            var bar = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            bar.style.width = 18;
            bar.style.height = 4;
            bar.style.backgroundColor = ParseHexOrWhite(textHex);
            bar.style.borderTopLeftRadius = 2;
            bar.style.borderTopRightRadius = 2;
            bar.style.borderBottomLeftRadius = 2;
            bar.style.borderBottomRightRadius = 2;
            plate.Add(bar);
            return plate;
        }

        /// <summary>
        /// Up/down chevron buttons.
        ///
        /// <paramref name="siblings"/> is the flat-list indices of the rows DISPLAYED in this
        /// group, in display order. A move steps to the adjacent entry in that list, so a preset
        /// can only ever swap with another preset from its own group, and the arrow is omitted at
        /// the group's ends. Using index +/- 1 here would reach into whatever happened to sit next
        /// in the flat list, which for the last of the user's own presets is a workshop pack's.
        /// </summary>
        private static void AddReorderButtons(UITK.VisualElement actions, int index, List<int> siblings, Action<int, int> swap)
        {
            int pos = siblings != null ? siblings.IndexOf(index) : -1;
            if (pos < 0) return;

            if (pos > 0)
            {
                int target = siblings[pos - 1];
                AddAction(actions, GameUI.ChevronButton(true, () => swap(index, target)));
            }
            if (pos < siblings.Count - 1)
            {
                int target = siblings[pos + 1];
                AddAction(actions, GameUI.ChevronButton(false, () => swap(index, target)));
            }
        }

        /// <summary>
        /// A collapsible group for one workshop pack: a heading with the pack name, a preset count
        /// badge and a SHOW/HIDE button, then the body the pack's table goes into. Starts closed.
        ///
        /// The heading and body share a wrapper tagged "cfg-group-wrap" so the search filter can
        /// hide the heading along with its rows; the body is tagged "cfg-group" so the filter can
        /// force it open while a query is active.
        /// </summary>
        private UITK.VisualElement MakePackGroup(UITK.VisualElement parent, string packName, int count)
        {
            var wrap = new UITK.VisualElement();
            wrap.style.flexDirection = UITK.FlexDirection.Column;
            wrap.style.marginTop = 16;
            wrap.AddToClassList("cfg-group-wrap");

            var header = GameUI.Row();
            header.style.marginBottom = 8;

            var name = new UITK.Label((packName ?? "").ToUpperInvariant());
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            name.style.minWidth = 0;
            name.style.whiteSpace = UITK.WhiteSpace.Normal;
            header.Add(name);

            header.Add(GameUI.Badge(count + (count == 1 ? " PRESET" : " PRESETS")));

            var body = new UITK.VisualElement();
            body.style.display = UITK.DisplayStyle.None;
            body.AddToClassList("cfg-group");

            var toggle = GameUI.Button("SHOW", null, small: true);
            toggle.style.marginLeft = 8;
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
            if (toggle != null) GameUI.SetText(toggle, open ? "HIDE" : "SHOW");
        }
    }
}
