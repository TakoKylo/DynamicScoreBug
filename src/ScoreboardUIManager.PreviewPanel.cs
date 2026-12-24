// ScoreboardUIManager.PreviewPanel.cs - the PREVIEW window: the scorebug as it will look on
// screen, drawn beside the config panel.
//
// The panel is opened from the main menu and from the pause screen. In the menu there is no
// scorebug at all - no game to report on - and in the pause screen it is behind the window being
// adjusted, so every slider was being set blind. This window gives it somewhere to be seen.
//
// It does not draw a scorebug. It borrows the one there is: for as long as this window is open the
// real scorebug lives in the stage inside the plate, and it goes back to the screen when the
// window closes. The first version built a second bug here from the same style and the same
// config, which was a faithful picture of the layout and nothing more - the popups, the cards and
// the goal and win animations belong to CustomBroadcastScoreboard and run off its own fields and
// its own tweens, so the TESTS buttons fired into a still picture. Borrowing costs no fidelity,
// makes every test play where it can be watched, and leaves no second drawing to keep in step.
//
// The plate carries a scaled stage the size of the game's real UI panel, and the bug is positioned
// inside that stage by the ScorebugAnchorLayout.Apply it goes through anyway. So the edge
// margin, the anchor percentages and SCALE all resolve against a stage with the screen's own
// proportions and come out exactly where they will come out in game, only smaller. Working in
// percentages of the plate instead would have been close but not true, and "close" is no use for a
// window whose whole job is to be checked against.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;
using PUI = global::UI;

namespace CustomScoreboard.UI
{
    public partial class ScoreboardUIManager
    {
        private UITK.VisualElement _previewSlot;
        private global::UITransitionPlayer _previewTransitionPlayer;

        /// <summary>
        /// The box the real scorebug is moved into while this window is open. The game panel's own
        /// size, scaled down to the plate, so the bug's positioning arithmetic is unchanged.
        /// </summary>
        private UITK.VisualElement _previewStage;

        /// <summary>The line under the plate: which style, how big, where.</summary>
        private UITK.Label _previewCaption;

        /// <summary>
        /// The plate, and the magnifier inside it. The plate is the screen; the magnifier is a box
        /// the plate's own size holding the stage, scaled about the pointer while it is over the
        /// plate. Zooming this rather than the stage keeps the fit untouched - the stage
        /// still carries the shrink that maps panel pixels onto plate pixels, and the magnifier
        /// multiplies it - so there is one place to change and no arithmetic to keep in step.
        /// </summary>
        private UITK.VisualElement _previewPlate;
        private UITK.VisualElement _previewZoom;

        /// <summary>
        /// How far the magnifier goes: enough to put the scorebug back at its true pixel size, so
        /// hovering answers "how big is this really" and not just "a bit bigger". Worked out from
        /// the plate's measured width in FitPreviewPlate, because that is what the shrink is.
        /// </summary>
        private float _previewZoomFactor = 1f;
        private bool _previewHovered;

        /// <summary>
        /// Set when the user closes the preview with its own X. Without it the window would slide
        /// straight back out on the next slider tick, which is a window that cannot be dismissed.
        /// Cleared when the panel is next opened, so closing it is for this sitting only.
        /// </summary>
        private bool _previewDismissed;

        /// <summary>
        /// Set while the export window has the slot. Both sit in the one place beside the panel -
        /// there is no room for a second slot on a 16:9 display - so the preview stands aside and
        /// is put back when the export window goes.
        /// </summary>
        private bool _previewWaitingForSlot;

        /// <summary>
        /// The preview takes the whole slot beside the panel - the same box the export window
        /// uses - and the plate fills the width of it. A plate the size of a postage stamp is a
        /// plate you cannot check a 300-pixel scorebug against, which is the one thing this window
        /// is for.
        /// </summary>
        private const float PreviewWidth = WindowWidth;
        private const float PreviewHeight = WindowHeight;

        /// <summary>The panel size assumed before the real one can be read. 16:9, the common case.</summary>
        private static readonly Vector2 FallbackPanelSize = new Vector2(1920f, 1080f);

