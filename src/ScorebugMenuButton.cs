// ScorebugMenuButton.cs - the SCOREBUG entry in the game's main and pause menus.
//
// This replaced the shared PonceMods ModMenuHub. The hub was a second menu layer (MOD HUB, then a
// list of mods, then the mod) that also owned the cursor and the vanilla menu buttons on every
// mod's behalf; the config panel now owns those itself (see ScoreboardUIManager), and this class
// only has to put one button in each menu and keep it there across the game's UI reloads.

using System;
using System.Collections.Generic;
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

        private static readonly Color32 FallbackButtonBg = new Color32(57, 57, 57, 255);

        private ScoreboardUIManager _ui;
        private float _nextPoll;
        private FieldInfo _fiMainSettings;
        private FieldInfo _fiPauseSettings;
        private UITK.Button _mainMenuButton;
        private UITK.Button _pauseMenuButton;
        private UIMainMenu _mainMenu;
        private UIPauseMenu _pauseMenu;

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
                // The menus are views owned by the game's UIManager; look them up once and keep
                // them (a destroyed view compares equal to null, which triggers a fresh lookup).
                if (_mainMenu == null) _mainMenu = UnityEngine.Object.FindAnyObjectByType<UIMainMenu>();
                if (_pauseMenu == null) _pauseMenu = UnityEngine.Object.FindAnyObjectByType<UIPauseMenu>();

                _mainMenuButton = EnsureButton(_mainMenu, _fiMainSettings, _mainMenuButton);
                _pauseMenuButton = EnsureButton(_pauseMenu, _fiPauseSettings, _pauseMenuButton);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Menu button wiring failed: " + e.Message);
            }
        }

        private UITK.Button EnsureButton(UIView menu, FieldInfo settingsField, UITK.Button existing)
        {
            // A view has no elements until the game has attached it to the UI panel.
            if (menu == null || settingsField == null || !menu.IsInitialized) return existing;

            var reference = settingsField.GetValue(menu) as UITK.Button;
            var parent = reference != null ? reference.parent : null;
            if (parent == null) return existing;

            // Still attached to the live menu: nothing to do.
            if (existing != null && existing.parent == parent) return existing;

            // Another instance (or an earlier root) may already have put one here.
            var found = parent.Q<UITK.Button>(ButtonName);
            if (found != null) return found;

            // Directly under the settings button, wherever the game has put that in the stack.
            var button = CreateMenuButton(reference);
            parent.Insert(Math.Min(parent.IndexOf(reference) + 1, parent.childCount), button);
            return button;
        }

        private UITK.Button CreateMenuButton(UITK.Button reference)
        {
            if (reference is global::UI.UniversalButton universal)
            {
                try { return CreateUniversalMenuButton(universal); }
                catch (Exception e) { Debug.LogWarning("[Scoreboard] Could not clone the game's menu button, using a plain one: " + e.Message); }
            }
            return CreatePlainMenuButton(reference);
        }

        // The game's menus are built from its UniversalButton element, whose look (fill, hover,
        // size, padding) comes entirely from USS classes on the button and on its icon/label
        // children. Rebuilding the same element with the same classes makes the new button a real
        // member of the menu: it picks up the game's styling, hover and any future restyle for free.
        private UITK.Button CreateUniversalMenuButton(global::UI.UniversalButton reference)
        {
            var b = new global::UI.UniversalButton { name = ButtonName };
            b.pickingMode = UITK.PickingMode.Position;

            foreach (var child in reference.Children()) b.Add(CloneShell(child, 0));
            if (b.Q<UITK.Label>("TextLabel") == null) b.Add(new UITK.Label { name = "TextLabel", pickingMode = UITK.PickingMode.Ignore });

            foreach (var cls in reference.GetClasses()) b.AddToClassList(cls);

            b.ButtonStyle = reference.ButtonStyle;
            b.HoverStyle = reference.HoverStyle;
            b.Size = reference.Size;
            b.Padding = reference.Padding;
            b.IconPosition = reference.IconPosition;
            b.LabelText = ButtonText;
            if (!string.IsNullOrEmpty(reference.text)) b.text = ButtonText;

            b.clicked += OnClicked;
            return b;
        }

        // An empty copy of an element: same type, name and classes, no content. Enough for USS to
        // style it exactly like the original.
        private static UITK.VisualElement CloneShell(UITK.VisualElement source, int depth)
        {
            UITK.VisualElement copy = null;
            try { copy = Activator.CreateInstance(source.GetType()) as UITK.VisualElement; }
            catch { }
            if (copy == null) copy = source is UITK.Label ? new UITK.Label() : new UITK.VisualElement();

            copy.name = source.name;
            copy.pickingMode = source.pickingMode;
            foreach (var cls in source.GetClasses()) copy.AddToClassList(cls);

            if (depth < 4 && copy.childCount == 0)
            {
                foreach (var child in source.Children()) copy.Add(CloneShell(child, depth + 1));
            }
            return copy;
        }

        // Fallback for a menu built from plain buttons: dress the new button like the reference
        // by copying its USS classes, box and resolved colours.
        private UITK.Button CreatePlainMenuButton(UITK.Button reference)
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

        // ---- hiding the menu behind the config panel ----

        private readonly List<UITK.VisualElement> _hiddenMenus = new List<UITK.VisualElement>();

        /// <summary>
        /// While the config panel is open its window sits where the main / pause menu's buttons
        /// are, so the menu (SCOREBUG button included) is hidden, the same as PlayerQoL does. The
        /// game re-shows menu buttons on every repaint by setting style.display, so this uses
        /// style.visibility, which the game never sets, and clears it again on close.
        /// </summary>
        public void SetMenusHidden(bool hidden)
        {
            if (!hidden)
            {
                foreach (var menu in _hiddenMenus)
                    if (menu != null) menu.style.visibility = UITK.StyleKeyword.Null;
                _hiddenMenus.Clear();
                return;
            }

            if (_mainMenu == null) _mainMenu = UnityEngine.Object.FindAnyObjectByType<UIMainMenu>();
            if (_pauseMenu == null) _pauseMenu = UnityEngine.Object.FindAnyObjectByType<UIPauseMenu>();
            HideMenu(_mainMenu, _fiMainSettings, "MainMenu");
            HideMenu(_pauseMenu, _fiPauseSettings, "PauseMenu");
        }

        // The menu's container is the ancestor of its settings button named "MainMenu" /
        // "PauseMenu"; fall back to the button's own stack if the layout ever changes.
        private void HideMenu(UIView menu, FieldInfo settingsField, string containerName)
        {
            if (menu == null || settingsField == null || !menu.IsInitialized) return;
            var button = settingsField.GetValue(menu) as UITK.VisualElement;
            if (button == null) return;

            UITK.VisualElement container = null;
            for (var p = button.parent; p != null; p = p.parent)
            {
                if (p.name == containerName) { container = p; break; }
            }
            if (container == null) container = button.parent;
            if (container == null || _hiddenMenus.Contains(container)) return;

            container.style.visibility = UITK.Visibility.Hidden;
            _hiddenMenus.Add(container);
        }

        private void OnClicked()
        {
            try
            {
                if (_ui == null) _ui = UnityEngine.Object.FindAnyObjectByType<ScoreboardUIManager>();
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
                SetMenusHidden(false);
                if (_mainMenuButton != null) _mainMenuButton.RemoveFromHierarchy();
                if (_pauseMenuButton != null) _pauseMenuButton.RemoveFromHierarchy();
            }
            catch { }
            _mainMenuButton = null;
            _pauseMenuButton = null;
            _mainMenu = null;
            _pauseMenu = null;
        }
    }
}
