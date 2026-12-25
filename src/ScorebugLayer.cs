// Draws the scorebug over the chat and/or the minimap, for ABOVE THE CHAT and ABOVE THE MINIMAP.
//
// UI Toolkit paints a panel's elements in tree order, so what the bug covers is decided by where
// it sits in the tree. It normally goes in as the root's first child, under everything. The
// game's own views are not beside it there: they are all inside one element of the root's, in
// this order (B1692):
//
//   Usernames, Chat, Votes, GameState, HUD, Pointer, Minimap, MainMenu, ... Scoreboard, PropWheel,
//   SceneDim, PauseMenu, ... Settings, Mods, Friends ...
//
// and the popups, the tooltip and other mods' windows come after that element. So to cover the
// chat and nothing else the bug has to go in among the game's views, straight after the chat.
//
// The minimap comes late in that list, and following it there would also put the bug over the
// vote prompt and the HUD. The minimap is moved instead, to straight behind the bug, which is
// also the only order in which the bug covers the minimap and the chat still covers the bug. It
// goes back where it was when the setting is turned off.
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    internal sealed class ScorebugLayer
    {
        // Holds the bug among the game's views. A screen-sized box rather than the bug itself,
        // because the bug is positioned in percents of its parent: this keeps X and Y meaning
        // the same place on screen whether or not the element the views are in fills it.
        private VisualElement _layer;
        private VisualElement _root;
        private VisualElement _views;

        // The minimap, while it is out of its own place, and the view it belongs after.
        private VisualElement _movedMap;
        private VisualElement _mapBelongsAfter;

        /// <summary>
        /// Puts the bug over the chat, the minimap or both. False when the game's layout has no
        /// such place (its views are not up yet, or a game update moved them); the bug is then
        /// not touched and the caller puts it where it normally goes.
        /// </summary>
        public bool Place(VisualElement bug, VisualElement root, bool overChat, bool overMinimap)
        {
            if (bug == null || root == null || (!overChat && !overMinimap)) return false;

            VisualElement chat = ViewOf<UIChat>();
            VisualElement map = ViewOf<UIMinimap>();
            if (chat == null || map == null) return false;

            // The element all the views are in, found by what it holds rather than by its name.
            VisualElement views = chat.FindCommonAncestor(map);
            if (views == null || !root.Contains(views)) return false;
            chat = ChildHolding(views, chat);
            map = ChildHolding(views, map);
            if (chat == null || map == null || chat == map) return false;

            if (!IsPlaced(views, chat, map, overChat, overMinimap))
            {
                Release();
                if (_layer == null) _layer = MakeLayer();

                int at = views.hierarchy.IndexOf(chat);
                views.hierarchy.Insert(overChat ? at + 1 : at, _layer);
                if (overMinimap && views.hierarchy.IndexOf(map) > views.hierarchy.IndexOf(_layer))
                {
                    _mapBelongsAfter = views.hierarchy.ElementAt(views.hierarchy.IndexOf(map) - 1);
                    _movedMap = map;
                    map.PlaceBehind(_layer);
                }

                _views = views;
                _root = root;
                _views.RegisterCallback<GeometryChangedEvent>(OnGeometry);
                _root.RegisterCallback<GeometryChangedEvent>(OnGeometry);
                FitToScreen();
            }

            if (bug.parent != _layer) _layer.Add(bug);
            return true;
        }

        /// <summary>Takes the layer out, and anything still in it, and puts the minimap back.</summary>
        public void Release()
        {
            if (_views != null) _views.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            if (_root != null) _root.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            _views = null;
            _root = null;

            if (_layer != null)
            {
                _layer.RemoveFromHierarchy();
                _layer.Clear();
            }

            // Only while the two are still side by side. After a UI reload they are both in a
            // tree nobody draws, and the new one has a minimap of its own in the right place.
            if (_movedMap != null && _mapBelongsAfter != null && _movedMap.parent != null
                && _movedMap.parent == _mapBelongsAfter.parent)
            {
                _movedMap.PlaceInFront(_mapBelongsAfter);
            }
            _movedMap = null;
            _mapBelongsAfter = null;
        }

        // Whether it is all where it should be already. A rebuild happens on every colour change,
        // and there is no reason for one to shuffle the game's views.
        private bool IsPlaced(VisualElement views, VisualElement chat, VisualElement map,
            bool overChat, bool overMinimap)
        {
            if (_layer == null || _layer.parent != views || _views != views) return false;

            int layer = views.hierarchy.IndexOf(_layer);
            return views.hierarchy.IndexOf(chat) < layer == overChat
                && views.hierarchy.IndexOf(map) < layer == overMinimap;
        }

        private static VisualElement MakeLayer()
        {
            var layer = new VisualElement();
            layer.name = "scorebugLayer";
            layer.pickingMode = PickingMode.Ignore; // it covers the screen; clicks go through it
            layer.style.position = Position.Absolute;
            layer.style.left = 0f;
            layer.style.top = 0f;
            layer.style.width = Length.Percent(100f);
            layer.style.height = Length.Percent(100f);
            return layer;
        }

        private void OnGeometry(GeometryChangedEvent evt)
        {
            FitToScreen();
        }

        private void FitToScreen()
        {
            if (_layer == null || _root == null || _views == null) return;

            // Not laid out yet reads as NaN, and every comparison with NaN is false.
            Rect screen = _root.layout;
            if (!(screen.width > 0f) || !(screen.height > 0f)) return;

            Rect here = _root.ChangeCoordinatesTo(_views, new Rect(0f, 0f, screen.width, screen.height));
            if (float.IsNaN(here.x) || float.IsNaN(here.y) || !(here.width > 0f) || !(here.height > 0f)) return;

            _layer.style.left = here.x;
            _layer.style.top = here.y;
            _layer.style.width = here.width;
            _layer.style.height = here.height;
        }

        private static VisualElement ViewOf<T>() where T : UIView
        {
            var view = GameAccess.View<T>();
            return view != null ? view.View : null;
        }

        // The child of parent that element is, or is somewhere inside.
        private static VisualElement ChildHolding(VisualElement parent, VisualElement element)
        {
            while (element != null && element.hierarchy.parent != parent) element = element.hierarchy.parent;
            return element;
        }
    }
}