        private bool IsPreviewOpen { get { return _previewSlot != null; } }

        // ========== OPEN / CLOSE ==========

        /// <summary>
        /// Redraws the preview if it is up. Called from every save helper, so it follows whatever
        /// was just changed without each row having to ask.
        ///
        /// It never opens the window. Opening it is the PREVIEW button's job and nothing else's:
        /// a window that came out by itself on every slider tick is a window that takes half the
        /// screen away from someone who only wanted to change a colour, and the X on it meant
        /// nothing because the next tick brought it straight back.
        /// </summary>
        private void RefreshPreview()
        {
            if (_layer == null || !_isUIVisible) return;
            if (!IsPreviewOpen) return;
            DrawPreview();
        }

        /// <summary>The PREVIEW button in the window's footer: out if it is away, away if it is out.</summary>
        private void TogglePreview()
        {
            if (IsPreviewOpen) { DismissPreview(); return; }

            _previewDismissed = false;

            // The export window has the one slot beside the panel. Ask for it and stand in line:
            // CloseExportDialog puts the preview out when it goes.
            if (IsExportDialogOpen) { _previewWaitingForSlot = true; SyncPreviewButton(); return; }

            ShowPreview();
        }

        /// <summary>
        /// The footer button's label, kept in step with what is actually on screen. The preview can
        /// be taken away by its own X, by Escape, by the export window wanting the slot and by the
        /// panel closing, so the button cannot set its own text when it is clicked and be right.
        /// </summary>
        private void SyncPreviewButton()
        {
            if (_previewBtn == null) return;
            GameUI.SetText(_previewBtn, IsPreviewOpen ? "HIDE PREVIEW"
                : _previewWaitingForSlot ? "PREVIEW (AFTER EXPORT)" : "PREVIEW");
            GameUI.SetPrimary(_previewBtn, IsPreviewOpen);
        }

