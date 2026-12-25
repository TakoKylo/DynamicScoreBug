using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Partial class containing configuration and hotswap methods.
    /// Handles UI refresh, config application, logo hotswapping, and position updates.
    /// </summary>
    public partial class CustomBroadcastScoreboard
    {
        /// <summary>
        /// Rebuilds the scorebug from scratch: a new style, a new section width, a new colour -
        /// anything the drawing code reads once while it builds.
        /// </summary>
        /// <param name="liveConfig">
        /// The panel's own config, when the panel is the caller. Without it the rebuild reads the
        /// config file, and the panel's saves are debounced by a quarter second, so a file read
        /// moments after a click still returns the settings from before it: the scorebug came back
        /// one change behind, and the change only showed up when the next one was made. POPUPS OUT
        /// THE SIDE needed the style re-picked afterwards for exactly this reason.
        /// </param>
        public void RefreshScoreboardUI(ScoreboardConfig liveConfig = null)
        {
            try
            {
                // Everything below is about to be replaced, so stop anything still animating it
                // first. A tween holds its element in a closure and keeps writing to it after it
                // has left the hierarchy - and the WIN banner's text loop never ends on its own,
                // so a rebuild during one left two tweens running for the session. See
                // KillScorebugTweens.
                KillScorebugTweens();

                // Remove old UI elements
                if (scoreboardContainer != null && scoreboardContainer.parent != null)
                {
                    scoreboardContainer.RemoveFromHierarchy();
                }
                if (leagueLogo != null && leagueLogo.parent != null)
                {
                    leagueLogo.RemoveFromHierarchy();
                }
                
                // The elements the old style built have just left the hierarchy; drop the
                // references to them so nothing can write to a detached scorebug if the rebuild
                // below bails out (the scorebug disabled in config, no UI root yet).
                _parts = new ScorebugParts();
                AdoptStyleParts(_parts);

                // Reset initialization
                isInitialized = false;

                // lastBlueScore / lastRedScore are NOT cleared here. They are what the game's
                // score was last seen to be, not something the old labels owned, and the poll
                // compares the live score against them to decide a goal has just been scored.
                // Zeroing them made the next poll read 2 > 0 and fire the goal fallback, so every
                // rebuild - a colour change, a team name, a preset - replayed a goal animation
                // mid-game. CreateCustomScoreboard pushes the totals we still hold into the new
                // labels, the same as it already does for shots.

                // Recreate the scoreboard
                CreateCustomScoreboard(liveConfig);

                // Handle showing/hiding based on config
                if (config != null && config.enableCustomScoreboard)
                {
                    HideOriginalScoreboard();
                    _originalScoreboardHidden = true;
                    // Show if not in main menu, or if the PREVIEW window is holding the bug,
                    // in which case it is in a window and the menu rule does not apply to it.
                    if (!isInMainMenu || IsLentOut)
                    {
                        TurnOn();
                    }
                    else
                    {
                        TurnOff();
                    }
                }
                else
                {
                    // Show original scoreboard
                    ShowOriginalScoreboard();
                    TurnOff();
                }
                
                isInitialized = true;
                
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in RefreshScoreboardUI: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Pushes the scorebug's team colours, team names and minimap number colours into
        /// ToasterReskinLoader while the sync is on, and hands ToasterReskinLoader's custom team
        /// colours back the moment the sync goes off.
        /// </summary>
        /// <remarks>
        /// One gate for all three values: they overwrite the same kind of persisted profile state,
        /// so a switch covering only some of them was a switch that did not govern everything the
        /// scorebug writes. Minimap number colours fall back to the team text colours when left
        /// empty.
        ///
        /// Off used to stop the push and do nothing else, which left ToasterReskinLoader drawing
        /// the scorebug's colours with no way back from inside the game: a white team colour meant
        /// white minimap icons, and they stayed white. Off now releases, so the switch reads the
        /// way a switch is supposed to. Every route to off counts, which is why this lives here
        /// and not in the toggle's handler - RESET TO DEFAULTS swaps in a whole fresh config and
        /// never goes near that handler.
        ///
        /// What comes back is ToasterReskinLoader's custom-team-colour FLAGS, switched off, which
        /// is the state it ships with - not the colour values it held before. See the long note in
        /// ToasterReskinLoaderColorSync for why no snapshot of those can be trusted. Minimap
        /// number colours have no such flag, so they stay as pushed; its own menu resets those.
        ///
        /// Only the ON to OFF transition releases, never the steady off state. Releasing on every
        /// apply while the sync is off would pin ToasterReskinLoader's flags down from the
        /// outside, so the user could never switch its custom colours on in its own menu - the
        /// scorebug would fight them, silently, from another mod's settings page.
        ///
        /// And a null _trlSyncWasOn must not count as "was on". A config that loads with the sync
        /// off, or that the v3 or v12 migration switched off, pushed nothing this session, and
        /// reaching into a neighbouring mod on startup because of a flag in a file is the one
        /// thing this integration refuses to do. That leaves one stuck case - sync already off,
        /// values already pushed, no transition left to catch - and GIVE COLORS BACK TO TRL on
        /// the General tab is the button for it.
        /// </remarks>
        private void SyncToToasterReskinLoader(ScoreboardConfig cfg)
        {
            if (cfg == null) return;

            bool on = cfg.syncTeamColorsToTRL;
            // No memory yet means no transition: the first config seen is taken as how things
            // have always been, so startup pushes or stays out of the way, never releases.
            bool wasOn = _trlSyncWasOn ?? on;
            _trlSyncWasOn = on;

            if (on)
            {
                Integration.ToasterReskinLoaderColorSync.SyncTeamColors(cfg.blueTeamColorHex, cfg.redTeamColorHex);
                Integration.ToasterReskinLoaderColorSync.SyncTeamNames(cfg.blueTeamName, cfg.redTeamName);
                Integration.ToasterReskinLoaderColorSync.SyncMinimapNumberColors(
                    cfg.blueMinimapNumberColorHex,
                    cfg.redMinimapNumberColorHex,
                    cfg.blueTeamTextColorHex,
                    cfg.redTeamTextColorHex
                );
            }
            else if (wasOn)
            {
                Integration.ToasterReskinLoaderColorSync.ReleaseTeamColors();
            }

            // The text on the game's own screens that ToasterReskinLoader fills with those colours.
            // It has no text colour of its own to push into, so the scorebug sets it - and takes it
            // off again here once the sync is off. See Client.Entry.Patches.TeamText.
            Scoreboard_ClientMod.RefreshTeamText();
        }

        /// <summary>
        /// Lightweight config application - updates colors/logos without recreating entire UI.
        /// Use this when only visual settings change (colors, logos, minimap colors).
        /// </summary>
        public void ApplyConfigChanges(ScoreboardConfig newConfig)
        {
            try
            {
                // A different layout cannot be reached by rewriting styles on the elements that
                // are already there - the element tree itself is different. The panel sends a
                // style change down RefreshScoreboardUI, and this is the backstop for any caller
                // that forgets: without it the metrics would describe one style and the elements
                // on screen another, and every popup would be placed against the wrong bug.
                // FLIP LAYOUT and a logo that has come or gone change the tree just the same.
                if (newConfig != null && scoreboardContainer != null
                    && (ScorebugStyleRegistry.Resolve(newConfig.styleId) != Style
                        || LayoutOutOfDate(newConfig)))
                {
                    config = newConfig;
                    // Handed on, not left to be re-read: without it CreateCustomScoreboard loads
                    // the file, and the panel's saves are debounced by a quarter second, so the
                    // rebuild would come back in the OLD style - the one thing this branch exists
                    // to change - and drop newConfig on the floor along with it.
                    RefreshScoreboardUI(newConfig);
                    return;
                }

                // Update internal config reference directly
                config = newConfig;
                RecomputeMetrics(newConfig);

                // The stat popups' clipping wells are the one piece of popup geometry that
                // outlives a config change without being rebuilt - see RefreshStatPopupWells.
                RefreshStatPopupWells(newConfig);

                SyncToToasterReskinLoader(newConfig);
                
                // Hotswap logos without recreating UI
                HotswapLogos(newConfig);

                // Handle enable/disable scoreboard
                if (config.enableCustomScoreboard)
                {
                    if (!_originalScoreboardHidden)
                    {
                        HideOriginalScoreboard();
                        _originalScoreboardHidden = true;
                    }
                    if (!isInMainMenu || IsLentOut)
                    {
                        TurnOn();
                    }
                }
                else
                {
                    ShowOriginalScoreboard();
                    TurnOff();
                }

                // After the enable/disable above, because meme mode only runs on a scorebug that
                // is actually switched on - SyncMemeMode reads both flags.
                SyncMemeMode(newConfig);

                DebugLog("[CustomScoreboard] Applied config changes (lightweight)");
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in ApplyConfigChanges: {ex.Message}");
            }
        }
        
        public ScoreboardConfig GetConfig()
        {
            if (config == null)
            {
                config = LoadScoreboardConfig();
            }
            return config;
        }

        public void HotswapLogos(ScoreboardConfig liveConfig = null)
        {
            try
            {
                var configToUse = liveConfig ?? config;
                if (configToUse == null)
                {
                    configToUse = LoadScoreboardConfig();
                    config = configToUse;
                }
                RecomputeMetrics(configToUse);

                // Whether the crests are inside their chips or standing over the bar is a matter
                // of hierarchy, not of style values: standing proud means the crest has been
                // lifted out of its row into the container. A slider drag that crosses the line
                // therefore cannot be hotswapped - rebuild instead, once, at the crossing. Inside
                // either mode the drag stays a hotswap, which is every tick but one.
                //
                // The same goes for a logo that is there now and was not before, or the other way
                // about: picking a file for a side that had none has no element to put it in.
                if (scoreboardContainer != null && Metrics != null
                    && (Metrics.BlueLogoStandsProud != _blueStandsProud
                        || Metrics.RedLogoStandsProud != _redStandsProud
                        || LayoutOutOfDate(configToUse)))
                {
                    RefreshScoreboardUI(configToUse);
                    return;
                }

                // Reload logo textures
                Texture2D leagueLogoTexture = LoadLogoImage(configToUse.leagueLogoFile);
                Texture2D blueLogoTexture = LoadLogoImage(configToUse.blueTeamLogoFile);
                Texture2D redLogoTexture = LoadLogoImage(configToUse.redTeamLogoFile);

                // The banners draw their crest from these two, not from the bug's own elements,
                // and only a rebuild used to refresh them: a logo changed from the panel left the
                // old one behind the next goal.
                blueTeamLogoTexture = blueLogoTexture;
                redTeamLogoTexture = redLogoTexture;

                // League logo: anchored to scoreboardContainer; recompute left from the
                // league logo section's center so it stays aligned when widths change.
                if (leagueLogo != null)
                {
                    ApplyLeagueLogoLayout(configToUse);

                    if (leagueLogoTexture != null)
                    {
                        ScorebugStyle.FitBackgroundImage(leagueLogo, leagueLogoTexture);
                    }
                }

                // Update blue team logo. Size and position go through the style's own placer, not
                // straight from the offsets: on the classic bar those ARE the position, but every
                // other style anchors the logo in a chip and reads them as a nudge, so writing
                // them raw here would move the logo somewhere the build would never have put it.
                if (blueTeamLogo != null)
                {
                    ScorebugStyle.PlaceTeamLogo(blueTeamLogo, Metrics, configToUse, true, _blueLogoChip);

                    if (blueLogoTexture != null)
                    {
                        ScorebugStyle.FitBackgroundImage(blueTeamLogo, blueLogoTexture);
                    }
                }

                // Update red team logo (see the blue one above for why this goes through the style)
                if (redTeamLogo != null)
                {
                    ScorebugStyle.PlaceTeamLogo(redTeamLogo, Metrics, configToUse, false, _redLogoChip);

                    if (redLogoTexture != null)
                    {
                        ScorebugStyle.FitBackgroundImage(redTeamLogo, redLogoTexture);
                    }
                }

                DebugLog("[CustomScoreboard] Logos hotswapped successfully");
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in HotswapLogos: {ex.Message}");
            }
        }


        /// <summary>
        /// The layout the elements on screen were built for - see ScorebugStyle.LayoutKey. Null
        /// when nothing is built.
        /// </summary>
        private string _builtLayout;

        /// <summary>
        /// Whether a config describes a different set of elements from the ones on screen, which
        /// is the one thing restyling cannot fix. Never true with nothing built, so a scorebug
        /// that is switched off is not rebuilt on every change.
        /// </summary>
        private bool LayoutOutOfDate(ScoreboardConfig c)
        {
            return _builtLayout != null && c != null && _builtLayout != ScorebugStyle.LayoutKey(c);
        }

        /// <summary>
        /// Sizes and places the league logo: centred on the league logo strip, then nudged by the
        /// configured X/Y offsets so a preset can shift it without giving up the anchoring. The
        /// one place this maths lives.
        ///
        /// Callers must have recomputed the metrics for <paramref name="c"/> first, so the strip
        /// this centres on is the one the config describes.
        /// </summary>
        private void ApplyLeagueLogoLayout(ScoreboardConfig c)
        {
            if (leagueLogo == null || c == null) return;

            // The slider is the size, on every style. Compact and Stacked used to report a
            // ceiling here and the logo was scaled down into it, which meant that past about 70
            // pixels the LEAGUE LOGO SIZE slider moved and nothing on screen did - no message, no
            // clamped readout, just a control that had stopped working. A logo standing proud of
            // the bar is the broadcast look the classic bar has always had, and the league logo
            // is an absolute overlay rather than a child of any block, so nothing cuts it either.
            // Each style still RECOMMENDS a size, through APPLY STYLE DEFAULTS.
            float size = Mathf.Max(0f, c.leagueLogoWidth);
            float tall = Mathf.Max(0f, c.leagueLogoHeight);

            leagueLogo.style.width = size;
            leagueLogo.style.height = tall;
            float centerY = float.IsNaN(Metrics.LeagueCenterY) ? Metrics.Height / 2f : Metrics.LeagueCenterY;
            leagueLogo.style.left = Metrics.LeagueCenterX - (size / 2f)
                + c.leagueLogoOffsetX * Metrics.LeagueNudgeSign;
            leagueLogo.style.top = centerY - (tall / 2f) + c.leagueLogoOffsetY;
        }

        /// <summary>
        /// Converts a pre-v7 config's pixel offsets into the same share of this player's screen,
        /// once, and writes the result back to disk. X and Y used to be panel units, which are a
        /// different fraction of the screen on every aspect ratio; the division needs a laid-out
        /// panel, so it cannot happen in ScoreboardConfig.Migrate where the rest of the upgrade
        /// bookkeeping lives.
        ///
        /// Called from the reposition path and from the per-poll show path, because whichever
        /// happens first should do it - a player who never opens the config panel still gets
        /// converted, and one who opens it sees percentages in the sliders rather than units. It
        /// early-outs on a config that is already in percent, so the repeat calls cost nothing.
        /// </summary>
        private void EnsureAbsolutePosition(ScoreboardConfig configToUse)
        {
            if (!ScorebugAnchorLayout.TryConvertToAbsolute(scoreboardContainer, configToUse, Metrics)) return;

            DebugLog("[CustomScoreboard] Converted scorebug position to a screen position: X "
                + configToUse.scoreboardX.ToString("0.##") + "%, Y "
                + configToUse.scoreboardY.ToString("0.##") + "%");
            ScoreboardConfigIO.Save(configToUse);

            // The conversion rewrote the config, so geometry resolved from it before this call is
            // out of date: which way popups leave the bug is read from Y once the numbers are a
            // position, and from the anchor while they are still an offset.
            RecomputeMetrics(configToUse);

            // Draw the numbers that just came out. Until the conversion lands, Apply parks the
            // scorebug at dead centre - it has no way to reproduce the old anchor-and-offset
            // model - and the poll path that usually gets here first has nothing else in it that
            // repositions, so without this an upgraded config stayed at the placeholder for the
            // whole session unless the player happened to open the config panel. The reposition
            // path applies again a line later; both calls are idempotent.
            PlaceScoreboard(configToUse);
            RefreshStatPopupWells(configToUse);
        }

        public void UpdatePositionAndScale(ScoreboardConfig liveConfig = null)
        {
            try
            {
                var configToUse = liveConfig ?? config;
                if (configToUse == null)
                {
                    configToUse = LoadScoreboardConfig();
                    config = configToUse;
                }
                RecomputeMetrics(configToUse);

                EnsureAbsolutePosition(configToUse);

                // Screen anchor, X/Y offset, scale and the origin it scales about. Changing the
                // anchor stays on this cheap path - the element tree does not change, only where
                // it hangs from.
                PlaceScoreboard(configToUse);

                // Moving the scorebug low on the screen sends its popups out of the top instead
                // of the bottom, and the stat popups' wells are built once with the bug rather
                // than per show, so they are re-cut here - see RefreshStatPopupWells.
                RefreshStatPopupWells(configToUse);

                // League logo is a child of scoreboardContainer; its position is anchored
                // to the league logo section and follows scoreboardContainer's scale
                // automatically. Left depends on leagueLogoSectionWidth so recompute it.
                ApplyLeagueLogoLayout(configToUse);
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in UpdatePositionAndScale: {ex.Message}");
            }
        }

        /// <summary>
        /// Lightweight opacity update - reapplies opacity to all scoreboard colors without recreating UI.
        /// </summary>
        public void UpdateOpacity(ScoreboardConfig liveConfig = null)
        {
            try
            {
                var configToUse = liveConfig ?? config;
                if (configToUse == null)
                    return;

                // The style knows which of its elements carry a fill: on the bar styles it is the
                // two team sections, as it has always been, but Minimal's one fill is a plate that
                // is not a team colour at all and painting it blue would be wrong.
                Style.ApplyOpacity(_parts, configToUse, GetBlueTeamColor(), GetRedTeamColor());

                // The fills the text is read against have just moved, so the outlines sized
                // against them are re-sized. A fill faded far enough stops counting as a backdrop
                // at all - what is behind the glyph by then is the rink - and the text falls back
                // to the middle width it gets over the game, which is the point of redoing this here
                // rather than leaving it to the next rebuild.
                ScorebugTextOutline.ApplyToTree(scoreboardContainer, configToUse);
                PlaceStrips(); // whose fills fade with the rest

                DebugLog("[CustomScoreboard] Updated opacity");
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in UpdateOpacity: {ex.Message}");
            }
        }
    }
}
