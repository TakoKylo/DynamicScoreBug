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

                // Same floor as the size presets: a team name wants room before anything else
                // on the row does.
                var table = trlColumn
                    ? GameUI.Table(false,
                        GameUI.Column("Preset", "TEAM PRESET", grow: 2f, minWidth: 300f),
                        GameUI.Column("Trl", "TRL", grow: 1f),
                        GameUI.Column("Actions", "", fit: true))
                    : GameUI.Table(false,
                        GameUI.Column("Preset", "TEAM PRESET", grow: 1f, minWidth: 300f),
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
                    if (row != null) row.userData = v + " " + preset.teamName + " " + preset.teamAbbreviation;
                    SavePresetsConfig(_presetsConfig);
                }, out nameField, null, true, "boxed", "full");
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
            MarkSearchable(row, preset.presetName, preset.teamName, preset.teamAbbreviation, preset.packName);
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
            if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI(_config);
            RefreshPreview();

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
            ConvertLegacySizePresetPositions(root);

            if (_presetsConfig.sizePresets.Count == 0)
                root.Add(GameUI.Note("No layout presets yet. Pick a style and place the scorebug under STYLES, then save it below."));

            var groups = GroupByPack(_presetsConfig.sizePresets.Select(p => p.packName).ToList());
            foreach (var group in groups)
            {
                UITK.VisualElement target = root;
                if (!IsBuiltIn(group.Key))
                    target = MakePackGroup(root, group.Key, group.Value.Count);

                // The name gets a floor and the readout gives way, not the other way round.
                // LAYOUT used to be a "fit" column, which sizes to its widest cell and never
                // shrinks: at a long readout - "X -1111px  Y 35px  x2.03" - it took nearly 400
                // pixels of the row and left the names about 240, so a preset called anything
                // longer than a dozen characters was cut off mid-word. It is content-sized and
                // shrinkable now, and its text ellipsises, so the names are served first.
                var table = GameUI.Table(false,
                    GameUI.Column("Preset", "LAYOUT PRESET", grow: 1f, minWidth: 300f),
                    GameUI.Column("Layout", "LAYOUT"),
                    GameUI.Column("Actions", "", fit: true));
                target.Add(table);

                foreach (int index in group.Value)
                    AddSizePresetRow(table, _presetsConfig.sizePresets[index], index, group.Value, IsBuiltIn(group.Key));
            }
        }

        /// <summary>
        /// Brings every size preset still holding pre-v8 pixel offsets onto the percentage model,
        /// once, and writes the result back.
        ///
        /// X and Y are a percent of the screen now, so a preset saved before that is the last
        /// place in the mod still carrying an offset from an anchor. It converted the moment it
        /// was applied, which worked but meant the list read "X -1111px" beside presets reading
        /// "X 50%" - two different things under one heading, and no way to compare them.
        ///
        /// The conversion needs to know how big the screen is, so it cannot live where the rest
        /// of the format upgrade does: it waits for a laid-out panel. That is here, the first
        /// time the list is drawn. If the panel is not measured yet the conversion declines and
        /// the next rebuild picks it up - the readout still says px in the meantime, which is
        /// true.
        ///
        /// Workshop presets are converted in memory so the list is consistent, and the save path
        /// drops them: the user's file has never held a pack's presets, and those are re-read
        /// from the pack each start.
        /// </summary>
        private void ConvertLegacySizePresetPositions(UITK.VisualElement measured)
        {
            if (_presetsConfig == null || measured == null) return;

            bool changed = false;
            foreach (var preset in _presetsConfig.sizePresets)
            {
                if (preset == null) continue;
                if (string.Equals(preset.scorebugPositionUnits, ScorebugAnchorLayout.Screen,
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                // Converted through a throwaway config carrying this preset's own layout, because
                // the sum depends on how wide the scorebug is and that is the preset's style and
                // section widths, not whatever is on screen at the moment.
                var asConfig = ScoreboardConfig.CreateDefault();
                asConfig.ApplySizePresetForMeasurement(preset);
                if (!ScorebugAnchorLayout.TryConvertToAbsolute(measured, asConfig, ScorebugMetrics.For(asConfig)))
                    continue;

                preset.scoreboardX = asConfig.scoreboardX;
                preset.scoreboardY = asConfig.scoreboardY;
                preset.scorebugPositionUnits = ScorebugAnchorLayout.Screen;
                changed = true;
                Debug.Log("[Scoreboard] Converted size preset '" + preset.presetName
                    + "' to a screen position: X " + preset.scoreboardX.ToString("0.##")
                    + "%, Y " + preset.scoreboardY.ToString("0.##") + "%");
            }

            if (changed) SavePresetsConfig(_presetsConfig);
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
                }, out nameField, null, true, "boxed", "full");
                nameCell.style.flexGrow = 1;
                nameCell.style.flexShrink = 1;
                nameCell.style.minWidth = 0;
            }
            else
            {
                nameCell = CellText(preset.presetName);
            }

            // A one-line readout of everything the preset applies, so the list is scannable and
            // nothing it is about to change goes unnamed. That is the whole of a layout preset
            // now: the style, the anchor, X, Y, scale and the league logo.
            var presetStyle = ScorebugStyleRegistry.Resolve(preset.styleId);
            string anchor = ScorebugAnchorLayout.Normalize(preset.scorebugAnchor);
            string shape = presetStyle.DisplayName + "  " + anchor + "  ";
            string logoName = System.IO.Path.GetFileNameWithoutExtension(preset.leagueLogoFile ?? "");
            if (!string.IsNullOrEmpty(logoName)) shape += logoName + "  ";

            // One decimal and a unit marker: the offsets are a percent of the screen now, and
            // whole numbers would round a fractional percentage to something wrong. A pack written
            // before format 5 still holds panel units, so it says so rather than claiming a
            // percentage it is not - it converts the first time it is actually used.
            bool presetPercent = !string.Equals(preset.scorebugPositionUnits, ScorebugAnchorLayout.Pixels,
                System.StringComparison.OrdinalIgnoreCase);
            string unit = presetPercent ? "%" : "px";
            var layout = CellSubText(shape
                + "X " + Fmt(preset.scoreboardX, "0.#") + unit
                + "  Y " + Fmt(preset.scoreboardY, "0.#") + unit
                + "  x" + Fmt(preset.scoreboardScale, "0.##"));
            // The name field now fills its column, so the readout needs a gap of its own or it
            // reads as the tail of whatever the preset is called.
            layout.style.marginLeft = 12;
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
                    _scoreboardReference.RefreshScoreboardUI(_config);
                RefreshPreview();
                Debug.Log("[Scoreboard] Applied size preset: " + preset.presetName);
                RefreshUI();
            }));

            row = GameUI.AddRow(table, nameCell, layout, actions);
            MarkSearchable(row, preset.presetName, preset.packName, presetStyle.DisplayName, anchor);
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

        // A readout beside a name: the same cell text, smaller and dimmer, because it describes
        // the row rather than naming it. It is also the column that gives way when the row runs
        // out of width, and type this size has far less to give up.
        private static UITK.Label CellSubText(string text)
        {
            var label = CellText(text);
            label.style.fontSize = 15;
            label.style.color = new Color(0.72f, 0.72f, 0.72f);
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

            // The first row has no up and the last has no down, and the gap is kept rather than
            // closed: without it the one remaining arrow slid into the other's place and the
            // chevrons zigzagged down the list instead of sitting in two columns.
            if (pos > 0)
            {
                int target = siblings[pos - 1];
                AddAction(actions, GameUI.ChevronButton(true, () => swap(index, target)));
            }
            else AddAction(actions, ChevronGap());

            if (pos < siblings.Count - 1)
            {
                int target = siblings[pos + 1];
                AddAction(actions, GameUI.ChevronButton(false, () => swap(index, target)));
            }
            else AddAction(actions, ChevronGap());
        }

        // An empty slot the width of a chevron button, to hold its column open.
        private static UITK.VisualElement ChevronGap()
        {
            var gap = new UITK.VisualElement();
            gap.style.width = 32;
            gap.style.flexShrink = 0;
            gap.pickingMode = UITK.PickingMode.Ignore;
            return gap;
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