        private void ShowPreview()
        {
            try
            {
                if (_layer == null) return;
                ClosePreviewAtOnce();

                var slot = new UITK.VisualElement { name = "Scorebug_PreviewSlot", pickingMode = UITK.PickingMode.Ignore };
                slot.style.position = UITK.Position.Absolute;
                slot.style.left = WindowLeft + WindowWidth + SlotGap;
                slot.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
                slot.style.translate = new UITK.Translate(new UITK.Length(0), new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
                slot.style.width = PreviewWidth;
                slot.style.height = PreviewHeight;

                var window = new PUI.Window { name = "Scorebug_Preview" };
                window.Title = "PREVIEW";
                window.Closable = true;
                window.CloseClicked += DismissPreview;
                window.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                window.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
                slot.Add(window);

                // Named Content so the theme pads it like a window body. flexGrow said out loud
                // rather than left to the theme: the tests below the plate need the rest of the
                // window to scroll in, and a body sized to its children instead would push them
                // past the bottom edge, where the window clips them - visible-but-unclickable,
                // which reads as buttons that do nothing.
                var content = new UITK.VisualElement { name = "Content" };
                content.style.flexDirection = UITK.FlexDirection.Column;
                content.style.flexGrow = 1;
                content.style.flexShrink = 1;
                content.style.minHeight = 0;
                window.Add(content);

                var note = GameUI.Note(
                    "Your real scorebug, moved in here while this window is open, on a plate the "
                    + "shape of your screen. Updates as you drag, and the TESTS below play on it. "
                    + "Point at the plate to magnify under the cursor.");
                note.style.marginTop = 0;
                content.Add(note);

                content.Add(BuildPreviewPlate());

                _previewCaption = GameUI.Note("");
                content.Add(_previewCaption);

                // The room under the plate goes to the tests, which is what it is for: the popups
                // and animations are the half of the scorebug a still preview cannot show, and
                // firing one meant leaving this window to find the foot of the ADVANCED tab. The
                // real scorebug is what answers - these draw nothing in here - so the preview and
                // the bug behind the panel are both in view when one goes off.
                var tests = new UITK.ScrollView(UITK.ScrollViewMode.Vertical)
                {
                    verticalScrollerVisibility = UITK.ScrollerVisibility.Auto,
                    horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden
                };
                tests.style.flexGrow = 1;
                tests.style.minHeight = 0;
                content.Add(tests);
                BuildTestsTab(tests.contentContainer);

                _layer.Add(slot);
                _previewSlot = slot;

                DrawPreview();
                SyncPreviewButton();

                // Out from behind the panel, through the game's own transition - the same slide the
                // export window and the game's match-details window use.
                _previewTransitionPlayer = new global::UITransitionPlayer(window);
                _previewTransitionPlayer.Show(new global::SlideFadeTransition(SlotHiddenOffset));
            }
            catch (Exception e)
            {
                Debug.LogError("[Scoreboard] Failed to show preview: " + e);
                ClosePreviewAtOnce();
            }
        }

        /// <summary>The X on the preview: closed, and left closed for the rest of this sitting.</summary>
        private void DismissPreview()
        {
            _previewDismissed = true;
            _previewWaitingForSlot = false;
            ClosePreview();
        }

        /// <summary>Slides the preview back behind the panel and takes it away.</summary>
        private void ClosePreview()
        {
            if (_previewSlot == null) return;

            UITK.VisualElement slot = _previewSlot;
            var player = _previewTransitionPlayer;

            _previewSlot = null;
            _previewTransitionPlayer = null;
            ReleasePreviewScorebug();
            _previewStage = null;
            _previewCaption = null;
            _previewPlate = null;
            _previewZoom = null;
            _previewHovered = false;

            if (player == null)
            {
                slot.RemoveFromHierarchy();
                // The footer button still says HIDE PREVIEW until it is told otherwise, and the
                // window has just gone either way - so it is re-labelled on this path too.
                SyncPreviewButton();
                return;
            }

            player.Hide(new global::SlideFadeTransition(SlotHiddenOffset), () =>
            {
                player.Kill();
                slot.RemoveFromHierarchy();
            });

            SyncPreviewButton();
        }

        /// <summary>
        /// Takes the preview away with no slide, for when the panel itself is closing: there is
        /// nothing left to slide out of, and a transition still running against a detached window
        /// would outlive the panel it belonged to.
        /// </summary>
        private void ClosePreviewAtOnce()
        {
            if (_previewTransitionPlayer != null)
            {
                _previewTransitionPlayer.HideAtOnce();
                _previewTransitionPlayer.Kill();
                _previewTransitionPlayer = null;
            }
            if (_previewSlot != null)
            {
                _previewSlot.RemoveFromHierarchy();
                _previewSlot = null;
            }
            ReleasePreviewScorebug();
            _previewStage = null;
            _previewCaption = null;
            _previewPlate = null;
            _previewZoom = null;
            _previewHovered = false;
            SyncPreviewButton();
        }

        /// <summary>
        /// Called when the export window gives the slot back. Only reopens a preview that was
        /// actually pushed aside, so pressing EXPORT and then CANCEL without touching a setting
        /// does not conjure one.
        /// </summary>
        private void RestorePreviewAfterExport()
        {
            if (!_previewWaitingForSlot) return;
            _previewWaitingForSlot = false;
            // ShowPreview, not RefreshPreview: this is the one place other than the button that is
            // allowed to open the window, because it is putting back one that was already open.
            if (!_previewDismissed && _layer != null && _isUIVisible) ShowPreview();
            else SyncPreviewButton();
        }

        // ========== THE PLATE ==========

        /// <summary>
        /// The screen stand-in: a dark plate the shape of the player's own panel, with a stage
        /// inside it the panel's real size, scaled down to fit. Anything placed on the stage in
        /// scorebug coordinates therefore lands where it will land in game.
        /// </summary>
        private UITK.VisualElement BuildPreviewPlate()
        {
            var plate = new UITK.VisualElement { name = "PreviewPlate" };
            plate.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            plate.style.flexShrink = 0;
            plate.style.marginTop = 4;
            plate.style.marginBottom = 8;
            // Nothing that overhangs the screen is drawn outside it in game either, so the plate
            // clips: a bug pushed to an edge at a big SCALE should look cut off here too.
            plate.style.overflow = UITK.Overflow.Hidden;
            plate.style.backgroundColor = new Color(0.08f, 0.10f, 0.13f, 1f);
            // The one element in the preview that answers the pointer: everything inside it is
            // Ignore, so the hover lands on the plate wherever on the plate it lands.
            plate.pickingMode = UITK.PickingMode.Position;
            plate.RegisterCallback<UITK.PointerEnterEvent>(evt =>
            {
                AimPreviewZoomAt(evt.localPosition);
                SetPreviewZoomed(true);
            });
            plate.RegisterCallback<UITK.PointerMoveEvent>(evt =>
            {
                if (_previewHovered) AimPreviewZoomAt(evt.localPosition);
            });
            plate.RegisterCallback<UITK.PointerLeaveEvent>(_ => SetPreviewZoomed(false));

            // A centre line and a horizon, so a bug placed off-centre reads as off-centre rather
            // than as floating in an empty box. Both in percentages, so neither has to be
            // rewritten when the plate is measured.
            plate.Add(PlateGuide(true));
            plate.Add(PlateGuide(false));

            // The magnifier. Fills the plate, holds the stage, and is the thing that scales on
            // hover; its origin follows the pointer, so whatever is under the cursor stays under the
            // cursor and the screen around it expands past the plate's clip - a loupe, not a zoom button.
            var zoom = new UITK.VisualElement { name = "PreviewZoom" };
            zoom.style.position = UITK.Position.Absolute;
            zoom.style.left = 0;
            zoom.style.top = 0;
            zoom.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            zoom.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
            zoom.pickingMode = UITK.PickingMode.Ignore;
            // Eased by UI Toolkit rather than by a tween: it is one property on one element, and a
            // DOTween sequence on a window that can be closed mid-slide is a tween to kill later.
            zoom.style.transitionProperty = new UITK.StyleList<UITK.StylePropertyName>(
                new List<UITK.StylePropertyName> { new UITK.StylePropertyName("scale") });
            zoom.style.transitionDuration = new UITK.StyleList<UITK.TimeValue>(
                new List<UITK.TimeValue> { new UITK.TimeValue(150, UITK.TimeUnit.Millisecond) });
            zoom.style.transitionTimingFunction = new UITK.StyleList<UITK.EasingFunction>(
                new List<UITK.EasingFunction> { new UITK.EasingFunction(UITK.EasingMode.EaseOutCubic) });
            plate.Add(zoom);

            var stage = new UITK.VisualElement { name = "PreviewStage" };
            stage.style.position = UITK.Position.Absolute;
            stage.style.left = 0;
            stage.style.top = 0;
            // Top-left origin, so the shrink pulls the whole stage into the plate's corner rather
            // than about its middle, and stage coordinates map straight onto plate coordinates.
            stage.style.transformOrigin = new UITK.TransformOrigin(
                new UITK.Length(0), new UITK.Length(0));
            stage.pickingMode = UITK.PickingMode.Ignore;
            zoom.Add(stage);

            // The plate is as wide as the window gives it, which is not known until it has been
            // laid out: its height and the stage's scale are both read off that width rather than
            // off a constant, so the plate is the screen's shape at whatever size there is room
            // for and the preview grows with the window instead of being pinned to one number.
            plate.RegisterCallback<UITK.GeometryChangedEvent>(evt => FitPreviewPlate(plate, stage));
            FitPreviewPlate(plate, stage);

            _previewPlate = plate;
            _previewZoom = zoom;
            _previewStage = stage;
            _previewHovered = false;
            return plate;
        }

        /// <summary>
        /// Sizes the plate to the screen's shape at whatever width it has been given, and scales
        /// the stage inside it to match.
        ///
        /// Re-entrant on purpose: writing the height is itself a geometry change, so this is
        /// called again by its own callback and has to settle. It settles because the second pass
        /// writes the same numbers and the half-pixel guards then skip both writes.
        /// </summary>
        private void FitPreviewPlate(UITK.VisualElement plate, UITK.VisualElement stage)
        {
            if (plate == null || stage == null) return;

            float width = plate.resolvedStyle.width;
            if (float.IsNaN(width) || width <= 1f) return;

            Vector2 panel = PanelSize();
            if (panel.x <= 0f || panel.y <= 0f) return;

            float height = Mathf.Round(width * panel.y / panel.x);
            if (Mathf.Abs(plate.resolvedStyle.height - height) > 0.5f)
                plate.style.height = height;

            // The stage is the panel's own size, shrunk into the plate. Laid out at full size and
            // then scaled rather than laid out small, so ScorebugAnchorLayout resolves against the
            // real screen dimensions and the bug lands on the same share of the plate that it will
            // land on of the screen.
            if (Mathf.Abs(stage.resolvedStyle.width - panel.x) > 0.5f) stage.style.width = panel.x;
            if (Mathf.Abs(stage.resolvedStyle.height - panel.y) > 0.5f) stage.style.height = panel.y;

            stage.style.scale = new UITK.StyleScale(new UITK.Scale(
                new Vector2(width / panel.x, height / panel.y)));

            // The shrink is panel.x / width, so undoing it is the magnification that puts the bug
            // back at its true size. Capped, because a very narrow plate would want a factor that
            // leaves nothing on screen but one team's crest.
            _previewZoomFactor = Mathf.Clamp(panel.x / width, 1.2f, 3.25f);
            if (_previewHovered) ApplyPreviewZoom();
        }

        /// <summary>
        /// Hover magnifies. The plate has to be small enough to sit beside the panel, which makes
        /// a 300-pixel scorebug about 115 pixels of it - enough to judge where the bug sits, not
        /// enough to judge a 1-pixel border or whether two shades of blue differ. So pointing at
        /// the plate blows it up to life size under the pointer, and moving off puts it back.
        /// </summary>
        private void SetPreviewZoomed(bool zoomed)
        {
            if (_previewZoom == null) return;
            if (_previewHovered == zoomed) return;
            _previewHovered = zoomed;
            ApplyPreviewZoom();
        }

        private void ApplyPreviewZoom()
        {
            if (_previewZoom == null) return;
            float z = _previewHovered ? Mathf.Max(1f, _previewZoomFactor) : 1f;
            _previewZoom.style.scale = new UITK.StyleScale(new UITK.Scale(new Vector2(z, z)));
        }

        /// <summary>
        /// Puts the magnifier's origin under the pointer, which is what makes it a loupe rather
        /// than a zoom button: scaling about a point leaves that point where it is, so whatever
        /// the cursor is on stays under the cursor and the rest of the plate spreads out around
        /// it. Move the cursor and the view tracks it. Aimed at the scorebug instead, the only
        /// part you could ever inspect was the scorebug, which is no use for checking that a card
        /// clears the edge of the screen or where the league strip sits.
        ///
        /// <paramref name="local"/> is the pointer in the plate's own coordinates - the plate is
        /// the event target, so that is what the event already carries - and the origin is given
        /// as a percentage because the magnifier box is exactly the plate's size.
        /// </summary>
        private void AimPreviewZoomAt(Vector3 local)
        {
            if (_previewZoom == null || _previewPlate == null) return;

            float w = _previewPlate.resolvedStyle.width;
            float h = _previewPlate.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 1f || h <= 1f) return;

            float fx = Mathf.Clamp01(local.x / w) * 100f;
            float fy = Mathf.Clamp01(local.y / h) * 100f;
            _previewZoom.style.transformOrigin = new UITK.TransformOrigin(
                new UITK.Length(fx, UITK.LengthUnit.Percent),
                new UITK.Length(fy, UITK.LengthUnit.Percent));
        }

