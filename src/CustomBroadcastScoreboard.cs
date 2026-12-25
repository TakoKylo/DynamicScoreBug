
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.IO;
using DG.Tweening;
using Unity.Netcode;
using System.Text.RegularExpressions;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard : MonoBehaviour
    {
        private VisualElement scoreboardContainer;
        private VisualElement leagueLogo;
        private VisualElement leagueLogoSection;
        private VisualElement blueSection;
        private VisualElement redSection;
        private VisualElement blueTeamLogo;
        private VisualElement redTeamLogo;
        private Label blueNameLabel;
        private Label redNameLabel;
        private Label blueScoreLabel;
        private Label redScoreLabel;
        private Label blueShotLabel;
        private Label redShotLabel;
        private VisualElement blueStatPopup;
        private Label blueStatLabel;
        private VisualElement redStatPopup;
        private Label redStatLabel;
        // The two stat popups' slides: which way they leave the bug and where the two ends of
        // that travel are. They are kept because these are the only wells built once with the
        // scorebug instead of cut fresh at every show - see RefreshStatPopupWells.
        private PopupSlide _blueStatSlide;
        private PopupSlide _redStatSlide;
        private VisualElement goalOverlay;
        private Label goalOverlayLabel;
        private VisualElement winOverlay; // Win/shutout overlay that persists
        private Label winOverlayLabel;
        private VisualElement periodSummaryPopup; // Separate popup for period summaries
        private VisualElement periodSummaryWell; // Its clipping well: what actually gets removed
        private VisualElement gameSummaryWell;   // The open end-of-game panel, for TAB to close
        // The style's own backdrop, if it has one, that popups should paint over rather than
        // disappear behind. Null on every style but Pill - see ScorebugParts.PopupsInFrontOf.
        private VisualElement popupsInFrontOf;

        // Where every section, popup and overlay sits, in scoreboardContainer-local pixels.
        // See ScorebugMetrics: the numbers are derived from the config's section widths rather
        // than being constants, so moving a width slider moves everything that lines up with it.
        // At the shipped defaults this resolves to the layout the mod has always drawn:
        // blue 0-280, logo 280-300, red 300-580, periodBox 580-660, timeBox 660-780, 780 x 41.
        private ScorebugMetrics _metrics = ScorebugMetrics.For(null);

        // The layout the scorebug is currently drawn in. Resolved from config.styleId alongside
        // the metrics, so the two can never describe different styles.
        private ScorebugStyle _style = ScorebugStyleRegistry.Classic;

        // The elements the style built, for the updates that run without a rebuild (scores, the
        // clock, a logo hotswap, an opacity change). A style leaves out whatever it does not draw.
        private ScorebugParts _parts = new ScorebugParts();

        /// <summary>
        /// The live geometry. Never null: it starts at the shipped defaults so the scorebug can
        /// be laid out before a config has been read.
        /// </summary>
        private ScorebugMetrics Metrics
        {
            get { return _metrics ?? (_metrics = ScorebugMetrics.For(config)); }
        }

        /// <summary>The live style. Never null; an unknown id resolves to classic.</summary>
        private ScorebugStyle Style
        {
            get { return _style ?? (_style = ScorebugStyleRegistry.Classic); }
        }

        /// <summary>
        /// Re-resolves the style and the geometry. Called wherever a config is adopted or handed
        /// in, so the metrics can never describe a different config than the one the elements were
        /// built from. Every slider that changes a section width rebuilds the scorebug, and so does
        /// every change of style, so there is no path where the two drift apart.
        /// </summary>
        private void RecomputeMetrics(ScoreboardConfig c)
        {
            var resolved = c ?? config;
            _style = ScorebugStyleRegistry.Resolve(resolved != null ? resolved.styleId : null);
            _metrics = ScorebugMetrics.For(_style, resolved);
        }

        private Dictionary<ulong, int> playerGoals = new Dictionary<ulong, int>(); // Track goals per player for HAT TRICK
        private Dictionary<ulong, int> playerShots = new Dictionary<ulong, int>(); // Track shots per player for shooting %
        
        // Save data from a stats mod (per goalie Steam ID), stored as (saves, shots faced)
        private Dictionary<string, (int saves, int shots)> goalieSaveStats = new Dictionary<string, (int, int)>();

        // The game's own goalie numbers (per Steam ID), remembered for goalies who have left
        private Dictionary<string, (int saves, int shots)> nativeGoalieStats = new Dictionary<string, (int, int)>();
        
        // Additional stats from Stats mod (per player Steam ID)
        private Dictionary<string, int> playerHits = new Dictionary<string, int>();
        private Dictionary<string, int> playerPasses = new Dictionary<string, int>();
        private Dictionary<string, int> playerTakeaways = new Dictionary<string, int>();
        private Dictionary<string, int> playerTurnovers = new Dictionary<string, int>();
        private Dictionary<string, int> playerBlocks = new Dictionary<string, int>();
        private Dictionary<string, int> playerSOG = new Dictionary<string, int>(); // Shots on goal per player (by Steam ID)
        
        // Extended stats from Stats mod v0.7.1+
        private Dictionary<string, int> playerStickSaves = new Dictionary<string, int>(); // Goalie stick saves
        private Dictionary<string, int> playerBodySaves = new Dictionary<string, int>(); // Goalie body saves
        private Dictionary<string, int> playerPlusMinus = new Dictionary<string, int>(); // Plus/minus rating
        private Dictionary<string, int> playerPuckBattleWins = new Dictionary<string, int>(); // Puck battle wins
        private Dictionary<string, int> playerPuckBattleLosses = new Dictionary<string, int>(); // Puck battle losses
        private Dictionary<string, double> playerTimeOnIce = new Dictionary<string, double>(); // Time on ice (seconds)
        
        // Cached player stats (so they appear in summary even after leaving) - includes position name
        private Dictionary<ulong, (string name, int number, PlayerTeam team, PlayerRole role, int goals, int assists, int shots, string steamId, string position)> cachedPlayerStats = 
            new Dictionary<ulong, (string, int, PlayerTeam, PlayerRole, int, int, int, string, string)>();
        
        // Last goal information for scoring summary command
        private GoalScored? lastGoalMessage = null;
        
        // Three stars tracking (from chat messages)
        private string firstStar = null;
        private string secondStar = null;
        private string thirdStar = null;

        private Label periodLabel;
        private Label timeLabel;

        // Shootout tracking
        private bool isShootoutActive = false;
        private bool shootoutLabelOverride = false; // Prevent period label from being overwritten
        private int shootoutMaxRounds = 5; // Default to best-of-5
        private int blueShootoutGoals = 0;
        private int redShootoutGoals = 0;
        private int blueShootoutAttempts = 0;
        private int redShootoutAttempts = 0;
        private List<string> blueShooters = new List<string>();
        private List<string> redShooters = new List<string>();
        private string currentShooter = "";
        private PlayerTeam currentShooterTeam = PlayerTeam.None;
        
        // Track which specific attempts were goals (true = goal, false = miss)
        private List<bool> blueShootoutResults = new List<bool>();
        private List<bool> redShootoutResults = new List<bool>();

        private int lastBlueScore = 0;
        private int lastRedScore = 0;

        /// <summary>
        /// Whether <see cref="lastBlueScore"/> and <see cref="lastRedScore"/> describe the game
        /// actually being played, rather than being the zeroes they start at.
        ///
        /// The goal animation has a fallback that watches the score for a goal the GoalScored RPC
        /// never arrived for. Joining a game 2-1 told that fallback the score had just gone from
        /// 0-0 to 2-1, and it played a goal animation - sometimes two - for goals scored before
        /// the player was even connected. The first state the scorebug sees is a baseline, not a
        /// change: it is adopted silently and only what happens after it is a goal.
        /// </summary>
        private bool _gameStateSynced;

        /// <summary>
        /// Whether each crest was lifted clear of its row when the scorebug was last built.
        /// Compared against the live answer in HotswapLogos, because crossing that line is a
        /// change of hierarchy and the hotswap only rewrites styles. One per team: a single flag
        /// for both would already be set when the second team crossed, and that crest would never
        /// be lifted.
        /// </summary>
        private bool _blueStandsProud;
        private bool _redStandsProud;

        /// <summary>
        /// The chip each lifted crest came out of. Null until that crest is lifted.
        ///
        /// A lifted crest is a child of the container, so its chip can no longer be found by
        /// looking at its parent - and two things still need it. The logo hotswap has to keep the
        /// chip in step with LogoAreaWidth, which is the width the crest is centred against. And
        /// TrackLiftedLogo watches it, because the lift is an offset into the container and has
        /// to be measured again whenever the chip moves underneath it.
        /// </summary>
        private VisualElement _blueLogoChip;
        private VisualElement _redLogoChip;

        /// <summary>
        /// Whether the config the scorebug last acted on had the ToasterReskinLoader sync ON.
        /// Null until it has acted on one. Read the remarks on SyncToToasterReskinLoader before
        /// touching this: both the null and the comparison are load-bearing.
        /// </summary>
        private bool? _trlSyncWasOn;
        private int blueTeamShots = 0;
        private int redTeamShots = 0;

        // What the shot labels are actually showing, or -1 when there was no label to write to.
        // The totals above are the model; these are the view, and they are not the same thing
        // across a rebuild - a new scorebug has new labels with nothing in them. Compared before
        // skipping a push, so a total that is already right cannot sit behind a label that is not.
        private int blueShotsDrawn = -1;
        private int redShotsDrawn = -1;

        // Shots banked from players who are no longer counted for a team: they quit, or went to
        // spectate, or switched sides. GameAccess.Players is the live roster, so summing it is
        // the whole total only while nobody moves - anyone leaving used to take their shots off
        // their team's count with them, and the number went down mid-game. Theirs are added here
        // instead and stay on that team for the rest of the game.
        private int departedBlueShots = 0;
        private int departedRedShots = 0;

        /// <summary>
        /// One player's running shot count, as the team totals see it.
        ///
        /// <see cref="Baseline"/> is what the game was reporting for them when they joined the
        /// team they are on now, so only what they have done since counts towards it. Without it
        /// a player who switched sides would be banked to their old team and then counted again
        /// in full for the new one, because the game does not restart the figure at a team change.
        /// </summary>
        private struct ShotTally
        {
            public PlayerTeam Team;
            public int Shots;
            public int Baseline;
            public int ForTeam { get { return Mathf.Max(0, Shots - Baseline); } }
        }

        // The last tally seen for each player on the roster, by SteamId. This is what gets banked
        // when one of them is gone: the game has taken their Player object away by then, so the
        // number has to have been kept here.
        private readonly Dictionary<string, ShotTally> shotTallies = new Dictionary<string, ShotTally>();

        // blueSaves / redSaves used to sit here: a per-team save count that was reset in three
        // places and never once incremented or read. Save percentage is per GOALIE, not per team -
        // GetGoalieSavePercentage reads goalieSaveStats and nativeGoalieStats, both keyed by
        // SteamId - so a team-level counter has nothing to say and the compiler said so (CS0414).
        // Gone rather than left write-only, for the same reason enableCompactLayout and
        // LogoFitsArea went: a field that names a real quantity and holds nothing is a trap for
        // whoever reads it next.

        // Track last shot speeds for each team (for /shotspeed commands)
        private float lastBlueShotSpeed = 0f;
        private float lastRedShotSpeed = 0f;

        // Correlates the scoring team from Event_OnGoalScored with the shot speed chat message
        private PlayerTeam? _pendingShotSpeedTeam = null;
        
        // Track pending win animations to prevent overlaps
        private bool hasShownWinAnimation = false;
        private bool isAnimationPlaying = false; // Lock to prevent multiple animations at once
        
        // Periodic Stats mod capture interval
        private const float STATS_MOD_CAPTURE_INTERVAL = 5f;
        
        // Log file monitoring for Stats mod (fallback when reflection fails)
        private System.Threading.Thread logMonitorThread;
        private bool isMonitoringLog = false;
        private long lastLogPosition = 0;

        private bool isInitialized = false;
        private bool isInMainMenu = false;
        private GamePhase currentPhase = GamePhase.None;
        private int currentPeriod = 0;
        private bool currentIsOvertime = false;
        private GamePhase previousPhase = GamePhase.None;

        /// <summary>
        /// The phase the debug log last named. Its own field rather than one of the two above:
        /// those drive behaviour and are written on a different schedule, and tying a log line to
        /// either of them would silently change when the log fires if that schedule ever moved.
        /// </summary>
        private GamePhase _loggedPhase = GamePhase.None;
        private ScoreboardConfig config;
        
        // Team logo textures for animations
        private Texture2D blueTeamLogoTexture;
        private Texture2D redTeamLogoTexture;
        
        // Texture cache to avoid reloading images from disk
        private Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();

        // Logo filenames that were searched for and not found anywhere, so the search - seven
        // File.Exists probes - is not repeated on every rebuild. See LoadLogoImage.
        private readonly HashSet<string> _missingTextures = new HashSet<string>();
        
        // Debug logging helper - only logs if debug is enabled in config
        private void DebugLog(string message)
        {
            if (config != null && config.enableDebugLogs)
            {
                Debug.Log(message);
            }
        }
        
        private void DebugWarning(string message)
        {
            if (config != null && config.enableDebugLogs)
            {
                Debug.LogWarning(message);
            }
        }
        
        // Always log important shot data even if debug is off
        private void LogShotData(string message)
        {
            if (config != null && config.enableDebugLogs)
            {
                Debug.Log($"[SHOTS] {message}");
            }
        }

        // Coroutine references for cleanup
        private Coroutine _periodicChecksCoroutine;
        private Coroutine _initializationCoroutine;
        
        // Cached WaitForSeconds to reduce GC pressure
        private static readonly WaitForSeconds _waitHalfSecond = new WaitForSeconds(0.5f);
        private static readonly WaitForSeconds _waitThreeSeconds = new WaitForSeconds(3f);
        
        // Tracking for optimized periodic checks
        private bool _originalScoreboardHidden = false;
        private int _pollGameStateCounter = 0;
        private float _lastGoalAnimationTriggerTime = -10f;

        // Typed subscriptions on the game's EventManager; disposed as one in OnDestroy.
        private readonly EventListener _gameEvents = new EventListener();

        private void Start()
        {
            DebugLog("[CustomScoreboard] Start() called - registering event listeners");

            // Core game state. Phase changes are derived from the GameState inside the handler.
            _gameEvents.Subscribe<GameStateChanged>(OnGameStateChanged);
            _gameEvents.Subscribe<GoalScored>(OnGoalScored);

            // Connection and menu events.
            _gameEvents.Subscribe<ClientConnected>(OnClientConnected);
            _gameEvents.Subscribe<ClientStopped>(OnClientStopped);
            _gameEvents.Subscribe<Disconnected>(OnDisconnected);
            _gameEvents.Subscribe<MainMenuShown>(OnMainMenuShown);
            _gameEvents.Subscribe<UIPhaseChanged>(OnUIPhaseChanged);

            // The game rebuilds its UI panel on a reload; our elements have to follow it.
            _gameEvents.Subscribe<UIReady>(OnUIReady);

            // Level events.
            _gameEvents.Subscribe<LevelSpawned>(OnLevelSpawned);
            _gameEvents.Subscribe<LevelDespawned>(OnLevelDespawned);

            // Native per-player shot statistics (the game tracks these itself now).
            _gameEvents.Subscribe<PlayerShotsOnGoalChanged>(OnPlayerShotsOnGoalChanged);
            _gameEvents.Subscribe<PlayerSavesChanged>(OnPlayerSavesChanged);
            _gameEvents.Subscribe<PlayerGoalsAgainstChanged>(OnPlayerGoalsAgainstChanged);
            _gameEvents.Subscribe<PlayerDespawned>(OnPlayerDespawned);

            // Start log file monitoring in background thread
            StartLogMonitoring();
            
            // Start initialization coroutine instead of polling in Update
            _initializationCoroutine = StartCoroutine(InitializationCoroutine());
            
            // Start periodic checks coroutine (replaces Update polling)
            _periodicChecksCoroutine = StartCoroutine(PeriodicChecksCoroutine());
        }

        private System.Collections.IEnumerator InitializationCoroutine()
        {
            // Wait for the game's UI panel to be loaded
            while (GetRootVisualElement() == null)
            {
                yield return new WaitForSeconds(0.5f);
            }
            
            // The UI root is ready, initialize
            try
            {
                // Remove any existing UI elements before recreating
                if (scoreboardContainer != null && scoreboardContainer.parent != null)
                {
                    scoreboardContainer.RemoveFromHierarchy();
                }
                if (leagueLogo != null && leagueLogo.parent != null)
                {
                    leagueLogo.RemoveFromHierarchy();
                }
                
                CreateCustomScoreboard();
                
                // Check if custom scoreboard is enabled
                if (config != null && config.enableCustomScoreboard)
                {
                    HideOriginalScoreboard();
                    // Only show if we're not in main menu and in a game phase
                    if (!isInMainMenu && currentPhase != GamePhase.None)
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
                    // Custom scoreboard disabled - show original
                    ShowOriginalScoreboard();
                    TurnOff();
                }
                isInitialized = true;

                DebugLog("[CustomScoreboard] Initialization complete via coroutine");
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error during initialization: {ex.Message}");
            }
        }

        private System.Collections.IEnumerator PeriodicChecksCoroutine()
        {
            // Wait for initialization first
            while (!isInitialized)
            {
                yield return _waitHalfSecond;
            }
            
            float lastStatsCapture = 0f;
            
            while (true)
            {
                yield return _waitThreeSeconds; // Check every 3 seconds instead of 1 to reduce overhead
                
                try
                {
                    // Only hide original scoreboard once per session (or when it becomes visible again)
                    if (config != null && config.enableCustomScoreboard && !_originalScoreboardHidden)
                    {
                        HideOriginalScoreboard();
                        _originalScoreboardHidden = true;
                    }
                    
                    // Periodically capture Stats mod data during gameplay (every 5 seconds)
                    if (Time.time >= lastStatsCapture + STATS_MOD_CAPTURE_INTERVAL)
                    {
                        lastStatsCapture = Time.time;
                        if (currentPhase == GamePhase.Play || currentPhase == GamePhase.FaceOff)
                        {
                            UpdateStatsFromStatsMod();
                            UpdateStatsFromToastersRink();
                            UpdateTeamShotsFromPlayerSOG();
                        }
                    }
                    
                    // Poll game state less frequently (every 9 seconds = every 3rd iteration)
                    _pollGameStateCounter++;
                    if (_pollGameStateCounter >= 3 && config != null && config.enableCustomScoreboard)
                    {
                        _pollGameStateCounter = 0;
                        PollGameState();
                    }
                    
                    // Hide scoreboard if we're in main menu
                    if (isInMainMenu && !IsLentOut && scoreboardContainer != null && scoreboardContainer.style.display == DisplayStyle.Flex)
                    {
                        TurnOff();
                        DebugLog("[CustomScoreboard] Hiding scoreboard - returned to main menu");
                    }

                    // Update period label to reflect current phase (lightweight operation)
                    UpdatePhaseDisplay();
                }
                catch (Exception ex)
                {
                    DebugWarning($"[CustomScoreboard] Error in periodic checks: {ex.Message}");
                }
            }
        }
        
        // Log monitoring and Stats mod integration methods moved to CustomBroadcastScoreboard.StatsIntegration.cs

        // RefreshScoreboardUI, ApplyConfigChanges, UpdateMinimapColors, GetConfig, HotswapLogos, UpdatePositionAndScale moved to CustomBroadcastScoreboard.ConfigHotswap.cs

        private void OnDestroy()
        {
            try
            {
                // Stop coroutines
                if (_periodicChecksCoroutine != null)
                {
                    StopCoroutine(_periodicChecksCoroutine);
                }
                if (_initializationCoroutine != null)
                {
                    StopCoroutine(_initializationCoroutine);
                }
                
                // The bounce, its clip player and the VideoPlayer and RenderTexture behind it.
                DisposeMemeMode();
                Integration.RulesetPenalties.HideLabels(false);

                // Stop log monitoring
                isMonitoringLog = false;
                if (logMonitorThread != null && logMonitorThread.IsAlive)
                {
                    logMonitorThread.Join(1000); // Wait up to 1 second for thread to stop
                }
                
                // Kill all DOTween animations on scoreboard elements
                // DOTween.Kill(this) sweeps any schedule-only sequences (delayed callbacks
                // for win animations, scoring summaries, polls) that target this MonoBehaviour.
                DOTween.Kill(this);
                KillScorebugTweens();

                if (scoreboardContainer != null && scoreboardContainer.parent != null)
                {
                    scoreboardContainer.RemoveFromHierarchy();
                }
                if (leagueLogo != null && leagueLogo.parent != null)
                {
                    leagueLogo.RemoveFromHierarchy();
                }
                
                _layer.Release();

                // Restore base game scoreboard UI
                RestoreBaseGameUI();

                // The decoded crests. Unity does not collect a Texture2D when the last managed
                // reference to it goes, so without this every logo the session decoded stayed in
                // video memory after the mod was switched off - and switching it on again
                // decoded a fresh set beside them.
                ClearTextureCache();

                // Remove all event listeners registered in Start().
                _gameEvents.Dispose();
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error in OnDestroy: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Restores the base game scorebug when the mod is disabled.
        /// (Minimap colours are owned by ToasterReskinLoader; the mod never writes them into the
        /// game's minimap directly, so there is nothing to put back there.)
        /// </summary>
        private void RestoreBaseGameUI()
        {
            try
            {
                SetNativeScorebugHidden(false);
                DebugLog("[CustomScoreboard] Restored native scorebug");
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error restoring base game UI: {ex.Message}");
            }
        }

        // Event handlers moved to CustomBroadcastScoreboard.Events.cs

        /// <summary>
        /// Hides or re-shows the game's own scorebug (UIGameState).
        /// The game decides that view's display every frame from UIGameState.ShouldBeVisible, which
        /// the mod overrides with a Harmony patch (see Client.Entry.Patches.NativeScorebug.cs). This
        /// inline visibility is the second line of defence: the game never writes "visibility" on
        /// the view, so it sticks even if the patch could not be applied.
        /// </summary>
        private void SetNativeScorebugHidden(bool hidden)
        {
            var nativeScorebug = GameAccess.NativeScorebug;
            var view = nativeScorebug != null ? nativeScorebug.View : null;
            if (view == null) return;

            if (hidden)
                view.style.visibility = Visibility.Hidden;
            else
                view.style.visibility = new StyleEnum<Visibility>(StyleKeyword.Null);
        }

        private void HideOriginalScoreboard()
        {
            try
            {
                SetNativeScorebugHidden(true);
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error hiding original scoreboard: {ex.Message}");
            }
        }
        
        private void ShowOriginalScoreboard()
        {
            _originalScoreboardHidden = false; // Reset flag so it will be hidden again if needed
            try
            {
                SetNativeScorebugHidden(false);
            }
            catch (Exception ex)
            {
                DebugWarning($"[CustomScoreboard] Error showing original scoreboard: {ex.Message}");
            }
        }

        // Event handlers moved to CustomBroadcastScoreboard.GameEvents.cs


        // ShowShotSpeedPopup, GetSpeedUnitLabel, ConvertSpeedToDisplayUnits moved to CustomBroadcastScoreboard.Popups.cs

        // ShowSavePercentages moved to CustomBroadcastScoreboard.Popups.cs

        // ShowPlayerLineup moved to CustomBroadcastScoreboard.Popups.cs
        
        // GetPlayerPositionName, AddPlayerFormation, GetUIFont, ShowStatPopup moved to CustomBroadcastScoreboard.Popups.cs
        
        // Test animation methods moved to CustomBroadcastScoreboard.Tests.cs
        
        // ShowWinAnimation, StartWinTextLoop, HideWinAnimation, ShowGoalAnimation, ShowOTWinAnimation moved to CustomBroadcastScoreboard.Animations.cs

        // GetGoalieSavePercentage moved to CustomBroadcastScoreboard.Stats.cs

        // ShowPeriodSummary, AddLeaderCategory moved to CustomBroadcastScoreboard.Summaries.cs

        /// <summary>
        /// Where the scorebug is drawn. Normally null, meaning the game's own UI root. The config
        /// panel's PREVIEW window sets it to the stage inside its plate, and the one scorebug moves
        /// in there for as long as that window is open.
        ///
        /// Lending the real bug rather than drawing a second one is what makes the preview's test
        /// buttons work. The popups, the cards, the goal and win animations are all children of
        /// <see cref="scoreboardContainer"/> driven by this class's own fields and DOTween; a copy
        /// built from the style alone has none of that, so a test fired into a still picture and
        /// nothing happened. Moved bodily, every one of them plays in the preview, and there is no
        /// second drawing to keep in step. The stage is the game panel's own size scaled down, so
        /// ScorebugAnchorLayout still resolves against real screen dimensions and the bug lands on
        /// the same share of the plate that it lands on of the screen.
        /// </summary>
        private VisualElement _displayHost;

        // Holds the bug over the chat or the minimap, when the config asks for that.
        private readonly ScorebugLayer _layer = new ScorebugLayer();

        /// <summary>True while the preview window has the scorebug.</summary>
        public bool IsLentOut { get { return _displayHost != null; } }

        /// <summary>
        /// Hands the scorebug to <paramref name="host"/>, or takes it back when that is null.
        ///
        /// While it is lent out it is always displayed: it is inside a window the user is looking
        /// at rather than on the screen, so the main menu's "no game, no scorebug" rule does not
        /// apply to it. Taking it back re-applies that rule, which is why closing the preview in
        /// the main menu makes the bug disappear rather than leaving it stranded on the menu.
        /// </summary>
        public void SetDisplayHost(VisualElement host)
        {
            try
            {
                _displayHost = host;
                AttachScoreboardToHost();

                if (config == null || !config.enableCustomScoreboard) return;
                if (host != null)
                {
                    TurnOn();
                    ApplyPreviewSampleIfLent();
                }
                else
                {
                    RestoreLiveNumbers();
                    if (isInMainMenu || currentPhase == GamePhase.None) TurnOff();
                    else TurnOn();
                }
            }
            catch (Exception ex)
            {
                DebugWarning("[CustomScoreboard] Display host change failed: " + ex.Message);
            }
        }

        /// <summary>
        /// A scoreline worth looking at while the preview holds the bug and there is no game to
        /// report. Built reading 0-0 with no shots, every style previews as a pair of zeroes and
        /// the score type - the thing half the styles differ on - cannot be judged at all. Only
        /// the labels are written; the totals behind them are untouched, so RestoreLiveNumbers
        /// puts the truth back when the bug goes home.
        /// </summary>
        private void ApplyPreviewSampleIfLent()
        {
            if (!IsLentOut) return;
            if (!isInMainMenu && currentPhase != GamePhase.None) return;

            SetBlueScore(2);
            SetRedScore(1);
            SetBlueShots(14);
            SetRedShots(9);
        }

        /// <summary>Writes the real score and shot totals back over any preview sample.</summary>
        private void RestoreLiveNumbers()
        {
            SetBlueScore(lastBlueScore);
            SetRedScore(lastRedScore);
            SetBlueShots(blueTeamShots);
            SetRedShots(redTeamShots);
        }

        /// <summary>
        /// Puts the container under whichever parent is currently right: the preview's stage when
        /// one is lending, otherwise the game root as the first child, which is where it has to be
        /// to paint behind the game's own menus. Called on every rebuild as well, so a rebuild
        /// while the preview holds the bug does not snatch it back to the screen.
        /// </summary>
        private void AttachScoreboardToHost()
        {
            if (scoreboardContainer == null) return;

            VisualElement host = _displayHost;
            // A host that has been torn out from under us - the panel closed without saying so, a
            // UI reload - is no host at all; fall back rather than leave the bug in a dead tree.
            if (host != null && host.panel == null) host = null;

            if (host != null)
            {
                if (scoreboardContainer.parent != host) host.Add(scoreboardContainer);
                return;
            }

            VisualElement root = GetRootVisualElement();
            if (root == null) return;

            if (config != null && (config.aboveChat || config.aboveMinimap)
                && _layer.Place(scoreboardContainer, root, config.aboveChat, config.aboveMinimap)) return;
            _layer.Release();

            // First child, not last: see the note in CreateCustomScoreboard.
            if (scoreboardContainer.parent != root) root.Insert(0, scoreboardContainer);
            else if (root.IndexOf(scoreboardContainer) != 0)
            {
                scoreboardContainer.RemoveFromHierarchy();
                root.Insert(0, scoreboardContainer);
            }
        }

        public void TurnOn()
        {
            if (scoreboardContainer != null)
            {
                scoreboardContainer.style.display = DisplayStyle.Flex;
            }
            if (leagueLogo != null)
            {
                leagueLogo.style.display = DisplayStyle.Flex;
            }
        }

        public void TurnOff()
        {
            if (scoreboardContainer != null)
            {
                scoreboardContainer.style.display = DisplayStyle.None;
            }
            if (leagueLogo != null)
            {
                leagueLogo.style.display = DisplayStyle.None;
            }
        }
        
        /// <summary>
        /// Stops every tween running on the scorebug's own elements.
        ///
        /// WHY THIS IS NOT ONLY A TEARDOWN CONCERN
        ///
        /// Each of these elements is built fresh by CreateCustomScoreboard, so every rebuild -
        /// a colour, a team name, a style, a preset, and the config panel does one per step of a
        /// slider drag - throws the old ones away. A DOTween tween does not go with them: it was
        /// created against a plain getter/setter pair that closes over the element, and SetTarget
        /// only tags it so Kill can find it. Nothing detaches it when the element leaves the
        /// hierarchy.
        ///
        /// So a rebuild landing while anything was mid-flight left a tween writing styles to an
        /// element nobody can see, for as long as it had left to run. The WIN banner's text loop
        /// is the case that actually bites: StartWinTextLoop builds TWO sequences with
        /// SetLoops(-1), which have no end to run to - change a setting while the banner is up
        /// and they tween a discarded label every frame for the rest of the session, and every
        /// further rebuild adds two more. That is a frame cost that only ever grows, which is
        /// exactly how "the game got laggy after a while" happens.
        ///
        /// Called from the two places elements are discarded as well as from OnDestroy, because
        /// a rebuild discards just as thoroughly as a teardown does - it just does it far more
        /// often.
        /// </summary>
        private void KillScorebugTweens()
        {
            // The container's tweens cover the popups' clipping wells too: those are children of
            // it, and they are tweened through the well, which goes with the container.
            if (scoreboardContainer != null) DOTween.Kill(scoreboardContainer);
            if (leagueLogo != null) DOTween.Kill(leagueLogo);
            if (goalOverlay != null) DOTween.Kill(goalOverlay);
            if (winOverlay != null) DOTween.Kill(winOverlay);
            if (winOverlayLabel != null) DOTween.Kill(winOverlayLabel);
            if (periodSummaryPopup != null) DOTween.Kill(periodSummaryPopup);
            if (blueStatPopup != null) DOTween.Kill(blueStatPopup);
            if (redStatPopup != null) DOTween.Kill(redStatPopup);
        }

        public void RemoveScoreboardUI()
        {
            // The elements are about to be dropped; anything still tweening them has to stop
            // first or it goes on writing to a detached tree - see KillScorebugTweens.
            KillScorebugTweens();

            // Completely remove UI elements from hierarchy
            if (scoreboardContainer != null && scoreboardContainer.parent != null)
            {
                scoreboardContainer.RemoveFromHierarchy();
                DebugLog("[CustomScoreboard] Removed scoreboard container from hierarchy");
            }
            _layer.Release();
            if (leagueLogo != null && leagueLogo.parent != null)
            {
                leagueLogo.RemoveFromHierarchy();
                DebugLog("[CustomScoreboard] Removed league logo from hierarchy");
            }
            scoreboardContainer = null;
            leagueLogo = null;
            // The style's elements went with the container, so drop the references to them
            // rather than leaving the scorebug's fields pointing into a detached tree.
            _parts = new ScorebugParts();
            AdoptStyleParts(_parts);

            // The overlays and stat popups are not part of ScorebugParts - they are built
            // alongside it - so they have to be dropped by hand for the same reason. Left
            // pointing at the discarded tree, a goal scored after the scorebug was switched off
            // would animate a banner that is no longer attached to anything: the null checks the
            // animation paths open with are what reads these fields as "there is no scorebug".
            goalOverlay = null;
            goalOverlayLabel = null;
            winOverlay = null;
            winOverlayLabel = null;
            periodSummaryPopup = null;
            blueStatPopup = null;
            redStatPopup = null;
            blueStatLabel = null;
            redStatLabel = null;
            _strips.Clear();

            isInitialized = false;
        }
        
        /// <summary>
        /// The user switched the custom scorebug off: remove ours and let the game's own show again.
        /// </summary>
        public void DisableCustomScoreboard()
        {
            RemoveScoreboardUI();
            if (config != null) config.enableCustomScoreboard = false;
            // The bounce and any clip over the HUD go with the bug. Without this a clip started
            // a moment ago would be left playing over a scorebug that no longer exists.
            if (config != null) SyncMemeMode(config);
            ShowOriginalScoreboard();
        }
        
        // Test methods moved to CustomBroadcastScoreboard.Tests.cs

        /// <summary>The clock value last written, and the label it was written to.</summary>
        private int _timeDrawn = int.MinValue;
        private Label _timeLabelDrawn;

        /// <summary>The five characters of mm:ss, reused so formatting the clock allocates once.</summary>
        private static readonly char[] _clockChars = new char[5];

        public void SetTime(int time)
        {
            if (timeLabel == null)
            {
                // Nothing drew it, so nothing is showing it - the same bookkeeping SetBlueShots
                // does, so the next call pushes rather than taking this value for drawn.
                _timeLabelDrawn = null;
                return;
            }

            // The clock moves once a second; the game republishes its whole GameState a good deal
            // more often than that, and HandleGameState calls this on every one of them. Building
            // the same "12:34" over and over was the scorebug's steadiest source of garbage.
            //
            // The label is part of the test, not just the value: a rebuild hands back a brand new
            // label with no text at all, and comparing the value alone would take the clock for
            // already drawn and leave the new label blank - which, with the clock stopped between
            // periods, is blank for as long as the stoppage lasts.
            if (time == _timeDrawn && ReferenceEquals(timeLabel, _timeLabelDrawn)) return;
            _timeDrawn = time;
            _timeLabelDrawn = timeLabel;

            timeLabel.text = FormatClock(time);
        }

        /// <summary>
        /// mm:ss, allocating the one string it returns and nothing else.
        ///
        /// This replaces TimeSpan.FromSeconds(...).ToString("mm") + ":" + ToString("ss"), which
        /// ran the custom TimeSpan format parser twice and allocated three strings per call. The
        /// arithmetic deliberately matches what those format specifiers did, wrap included: "mm"
        /// is the minutes component of a TimeSpan, so an hour reads as 00 there and reads as 00
        /// here. A period clock never gets near that, and quietly changing what the bug shows
        /// was not the job here.
        /// </summary>
        private static string FormatClock(int totalSeconds)
        {
            // TimeSpan's custom specifiers print a negative span's components unsigned.
            if (totalSeconds < 0) totalSeconds = -totalSeconds;

            int minutes = (totalSeconds / 60) % 60;
            int seconds = totalSeconds % 60;

            _clockChars[0] = (char)('0' + (minutes / 10));
            _clockChars[1] = (char)('0' + (minutes % 10));
            _clockChars[2] = ':';
            _clockChars[3] = (char)('0' + (seconds / 10));
            _clockChars[4] = (char)('0' + (seconds % 10));
            return new string(_clockChars);
        }

        /// <summary>
        /// Whether a phase is one of the game's pre- or post-game states, worked out from its
        /// NAME rather than from a list of enum members.
        ///
        /// Reading the name is deliberate: the game has added phases before and will again, and
        /// a build that introduces a "PreMatch" should put PRE-GAME on the bug without this mod
        /// being rebuilt for it. What was wrong was doing that work per call - currentPhase
        /// .ToString() is a reflection lookup that allocates, and five case-insensitive IndexOf
        /// passes over the result followed, on every replicated game state for a whole match,
        /// to answer a question whose answer per phase never changes.
        ///
        /// So the answer is worked out once per phase value and kept. The dictionary holds every
        /// phase the session has actually seen, which is a handful.
        /// </summary>
        private static readonly Dictionary<GamePhase, bool> _preGamePhases = new Dictionary<GamePhase, bool>();
        private static readonly Dictionary<GamePhase, bool> _postGamePhases = new Dictionary<GamePhase, bool>();

        private static bool IsPreGamePhase(GamePhase phase)
        {
            bool known;
            if (_preGamePhases.TryGetValue(phase, out known)) return known;

            string name = phase.ToString();
            known = name.IndexOf("pregame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("prematch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("lobby", StringComparison.OrdinalIgnoreCase) >= 0;
            _preGamePhases[phase] = known;
            return known;
        }

        private static bool IsPostGamePhase(GamePhase phase)
        {
            bool known;
            if (_postGamePhases.TryGetValue(phase, out known)) return known;

            string name = phase.ToString();
            known = name.IndexOf("postgame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("postmatch", StringComparison.OrdinalIgnoreCase) >= 0;
            _postGamePhases[phase] = known;
            return known;
        }

        public void SetPeriod(int period)
        {
            if (periodLabel != null && !shootoutLabelOverride)
            {
                bool isPreGame = IsPreGamePhase(currentPhase);
                bool isPostGame = IsPostGamePhase(currentPhase);

                if (isPreGame)
                {
                    periodLabel.text = "PRE-GAME";
                    return;
                }

                if (isPostGame)
                {
                    periodLabel.text = "POST-GAME";
                    return;
                }

                // Don't override if we're in Warmup or other special phases
                if (currentPhase == GamePhase.Play || currentPhase == GamePhase.None)
                {
                    string periodText = "";
                    if (IsOvertimeNow()) periodText = "OT";
                    else if (period == 1) periodText = "1ST";
                    else if (period == 2) periodText = "2ND";
                    else if (period == 3) periodText = "3RD";
                    else if (period > 3) periodText = period + "TH";
                    periodLabel.text = periodText;
                }
                // If we're in Warmup, make sure the label shows WARM-UP
                else if (currentPhase == GamePhase.Warmup)
                {
                    periodLabel.text = "WARM-UP";
                }
            }
        }

        private void UpdatePhaseDisplay()
        {
            if (periodLabel == null) return;

            bool isPreGame = IsPreGamePhase(currentPhase);
            bool isPostGame = IsPostGamePhase(currentPhase);

            if (isPreGame)
            {
                periodLabel.text = "PRE-GAME";
                return;
            }

            if (isPostGame)
            {
                periodLabel.text = "POST-GAME";
                return;
            }

            // Reset shootout override on warmup
            if (currentPhase == GamePhase.Warmup)
            {
                shootoutLabelOverride = false;
            }

            // Don't override if shootout is active
            if (shootoutLabelOverride) return;

            string phaseText = "";
            switch (currentPhase)
            {
                case GamePhase.Warmup:
                    phaseText = "WARM-UP";
                    break;
                case GamePhase.FaceOff:
                    phaseText = "FACE-OFF";
                    break;
                case GamePhase.Replay:
                    phaseText = "REPLAY";
                    break;
                case GamePhase.BlueScore:
                    phaseText = "GOAL";
                    break;
                case GamePhase.RedScore:
                    phaseText = "GOAL";
                    break;
                case GamePhase.Intermission:
                    phaseText = "END";
                    break;
                case GamePhase.GameOver:
                    phaseText = "FINAL";
                    break;
                default:
                    return; // Keep the period number for Playing phase
            }

            if (!string.IsNullOrEmpty(phaseText))
            {
                periodLabel.text = phaseText;
            }
        }

        public void SetBlueScore(int score)
        {
            if (blueScoreLabel != null)
            {
                blueScoreLabel.text = MemeText.Score(score, config);
            }
        }

        public void SetRedScore(int score)
        {
            if (redScoreLabel != null)
            {
                redScoreLabel.text = MemeText.Score(score, config);
            }
        }
        
        // Reset stats when /warmup or /start command is triggered (called from chat message detection)
        public void ResetStatsOnCommand()
        {
            DebugLog("[CustomScoreboard] Resetting stats due to game reset command/vote");
            ResetShotTotals();
            lastBlueScore = 0;
            lastRedScore = 0;
            // See the warmup reset: the next state read is a baseline, not a goal.
            _gameStateSynced = false;
            playerShots.Clear();
            playerGoals.Clear();
            cachedPlayerStats.Clear();
            nativeGoalieStats.Clear();
            hasShownWinAnimation = false;

            // Clear the Stats-mod dictionaries too (mirrors the Warmup reset in Event_OnGamePhaseChanged).
            // Without this, the keep-higher ratchet freezes per-player SOG, so the live team totals
            // jump straight back to the pre-reset values. playerHits is the shared monitor.
            lock (playerHits)
            {
                playerHits.Clear();
                playerPasses.Clear();
                playerTakeaways.Clear();
                playerTurnovers.Clear();
                playerBlocks.Clear();
                goalieSaveStats.Clear();
                playerSOG.Clear();
                playerStickSaves.Clear();
                playerBodySaves.Clear();
                playerPlusMinus.Clear();
                playerPuckBattleWins.Clear();
                playerPuckBattleLosses.Clear();
                playerTimeOnIce.Clear();
            }
            
            // Reset shootout data
            blueShootoutGoals = 0;
            redShootoutGoals = 0;
            blueShootoutAttempts = 0;
            redShootoutAttempts = 0;
            blueShooters.Clear();
            redShooters.Clear();
            currentShooter = null;
            blueShootoutResults.Clear();
            redShootoutResults.Clear();
        }

        public void SetBlueShots(int shots)
        {
            if (blueShotLabel != null)
            {
                blueShotLabel.text = shots.ToString();
                blueShotsDrawn = shots;
                if (config != null && config.enableDebugLogs)
                    DebugLog($"[CustomScoreboard] SetBlueShots called with {shots}");
            }
            else
            {
                // Nothing drew it, so nothing is showing it. Saying so is what lets the next
                // refresh push the same number again instead of taking it for drawn.
                blueShotsDrawn = -1;
                DebugWarning("[CustomScoreboard] SetBlueShots called but blueShotLabel is null");
            }
        }

        public void SetRedShots(int shots)
        {
            if (redShotLabel != null)
            {
                redShotLabel.text = shots.ToString();
                redShotsDrawn = shots;
                if (config != null && config.enableDebugLogs)
                    DebugLog($"[CustomScoreboard] SetRedShots called with {shots}");
            }
            else
            {
                redShotsDrawn = -1;
                DebugWarning("[CustomScoreboard] SetRedShots called but redShotLabel is null");
            }
        }

        /// <summary>
        /// Puts both shot counts back to zero: the totals, the labels, the bank of shots left
        /// behind by players who have gone, and the per-player figures the bank is built from.
        ///
        /// One method because there are five places that start a fresh count - connecting to a
        /// server, warm-up, the first period, a game ending, leaving - and a reset that cleared
        /// the totals but not the bank would carry the last game's departed shots into the next.
        /// </summary>
        private void ResetShotTotals()
        {
            blueTeamShots = 0;
            redTeamShots = 0;
            departedBlueShots = 0;
            departedRedShots = 0;
            shotTallies.Clear();
            SetBlueShots(0);
            SetRedShots(0);
        }

        /// <summary>
        /// Decodes a logo PNG into a texture built for being drawn small.
        ///
        /// A crest is a few hundred pixels square and gets drawn into a 40-pixel chip, which is
        /// the one thing a plain bilinear texture is bad at: with no mip chain to fall back on,
        /// each screen pixel takes a single sample out of a much larger image and the result is
        /// a mush of whichever texels it happened to land on. The chain is built here rather than
        /// left to ImageConversion, which only keeps one if the texture it is handed already has
        /// one, and then sampled trilinear so the two nearest levels are blended instead of one
        /// being picked and stretched.
        ///
        /// The bias pulls the choice towards the sharper of those two levels. Straight trilinear
        /// is correct and looks soft; a crest is a flat shape with hard edges and reads better
        /// slightly over-sharp than slightly smeared.
        /// </summary>
        private static Texture2D LoadLogoTexture(byte[] fileData)
        {
            // Decoded without a chain first, so the pixels are exactly what is in the file.
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!decoded.LoadImage(fileData))
            {
                UnityEngine.Object.Destroy(decoded);
                return null;
            }

            var texture = new Texture2D(decoded.width, decoded.height, TextureFormat.RGBA32, true);
            texture.SetPixels32(decoded.GetPixels32());
            texture.Apply(true, false);
            UnityEngine.Object.Destroy(decoded);

            texture.filterMode = FilterMode.Trilinear;
            texture.mipMapBias = -0.5f;
            texture.anisoLevel = 9;
            // A crest drawn into a chip it does not fill would otherwise take its edge pixels
            // from the opposite edge of the image.
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        /// <summary>
        /// A logo texture by filename, from the first place it is found, cached for the session.
        /// Public so the config panel's PREVIEW window can draw the same crests through the same
        /// cache: the panel applies live now, and decoding a PNG on every slider tick would stutter.
        /// </summary>
        public Texture2D LoadLogoImage(string filename)
        {
            try
            {
                if (string.IsNullOrEmpty(filename)) return null;

                // Check texture cache first
                if (_textureCache.TryGetValue(filename, out Texture2D cachedTexture) && cachedTexture != null)
                {
                    return cachedTexture;
                }

                // A name that was looked for and not found is remembered too, because a MISS is
                // the expensive answer here: seven File.Exists calls down seven Path.Combine'd
                // candidate paths, and nothing was caching it. Three logos are asked for on every
                // rebuild, and the config panel rebuilds once per step of a slider drag - so a
                // scorebug configured with a logo file that is not installed, or with the field
                // left blank, was doing twenty-one filesystem probes per frame while a slider
                // moved. The panel's RESCAN clears this along with the textures.
                if (_missingTextures.Contains(filename)) return null;

                // Where the mod is installed (the DLL may sit in a B<version> sub-folder of it)
                string dllDirectory = ScoreboardPaths.DllDir;
                string modRoot = ScoreboardPaths.ModRoot;
                
                // Try multiple possible paths (new ModHub location first)
                string[] possiblePaths = new string[]
                {
                    Path.Combine(ScoreboardPaths.LogosDir, filename), // ModHub location (preferred)
                    Path.Combine(dllDirectory, "scorebuglogos", filename), // Next to DLL
                    Path.Combine(modRoot, "scorebuglogos", filename), // Mod folder
                    Path.Combine(Application.dataPath, "..", "config", "Scoreboard", "scorebuglogos", filename), // Legacy location
                    Path.Combine(Application.dataPath, "..", "Plugins", "Scoreboard", "scorebuglogos", filename), // In mod folder
                    Path.Combine(Application.dataPath, "..", "scorebuglogos", filename), // Game root
                    Path.Combine(Application.dataPath, "scorebuglogos", filename) // Data folder
                };

                foreach (string path in possiblePaths)
                {
                    if (File.Exists(path))
                    {
                        byte[] fileData = File.ReadAllBytes(path);
                        Texture2D texture = LoadLogoTexture(fileData);
                        if (texture == null) continue;

                        // Cache the texture
                        _textureCache[filename] = texture;
                        _missingTextures.Remove(filename);

                        if (config != null && config.enableDebugLogs)
                            DebugLog($"[CustomScoreboard] Loaded {filename} from {path}");
                        return texture;
                    }
                }

                _missingTextures.Add(filename);
                if (config != null && config.enableDebugLogs)
                    DebugWarning($"[CustomScoreboard] Could not find {filename} in any expected location");
            }
            catch (Exception ex)
            {
                // Not remembered as missing: the file may well be there and something else went
                // wrong (a file being written as it was read), and a retry costs one probe.
                DebugWarning($"[CustomScoreboard] Failed to load {filename}: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// Clears the texture cache to force reloading images from disk.
        /// Call this if user has updated logo files and wants to see changes.
        ///
        /// The crests on the bug point at these textures, so anything calling this while a
        /// scorebug is on screen has to hotswap or rebuild straight afterwards.
        /// </summary>
        public void ClearTextureCache()
        {
            // The textures themselves are destroyed, not just forgotten. A Texture2D decoded
            // from a file is native memory with a managed wrapper, and Unity does not reclaim it
            // when the wrapper is collected - so dropping the dictionary alone would let every
            // crest the session had decoded sit in video memory with nothing pointing at it.
            foreach (var texture in _textureCache.Values)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
            }
            _textureCache.Clear();

            // And the names that were looked for and not found, so this really is a fresh look:
            // a logo dropped into the folder since the last one has to be findable again.
            _missingTextures.Clear();

            DebugLog("[CustomScoreboard] Texture cache cleared");
        }

        public Color ParseHexColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            if (!hex.StartsWith("#")) hex = "#" + hex;
            return ColorUtility.TryParseHtmlString(hex, out var color) ? color : fallback;
        }

        // OnShootoutBegin, OnShootoutShooterOrder, OnShootoutShooterMessage, OnShootoutResultMessage moved to CustomBroadcastScoreboard.Shootout.cs

        // UpdateShootoutScoreboard, CheckShootoutWinner, OnShootoutWin, ShowShootoutWinAnimation moved to CustomBroadcastScoreboard.Stats.cs

        // OnFirstStarAnnounced, OnSecondStarAnnounced, OnThirdStarAnnounced moved to CustomBroadcastScoreboard.Stats.cs
        
        // UpdatePlayerShots, UpdateGoalieSaves moved to CustomBroadcastScoreboard.Stats.cs
        
        // ShowEndOfGameSummary, CreateTeamStatsColumn moved to CustomBroadcastScoreboard.GameSummary.cs

        // OnShootoutAttempt moved to CustomBroadcastScoreboard.Stats.cs

        // Helper methods moved to CustomBroadcastScoreboard.Helpers.cs

    }
}