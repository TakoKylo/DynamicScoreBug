using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DG.Tweening;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        // ============================================
        // WHAT THE TWO BANNERS SHARE
        // ============================================

        private const string BannerShapeName = "bannerShape";

        /// <summary>
        /// Fills a goal or win banner with a team's colour. The banner covers the whole bug, so on
        /// a style whose bug is not a rectangle the fill is cut to the bug's own outline.
        /// </summary>
        private void PaintBanner(VisualElement overlay, Color fill)
        {
            var old = overlay.Q<VisualElement>(BannerShapeName);
            if (old != null) old.RemoveFromHierarchy();

            var corners = new List<Vector2>();
            bool shaped = Style.OutlineShape(Metrics, config, corners);
            overlay.style.backgroundColor = shaped ? Color.clear : fill;
            if (!shaped) return;

            overlay.Insert(0, new ScorebugPoly(corners, fill) { name = BannerShapeName });
        }

        /// <summary>
        /// Writes a banner: a team, and what it did. A long name brings the type down, or puts the
        /// two on a line each where the bug is tall enough for that to leave them a good deal
        /// bigger. On a style that stacks its banners the words go one under another, short ones
        /// sharing a line, in the biggest type the longest line has room for.
        /// </summary>
        private void SetBannerText(Label label, string team, string what)
        {
            string text = (team + " " + what).Trim();
            if (!Metrics.OverlayStacked)
            {
                string split = team + "\n" + what;
                float oneLine = BannerTypeSize(label, text, false);
                float twoLines = team.Length > 0 ? BannerTypeSize(label, split, true) : 0f;
                bool stack = twoLines > oneLine * 1.25f;
                label.style.fontSize = stack ? twoLines : oneLine;
                label.text = stack ? split : text;
                return;
            }

            string[] words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int longest = 4;
            foreach (string word in words) longest = Mathf.Max(longest, word.Length);

            var lines = new List<string>();
            foreach (string word in words)
            {
                int last = lines.Count - 1;
                if (last >= 0 && lines[last].Length + 1 + word.Length <= longest) lines[last] += " " + word;
                else lines.Add(word);
            }

            // Two thirds of an em a letter, and room left for the 1.3x pulse.
            float across = Metrics.OverlayTextLength / (longest * 0.66f * 1.3f);
            float down = Metrics.OverlayTextThickness * 0.5f / Mathf.Max(1, lines.Count);
            float size = Mathf.Min(across, down) * MemeText.Size(config);
            label.style.fontSize = Mathf.Clamp(Mathf.RoundToInt(size), 10, 64);
            label.text = string.Join("\n", lines);
        }

        /// <summary>
        /// The biggest type, up to the style's own size, that a banner's text fits across the bug
        /// in at the top of its 1.3x pulse, with a little to spare for ends that are round or
        /// slanted. Two lines have to fit down it as well; one line has always filled the bug.
        /// </summary>
        private float BannerTypeSize(Label label, string text, bool twoLines)
        {
            float size = Metrics.OverlayFontSize * MemeText.Size(config);
            float drawn = label.resolvedStyle.fontSize;
            Vector2 needs = label.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined,
                0f, VisualElement.MeasureMode.Undefined);
            if (!(needs.x > 0f) || !(needs.y > 0f) || !(drawn > 0f)) return size; // no font on it yet

            size = Mathf.Min(size, Metrics.OverlayTextLength * 0.95f / (needs.x / drawn * 1.3f));
            return twoLines ? Mathf.Min(size, Metrics.OverlayTextThickness * 0.9f / (needs.y / drawn)) : size;
        }

        /// <summary>
        /// Wipes a banner away left to right: narrower and further right by the same amount, so
        /// its right edge stays put. A banner cut to a shape is moved back by as much, or the
        /// shape would slide along with the edge instead of being uncovered by it.
        /// </summary>
        private static void WipeBannerOut(VisualElement overlay, float full, float left)
        {
            overlay.style.width = left;
            overlay.style.translate = new StyleTranslate(new Translate(
                new Length(full - left, LengthUnit.Pixel), new Length(0, LengthUnit.Pixel)));

            var shape = overlay.Q<VisualElement>(BannerShapeName);
            if (shape != null)
                shape.style.translate = new StyleTranslate(new Translate(
                    new Length(left - full, LengthUnit.Pixel), new Length(0, LengthUnit.Pixel)));
        }

        /// <summary>
        /// The crest behind a goal or win banner's text, washed in the team's colour. Taken off
        /// the screen when this team has no logo rather than skipped: the element is kept between
        /// banners, so leaving it alone would show the other team's crest behind this one's goal.
        /// </summary>
        private void DrawBannerCrest(VisualElement overlay, PlayerTeam team, Color fill)
        {
            VisualElement crest = overlay.Q<VisualElement>("animationLogoBackground");
            Texture2D logo = config.showAnimationLogo ? GetTeamLogoTexture(team) : null;
            Color tint = fill;
            tint.a = config.animationLogoOpacity;

            // A banner cut to a shape draws the crest itself, so the crest is cut to it as well.
            var shape = overlay.Q<VisualElement>(BannerShapeName) as ScorebugPoly;
            if (shape != null)
                shape.SetPicture(logo, new Vector2(config.animationLogoWidth, config.animationLogoHeight), tint);

            if (logo == null || shape != null)
            {
                if (crest != null) crest.style.display = DisplayStyle.None;
                return;
            }

            if (crest == null)
            {
                crest = new VisualElement();
                crest.name = "animationLogoBackground";
                crest.style.position = Position.Absolute;
                crest.style.alignItems = Align.Center;
                crest.style.justifyContent = Justify.Center;
                overlay.Insert(0, crest);
            }

            crest.style.width = config.animationLogoWidth;
            crest.style.height = config.animationLogoHeight;
            SetTeamLogoBackground(crest, logo, tint);
            crest.style.display = DisplayStyle.Flex;
        }

        /// <summary>
        /// Shrinks the league logo away as a banner wipes in. It stands proud of the bug, so it
        /// would otherwise poke out from behind the banner. Nothing to do on a scorebug without
        /// one. The tween holds the logo it started with, not the field: a rebuild can replace
        /// that with nothing at all.
        /// </summary>
        private void TuckLeagueLogoAway()
        {
            VisualElement logo = leagueLogo;
            if (logo == null) return;

            DOTween.Kill(logo);
            DOTween.Sequence()
                .SetTarget(logo)
                .Append(DOTween.To(() => 1f, s => {
                    logo.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
                    logo.style.opacity = s;
                }, 0f, 0.3f).SetEase(Ease.InBack))
                .OnComplete(() => logo.style.display = DisplayStyle.None);
        }

        /// <summary>Grows the league logo back once a banner has gone.</summary>
        private void BringLeagueLogoBack()
        {
            VisualElement logo = leagueLogo;
            if (logo == null) return;

            DOTween.Kill(logo);
            logo.style.display = DisplayStyle.Flex;
            DOTween.Sequence()
                .SetTarget(logo)
                .Append(DOTween.To(() => 0f, s => {
                    logo.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
                    logo.style.opacity = s;
                }, 1f, 0.3f).SetEase(Ease.OutBack));
        }

        // ============================================
        // WIN ANIMATION METHODS
        // ============================================
        
        private void ShowWinAnimation(PlayerTeam winningTeam, bool isShutout, string customSuffix = null, bool temporary = false)
        {
            if (winOverlay == null || config == null || !config.enableAnimations) return;
            
            // Kill any existing animations
            DOTween.Kill(winOverlay);
            DOTween.Kill(winOverlayLabel);
            
            // Set the overlay color based on winning team from config colors (fully opaque)
            Color winColor = GetTeamColor(winningTeam);
            winColor.a = 1f; // Ensure fully opaque
            
            PaintBanner(winOverlay, winColor);
            
            // Team crest behind the text, washed in the team colour
            DrawBannerCrest(winOverlay, winningTeam, winColor);
            
            // Get team name from config and trim spaces for centered display
            string teamName = GetTeamName(winningTeam).Trim();
            
            // Set text color from config
            Color textColor = GetTeamTextColor(winningTeam);
            winOverlayLabel.style.color = textColor;
            
            // Set text based on custom suffix or shutout/normal win
            SetBannerText(winOverlayLabel, teamName, customSuffix ?? (isShutout ? "SHUTOUT WIN!" : config.winBannerWording));
            
            // Start with width 0 for wipe effect (overlay stays in place).
            // Reset translate in case a previous animation was killed mid-flight.
            winOverlay.style.width = 0;
            winOverlay.style.translate = new StyleTranslate(new Translate(
                new Length(0, LengthUnit.Pixel), new Length(0, LengthUnit.Pixel)));
            winOverlay.style.display = DisplayStyle.Flex;
            
            // Reset text position and scale
            winOverlayLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(0), Length.Percent(0)));
            winOverlayLabel.style.scale = new StyleScale(new Scale(Vector2.one));
            
            TuckLeagueLogoAway();
            
            float targetWidth = Metrics.OverlayWidth;
            float holdDuration = temporary ? 3.0f : 4.5f; // 2x or 3x the goal hold time
            float rockAngle = 3f; // Rotation angle in degrees
            
            // All wins are now temporary with rocking animations
            var mainSequence = DOTween.Sequence().SetTarget(winOverlay);
            
            // Wipe in from left to right
            mainSequence.Append(DOTween.To(() => 0f, w => {
                winOverlay.style.width = w;
            }, targetWidth, 0.6f).SetEase(Ease.OutCubic));
            
            // Pulse scale AND rotation together
            mainSequence.Append(DOTween.To(() => 1f, s => {
                winOverlayLabel.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
            }, 1.3f, 0.4f).SetEase(Ease.OutBack));
            
            // Add rotation during pulse (runs at same time as scale down)
            mainSequence.Join(DOTween.To(() => 0f, angle => {
                winOverlayLabel.style.rotate = BannerAngle(angle);
            }, rockAngle * 0.7f, 0.4f).SetEase(Ease.OutBack));
            
            mainSequence.Append(DOTween.To(() => 1.3f, s => {
                winOverlayLabel.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
            }, 1.0f, 0.3f));
            
            mainSequence.Join(DOTween.To(() => rockAngle * 0.7f, angle => {
                winOverlayLabel.style.rotate = BannerAngle(angle);
            }, 0f, 0.3f));
            
            // Rocking rotation animation during hold (back and forth)
            mainSequence.Append(DOTween.To(() => 0f, angle => {
                winOverlayLabel.style.rotate = BannerAngle(angle);
            }, rockAngle, holdDuration * 0.25f).SetEase(Ease.InOutSine))
            .Append(DOTween.To(() => rockAngle, angle => {
                winOverlayLabel.style.rotate = BannerAngle(angle);
            }, -rockAngle, holdDuration * 0.5f).SetEase(Ease.InOutSine))
            .Append(DOTween.To(() => -rockAngle, angle => {
                winOverlayLabel.style.rotate = BannerAngle(angle);
            }, 0f, holdDuration * 0.25f).SetEase(Ease.InOutSine));
            
            mainSequence.Append(DOTween.To(() => targetWidth,
                w => WipeBannerOut(winOverlay, targetWidth, w), 0f, 0.6f).SetEase(Ease.InCubic))
            .OnComplete(() => {
                    winOverlay.style.display = DisplayStyle.None;
                    winOverlay.style.width = 0; // ready for next wipe-in
                    winOverlay.style.translate = new StyleTranslate(new Translate(
                        new Length(0, LengthUnit.Pixel),
                        new Length(0, LengthUnit.Pixel)));
                    winOverlayLabel.style.scale = new StyleScale(new Scale(Vector2.one));
                    winOverlayLabel.style.rotate = BannerAngle(0f);
                    
                    BringLeagueLogoBack();
                });
            
            DebugLog($"[CustomScoreboard] Showing win animation for {teamName}, shutout: {isShutout}, temporary: {temporary}");
        }
        
        private void StartWinTextLoop()
        {
            if (winOverlayLabel == null) return;
            
            // Kill any existing text loop
            DOTween.Kill(winOverlayLabel);
            
            // Create a looping sequence with movement and pulse
            Sequence loopSequence = DOTween.Sequence()
                .SetTarget(winOverlayLabel);
            
            // Movement: left to right and back (8 seconds total cycle)
            // Scale pulse: grow and shrink (happens during movement)
            
            // Move right while pulsing
            loopSequence.Append(DOTween.To(() => 0f, x => {
                winOverlayLabel.style.translate = new StyleTranslate(new Translate(
                    new Length(x, LengthUnit.Pixel), 
                    new Length(0, LengthUnit.Pixel)));
            }, 15f, 2f).SetEase(Ease.InOutSine));
            
            // Move left while pulsing
            loopSequence.Append(DOTween.To(() => 15f, x => {
                winOverlayLabel.style.translate = new StyleTranslate(new Translate(
                    new Length(x, LengthUnit.Pixel), 
                    new Length(0, LengthUnit.Pixel)));
            }, -15f, 4f).SetEase(Ease.InOutSine));
            
            // Move back to center while pulsing
            loopSequence.Append(DOTween.To(() => -15f, x => {
                winOverlayLabel.style.translate = new StyleTranslate(new Translate(
                    new Length(x, LengthUnit.Pixel), 
                    new Length(0, LengthUnit.Pixel)));
            }, 0f, 2f).SetEase(Ease.InOutSine));
            
            // Loop the sequence
            loopSequence.SetLoops(-1, LoopType.Restart);
            
            // Separate scale pulse animation that loops independently
            DOTween.Sequence()
                .SetTarget(winOverlayLabel)
                .Append(DOTween.To(() => 1f, s => {
                    winOverlayLabel.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
                }, 1.15f, 1.5f).SetEase(Ease.InOutSine))
                .Append(DOTween.To(() => 1.15f, s => {
                    winOverlayLabel.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
                }, 1f, 1.5f).SetEase(Ease.InOutSine))
                .SetLoops(-1, LoopType.Restart);
        }
        
        private void HideWinAnimation()
        {
            if (winOverlay == null) return;
            
            // Kill any ongoing animations (overlay and text loop)
            DOTween.Kill(winOverlay);
            DOTween.Kill(winOverlayLabel);
            
            float targetWidth = Metrics.OverlayWidth;

            DOTween.Sequence()
                .SetTarget(winOverlay)
                .Append(DOTween.To(() => targetWidth,
                    w => WipeBannerOut(winOverlay, targetWidth, w), 0f, 0.6f).SetEase(Ease.InCubic))
                .OnComplete(() => {
                    winOverlay.style.display = DisplayStyle.None;
                    winOverlay.style.width = 0;
                    winOverlay.style.translate = new StyleTranslate(new Translate(
                        new Length(0, LengthUnit.Pixel),
                        new Length(0, LengthUnit.Pixel)));
                    winOverlayLabel.style.scale = new StyleScale(new Scale(Vector2.one));
                    winOverlayLabel.style.rotate = BannerAngle(0f);
                    
                    BringLeagueLogoBack();
                });
        }

        // ============================================
        // GOAL ANIMATION METHODS
        // ============================================
        
        private void ShowGoalAnimation(PlayerTeam team, Action onComplete, bool isHatTrick = false)
        {
            try
            {
                // Meme mode's goal clip, before the popup gate below rather than after it: it is
                // its own feature with its own toggle, and somebody running with ENABLE POPUPS
                // off has not thereby asked for the clips to stop too. Every goal path in the mod
                // comes through here - both live ones and the TESTS tab's buttons - so this is
                // the one place it needs to go.
                MemeClipOnGoal();

                if (goalOverlay == null || config == null || !config.enablePopups)
                {
                    onComplete?.Invoke();
                    return;
                }
            
            // Set animation lock
            isAnimationPlaying = true;
            
            // Set the overlay color based on team from config colors (fully opaque)
            Color goalColor = GetTeamColor(team);
            goalColor.a = 1f; // Ensure fully opaque
            
            PaintBanner(goalOverlay, goalColor);
            
            // Team crest behind the text, washed in the team colour
            DrawBannerCrest(goalOverlay, team, goalColor);
            
            // Get team name from config and trim spaces for centered display
            string teamName = GetTeamName(team).Trim();
            SetBannerText(goalOverlayLabel, teamName, isHatTrick ? "HAT TRICK!" : MemeText.GoalWord(config));
            
            // Set text color from config
            Color textColor = GetTeamTextColor(team);
            goalOverlayLabel.style.color = textColor;
            
            // Start with width 0 for wipe effect. Reset translate so a previously-killed
            // animation can't leave the overlay shifted.
            goalOverlay.style.width = 0;
            goalOverlay.style.translate = new StyleTranslate(new Translate(
                new Length(0, LengthUnit.Pixel), new Length(0, LengthUnit.Pixel)));
            goalOverlay.style.display = DisplayStyle.Flex;
            
            TuckLeagueLogoAway();
            
            // Animate: wipe left-to-right, pulse with rotation, rock text back-and-forth, then wipe away
            float targetWidth = Metrics.OverlayWidth;
            float rockAngle = 3f; // Rotation angle in degrees
            // SetTarget so DOTween.Kill(goalOverlay) in OnDestroy can find this sequence;
            // OnKill releases the animation lock if the sequence is killed before OnComplete.
            var mainSequence = DOTween.Sequence()
                .SetTarget(goalOverlay)
                .OnKill(() => isAnimationPlaying = false);
            
            // Wipe in from left to right
            mainSequence.Append(DOTween.To(() => 0f, w => {
                goalOverlay.style.width = w;
            }, targetWidth, 0.6f).SetEase(Ease.OutCubic));
            
            // Pulse scale AND rotation together
            mainSequence.Append(DOTween.To(() => 1f, s => {
                goalOverlayLabel.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
            }, 1.3f, 0.4f).SetEase(Ease.OutBack));
            
            mainSequence.Join(DOTween.To(() => 0f, angle => {
                goalOverlayLabel.style.rotate = BannerAngle(angle);
            }, rockAngle * 0.7f, 0.4f).SetEase(Ease.OutBack));
            
            mainSequence.Append(DOTween.To(() => 1.3f, s => {
                goalOverlayLabel.style.scale = new StyleScale(new Scale(new Vector2(s, s)));
            }, 1.0f, 0.3f));
            
            mainSequence.Join(DOTween.To(() => rockAngle * 0.7f, angle => {
                goalOverlayLabel.style.rotate = BannerAngle(angle);
            }, 0f, 0.3f));
            
            // Rocking rotation animation (back and forth)
            mainSequence.Append(DOTween.To(() => 0f, angle => {
                goalOverlayLabel.style.rotate = BannerAngle(angle);
            }, rockAngle, 0.4f).SetEase(Ease.InOutSine))
                .Append(DOTween.To(() => rockAngle, angle => {
                    goalOverlayLabel.style.rotate = BannerAngle(angle);
                }, -rockAngle, 0.8f).SetEase(Ease.InOutSine))
                .Append(DOTween.To(() => -rockAngle, angle => {
                    goalOverlayLabel.style.rotate = BannerAngle(angle);
                }, 0f, 0.4f).SetEase(Ease.InOutSine))
                .Append(DOTween.To(() => targetWidth,
                    w => WipeBannerOut(goalOverlay, targetWidth, w), 0f, 0.6f).SetEase(Ease.InCubic))
                .OnComplete(() => {
                    goalOverlay.style.display = DisplayStyle.None;
                    goalOverlay.style.width = 0;
                    goalOverlay.style.translate = new StyleTranslate(new Translate(
                        new Length(0, LengthUnit.Pixel),
                        new Length(0, LengthUnit.Pixel)));
                    goalOverlayLabel.style.scale = new StyleScale(new Scale(Vector2.one));
                    goalOverlayLabel.style.rotate = BannerAngle(0f);
                    
                    BringLeagueLogoBack();
                    
                    isAnimationPlaying = false; // Release animation lock
                    onComplete?.Invoke();
                });
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing goal animation: {ex.Message}");
                isAnimationPlaying = false;
                onComplete?.Invoke();
            }
        }

        // ============================================
        // OT/SHOOTOUT WIN ANIMATION METHODS
        // ============================================
        
        private void ShowOTWinAnimation(PlayerTeam team, Action onComplete = null)
        {
            try
            {
                // OT wins - shorter hold duration (temporary=true)
                ShowWinAnimation(team, false, "OT WIN", true);
                onComplete?.Invoke();
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing OT win animation: {ex.Message}");
                onComplete?.Invoke();
            }
        }

        private void ShowShootoutWinAnimation(PlayerTeam team)
        {
            // SO wins - shorter hold duration (temporary=true)
            ShowWinAnimation(team, false, "SO WIN", true);
        }
    }
}
