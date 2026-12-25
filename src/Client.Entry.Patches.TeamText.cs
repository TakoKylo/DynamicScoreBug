using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class Scoreboard_ClientMod
{
    // The other half of SYNC COLORS AND NAMES: the TEXT colours.
    //
    // ToasterReskinLoader paints three of the game's screens in the team colour the scorebug pushes
    // into it - the two team-select buttons, the position markers and, with its own row option on,
    // the rows of the Tab scoreboard. It has no text colour to push alongside, so the text on them
    // stayed the game's white whatever the scorebug was set to, and a white team got white text on
    // white. There is nothing to write in its profile for this, so the scorebug colours that text
    // itself, only where the sync has put a team colour behind it, and takes it off again when the
    // sync goes off.
    //
    // Every colour here is an inline style on the game's own label. Clearing one is setting it to
    // StyleKeyword.Null, which hands the label back to the game's stylesheet.

    private static bool _teamTextOn;
    private static bool _rowPatchTried;

    private void PatchTeamText()
    {
        TryPatchTeamText(typeof(UITeamSelect), "Render", nameof(UITeamSelect_Render_Postfix));
        TryPatchTeamText(typeof(UIPositionSelect), "UpdatePosition", nameof(UIPositionSelect_UpdatePosition_Postfix));
    }

    private void TryPatchTeamText(Type type, string method, string postfix)
    {
        try
        {
            var target = AccessTools.Method(type, method);
            if (target == null)
            {
                Debug.LogWarning("[Scoreboard] " + type.Name + "." + method + " not found - its text will not follow the team text colours");
                return;
            }
            _harmony.Patch(target, postfix: new HarmonyMethod(typeof(Scoreboard_ClientMod), postfix));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Scoreboard] Could not patch " + type.Name + "." + method + ": " + e.Message);
        }
    }

    /// <summary>
    /// Brings the text on those screens in line with the config: the team text colours while the
    /// sync is on, the game's own while it is off. Called wherever the sync itself runs.
    /// </summary>
    public static void RefreshTeamText()
    {
        try
        {
            bool on = SyncedTextColor(PlayerTeam.Blue).HasValue;
            if (!on && !_teamTextOn) return; // never coloured anything, so nothing to take back
            _teamTextOn = on;

            if (on) EnsureScoreboardRowPatch();
            // Redrawn rather than only recoloured: TRL paints its half of these two screens on
            // that same call, and waits for the screen to be opened again without it. The two
            // halves would disagree for anyone who throws the sync with the screen up.
            var teamSelect = CustomScoreboard.GameAccess.View<UITeamSelect>();
            if (teamSelect != null && _renderTeamSelect != null && TeamSelectButton(teamSelect, PlayerTeam.Blue) != null)
                _renderTeamSelect.Invoke(teamSelect, null);
            ColorTeamSelect(teamSelect);

            var positions = CustomScoreboard.GameAccess.View<UIPositionSelect>();
            if (_renderPositions != null && PositionRows(positions) != null)
                _renderPositions.Invoke(positions, null);
            ColorPositions(positions);
            // The scoreboard rows are not walked here. ToasterReskinLoader restyles all of them
            // when it is told the colours changed, and the patch on that does the text.
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Scoreboard] Could not update the team text colours: " + e.Message);
        }
    }

    /// <summary>
    /// Clears the colour ToasterReskinLoader left on the two team-select buttons and on the rings
    /// of the position markers. It stops painting them when its custom team colours go off but
    /// does not take the last colour back, so after a release they kept the scorebug's until the
    /// game was restarted.
    /// </summary>
    public static void ClearTeamFills()
    {
        try
        {
            var view = CustomScoreboard.GameAccess.View<UITeamSelect>();
            foreach (var team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
            {
                var button = TeamSelectButton(view, team);
                if (button != null) button.style.backgroundColor = StyleKeyword.Null;
            }

            var rows = PositionRows(CustomScoreboard.GameAccess.View<UIPositionSelect>());
            if (rows == null) return;
            foreach (var row in rows)
            {
                var marker = row.Value != null ? row.Value.Q("Position") : null;
                if (marker != null) marker.style.unityBackgroundImageTintColor = StyleKeyword.Null;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Scoreboard] Could not clear the team colours: " + e.Message);
        }
    }

    /// <summary>A team's text colour, or null when the game's own should be left alone.</summary>
    private static Color? SyncedTextColor(PlayerTeam team)
    {
        if (!IsModEnabled || _staticScoreboard == null) return null;
        if (team != PlayerTeam.Blue && team != PlayerTeam.Red) return null;
        if (!CustomScoreboard.Integration.ToasterReskinLoaderColorSync.IsToasterLoaderAvailable) return null;

        var config = _staticScoreboard.GetConfig();
        if (config == null || !config.syncTeamColorsToTRL) return null;
        return CustomScoreboard.UI.ScorebugStyle.Hex(
            team == PlayerTeam.Blue ? config.blueTeamTextColorHex : config.redTeamTextColorHex, Color.white);
    }

    private static void SetTextColor(TextElement text, Color? color)
    {
        if (text == null) return;
        text.style.color = color.HasValue ? new StyleColor(color.Value) : new StyleColor(StyleKeyword.Null);
    }

    // ---- team select ----

    private static readonly System.Reflection.FieldInfo _blueSelectField = AccessTools.Field(typeof(UITeamSelect), "blueButton");
    private static readonly System.Reflection.FieldInfo _redSelectField = AccessTools.Field(typeof(UITeamSelect), "redButton");
    private static readonly System.Reflection.MethodInfo _renderTeamSelect = AccessTools.Method(typeof(UITeamSelect), "Render");

    private static Button TeamSelectButton(UITeamSelect view, PlayerTeam team)
    {
        if (view == null) return null;
        var field = team == PlayerTeam.Blue ? _blueSelectField : _redSelectField;
        return field != null ? field.GetValue(view) as Button : null;
    }

    private static void ColorTeamSelect(UITeamSelect view)
    {
        foreach (var team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
        {
            var button = TeamSelectButton(view, team);
            if (button == null) continue;
            Color? color = SyncedTextColor(team);
            SetTextColor(button, color);
            button.Query<Label>().ForEach(label => SetTextColor(label, color));
        }
    }

    private static void UITeamSelect_Render_Postfix(UITeamSelect __instance)
    {
        if (!_teamTextOn) return;
        try { ColorTeamSelect(__instance); }
        catch { } // the game's own colours are a fine answer
    }

    // ---- position select ----

    private static readonly System.Reflection.FieldInfo _positionRowsField = AccessTools.Field(typeof(UIPositionSelect), "positionRows");
    private static readonly System.Reflection.MethodInfo _renderPositions = AccessTools.Method(typeof(UIPositionSelect), "Render");

    // Its own type rather than an IEnumerable: the list can be walked but does not say so in an
    // interface, and a cast to one quietly comes back null.
    private static KeyedElementList<PlayerPosition> PositionRows(UIPositionSelect view)
    {
        return view != null && _positionRowsField != null
            ? _positionRowsField.GetValue(view) as KeyedElementList<PlayerPosition>
            : null;
    }

    private static void ColorPosition(PlayerPosition position, VisualElement element)
    {
        if (position == null || element == null) return;
        // Only the marker's own text. The name of whoever has claimed it is drawn beside the
        // marker, over the rink rather than over the team colour.
        SetTextColor(element.Q<Button>(), SyncedTextColor(position.Team));
    }

    private static void ColorPositions(UIPositionSelect view)
    {
        var rows = PositionRows(view);
        if (rows == null) return;
        foreach (var row in rows) ColorPosition(row.Key, row.Value);
    }

    private static void UIPositionSelect_UpdatePosition_Postfix(PlayerPosition playerPosition, VisualElement visualElement)
    {
        if (!_teamTextOn) return;
        try { ColorPosition(playerPosition, visualElement); }
        catch { }
    }

    // ---- scoreboard rows ----

    /// <summary>
    /// Follows ToasterReskinLoader's own row styling, which is what decides whether a row is filled
    /// with the team colour at any moment: its option can be off, and a hovered row is not filled.
    /// Patched on first use rather than at startup, because the two mods load in either order.
    /// </summary>
    private static void EnsureScoreboardRowPatch()
    {
        if (_rowPatchTried || _activeHarmony == null) return;
        _rowPatchTried = true;

        var target = CustomScoreboard.Integration.ToasterReskinLoaderColorSync.ScoreboardRowStyler;
        if (target == null)
        {
            Debug.Log("[Scoreboard] ToasterReskinLoader does not style scoreboard rows on this build - nothing to colour there");
            return;
        }
        _activeHarmony.Patch(target, postfix: new HarmonyMethod(typeof(Scoreboard_ClientMod), nameof(ScoreboardRowStyle_Postfix)));
    }

    private static void ScoreboardRowStyle_Postfix(VisualElement __0)
    {
        try
        {
            VisualElement row = __0;
            if (row == null) return;

            StyleColor fill = row.style.backgroundColor;
            bool filled = fill.keyword == StyleKeyword.Undefined && fill.value.a > 0f;
            PlayerTeam team = row.ClassListContains("teamBlue") ? PlayerTeam.Blue
                : row.ClassListContains("teamRed") ? PlayerTeam.Red
                : PlayerTeam.None;
            Color? color = filled ? SyncedTextColor(team) : null;

            // Supporters and staff have a name colour of their own, which says who they are.
            bool named = row.ClassListContains("supporter") || row.ClassListContains("moderator")
                || row.ClassListContains("admin") || row.ClassListContains("developer");

            row.Query<Label>().ForEach(label =>
            {
                if (named && label.name == "UsernameLabel") return;
                // The rank badge is its own coloured plate, not text on the row.
                if (label.GetFirstAncestorOfType<global::UI.Mmr>() != null) return;
                SetTextColor(label, color);
            });
        }
        catch { }
    }
}
