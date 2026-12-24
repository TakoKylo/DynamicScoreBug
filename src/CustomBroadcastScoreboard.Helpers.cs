using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DG.Tweening;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        // ========== HELPER METHODS ==========
        
        /// <summary>Helper to get blue team color with config fallback</summary>
        private Color GetBlueTeamColor()
        {
            return ParseHexColor(config.blueTeamColorHex, new Color(0.15f, 0.35f, 0.75f, 1f));
        }
        
        /// <summary>Helper to get red team color with config fallback</summary>
        private Color GetRedTeamColor()
        {
            return ParseHexColor(config.redTeamColorHex, new Color(0.85f, 0.15f, 0.15f, 1f));
        }
        
        /// <summary>Helper to get blue team text color with config fallback</summary>
        private Color GetBlueTeamTextColor()
        {
            return ParseHexColor(config.blueTeamTextColorHex, Color.white);
        }
        
        /// <summary>Helper to get red team text color with config fallback</summary>
        private Color GetRedTeamTextColor()
        {
            return ParseHexColor(config.redTeamTextColorHex, Color.white);
        }
        
        /// <summary>Helper to get team color based on PlayerTeam</summary>
        private Color GetTeamColor(PlayerTeam team)
        {
            return team == PlayerTeam.Blue ? GetBlueTeamColor() : GetRedTeamColor();
        }
        
        /// <summary>Helper to get team text color based on PlayerTeam</summary>
        private Color GetTeamTextColor(PlayerTeam team)
        {
            return team == PlayerTeam.Blue ? GetBlueTeamTextColor() : GetRedTeamTextColor();
        }
        
        /// <summary>Helper to get team name from config</summary>
        private string GetTeamName(PlayerTeam team)
        {
            return team == PlayerTeam.Blue ? config.blueTeamName : config.redTeamName;
        }
        
        /// <summary>Helper to get team logo texture</summary>
        private Texture2D GetTeamLogoTexture(PlayerTeam team)
        {
            return team == PlayerTeam.Blue ? blueTeamLogoTexture : redTeamLogoTexture;
        }
        
        /// <summary>Helper to safely get the root of the game's UI panel (null until it has loaded)</summary>
        private VisualElement GetRootVisualElement()
        {
            return GameAccess.Root;
        }
        
        /// <summary>
        /// Resolved FieldInfos, so a name is looked up on a type once instead of per read.
        ///
        /// The stats capture reads thirteen private fields off the Stats mod, and each read used
        /// to re-resolve the FieldInfo by name - plus one more inside UnwrapLockDictionary for
        /// the dictionary behind each of them. Type.GetField walks the type's members and builds
        /// a RuntimeFieldInfo for the result; none of that changes between calls, and the capture
        /// runs every five seconds for the whole match.
        ///
        /// A miss is cached as null for the same reason: a stats mod that does not have a field
        /// the mod looks for should cost one failed lookup, not one per capture.
        /// </summary>
        private static readonly Dictionary<(System.Type, string), System.Reflection.FieldInfo> _fieldCache
            = new Dictionary<(System.Type, string), System.Reflection.FieldInfo>();

        private static System.Reflection.FieldInfo CachedField(System.Type type, string fieldName,
            System.Reflection.BindingFlags flags)
        {
            if (type == null || string.IsNullOrEmpty(fieldName)) return null;

            var key = (type, fieldName);
            System.Reflection.FieldInfo cached;
            if (_fieldCache.TryGetValue(key, out cached)) return cached;

            cached = type.GetField(fieldName, flags);
            _fieldCache[key] = cached;
            return cached;
        }

        /// <summary>Helper to get a private static field via reflection</summary>
        private System.Reflection.FieldInfo GetPrivateStaticField(System.Type type, string fieldName)
        {
            return CachedField(type, fieldName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        }

        /// <summary>Helper to get a private instance field via reflection</summary>
        private System.Reflection.FieldInfo GetPrivateInstanceField(System.Type type, string fieldName)
        {
            return CachedField(type, fieldName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        }
        
        /// <summary>Helper to set horizontal position with centering translate</summary>
        private void SetCenteredHorizontalPosition(VisualElement element, float xOffset)
        {
            element.style.left = new StyleLength(new Length(50, LengthUnit.Percent));
            element.style.translate = new StyleTranslate(new Translate(
                new Length(xOffset, LengthUnit.Pixel), 
                new Length(0, LengthUnit.Pixel)
            ));
        }
        
        /// <summary>Helper to create a slide animation with DOTween</summary>
        private Tween CreateSlideAnimation(VisualElement element, float startY, float endY, float duration)
        {
            return DOTween.To(() => startY, 
                y => element.style.top = y, endY, duration);
        }
        
        /// <summary>Helper to set team logo background with proper scaling</summary>
        private void SetTeamLogoBackground(VisualElement element, Texture2D logo, Color tintColor)
        {
            if (logo != null)
            {
                // Same fit as every other logo, so the crest behind an animation cannot end up
                // stretched when the other four do not - see ScorebugStyle.FitBackgroundImage.
                UI.ScorebugStyle.FitBackgroundImage(element, logo);
                element.style.unityBackgroundImageTintColor = tintColor;
            }
        }
    }
}
