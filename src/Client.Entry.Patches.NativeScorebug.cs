using System;
using HarmonyLib;
using UnityEngine;

public sealed partial class Scoreboard_ClientMod
{
    // The game shows and hides each of its views every frame from the view's ShouldBeVisible
    // property. Overriding that for the native scorebug (UIGameState) makes the game itself keep
    // it hidden while the custom scorebug is on, and bring it straight back when it is off.
    private void PatchNativeScorebugSuppression()
    {
        try
        {
            var shouldBeVisible = AccessTools.PropertyGetter(typeof(UIGameState), "ShouldBeVisible");
            if (shouldBeVisible != null)
            {
                _harmony.Patch(shouldBeVisible, postfix: new HarmonyMethod(typeof(Scoreboard_ClientMod), nameof(UIGameState_ShouldBeVisible_Postfix)));
                Debug.Log("[Scoreboard] Patched UIGameState.ShouldBeVisible for native scorebug suppression");
            }
            else
            {
                Debug.LogWarning("[Scoreboard] UIGameState.ShouldBeVisible not found - falling back to hiding the native scorebug by style");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[Scoreboard] Native scorebug suppression patch failed: " + e);
        }
    }

    private static void UIGameState_ShouldBeVisible_Postfix(ref bool __result)
    {
        try
        {
            if (__result && ShouldSuppressNativeScorebug())
            {
                __result = false;
            }
        }
        catch
        {
            // Leave the game's own answer alone.
        }
    }

    private static bool ShouldSuppressNativeScorebug()
    {
        if (!IsModEnabled)
        {
            return false;
        }

        var scoreboard = _staticScoreboard;
        if (scoreboard == null)
        {
            return false;
        }

        var config = scoreboard.GetConfig();
        return config != null && config.enableCustomScoreboard;
    }
}