        /// <summary>A faint centre line, down or across the plate.</summary>
        private static UITK.VisualElement PlateGuide(bool vertical)
        {
            var guide = new UITK.VisualElement();
            guide.style.position = UITK.Position.Absolute;
            guide.style.backgroundColor = new Color(1f, 1f, 1f, 0.07f);
            guide.pickingMode = UITK.PickingMode.Ignore;
            if (vertical)
            {
                guide.style.width = 1;
                guide.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
                guide.style.left = new UITK.Length(50, UITK.LengthUnit.Percent);
                guide.style.top = 0;
            }
            else
            {
                guide.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                guide.style.height = 1;
                guide.style.left = 0;
                guide.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            }
            return guide;
        }

        /// <summary>
        /// The game's UI panel, in the units ScorebugAnchorLayout works in. The same source the
        /// real positioning reads, so the preview is laid out against the player's own display
        /// rather than an assumed one - on an ultrawide the plate comes out wide and the bug sits
        /// the same share of the way across it as it will in game.
        /// </summary>
        private Vector2 PanelSize()
        {
            try
            {
                if (_layer != null && _layer.panel != null && _layer.panel.visualTree != null)
                {
                    Rect layout = _layer.panel.visualTree.layout;
                    if (!float.IsNaN(layout.width) && !float.IsNaN(layout.height)
                        && layout.width > 0f && layout.height > 0f)
                        return new Vector2(layout.width, layout.height);
                }
            }
            catch { }
            return FallbackPanelSize;
        }

