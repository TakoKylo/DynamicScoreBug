// ScorebugMenuButton.cs - the SCOREBUG entry in the game's main and pause menus.
//
// This replaced the shared PonceMods ModMenuHub. The hub was a second menu layer (MOD HUB, then a
// list of mods, then the mod) that also owned the cursor and the vanilla menu buttons on every
// mod's behalf; the config panel now owns those itself (see ScoreboardUIManager), and this class
// only has to put one button in each menu and keep it there across the game's menu rebuilds.

using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public class ScorebugMenuButton : MonoBehaviour
    {
        private const string ButtonName = "Scorebug_MenuButton";
        private const string ButtonText = "SCOREBUG";
        private const float PollInterval = 0.5f;

        // Where the button lands in each menu's button stack, counted from the top. Matches where
        // the old MOD HUB entry sat so muscle memory carries over.
        private const int MainMenuInsertIndex = 4;
        private const int PauseMenuInsertIndex = 2;

        private static readonly Color32 FallbackButtonBg = new Color32(57, 57, 57, 255);

        private ScoreboardUIManager _ui;
        private float _nextPoll;
        private FieldInfo _fiMainSettings;
        private FieldInfo _fiPauseSettings;
        private UITK.Button _mainMenuButton;
        private UITK.Button _pauseMenuButton;

        public void SetUIManager(ScoreboardUIManager ui)
        {
            _ui = ui;
        }

        private void Awake()
        {
            // The menus keep their buttons in private fields. The settings button is the anchor:
            // every menu has one, and it lives in the same stack the SCOREBUG button should join.
            _fiMainSettings = FindField(typeof(UIMainMenu), "settingsButton");
            _fiPauseSettings = FindField(typeof(UIPauseMenu), "settingsButton");
            if (_fiMainSettings == null) Debug.LogWarning("[Scoreboard] UIMainMenu.settingsButton not found - no main menu button");
            if (_fiPauseSettings == null) Debug.LogWarning("[Scoreboard] UIPauseMenu.settingsButton not found - no pause menu button");
        }

        private static FieldInfo FindField(Type type, string name)
        {
            return type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public);
        }

        private void Update()
        {
            // The game rebuilds its menus on scene changes and root swaps, so the button has to be
            // re-inserted whenever it has gone missing. Polling twice a second is cheap: the check
            // is one field read and one query on a small element.
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + PollInterval;

            try
            {
                var uiManager = MonoBehaviourSingleton<UIManager>.Instance;
                if (uiManager == null) return;

                _mainMenuButton = EnsureButton(uiManager.MainMenu, _fiMainSettings, _mainMenuButton, MainMenuInsertIndex);
                _pauseMenuButton = EnsureButton(uiManager.PauseMenu, _fiPauseSettings, _pauseMenuButton, PauseMenuInsertIndex);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Menu button wiring failed: " + e.Message);
            }
        }

        private UITK.Button EnsureButton(object menu, FieldInfo settingsField, UITK.Button existing, int insertAt)
        {
            if (menu == null || settingsField == null) return existing;

            var reference = settingsField.GetValue(menu) as UITK.Button;
            var parent = reference != null ? reference.parent : null;
            if (parent == null) return existing;

            // Still attached to the live menu: nothing to do.
            if (existing != null && existing.parent == parent) return existing;

            // Another instance (or an earlier root) may already have put one here.
            var found = parent.Q<UITK.Button>(ButtonName);
            if (found != null) return found;

            var button = CreateMenuButton(reference);
            parent.Insert(Math.Min(insertAt, parent.childCount), button);
            return button;
        }

        // Dresses the new button exactly like the game's own settings button: same USS classes,
        // same box, same resolved colours, so it reads as part of the menu rather than bolted on.
        private UITK.Button CreateMenuButton(UITK.Button reference)
        {
            var b = new UITK.Button(OnClicked) { text = ButtonText, name = ButtonName };
            foreach (var cls in reference.GetClasses()) b.AddToClassList(cls);
            b.pickingMode = UITK.PickingMode.Position;

            b.style.width = reference.style.width;
            b.style.minWidth = reference.style.minWidth;
            b.style.maxWidth = reference.style.maxWidth;
            b.style.height = reference.style.height;
            b.style.minHeight = reference.style.minHeight;
            b.style.maxHeight = reference.style.maxHeight;
            b.style.marginLeft = reference.style.marginLeft;
            b.style.marginRight = reference.style.marginRight;
            b.style.marginTop = reference.style.marginTop;
            b.style.marginBottom = reference.style.marginBottom;
            b.style.paddingLeft = reference.style.paddingLeft;
            b.style.paddingRight = reference.style.paddingRight;
            b.style.paddingTop = reference.style.paddingTop;
            b.style.paddingBottom = reference.style.paddingBottom;
            b.style.unityTextAlign = reference.style.unityTextAlign;

            b.style.backgroundColor = new UITK.StyleColor(ResolveMenuBg(reference));

            var refTextColor = reference.resolvedStyle.color;
            if (refTextColor.a > 0f) b.style.color = new UITK.StyleColor(refTextColor);

            ScorebugTheme.ForceUIFont(b);
            AddMenuHover(b, reference);
            return b;
        }

        // The game's own fill for this menu's buttons, read LIVE rather than cached once. The
        // poll can land before the reference button has been laid out, when resolvedStyle is
        // still transparent; caching that moment would latch the hardcoded grey fallback for the
        // rest of the session even after the real colour resolved.
        private static Color ResolveMenuBg(UITK.Button reference)
        {
            var bg = reference.resolvedStyle.backgroundColor;
            if (bg.a > 0f) return bg;

            if (reference.style.backgroundColor.keyword != UITK.StyleKeyword.Null)
            {
                var inline = reference.style.backgroundColor.value;
                if (inline.a > 0f) return inline;
            }
            return FallbackButtonBg;
        }

        // The game's menu buttons invert to white on hover; copy that rather than the config
        // panel's accent flash, because this button lives in the game's menu, not in ours.
        private static void AddMenuHover(UITK.Button b, UITK.Button reference)
        {
            void SetBase()
            {
                b.style.backgroundColor = new UITK.StyleColor(ResolveMenuBg(reference));
                b.style.color = new UITK.StyleColor(Color.white);
            }

            bool hover = false, flashing = false;
            b.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                hover = true;
                b.style.backgroundColor = new UITK.StyleColor(Color.white);
                b.style.color = new UITK.StyleColor(Color.black);
            });
            b.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
            {
                hover = false;
                if (!flashing) SetBase();
            });
            b.RegisterCallback<UITK.PointerUpEvent>(_ =>
            {
                flashing = true;
                b.style.backgroundColor = new UITK.StyleColor(Color.white);
                b.style.color = new UITK.StyleColor(Color.black);
                b.schedule.Execute(() => { flashing = false; if (!hover) SetBase(); }).StartingIn(140);
            });
        }

        private void OnClicked()
        {
            try
            {
                if (_ui == null) _ui = UnityEngine.Object.FindFirstObjectByType<ScoreboardUIManager>();
                if (_ui == null)
                {
                    Debug.LogError("[Scoreboard] ScoreboardUIManager not found - cannot open the config panel");
                    return;
                }
                _ui.ToggleUI();
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to open the config panel: " + e);
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_mainMenuButton != null) _mainMenuButton.RemoveFromHierarchy();
                if (_pauseMenuButton != null) _pauseMenuButton.RemoveFromHierarchy();
            }
            catch { }
            _mainMenuButton = null;
            _pauseMenuButton = null;
        }
    }
}
