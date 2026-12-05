// ScorebugInputView.cs - how the config panel asks the game for the mouse.
//
// The game no longer has a mouse-required flag a mod can set. Every frame its UIManager derives
// the whole input state (cursor shown, skater input blocked) from its registered views: a view
// that reports it captures input while visible is what frees the cursor and stops the player from
// skating. This is that view for the config panel. It owns no visuals - the panel builds and shows
// its own elements - it only tells the game "a menu is open" for as long as the panel is.
//
// Registering a real view also puts the panel in the game's Esc chain (HandleCancel), so Esc
// closes the panel instead of reaching the pause menu underneath it.

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public class ScorebugInputView : UIView
    {
        private const string MarkerName = "ScorebugInputView";

        private ScoreboardUIManager _owner;
        private bool _registered;

        public void SetOwner(ScoreboardUIManager owner)
        {
            _owner = owner;
        }

        /// <summary>True once the game has attached this view, i.e. it is feeding the input state.</summary>
        public bool IsDrivingInput => _registered && IsInitialized;

        public override void Awake()
        {
            base.Awake();
            InputCapture = UIInputCapture.WhileVisible;
            AlwaysVisible = false;
        }

        private void Start()
        {
            try
            {
                UIManager.RegisterView(this);
                _registered = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Could not register the config panel with the game's UI: " + e.Message);
            }
        }

        public override void OnDestroy()
        {
            try
            {
                if (_registered) UIManager.UnregisterView(this);
            }
            catch { }
            _registered = false;
            base.OnDestroy();
        }

        protected override bool ShouldBeVisible => _owner != null && _owner.IsOpen;

        // Typing a team name must not skate, open chat or fire a quick chat.
        public override bool BlocksGameInput => IsVisible;

        // The game expects every view to map to an element under its UI root. Ours is an empty,
        // unpickable marker; the game toggles its display, which shows nothing either way.
        protected override VisualElement ResolveView(VisualElement root)
        {
            var marker = root.Q<VisualElement>(MarkerName);
            if (marker == null)
            {
                marker = new VisualElement { name = MarkerName };
                marker.pickingMode = PickingMode.Ignore;
                marker.style.position = Position.Absolute;
                marker.style.width = 0;
                marker.style.height = 0;
                root.Add(marker);
            }
            return marker;
        }

        // Esc: the game offers it to its views before falling through to the pause menu.
        protected override bool HandleCancel()
        {
            try
            {
                return _owner != null && _owner.HandleEscape();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Esc handling failed: " + e.Message);
                return false;
            }
        }
    }
}