        // ========== THE SCOREBUG ==========

        /// <summary>
        /// Brings the scorebug onto the plate, and updates the line under it.
        ///
        /// The preview does not draw a scorebug of its own. It borrows the real one: the scorebug
        /// moves into the stage for as long as this window is open, and goes back to the screen
        /// when it closes. The first version did build a second bug here, from the same style and
        /// the same metrics, and as a picture of the layout it was faithful - but a picture is all
        /// it was. The popups, the cards, the goal and win animations belong to
        /// CustomBroadcastScoreboard and run off its own fields and its own tweens, so every TESTS
        /// button fired into the real bug behind the window and the preview showed nothing. Moving
        /// the real one in costs no fidelity and gains all of that, and there is no second drawing
        /// to keep in step with the first.
        ///
        /// So this is not a redraw. The bug redraws itself through the paths it already has -
        /// RefreshScoreboardUI for a rebuild, UpdatePositionAndScale, HotswapLogos, UpdateOpacity -
        /// and every one of them lands in the stage, because CreateCustomScoreboard re-attaches
        /// through AttachScoreboardToHost. All that is left here is to make sure it is in the
        /// stage and to write the caption.
        /// </summary>
        private void DrawPreview()
        {
            if (_previewStage == null || _config == null) return;

            try
            {
                if (_scoreboardReference != null) _scoreboardReference.SetDisplayHost(_previewStage);

                var c = _config;
                ScorebugStyle style = ScorebugStyleRegistry.Resolve(c.styleId);
                UpdatePreviewCaption(style, ScorebugMetrics.For(style, c), c);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Preview draw failed: " + e.Message);
            }
        }

