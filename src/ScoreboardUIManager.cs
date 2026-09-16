// ScoreboardUIManager.cs - the config panel shell: open/close, cursor and input ownership,
// header, tabs, footer. The tab contents live in the *Tab.cs partials, the row builders in
// Controls.cs and the search filter in Search.cs.
//
// The panel used to be reached through the shared PonceMods ModMenuHub, which owned the cursor
// and the game's mouse-required flag on every mod's behalf. It is opened from the SCOREBUG menu
// button now (ScorebugMenuButton) and owns both itself, the same way MaxPractice and
// CompetitiveAdjustments do: snapshot the cursor on open, ask the game to recompute the mouse
// requirement on close, hold the flag while open so the skater does not eat keystrokes.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager : MonoBehaviour
    {
        // ---- model ----
        private CustomBroadcastScoreboard _scoreboardReference;
        private ScoreboardConfig _config;
        private PresetsConfig _presetsConfig;

        // ---- panel elements ----
        private UITK.VisualElement _backdrop;
        private UITK.VisualElement _panel;
        private UITK.ScrollView _scrollView;
        private UITK.VisualElement _generalContent, _presetsContent, _advancedContent, _testsContent;
        private UITK.Button _tabGeneral, _tabPresets, _tabAdvanced, _tabTests;
        private UITK.TextField _searchField;
        private string _searchQuery = "";
        private UITK.Button _resetBtn;
        private bool _resetArmed;
        private IVisualElementScheduledItem _resetDisarmTimer;

        private enum ScoreboardTab { General, Presets, Advanced, Tests }
        private ScoreboardTab _activeTab = ScoreboardTab.General;

        // Authoritative open/closed state, deliberately not derived from the element's display.
        private bool _isUIVisible;

        // ---- cursor and input ownership ----
        private bool _savedCursorState;
        private CursorLockMode _prevLockState = CursorLockMode.None;
        private bool _prevCursorVisible;
        private bool _savedMouseRequired;
        private bool _prevIsMouseRequired;
        private bool _chatActionsDisabled;
        private static MethodInfo _checkMouseRequirement;
        private static bool _checkMouseRequirementResolved;

        private bool _eventsHooked;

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

            _config = LoadScoreboardConfig();
            _presetsConfig = LoadPresetsConfig();

            // Scan workshop mods for additional presets
            ScanWorkshopForPresets();

            HookEvents();
        }

        private void HookEvents()
        {
            if (_eventsHooked) return;
            try
            {
                EventManager.AddEventListener("Event_Everyone_OnClientConnected", new Action<Dictionary<string, object>>(OnClientConnected));
                EventManager.AddEventListener("Event_OnDisconnected", new Action<Dictionary<string, object>>(OnClientDisconnected));
                EventManager.AddEventListener("Event_OnMainMenuShow", new Action<Dictionary<string, object>>(OnMainMenuShow));
                _eventsHooked = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Failed to hook events: " + e.Message);
            }
        }

        private void UnhookEvents()
        {
            if (!_eventsHooked) return;
            try
            {
                EventManager.RemoveEventListener("Event_Everyone_OnClientConnected", new Action<Dictionary<string, object>>(OnClientConnected));
                EventManager.RemoveEventListener("Event_OnDisconnected", new Action<Dictionary<string, object>>(OnClientDisconnected));
                EventManager.RemoveEventListener("Event_OnMainMenuShow", new Action<Dictionary<string, object>>(OnMainMenuShow));
                _eventsHooked = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] UnhookEvents failed: " + e.Message);
            }
        }

        private void OnClientConnected(Dictionary<string, object> message)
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

        private void OnClientDisconnected(Dictionary<string, object> message)
        {
            try { if (_isUIVisible) HideUI(); }
            catch (Exception e) { Debug.LogWarning("[Scoreboard] OnClientDisconnected HideUI failed: " + e.Message); }
        }

        private void OnMainMenuShow(Dictionary<string, object> message)
        {
            try { if (_isUIVisible) HideUI(); }
            catch (Exception e) { Debug.LogWarning("[Scoreboard] OnMainMenuShow HideUI failed: " + e.Message); }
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
                string dllDirectory = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                string sourceLogosFolder = Path.Combine(dllDirectory ?? "", "scorebuglogos");
                if (Directory.Exists(sourceLogosFolder))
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
                // The game swaps its UIDocument root between the menu and the ice, and nothing
                // parented to the old root survives that. Rebuild when the panel is detached.
                if (_panel == null || _panel.panel == null)
                {
                    TearDownUI();
                    CreateUI();
                }
                if (_panel == null) return;

                _prevLockState = UnityEngine.Cursor.lockState;
                _prevCursorVisible = UnityEngine.Cursor.visible;
                _savedCursorState = true;
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;

                SuppressPlayerInput();
                DisableChatActions();

                try
                {
                    // Rows are rebuilt on every open so config reloaded elsewhere (a server
                    // connect, a preset applied) is what the panel shows.
                    RebuildTabs();

                    _backdrop.style.display = UITK.DisplayStyle.Flex;
                    _panel.style.display = UITK.DisplayStyle.Flex;
                    _backdrop.BringToFront();
                    _isUIVisible = true;
                }
                catch
                {
                    // The two calls above already stopped the skater and killed chat. Failing
                    // here without undoing them would leave the player unable to move or type,
                    // with no panel on screen to close and _isUIVisible false so neither Update
                    // nor HideUI would ever hand control back.
                    _isUIVisible = false;
                    if (_backdrop != null) _backdrop.style.display = UITK.DisplayStyle.None;
                    if (_panel != null) _panel.style.display = UITK.DisplayStyle.None;
                    EnableChatActions();
                    if (!RestorePlayerInput()) RestoreCursor();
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
            if (!_isUIVisible && (_backdrop == null || _backdrop.style.display == UITK.DisplayStyle.None)) return;

            CommitFocusedField();
            ScorebugTheme.CloseAllPickers();
            CloseExportDialog();
            DisarmReset();
            FlushDebounced();

            if (_backdrop != null) _backdrop.style.display = UITK.DisplayStyle.None;
            if (_panel != null) _panel.style.display = UITK.DisplayStyle.None;
            _isUIVisible = false;

            EnableChatActions();

            // When the game recomputes the requirement it also drives the cursor, so replaying
            // our captured lock state on top would re-hide the cursor over whatever it opened.
            bool gameOwnsCursor = RestorePlayerInput();
            if (gameOwnsCursor) _savedCursorState = false;
            else RestoreCursor();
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
                if (_panel == null || _panel.panel == null) return;
                var focusController = _panel.focusController;
                if (focusController == null) return;

                var focused = focusController.focusedElement as UITK.VisualElement;
                if (focused != null && _panel.Contains(focused)) focused.Blur();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not commit the focused field: " + e.Message);
            }
        }

        private void TearDownUI()
        {
            // Anything still queued was scheduled on _panel, and a scheduled item does not tick
            // while its element is detached from a panel. A save frozen that way would be thrown
            // out by the Clear() below rather than written, so drain the queue first.
            FlushDebounced();

            ScorebugTheme.CloseAllPickers();
            CloseExportDialog();
            if (_backdrop != null) _backdrop.RemoveFromHierarchy();
            _backdrop = null;
            _panel = null;
            _scrollView = null;
            _generalContent = _presetsContent = _advancedContent = _testsContent = null;
            _tabGeneral = _tabPresets = _tabAdvanced = _tabTests = null;
            _searchField = null;
            _resetBtn = null;
            _resetArmed = false;
            _debounced.Clear();
        }

        private void Update()
        {
            if (!_isUIVisible) return;

            // The game swaps its UIDocument root when it moves between the menu and the ice, and
            // everything parented to the old root goes with it. The panel is off the screen but
            // _isUIVisible is still true, so without this the tail of this method would keep
            // forcing isMouseRequired on for the rest of the session: cursor stuck visible,
            // skater unable to move, and no panel left on screen to close.
            if (_panel == null || _panel.panel == null)
            {
                HideUI();
                return;
            }

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                // Esc unwinds one surface at a time, outermost first: a dialog, then an open
                // dropdown list, then the panel itself. Tearing the whole panel down because
                // someone backed out of a logo list would throw away their tab and scroll
                // position, which is exactly what they were trying not to lose.
                if (IsExportDialogOpen) { CloseExportDialog(); return; }
                if (ScorebugTheme.AnyPickerOpen) { ScorebugTheme.CloseAllPickers(); return; }
                HideUI();
                return;
            }

            // The game re-locks the cursor whenever one of its own views changes state; keep it
            // usable while the panel is up.
            if (UnityEngine.Cursor.lockState != CursorLockMode.None)
                UnityEngine.Cursor.lockState = CursorLockMode.None;
            if (!UnityEngine.Cursor.visible)
                UnityEngine.Cursor.visible = true;

            HoldPlayerInputSuppressed();
        }

        /// <summary>
        /// Tell the game a menu wants the mouse, so skating input stops while the panel is up.
        /// Every action handler in the game's PlayerInput checks this flag. The previous value is
        /// kept so close can restore it if the game cannot recompute it.
        /// </summary>
        private void SuppressPlayerInput()
        {
            try
            {
                _prevIsMouseRequired = GlobalStateManager.UIState.IsMouseRequired;
                _savedMouseRequired = true;
                if (!_prevIsMouseRequired)
                    GlobalStateManager.SetUIState(new Dictionary<string, object> { { "isMouseRequired", true } });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] SuppressPlayerInput failed: " + e.Message);
            }
        }

        // UIManager recomputes the flag off whenever one of its own views opens or closes, so
        // it is re-asserted every frame rather than set once.
        private void HoldPlayerInputSuppressed()
        {
            try
            {
                if (!GlobalStateManager.UIState.IsMouseRequired)
                    GlobalStateManager.SetUIState(new Dictionary<string, object> { { "isMouseRequired", true } });
            }
            catch { }
        }

        /// <summary>
        /// Hand the mouse back by asking the game to recompute it, not by replaying the value
        /// captured on open. Esc reaches both the panel and the game's pause action in the same
        /// frame, and writing a remembered "false" over the pause menu's "true" left the menu up
        /// with a hidden, locked cursor. Returns true when the game recomputed and now owns the
        /// mouse and cursor state.
        /// </summary>
        private bool RestorePlayerInput()
        {
            if (!_savedMouseRequired) return false;
            _savedMouseRequired = false;
            try
            {
                if (TryGameRecomputeMouseRequirement()) return true;
                GlobalStateManager.SetUIState(new Dictionary<string, object> { { "isMouseRequired", _prevIsMouseRequired } });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] RestorePlayerInput failed: " + e.Message);
            }
            return false;
        }

        private static bool TryGameRecomputeMouseRequirement()
        {
            if (!_checkMouseRequirementResolved)
            {
                _checkMouseRequirementResolved = true;
                try
                {
                    _checkMouseRequirement = typeof(UIManager).GetMethod("CheckMouseRequirement",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null, Type.EmptyTypes, null);
                }
                catch { _checkMouseRequirement = null; }

                if (_checkMouseRequirement == null)
                    Debug.LogWarning("[Scoreboard] UIManager.CheckMouseRequirement not found; falling back to restoring the captured mouse state.");
            }

            if (_checkMouseRequirement == null) return false;
            var mgr = MonoBehaviourSingleton<UIManager>.Instance;
            if (mgr == null) return false;
            _checkMouseRequirement.Invoke(mgr, null);
            return true;
        }

        private void RestoreCursor()
        {
            if (!_savedCursorState) return;
            UnityEngine.Cursor.lockState = _prevLockState;
            UnityEngine.Cursor.visible = _prevCursorVisible;
            _savedCursorState = false;
        }

        // Typing a team name must not open chat or fire a quick chat, so the chat actions are
        // disabled while the panel is up. The mouse-required flag does not cover these.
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

        // ========== DEBOUNCED SAVES ==========

        // Collapses a burst of changes (a slider drag, an HSV picker drag) into one save or one
        // scoreboard rebuild, keyed so unrelated bursts do not cancel each other.
        private void Debounced(string key, Action action, long delayMs = 120)
        {
            if (action == null) return;
            if (_panel == null) { action(); return; }

            PendingAction pending;
            if (_debounced.TryGetValue(key, out pending) && pending != null && pending.Item != null)
                pending.Item.Pause();

            var entry = new PendingAction { Action = action };
            entry.Item = _panel.schedule.Execute(() =>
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

        // For colours, borders, names: the scorebug is rebuilt, which is the heavy path, so it
        // waits for the burst to end.
        private void SaveAndRebuildScoreboard()
        {
            Debounced("rebuild", () =>
            {
                SaveScoreboardConfig(_config);
                if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI();
            }, 150);
        }

        // For settings that only push into ToasterReskinLoader or hotswap logos.
        private void SaveAndApplyLight()
        {
            Debounced("apply", () =>
            {
                SaveScoreboardConfig(_config);
                if (_scoreboardReference != null) _scoreboardReference.ApplyConfigChanges(_config);
            }, 150);
        }

        // Cheap live updates run immediately; only the disk write is debounced.
        private void SaveAndHotswapLogos()
        {
            if (_scoreboardReference != null) _scoreboardReference.HotswapLogos(_config);
            SaveConfigDebounced();
        }

        private void SaveAndReposition()
        {
            if (_scoreboardReference != null) _scoreboardReference.UpdatePositionAndScale(_config);
            SaveConfigDebounced();
        }

        private void SaveAndReopacity()
        {
            if (_scoreboardReference != null) _scoreboardReference.UpdateOpacity(_config);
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

                _backdrop = ScorebugTheme.MakeBackdrop();
                _backdrop.RegisterCallback<UITK.PointerUpEvent>(_ =>
                {
                    // Click outside to close, except while previewing on the Tests tab. There the
                    // backdrop is transparent and the scorebug is the thing being watched, so a
                    // click aimed at the ice or at an animation must not throw the panel away
                    // along with the tab and scroll position. The click is still swallowed either
                    // way; Esc and the footer CLOSE remain the ways out.
                    if (_activeTab != ScoreboardTab.Tests) HideUI();
                });

                // MakePanelRoot registers the inside-click StopPropagation itself, so a click on a
                // row cannot reach the backdrop's close handler.
                _panel = ScorebugTheme.MakePanelRoot();

                // "SCOREBUG" has no space, so the split is explicit and the accent half has no
                // leading space: the two labels sit flush and read as one word.
                _panel.Add(ScorebugTheme.MakeHeader("SCORE", "BUG",
                    "Broadcast scoreboard" + ScorebugTheme.SubtitleSeparator + "SCOREBUG button in the pause menu"
                    + ScorebugTheme.SubtitleSeparator + "Esc to close",
                    MakeSearchAside()));

                var tabStrip = ScorebugTheme.MakeTabStrip();
                _tabGeneral = ScorebugTheme.MakeTab("General", _activeTab == ScoreboardTab.General, () => SwitchToTab(ScoreboardTab.General));
                _tabPresets = ScorebugTheme.MakeTab("Presets", _activeTab == ScoreboardTab.Presets, () => SwitchToTab(ScoreboardTab.Presets));
                _tabAdvanced = ScorebugTheme.MakeTab("Advanced", _activeTab == ScoreboardTab.Advanced, () => SwitchToTab(ScoreboardTab.Advanced));
                _tabTests = ScorebugTheme.MakeTab("Tests", _activeTab == ScoreboardTab.Tests, () => SwitchToTab(ScoreboardTab.Tests));
                ScorebugTheme.AddTabHover(_tabGeneral, () => _activeTab == ScoreboardTab.General);
                ScorebugTheme.AddTabHover(_tabPresets, () => _activeTab == ScoreboardTab.Presets);
                ScorebugTheme.AddTabHover(_tabAdvanced, () => _activeTab == ScoreboardTab.Advanced);
                ScorebugTheme.AddTabHover(_tabTests, () => _activeTab == ScoreboardTab.Tests);
                // Every tab carries a right margin for spacing; the last one must not, or TESTS
                // sits short of the right edge while GENERAL hugs the left.
                _tabTests.style.marginRight = 0;
                tabStrip.Add(_tabGeneral);
                tabStrip.Add(_tabPresets);
                tabStrip.Add(_tabAdvanced);
                tabStrip.Add(_tabTests);
                _panel.Add(tabStrip);

                _scrollView = new UITK.ScrollView();
                ScorebugTheme.StyleScrollView(_scrollView);
                _panel.Add(_scrollView);

                _generalContent = new UITK.VisualElement();
                _presetsContent = new UITK.VisualElement();
                _advancedContent = new UITK.VisualElement();
                _testsContent = new UITK.VisualElement();
                _scrollView.Add(_generalContent);
                _scrollView.Add(_presetsContent);
                _scrollView.Add(_advancedContent);
                _scrollView.Add(_testsContent);

                // Footer: COFFEE alone on the left, then the closing actions on the right. Every
                // footer button is neutral, including CLOSE; the two-click RESET is the only one
                // that ever changes colour, and only while armed.
                var footer = ScorebugTheme.MakeFooter();

                var donate = new UITK.Button(() => Application.OpenURL("https://buymeacoffee.com/amikiir")) { text = "Coffee?" };
                ScorebugTheme.StyleFooterButton(donate);
                donate.style.marginLeft = 0;
                ScorebugTheme.AddButtonFlash(donate);
                footer.Add(donate);
                footer.Add(ScorebugTheme.MakeSpacer());

                var export = new UITK.Button(ShowExportPackDialog) { text = "Export pack" };
                ScorebugTheme.StyleFooterButton(export);
                ScorebugTheme.AddButtonFlash(export);
                footer.Add(export);

                _resetBtn = new UITK.Button(OnResetClicked) { text = "Reset to defaults" };
                ScorebugTheme.StyleFooterButton(_resetBtn);
                _resetBtn.style.paddingLeft = 14;
                _resetBtn.style.paddingRight = 14;
                ScorebugTheme.SetArmedLook(_resetBtn, false);
                footer.Add(_resetBtn);

                var close = new UITK.Button(HideUI) { text = "Close" };
                ScorebugTheme.StyleFooterButton(close);
                ScorebugTheme.AddButtonFlash(close);
                footer.Add(close);

                _panel.Add(footer);

                // Backdrop first so the panel paints on top of it; the panel is its child, so the
                // two displays are flipped together.
                root.Add(_backdrop);
                _backdrop.Add(_panel);
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to create UI: " + e);
            }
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
            if (_panel == null) return;
            ScorebugTheme.CloseAllPickers();

            if (_generalContent != null) _generalContent.Clear();
            if (_presetsContent != null) _presetsContent.Clear();
            if (_advancedContent != null) _advancedContent.Clear();
            if (_testsContent != null) _testsContent.Clear();

            SwitchToTab(_activeTab);
        }

        // Builds one tab's rows if they are not already there. An empty container IS the "not
        // built yet" signal: every builder adds at least one section, so a built tab always has
        // children and this cannot rebuild one twice.
        private void EnsureTabBuilt(ScoreboardTab tab)
        {
            switch (tab)
            {
                case ScoreboardTab.General:
                    if (_generalContent != null && _generalContent.childCount == 0) BuildGeneralTab(_generalContent);
                    break;
                case ScoreboardTab.Presets:
                    if (_presetsContent != null && _presetsContent.childCount == 0) BuildPresetsTab(_presetsContent);
                    break;
                case ScoreboardTab.Advanced:
                    if (_advancedContent != null && _advancedContent.childCount == 0) BuildAdvancedTab(_advancedContent);
                    break;
                case ScoreboardTab.Tests:
                    if (_testsContent != null && _testsContent.childCount == 0) BuildTestsTab(_testsContent);
                    break;
            }
        }

        private void SwitchToTab(ScoreboardTab tab)
        {
            DisarmReset();                     // leaving the tab cancels a pending reset confirm
            ScorebugTheme.CloseAllPickers();   // the rows a list was anchored to may be hidden
            _activeTab = tab;
            UpdateTabStyles();
            EnsureTabBuilt(tab);

            if (_generalContent != null) _generalContent.style.display = tab == ScoreboardTab.General ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            if (_presetsContent != null) _presetsContent.style.display = tab == ScoreboardTab.Presets ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            if (_advancedContent != null) _advancedContent.style.display = tab == ScoreboardTab.Advanced ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;
            if (_testsContent != null) _testsContent.style.display = tab == ScoreboardTab.Tests ? UITK.DisplayStyle.Flex : UITK.DisplayStyle.None;

            // The scorebug sits above the panel and stays on screen, and the Tests tab exists to
            // watch it fire. The design system's 55% backdrop would have a broadcaster judging
            // goal animations and team colours through a black wash, so it is cleared there.
            //
            // Picking has to go with the colour. The wash was the only thing saying the screen was
            // modal, so a transparent backdrop that still hit-tests is an invisible full-screen
            // click-catcher: clicking the ice to watch the animation you just fired would close
            // the panel. UITK still routes clicks to descendants of an Ignore element, so the
            // panel and its tiles keep working, leaving Esc and CLOSE as the ways out.
            // Only the colour moves. Picking deliberately stays on: the backdrop must keep
            // swallowing clicks, or the game's own pause and main menu buttons would be live
            // behind a transparent panel backdrop. The accidental-close problem is solved in the
            // backdrop's click handler instead, which does not close while this tab is up.
            if (_backdrop != null)
                _backdrop.style.backgroundColor = tab == ScoreboardTab.Tests ? Color.clear : ScorebugTheme.Backdrop;

            ApplySearchFilter();
        }

        private void UpdateTabStyles()
        {
            ScorebugTheme.SetTabVisual(_tabGeneral, _activeTab == ScoreboardTab.General);
            ScorebugTheme.SetTabVisual(_tabPresets, _activeTab == ScoreboardTab.Presets);
            ScorebugTheme.SetTabVisual(_tabAdvanced, _activeTab == ScoreboardTab.Advanced);
            ScorebugTheme.SetTabVisual(_tabTests, _activeTab == ScoreboardTab.Tests);
        }

        // ========== RESET ==========

        // Two-click: the first press arms the button and it disarms itself after a few seconds,
        // so a misaimed click next to CLOSE cannot wipe the config.
        private void OnResetClicked()
        {
            if (!_resetArmed)
            {
                _resetArmed = true;
                _resetBtn.text = "CONFIRM RESET";
                ScorebugTheme.SetArmedLook(_resetBtn, true);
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
                _resetBtn.text = "RESET TO DEFAULTS";
                ScorebugTheme.SetArmedLook(_resetBtn, false);
            }
        }

        private void ResetToDefaults()
        {
            FlushDebounced();
            _config = new ScoreboardConfig();
            ScoreboardConfig.Migrate(_config);
            SaveScoreboardConfig(_config);
            if (_scoreboardReference != null) _scoreboardReference.RefreshScoreboardUI();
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
                var uiManager = MonoBehaviourSingleton<UIManager>.Instance;
                if (uiManager != null && uiManager.RootVisualElement != null)
                    return uiManager.RootVisualElement;

                var doc = UnityEngine.Object.FindFirstObjectByType<UITK.UIDocument>(FindObjectsInactive.Include);
                if (doc != null) return doc.rootVisualElement;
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
                if (_isUIVisible)
                {
                    if (!RestorePlayerInput()) RestoreCursor();
                    _savedCursorState = false;
                }
                TearDownUI();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] OnDestroy cleanup failed: " + e.Message);
            }
        }
    }
}
