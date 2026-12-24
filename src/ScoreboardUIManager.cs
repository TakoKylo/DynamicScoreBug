// ScoreboardUIManager.cs - the config panel shell: open/close, cursor and input ownership, the
// window, its tabs and its footer. The tab contents live in the *Tab.cs partials, the row
// builders in Controls.cs and the search filter in Search.cs.
//
// The panel is made of the game's own UI (see GameUI.cs), the same way PlayerQoL builds its
// panel: a game Window placed where MATCH HISTORY sits, Unity's TabView like the game's SETTINGS
// window, and the SETTINGS rows' markup. The game's theme styles all of it.
//
// The panel is opened from the SCOREBUG menu button (ScorebugMenuButton). While it is up it needs
// the cursor and it needs the skater to stop eating keystrokes. The game derives both from its
// registered views every frame, so the panel registers one (ScorebugInputView) and lets the game
// do the rest: cursor, input blocking and Esc all follow from the view being "visible".

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;
using PUI = global::UI;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager : MonoBehaviour
    {
        // Placed like MATCH HISTORY's window, which the game's theme gives "#MatchHistoryView
        // #MatchHistory": position absolute, left 16px, top 50%, translate 0 -50%, 640 x 896.
        // Wider than its 640 so the settings' names fit beside their controls: 768 is the width of
        // the game's MATCH HISTORY details window.
        private const float WindowLeft = 16f;
        private const float WindowWidth = 768f;
        private const float WindowHeight = 896f;

        // ---- model ----
        private CustomBroadcastScoreboard _scoreboardReference;
        private ScoreboardConfig _config;
        private PresetsConfig _presetsConfig;

        // ---- panel elements ----
        // _backdrop is a transparent full-screen catcher: a click on it closes the panel.
        // _layer is the full-screen layer the windows sit in, like one of the game's views. It
        // lets clicks through where there is no window, so they reach the backdrop.
        private UITK.VisualElement _backdrop;
        private UITK.VisualElement _layer;
        private PUI.Window _window;
        private UITK.TabView _tabView;
        private UITK.Tab _tabGeneral, _tabStyles, _tabPresets, _tabAdvanced;
        private bool _syncingTab;
        private UITK.VisualElement _generalContent, _stylesContent, _presetsContent, _advancedContent;
        private UITK.TextField _searchField;
        private string _searchQuery = "";
        private UITK.Button _resetBtn;

        /// <summary>The footer's PREVIEW toggle. See ScoreboardUIManager.PreviewPanel.cs.</summary>
        private UITK.Button _previewBtn;
        private bool _resetArmed;
        private IVisualElementScheduledItem _resetDisarmTimer;

        // Set by a press that starts on the backdrop. Only a click that both starts and ends there
        // closes the panel: a click that dismisses an open dropdown list lands its release on the
        // backdrop too, and that one must not take the panel with it.
        private bool _backdropPressed;

        private enum ScoreboardTab { General, Styles, Presets, Advanced }
        private ScoreboardTab _activeTab = ScoreboardTab.General;

        // Authoritative open/closed state, deliberately not derived from the element's display.
        private bool _isUIVisible;

        // ---- cursor and input ownership ----
        private ScorebugInputView _inputView;
        private bool _chatActionsDisabled;

        // Only used when the input view could not be registered with the game (see Update).
        private bool _forcedCursor;

        private ScorebugMenuButton _menuButton;
        private EventListener _gameEvents;

        // Pending debounced work, keyed so a slider drag collapses into one save/rebuild.
        private class PendingAction
        {
            public IVisualElementScheduledItem Item;
            public Action Action;
        }
        private readonly Dictionary<string, PendingAction> _debounced = new Dictionary<string, PendingAction>();

        // ========== LIFECYCLE ==========

        private void Start()
        {
            EnsureDefaultLogosExist();
            EnsureShippedMemeClipsExist();

            _config = LoadScoreboardConfig();
            _presetsConfig = LoadPresetsConfig();

            // Scan workshop mods for additional presets
            ScanWorkshopForPresets();

            HookEvents();

            // Tells the game a menu is open while the panel is up (cursor, input blocking, Esc).
            try
            {
                _inputView = gameObject.AddComponent<ScorebugInputView>();
                _inputView.SetOwner(this);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not create the config panel's input view: " + e.Message);
            }
        }

        private void HookEvents()
        {
            if (_gameEvents != null) return;
            try
            {
                _gameEvents = new EventListener();
                _gameEvents.Subscribe<ClientConnected>(OnClientConnected);
                _gameEvents.Subscribe<ClientStopped>(_ => OnLeftServerOrMenu());
                _gameEvents.Subscribe<Disconnected>(_ => OnLeftServerOrMenu());
                _gameEvents.Subscribe<UIPhaseChanged>(_ => OnLeftServerOrMenu());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Failed to hook events: " + e.Message);
            }
        }

        private void UnhookEvents()
        {
            if (_gameEvents == null) return;
            try
            {
                _gameEvents.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] UnhookEvents failed: " + e.Message);
            }
            _gameEvents = null;
        }

        private void OnClientConnected(ClientConnected message)
        {
            try
            {
                // Reload config when connecting to a server
                FlushDebounced();
                _config = LoadScoreboardConfig();
                _presetsConfig = LoadPresetsConfig();
                ScanWorkshopForPresets();

                // The rows already on screen captured the PREVIOUS _config instance in their
                // callbacks, so an edit made after this point would be written into an object
                // nothing saves and would vanish without a trace. Rebuild them against the
                // instance we just loaded.
                if (_isUIVisible) RefreshUI();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] OnClientConnected error: " + e.Message);
            }
        }

        // The panel belongs to wherever it was opened: leaving the server, or the game moving
        // between the locker room and the rink, closes it.
        private void OnLeftServerOrMenu()
        {
            try { if (_isUIVisible) HideUI(); }
            catch (Exception e) { Debug.LogWarning("[Scoreboard] Closing the panel on a scene change failed: " + e.Message); }
        }

        private void EnsureDefaultLogosExist()
        {
            try
            {
                string targetLogosFolder = ScoreboardPaths.LogosDir;
                Directory.CreateDirectory(targetLogosFolder);

                int migratedCount = 0;
                int copiedCount = 0;

                // First, migrate from old locations
                foreach (string oldLocation in ScoreboardPaths.GetLegacyLogosLocations())
                {
                    if (!Directory.Exists(oldLocation)) continue;
                    foreach (var logoFile in Directory.GetFiles(oldLocation, "*.png"))
                    {
                        string targetPath = Path.Combine(targetLogosFolder, Path.GetFileName(logoFile));
                        File.Copy(logoFile, targetPath, true);
                        migratedCount++;
                    }
                }
                if (migratedCount > 0)
                    Debug.Log("[Scoreboard] Migrated " + migratedCount + " logo files from old locations to " + targetLogosFolder);

                // Then copy default logos from the DLL directory if missing
                string sourceLogosFolder = ScoreboardPaths.FindShipped("scorebuglogos");
                if (sourceLogosFolder != null && Directory.Exists(sourceLogosFolder))
                {
                    foreach (var logoFile in Directory.GetFiles(sourceLogosFolder, "*.png"))
                    {
                        string targetPath = Path.Combine(targetLogosFolder, Path.GetFileName(logoFile));
                        if (!File.Exists(targetPath))
                        {
                            File.Copy(logoFile, targetPath, false);
                            copiedCount++;
                        }
                    }
                    if (copiedCount > 0)
                        Debug.Log("[Scoreboard] Copied " + copiedCount + " default logo files to " + targetLogosFolder);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Failed to ensure default logos exist: " + e.Message);
            }
        }

        /// <summary>
        /// Copies any clip pack sitting next to the DLL into the folder meme mode reads from.
        ///
        /// Meme mode plays clips out of config/ModHub/Scoreboard/memeclips, and until now the
        /// only way to fill that folder was to point tools/build-memeclips.ps1 straight at it.
        /// The logos have always worked the other way round: they ship beside the DLL and are
        /// copied in on first run, so building the mod installs them. Clips now do the same, so
        /// a pack in the repo's memeclips folder is installed by building like everything else.
        ///
        /// The copy is one-way and never overwrites. A clip the player has deleted on purpose
        /// stays deleted until the folder is cleared, which is the same rule the logos follow.
        ///
        /// Nothing ships in a release. The clips are cut from somebody else's video, so the
        /// source folder is gitignored and is empty in a clean clone, and then this does nothing
        /// at all.
        /// </summary>
        private void EnsureShippedMemeClipsExist()
        {
            try
            {
                string sourceClipsFolder = ScoreboardPaths.FindShipped("memeclips");
                if (sourceClipsFolder == null || !Directory.Exists(sourceClipsFolder)) return;

                string targetClipsFolder = ScoreboardPaths.MemeClipsDir;

                // Do not create the folder for nothing: an empty source means there is no pack
                // to install, and MemeClipPlayer is happy with a folder that is not there.
                var clips = Directory.GetFiles(sourceClipsFolder, "*.webm");
                if (clips.Length == 0) return;

                // The clips folder and the shipped folder are the same folder when the mod is
                // run straight out of its build directory with the config root pointing at it.
                // Copying a file onto itself throws, so just stop.
                if (string.Equals(Path.GetFullPath(sourceClipsFolder).TrimEnd(Path.DirectorySeparatorChar),
                                  Path.GetFullPath(targetClipsFolder).TrimEnd(Path.DirectorySeparatorChar),
                                  StringComparison.OrdinalIgnoreCase)) return;

                Directory.CreateDirectory(targetClipsFolder);

                int copiedCount = 0;
                foreach (var clipFile in clips)
                {
                    string targetPath = Path.Combine(targetClipsFolder, Path.GetFileName(clipFile));
                    if (File.Exists(targetPath)) continue;
                    File.Copy(clipFile, targetPath, false);
                    copiedCount++;
                }

                if (copiedCount > 0)
                    Debug.Log("[Scoreboard] Copied " + copiedCount + " meme clips to " + targetClipsFolder);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Failed to install the shipped meme clips: " + e.Message);
            }
        }

        public void SetScoreboardReference(CustomBroadcastScoreboard scoreboard)
        {
            _scoreboardReference = scoreboard;
        }

        // ========== OPEN / CLOSE ==========

        public bool IsOpen => _isUIVisible;

        public void ToggleUI()
        {
            if (_isUIVisible) HideUI();
            else ShowUI();
        }

        private void ShowUI()
        {
            try
            {
                // Nothing parented to the game's UI root survives a UI reload. Rebuild when the
                // panel is detached.
                if (_layer == null || _layer.panel == null)
                {
                    TearDownUI();
                    CreateUI();
                }
                if (_layer == null) return;

                // The cursor and the skater's input follow from _isUIVisible through the input
                // view. Voice and chat keys are separate actions, so those are switched off here.
                DisableChatActions();

                try
                {
                    // Rows are rebuilt on every open so config reloaded elsewhere (a server
                    // connect, a preset applied) is what the panel shows.
                    RebuildTabs();

                    // The game may have added to its root since the panel was built.
                    AttachToRoot(GetUIRoot());

                    _backdropPressed = false;
                    _backdrop.style.display = UITK.DisplayStyle.Flex;
                    _layer.style.display = UITK.DisplayStyle.Flex;
                    _isUIVisible = true;

                    // The panel opens with the preview away, however it was left last time: it is
                    // a window the user asks for, and asking again is one click on the footer.
                    _previewDismissed = false;
                    _previewWaitingForSlot = false;
                    SyncPreviewButton();

                    // The window sits where the main / pause menu's buttons are, so the menu is
                    // hidden while it is open, the same as PlayerQoL does.
                    SetGameMenusHidden(true);
                }
                catch
                {
                    // Chat is already switched off. Failing here without undoing that would
                    // leave the player unable to type, with no panel on screen to close.
                    _isUIVisible = false;
                    if (_backdrop != null) _backdrop.style.display = UITK.DisplayStyle.None;
                    if (_layer != null) _layer.style.display = UITK.DisplayStyle.None;
                    SetGameMenusHidden(false);
                    EnableChatActions();
                    ReleaseForcedCursor();
                    throw;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to show UI: " + e);
            }
        }

        private void HideUI()
        {
            if (!_isUIVisible && (_layer == null || _layer.style.display == UITK.DisplayStyle.None)) return;

            CommitFocusedField();
            GameUI.CloseOpenDropdowns(_layer);
            GameUI.HideInfoTips(_layer);
            CloseExportDialogAtOnce();
            ClosePreviewAtOnce();
            DisarmReset();
            FlushDebounced();

            if (_backdrop != null) _backdrop.style.display = UITK.DisplayStyle.None;
            if (_layer != null) _layer.style.display = UITK.DisplayStyle.None;
            _isUIVisible = false;
            _backdropPressed = false;

            SetGameMenusHidden(false);
            EnableChatActions();
            ReleaseForcedCursor();
        }

        /// <summary>
        /// Esc unwinds one surface at a time, outermost first: an open dropdown list, then the
        /// export window, then the panel itself. Tearing the whole panel down because someone
        /// backed out of a logo list would throw away their tab and scroll position, which is
        /// exactly what they were trying not to lose. Returns true when the key was used.
        /// </summary>
        public bool HandleEscape()
        {
            if (!_isUIVisible) return false;
            if (GameUI.CloseOpenDropdowns(_layer)) return true;
            if (IsExportDialogOpen) { CloseExportDialog(); return true; }
            // Escape closes the preview before it closes the panel, so the window nearest the
            // front goes first, the same order the export window follows.
            if (IsPreviewOpen) { DismissPreview(); return true; }
            HideUI();
            return true;
        }

        /// <summary>
        /// Text, hex and numeric fields commit on focus-out or Enter rather than per keystroke, so
        /// that typing a team name does not rebuild the scorebug on every character. Hiding the
        /// panel does not dispatch focus-out, so a value the user was still typing when they hit
        /// Esc would simply be discarded. Blurring first makes the normal commit path run.
        /// </summary>
        private void CommitFocusedField()
        {
            try
            {
                if (_layer == null || _layer.panel == null) return;
                var focusController = _layer.focusController;
                if (focusController == null) return;

                var focused = focusController.focusedElement as UITK.VisualElement;
                if (focused != null && _layer.Contains(focused)) focused.Blur();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not commit the focused field: " + e.Message);
            }
        }

        private void TearDownUI()
        {
            // Anything still queued was scheduled on _layer, and a scheduled item does not tick
            // while its element is detached from a panel. A save frozen that way would be thrown
            // out by the Clear() below rather than written, so drain the queue first.
            FlushDebounced();

            GameUI.CloseOpenDropdowns(_layer);
            CloseExportDialogAtOnce();
            ClosePreviewAtOnce();
            if (_backdrop != null) _backdrop.RemoveFromHierarchy();
            if (_layer != null) _layer.RemoveFromHierarchy();
            _backdrop = null;
            _layer = null;
            _window = null;
            _tabView = null;
            _tabGeneral = _tabStyles = _tabPresets = _tabAdvanced = null;
            _generalContent = _stylesContent = _presetsContent = _advancedContent = null;
            _searchField = null;
            _resetBtn = null;
            _previewBtn = null;
            _resetArmed = false;
            _debounced.Clear();
        }

        private void Update()
        {
            if (!_isUIVisible) return;

            // A UI reload replaces the game's UI root and everything parented to the old one goes
            // with it. The panel is off the screen but _isUIVisible is still true, so without
            // this the input view would keep the cursor free and the skater frozen for the rest
            // of the session, with no panel left on screen to close.
            if (_layer == null || _layer.panel == null)
            {
                HideUI();
                return;
            }

            // Normally the game runs all of this from the input view. If that view could not be
            // registered (a future game build moving the API again), fall back to the bare
            // minimum by hand so the panel is still usable: Esc closes it and the cursor is free.
            if (_inputView != null && _inputView.IsDrivingInput) return;

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                HandleEscape();
                return;
            }

            if (UnityEngine.Cursor.lockState != CursorLockMode.None)
                UnityEngine.Cursor.lockState = CursorLockMode.None;
            if (!UnityEngine.Cursor.visible)
                UnityEngine.Cursor.visible = true;
            _forcedCursor = true;
        }

        // Undo the fallback above: hand the cursor back in whatever state the game wants it.
        private void ReleaseForcedCursor()
        {
            if (!_forcedCursor) return;
            _forcedCursor = false;
            try
            {
                bool mouseRequired = GlobalStateManager.UIState.IsMouseRequired;
                UnityEngine.Cursor.visible = mouseRequired;
                UnityEngine.Cursor.lockState = mouseRequired ? CursorLockMode.None : CursorLockMode.Locked;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not hand the cursor back: " + e.Message);
            }
        }

        // Typing a team name must not key the mic, open chat or fire a quick chat, so those
        // actions are disabled while the panel is up.
        private void DisableChatActions()
        {
            try
            {
                InputManager.TalkAction?.Disable();
                InputManager.AllChatAction?.Disable();
                InputManager.TeamChatAction?.Disable();
                InputManager.QuickChat1Action?.Disable();
                InputManager.QuickChat2Action?.Disable();
                InputManager.QuickChat3Action?.Disable();
                InputManager.QuickChat4Action?.Disable();
                InputManager.QuickChat5Action?.Disable();
                _chatActionsDisabled = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not disable chat inputs: " + e.Message);
            }
        }

        private void EnableChatActions()
        {
            if (!_chatActionsDisabled) return;
            _chatActionsDisabled = false;
            try
            {
                InputManager.TalkAction?.Enable();
                InputManager.AllChatAction?.Enable();
                InputManager.TeamChatAction?.Enable();
                InputManager.QuickChat1Action?.Enable();
                InputManager.QuickChat2Action?.Enable();
                InputManager.QuickChat3Action?.Enable();
                InputManager.QuickChat4Action?.Enable();
                InputManager.QuickChat5Action?.Enable();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not re-enable chat inputs: " + e.Message);
            }
        }

        private void SetGameMenusHidden(bool hidden)
        {
            try
            {
                if (_menuButton == null) _menuButton = GetComponent<ScorebugMenuButton>();
                if (_menuButton != null) _menuButton.SetMenusHidden(hidden);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not " + (hidden ? "hide" : "show") + " the game's menu: " + e.Message);
            }
        }

        // ========== DEBOUNCED SAVES ==========

        // Collapses a burst of changes (a slider drag, an HSV picker drag) into one save or one
        // scoreboard rebuild, keyed so unrelated bursts do not cancel each other.
        private void Debounced(string key, Action action, long delayMs = 120)
        {
            if (action == null) return;
            if (_layer == null) { action(); return; }

            PendingAction pending;
            if (_debounced.TryGetValue(key, out pending) && pending != null && pending.Item != null)
                pending.Item.Pause();

            var entry = new PendingAction { Action = action };
            entry.Item = _layer.schedule.Execute(() =>
            {
                _debounced.Remove(key);
                action();
            }).StartingIn(delayMs);
            _debounced[key] = entry;
        }

        // Runs everything still pending, so closing the panel mid-drag never loses an edit.
        private void FlushDebounced()
        {
            if (_debounced.Count == 0) return;
            var pending = new List<PendingAction>(_debounced.Values);
            _debounced.Clear();
            foreach (var p in pending)
            {
                try
                {
                    if (p.Item != null) p.Item.Pause();
                    if (p.Action != null) p.Action();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Scoreboard] Pending save failed: " + e.Message);
                }
            }
        }

        private void SaveConfigDebounced()
        {
            Debounced("save", () => SaveScoreboardConfig(_config), 250);
        }

        // For colours, borders, names: the scorebug is rebuilt, which is the heavy path.
        //
        // The rebuild runs on the spot and only the disk write waits, which is what the three
        // helpers below have always done. Debouncing the rebuild as well meant a slider showed
        // nothing at all until the drag stopped for 150ms - you set a border width or a team
        // colour blind and then saw the result - and with the preview window open that is the one
        // thing it is there to do. A rebuild is work, but it is work UI Toolkit does inside a
        // frame; the disk write is the part worth batching.
        private void SaveAndRebuildScoreboard()
        {
            if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI(_config);
            RefreshPreview();
            SaveConfigDebounced();
        }

        // For settings that only push into ToasterReskinLoader or hotswap logos.
        private void SaveAndApplyLight()
        {
            if (_scoreboardReference != null) _scoreboardReference.ApplyConfigChanges(_config);
            RefreshPreview();
            SaveConfigDebounced();
        }

        // Cheap live updates run immediately; only the disk write is debounced.
        private void SaveAndHotswapLogos()
        {
            if (_scoreboardReference != null) _scoreboardReference.HotswapLogos(_config);
            RefreshPreview();
            SaveConfigDebounced();
        }

        private void SaveAndReposition()
        {
            if (_scoreboardReference != null) _scoreboardReference.UpdatePositionAndScale(_config);
            RefreshPreview();
            SaveConfigDebounced();
        }

        private void SaveAndReopacity()
        {
            if (_scoreboardReference != null) _scoreboardReference.UpdateOpacity(_config);
            RefreshPreview();
            SaveConfigDebounced();
        }

        // ========== PANEL BUILD ==========

        private void CreateUI()
        {
            try
            {
                var root = GetUIRoot();
                if (root == null)
                {
                    Debug.LogError("[Scoreboard] Could not get UI root");
                    return;
                }

                _backdrop = MakeFullScreen("Scorebug_Backdrop", UITK.PickingMode.Position);
                _backdrop.RegisterCallback<UITK.PointerDownEvent>(_ => _backdropPressed = true);
                _backdrop.RegisterCallback<UITK.PointerUpEvent>(_ =>
                {
                    bool pressedHere = _backdropPressed;
                    _backdropPressed = false;

                    // Click outside to close, except on Advanced. The tests live at the foot of
                    // that tab and the scorebug is the thing being watched while they run, so a
                    // click aimed at the ice or at an animation must not throw the panel away
                    // along with the tab and scroll position. The click is still swallowed either
                    // way; Esc, the X and CLOSE remain the ways out.
                    if (pressedHere && _activeTab != ScoreboardTab.Advanced) HideUI();
                });

                _layer = MakeFullScreen("Scorebug_Panel", UITK.PickingMode.Ignore);

                // The panel is a game Window (title bar and close X), the same control as the
                // game's MATCH HISTORY window, and placed exactly like it.
                _window = new PUI.Window { name = "Scorebug_Window" };
                _window.Title = "SCOREBUG";
                _window.Closable = true;
                _window.CloseClicked += HideUI;
                _window.style.position = UITK.Position.Absolute;
                _window.style.left = WindowLeft;
                _window.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
                _window.style.translate = new UITK.Translate(new UITK.Length(0), new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
                _window.style.width = WindowWidth;
                _window.style.height = WindowHeight;
                _layer.Add(_window);

                // Window body. The theme pads a window's #Content and lays out its #Footer, the
                // same as in the game's own windows.
                var body = new UITK.VisualElement { name = "Content" };
                body.style.flexDirection = UITK.FlexDirection.Column;
                body.style.flexShrink = 1;
                body.style.minHeight = 0;
                _window.Add(body);

                body.Add(MakeSearchRow());

                // Tabs: the game's SETTINGS window uses Unity's TabView, so this does too.
                _tabView = new UITK.TabView();
                _tabView.style.flexGrow = 1;
                _tabView.style.flexShrink = 1;
                _tabView.style.minHeight = 0;
                // Leave contentViewport alone: in Unity 6 it is the strip holding the tab headers,
                // and the theme keeps it at its natural height. Only the tab content grows.
                _tabView.contentContainer.style.flexGrow = 1;
                _tabView.contentContainer.style.minHeight = 0;
                body.Add(_tabView);

                _generalContent = new UITK.VisualElement();
                _stylesContent = new UITK.VisualElement();
                _presetsContent = new UITK.VisualElement();
                _advancedContent = new UITK.VisualElement();
                _tabGeneral = AddPanelTab("GENERAL", _generalContent);
                _tabStyles = AddPanelTab("STYLES", _stylesContent);
                _tabPresets = AddPanelTab("PRESETS", _presetsContent);
                _tabAdvanced = AddPanelTab("ADVANCED", _advancedContent);
                _tabView.activeTabChanged += OnTabViewChanged;

                // Four tabs, one more than the panel was built for, and the theme's 16px of side
                // padding each would crowd the strip. 2px rather than the old 4: GENERAL + STYLES
                // + PRESETS + ADVANCED is 32 characters of header against the window's 768.
                foreach (var tab in new[] { _tabGeneral, _tabStyles, _tabPresets, _tabAdvanced })
                {
                    var header = tab.tabHeader;
                    if (header == null) continue;
                    header.style.paddingLeft = 2;
                    header.style.paddingRight = 2;
                }

                // The window's footer: COFFEE? on the left, RESET / CLOSE on the right, as in
                // PlayerQoL. RESET takes two clicks so a misaimed click next to CLOSE cannot wipe
                // the config.
                var footer = new PUI.ChildClassifier { name = "Footer" };
                footer.Add(GameUI.Button("COFFEE?", () => Application.OpenURL("https://buymeacoffee.com/amikiir")));

                var spacer = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                spacer.style.flexGrow = 1;
                footer.Add(spacer);

                // The preview is opened from here and nowhere else. It used to slide out by itself
                // the moment anything was adjusted, which takes half the screen from someone who
                // only wanted to change a colour and made its own X meaningless.
                _previewBtn = GameUI.Button("PREVIEW", TogglePreview);
                footer.Add(_previewBtn);

                _resetBtn = GameUI.Button("RESET TO DEFAULTS", OnResetClicked);
                footer.Add(_resetBtn);
                footer.Add(GameUI.Button("CLOSE", HideUI, primary: true));
                _window.Add(footer);

                AttachToRoot(root);
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to create UI: " + e);
            }
        }

        private static UITK.VisualElement MakeFullScreen(string name, UITK.PickingMode picking)
        {
            var element = new UITK.VisualElement { name = name, pickingMode = picking };
            element.style.position = UITK.Position.Absolute;
            element.style.left = 0;
            element.style.top = 0;
            element.style.right = 0;
            element.style.bottom = 0;
            element.style.display = UITK.DisplayStyle.None;
            return element;
        }

        /// <summary>
        /// Puts the backdrop and the window layer into the game's root: above the game's windows
        /// and menus, below its tooltip, context menu and popups. The game's tooltip is what the
        /// rows' "i" tips open, so a window painted over it would hide every description.
        /// </summary>
        private void AttachToRoot(UITK.VisualElement root)
        {
            if (root == null || _backdrop == null || _layer == null) return;

            int target = GameUI.LayerIndex(root);
            int at = _backdrop.hierarchy.parent == root ? root.hierarchy.IndexOf(_backdrop) : -1;
            bool together = at >= 0 && _layer.hierarchy.parent == root && root.hierarchy.IndexOf(_layer) == at + 1;
            if (together)
            {
                // Already directly under the overlays (target is the first overlay's index, which
                // with ours in front of it is at + 2), or on top when there is no slot.
                bool placed = target >= 0 ? target == at + 2 : at + 2 == root.hierarchy.childCount;
                if (placed) return;
            }

            _backdrop.RemoveFromHierarchy();
            _layer.RemoveFromHierarchy();
            target = GameUI.LayerIndex(root);
            if (target < 0)
            {
                root.hierarchy.Add(_backdrop);
                root.hierarchy.Add(_layer);
            }
            else
            {
                root.hierarchy.Insert(target, _backdrop);
                root.hierarchy.Insert(target + 1, _layer);
            }
        }

        // One tab of the TabView. Each scrolls as a whole, like the game's SETTINGS tabs.
        private UITK.Tab AddPanelTab(string label, UITK.VisualElement content)
        {
            var tab = new UITK.Tab(label);
            tab.style.flexGrow = 1;
            tab.style.minHeight = 0;
            tab.contentContainer.style.flexGrow = 1;
            tab.contentContainer.style.minHeight = 0;

            var scroll = new UITK.ScrollView(UITK.ScrollViewMode.Vertical)
            {
                verticalScrollerVisibility = UITK.ScrollerVisibility.Auto,
                horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden
            };
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            scroll.Add(content);
            tab.Add(scroll);

            _tabView.Add(tab);
            return tab;
        }

        // Drops every tab's rows so they are rebuilt from the live config, then builds only the
        // tab the user is actually looking at. The other three are built on demand by SwitchToTab.
        //
        // Building all four eagerly meant every open, every preset apply, every reorder and every
        // server connect constructed the Advanced tab's twenty-odd colour rows - three sliders
        // each, inside a collapsed picker - and re-scanned the logo folder from disk, only to hide
        // the result immediately.
        private void RebuildTabs()
        {
            if (_layer == null) return;
            GameUI.CloseOpenDropdowns(_layer);

            if (_generalContent != null) _generalContent.Clear();
            if (_stylesContent != null) _stylesContent.Clear();
            if (_presetsContent != null) _presetsContent.Clear();
            if (_advancedContent != null) _advancedContent.Clear();

            SwitchToTab(_activeTab);
        }

        // Builds one tab's rows if they are not already there. An empty container IS the "not
        // built yet" signal: every builder adds at least one section, so a built tab always has
        // children and this cannot rebuild one twice.
        private void EnsureTabBuilt(ScoreboardTab tab)
        {
            var container = ContainerFor(tab);
            if (container == null || container.childCount > 0) return;

            switch (tab)
            {
                case ScoreboardTab.General: BuildGeneralTab(container); break;
                case ScoreboardTab.Styles: BuildStylesTab(container); break;
                case ScoreboardTab.Presets: BuildPresetsTab(container); break;
                case ScoreboardTab.Advanced: BuildAdvancedTab(container); break;
            }
            GameUI.SpaceSectionRows(container);
        }

        private UITK.VisualElement ContainerFor(ScoreboardTab tab)
        {
            switch (tab)
            {
                case ScoreboardTab.General: return _generalContent;
                case ScoreboardTab.Styles: return _stylesContent;
                case ScoreboardTab.Presets: return _presetsContent;
                case ScoreboardTab.Advanced: return _advancedContent;
                default: return null;
            }
        }

        private UITK.Tab TabFor(ScoreboardTab tab)
        {
            switch (tab)
            {
                case ScoreboardTab.General: return _tabGeneral;
                case ScoreboardTab.Styles: return _tabStyles;
                case ScoreboardTab.Presets: return _tabPresets;
                case ScoreboardTab.Advanced: return _tabAdvanced;
                default: return null;
            }
        }

        private void SwitchToTab(ScoreboardTab tab)
        {
            DisarmReset();                        // leaving the tab cancels a pending reset confirm
            GameUI.CloseOpenDropdowns(_layer);    // the row a list was opened from may be hidden
            _activeTab = tab;
            EnsureTabBuilt(tab);

            var t = TabFor(tab);
            if (_tabView != null && t != null && _tabView.activeTab != t)
            {
                _syncingTab = true;
                try { _tabView.activeTab = t; }
                finally { _syncingTab = false; }
            }

            ApplySearchFilter();
        }

        // A tab header clicked in the TabView.
        private void OnTabViewChanged(UITK.Tab previous, UITK.Tab next)
        {
            if (_syncingTab) return;
            if (next == _tabGeneral) SwitchToTab(ScoreboardTab.General);
            else if (next == _tabStyles) SwitchToTab(ScoreboardTab.Styles);
            else if (next == _tabPresets) SwitchToTab(ScoreboardTab.Presets);
            else if (next == _tabAdvanced) SwitchToTab(ScoreboardTab.Advanced);
        }

        // ========== RESET ==========

        // Two-click: the first press arms the button and it disarms itself after a few seconds,
        // so a misaimed click next to CLOSE cannot wipe the config.
        private void OnResetClicked()
        {
            if (!_resetArmed)
            {
                _resetArmed = true;
                GameUI.SetText(_resetBtn, "CONFIRM RESET");
                GameUI.SetPrimary(_resetBtn, true);
                if (_resetDisarmTimer != null) _resetDisarmTimer.Pause();
                _resetDisarmTimer = _resetBtn.schedule.Execute(DisarmReset).StartingIn(4000);
                return;
            }

            DisarmReset();
            ResetToDefaults();
        }

        private void DisarmReset()
        {
            _resetArmed = false;
            if (_resetDisarmTimer != null) { _resetDisarmTimer.Pause(); _resetDisarmTimer = null; }
            if (_resetBtn != null)
            {
                GameUI.SetText(_resetBtn, "RESET TO DEFAULTS");
                GameUI.SetPrimary(_resetBtn, false);
            }
        }

        private void ResetToDefaults()
        {
            FlushDebounced();
            // CreateDefault, not new + Migrate: the defaults are already written in the current
            // terms, and running the migrations over them applied the v5 and v6 position
            // corrections to numbers that had never needed them.
            _config = ScoreboardConfig.CreateDefault();
            SaveScoreboardConfig(_config);
            if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI(_config);
            RefreshPreview();
            RefreshUI();
        }

        // ========== CONFIG IO ==========

        private ScoreboardConfig LoadScoreboardConfig()
        {
            return ScoreboardConfigIO.Load();
        }

        private void SaveScoreboardConfig(ScoreboardConfig config)
        {
            ScoreboardConfigIO.Save(config);
        }

        // ========== ROOT ==========

        private UITK.VisualElement GetUIRoot()
        {
            try
            {
                return GameAccess.Root;
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to get UI root: " + e);
            }
            return null;
        }

        private void OnDestroy()
        {
            try
            {
                FlushDebounced();
                UnhookEvents();
                EnableChatActions();
                _isUIVisible = false;
                SetGameMenusHidden(false);
                ReleaseForcedCursor();
                TearDownUI();
                if (_inputView != null) Destroy(_inputView);
                _inputView = null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] OnDestroy cleanup failed: " + e.Message);
            }
        }
    }
}