        /// <summary>
        /// Gives the scorebug back to the screen. Called from both ways out of the window, and
        /// from the panel's own teardown, because a bug left in a stage that has been removed from
        /// the hierarchy is a bug nobody can see and no setting can bring back.
        /// </summary>
        private void ReleasePreviewScorebug()
        {
            try
            {
                if (_scoreboardReference != null) _scoreboardReference.SetDisplayHost(null);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Scoreboard] Preview release failed: " + e.Message);
            }
        }

        private void UpdatePreviewCaption(ScorebugStyle style, ScorebugMetrics metrics, ScoreboardConfig c)
        {
            if (_previewCaption == null) return;

            // Said here rather than left as an empty plate: with the scorebug switched off on the
            // GENERAL tab there is nothing to move in, and a blank preview reads as a broken one.
            if (!c.enableCustomScoreboard)
            {
                _previewCaption.text = "CUSTOM SCOREBOARD is off on the GENERAL tab, so there is "
                    + "no scorebug to show. It would be " + style.DisplayName + ".";
                return;
            }

            string anchor = ScorebugAnchorLayout.PresetFor(c) ?? "custom";
            _previewCaption.text = string.Format(
                "{0} - {1} x {2} at {3}x, {4} ({5}% across, {6}% down)",
                style.DisplayName,
                Mathf.RoundToInt(metrics.Width),
                Mathf.RoundToInt(metrics.Height),
                c.scoreboardScale.ToString("0.##"),
                anchor,
                c.scoreboardX.ToString("0.#"),
                c.scoreboardY.ToString("0.#"));
        }
    }
}
