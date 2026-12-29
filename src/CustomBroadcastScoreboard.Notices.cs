// CustomBroadcastScoreboard.Notices.cs - the referee's calls and the penalty clocks.
//
// On a server running oomtm450's Ruleset the scorebug grows a strip along its open edge: the row
// that a broadcast hangs a power play off. It is out while there is something to say and tucked
// away behind the bug when there is not, and it says one of two things:
//
//   a call        "OFFSIDE  TORONTO", in the colours of the team it is on. A delayed one stays out
//                 for as long as the referee's arm is up, and is answered by the call itself or
//                 by its being waved off.
//   the clocks    each team's half of the strip lists the penalties it is serving, and a team with
//                 none while the other has some is on the power play.
//
// A call covers the clocks for the few seconds it is up. Where the calls come from is
// Integration.RulesetMessages, and the clocks Integration.RulesetPenalties; without that mod on
// the server neither ever has anything and the strip never comes out.
//
// ONE STRIP, WHATEVER THE STYLE
//
// The strip is cut to the straight part of the edge the popups leave by, worked out from the
// style's own outline, so no bar style has to know about it. The exceptions are the tall columns,
// which have no edge wide enough: ScorebugMetrics.StripSideways gives each team a tab of its own
// out of the side instead. And a style with a panel of its own to put the calls in names it in
// ScorebugParts.NoticePanel, and they are drawn there rather than in the strip.
//
// Every other popup comes out from under the strip. Their wells are cut against the bug's own edge
// and carried down by however far the strip is out - see ShiftWells.

using System;
using System.Collections.Generic;
using CustomScoreboard.Integration;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    public partial class CustomBroadcastScoreboard
    {
        private const float StripRow = 18f;
        private const float NoticeRow = 20f;
        private const int StripMaxRows = 3;

        /// <summary>Narrower than this and a call is set over two lines.</summary>
        private const float NoticeOneLineWidth = 330f;

        /// <summary>How long an arm can stay up before the strip gives up on hearing the end of it.</summary>
        private const float DelayedLimit = 20f;

        private const string SidewaysWellClass = "popupWell--side";

        /// <summary>One strip and how far out it is.</summary>
        private sealed class InfoStrip
        {
            /// <summary>Whose it is, or None for the one that spans the bug.</summary>
            public PlayerTeam Team;
            public VisualElement Well;
            public VisualElement Body;
            public ScorebugPopupExit Exit;

            /// <summary>The strip's place along the edge, and its length along it.</summary>
            public float At, Length;

            /// <summary>How far out it is, and how far it is going.</summary>
            public float Depth, Target;

            /// <summary>What is written in it, so it is only drawn again when that changes.</summary>
            public string Key = "";
        }

        private readonly List<InfoStrip> _strips = new List<InfoStrip>();

        private readonly List<RulesetCall> _calls = new List<RulesetCall>();
        private RulesetCall _call;
        private float _callUntil;
        private RulesetCall _delayedCall;
        private float _delayedUntil;

        private List<RulesetPenalty> _penalties = new List<RulesetPenalty>();
        private List<RulesetPenalty> _penaltiesRead = new List<RulesetPenalty>();
        private readonly List<RulesetPenalty> _samplePenalties = new List<RulesetPenalty>();
        private float _sampleUntil;
        private float _nextPenaltyPoll;

        /// <summary>The clock labels in the strips as drawn, with the penalty each belongs to.</summary>
        private readonly List<KeyValuePair<Label, int>> _penaltyClocks = new List<KeyValuePair<Label, int>>();

        private string _panelKey = "";
        private GamePhase _noticePhase = GamePhase.None;
        private VisualElement _panelNotice;

        // ---------------- what there is to say ----------------

        /// <summary>A system line from the chat, which may or may not be one of Ruleset's.</summary>
        public void OnSystemMessage(string line)
        {
            RulesetCall call = RulesetMessages.Parse(line);
            if (call != null) AddCall(call);
        }

        private void AddCall(RulesetCall call)
        {
            if (config == null || !config.showRulesetCalls || !config.enablePopups) return;

            if (call.Team == PlayerTeam.None && call.Number >= 0) call.Team = TeamOfPlayer(call.Number, call.Name);

            bool answers = call.Settles(_delayedCall);
            if (answers) _delayedCall = null;

            switch (call.Kind)
            {
                case RulesetCallKind.Delayed:
                    if (!config.showDelayedCalls) return;
                    _delayedCall = call;
                    _delayedUntil = Time.unscaledTime + DelayedLimit;
                    return;
                case RulesetCallKind.WavedOff:
                    // The end of something that was never shown is not news.
                    if (!answers) return;
                    break;
                case RulesetCallKind.Called:
                    // The penalty itself, with the player's name on it, has a line of its own.
                    if (call.Title == "PENALTY") return;
                    break;
            }

            if (_calls.Count >= 4) _calls.RemoveAt(0);
            _calls.Add(call);
        }

        /// <summary>
        /// The team a player is on, for the lines that name a player and not a team. By number and
        /// name, since both teams can have an 11.
        /// </summary>
        private static PlayerTeam TeamOfPlayer(int number, string name)
        {
            PlayerTeam byNumber = PlayerTeam.None;
            int found = 0;
            foreach (Player player in GameAccess.Players)
            {
                if (player == null || player.Number != number) continue;
                if (player.Team != PlayerTeam.Blue && player.Team != PlayerTeam.Red) continue;
                if (string.Equals(player.Username.ToString(), name, StringComparison.Ordinal)) return player.Team;
                byNumber = player.Team;
                found++;
            }
            return found == 1 ? byNumber : PlayerTeam.None;
        }

        private static string NameOfPlayer(PlayerTeam team, int number)
        {
            foreach (Player player in GameAccess.Players)
                if (player != null && player.Team == team && player.Number == number)
                    return player.Username.ToString();
            return null;
        }

        private static float HoldSeconds(RulesetCall call)
        {
            switch (call.Kind)
            {
                case RulesetCallKind.WavedOff: return 2.5f;
                case RulesetCallKind.Penalty: return 5.5f;
                case RulesetCallKind.Called: return 4f;
                default: return 3.5f;
            }
        }

        /// <summary>Forgets every call and penalty: the server they came from is gone.</summary>
        private void ClearNotices()
        {
            _calls.Clear();
            _call = null;
            _delayedCall = null;
            _penalties.Clear();
            _samplePenalties.Clear();
        }

        /// <summary>One frame of the strip. Nothing is drawn unless what it says has changed.</summary>
        private void TickNotices()
        {
            if (config == null || scoreboardContainer == null || _strips.Count == 0)
            {
                RulesetPenalties.HideLabels(false); // no scorebug to show them instead
                return;
            }

            float now = Time.unscaledTime;
            if (_call != null && now >= _callUntil) _call = null;
            if (_call == null && _calls.Count > 0)
            {
                _call = _calls[0];
                _calls.RemoveAt(0);
                // Hurried along when more are waiting: a penalty often comes with two or three
                // lines at once.
                _callUntil = now + HoldSeconds(_call) * (_calls.Count > 0 ? 0.6f : 1f);
            }
            if (_delayedCall != null && now >= _delayedUntil) _delayedCall = null;

            // A whistle for anything else ends a delayed call as well, and Ruleset says nothing
            // about it then: its offside would have stayed up through the face-off.
            if (currentPhase != _noticePhase)
            {
                _noticePhase = currentPhase;
                if (currentPhase != GamePhase.Play) _delayedCall = null;
            }

            if (now >= _nextPenaltyPoll)
            {
                _nextPenaltyPoll = now + 0.25f;
                PollPenalties(now);
            }

            DrawStrips();
            MoveStrips(Time.unscaledDeltaTime);
        }

        private void PollPenalties(float now)
        {
            bool wanted = config.showPenaltyClocks && config.enableCustomScoreboard;
            RulesetPenalties.HideLabels(wanted && config.hideRulesetPenaltyLabels);

            if (_samplePenalties.Count > 0)
            {
                _penalties.Clear();
                foreach (RulesetPenalty sample in _samplePenalties)
                {
                    RulesetPenalty running = sample;
                    running.SecondsLeft = sample.SecondsLeft - (SampleSeconds - (_sampleUntil - now));
                    if (running.SecondsLeft > 0f && now < _sampleUntil) _penalties.Add(running);
                }
                if (now >= _sampleUntil) _samplePenalties.Clear();
            }
            else if (!wanted) _penalties.Clear();
            else if (RulesetPenalties.TryRead(_penaltiesRead))
            {
                var last = _penalties;
                _penalties = _penaltiesRead;
                _penaltiesRead = last;
            }

            foreach (KeyValuePair<Label, int> clock in _penaltyClocks)
                if (clock.Value < _penalties.Count) clock.Key.text = Clock(_penalties[clock.Value].SecondsLeft);
        }

        private static string Clock(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (whole / 60) + ":" + (whole % 60).ToString("00");
        }

        // ---------------- the strips ----------------

        /// <summary>
        /// Makes the strips for a scorebug that has just been built. One that was out stays out,
        /// so changing a colour during a power play does not send it in and out again.
        /// </summary>
        private void BuildStrips()
        {
            float was = _strips.Count == 1 ? _strips[0].Depth : 0f;
            _strips.Clear();
            _penaltyClocks.Clear();
            _panelKey = "";
            _panelNotice = null;

            if (Metrics.StripSideways)
            {
                AddStrip(PlayerTeam.Blue);
                AddStrip(PlayerTeam.Red);
            }
            else AddStrip(PlayerTeam.None).Depth = was;

            PlaceStrips();
            DrawStrips();
            MoveStrips(0f);
        }

        private InfoStrip AddStrip(PlayerTeam team)
        {
            var strip = new InfoStrip { Team = team, Well = new VisualElement() };
            strip.Well.name = "infoStrip";
            strip.Well.style.position = Position.Absolute;
            strip.Well.style.overflow = Overflow.Hidden;
            strip.Well.pickingMode = PickingMode.Ignore;
            _strips.Add(strip);
            InsertPopupWell(strip.Well);
            return strip;
        }

        /// <summary>
        /// Works out where the strips belong. Again whenever the popups are, because the bug can
        /// change which way it sends them without being rebuilt.
        /// </summary>
        private void PlaceStrips()
        {
            foreach (InfoStrip strip in _strips)
            {
                bool blue = strip.Team == PlayerTeam.Blue;
                if (strip.Team == PlayerTeam.None)
                {
                    strip.Exit = Metrics.PopupsSlideUp ? ScorebugPopupExit.Up : ScorebugPopupExit.Down;
                    strip.At = Metrics.StripLeft;
                    strip.Length = Metrics.StripWidth;
                }
                else
                {
                    strip.Exit = blue ? Metrics.BlueStripExit : Metrics.RedStripExit;
                    strip.At = blue ? Metrics.BlueStripTop : Metrics.RedStripTop;
                    strip.Length = ScorebugMetrics.StripTabWidth;
                }
                strip.Key = ""; // drawn again: its colours or its corners may be out of date
            }
            _panelKey = null; // the same, and not "" - that is what no call looks like
        }

        private void MoveStrips(float dt)
        {
            foreach (InfoStrip strip in _strips)
            {
                strip.Depth = Mathf.Abs(strip.Target - strip.Depth) < 0.3f
                    ? strip.Target
                    : Mathf.Lerp(strip.Depth, strip.Target, 1f - Mathf.Exp(-13f * dt));

                bool shown = strip.Depth > 0f && strip.Body != null;
                strip.Well.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) { if (strip.Body != null && strip.Target <= 0f) DropBody(strip); }
                else PlaceStripWell(strip);

                if (strip.Team == PlayerTeam.None)
                    ShiftWells(strip.Exit == ScorebugPopupExit.Up ? -strip.Depth : strip.Depth);
            }
        }

        private void PlaceStripWell(InfoStrip strip)
        {
            IStyle well = strip.Well.style;
            if (ScorebugMetrics.IsSideways(strip.Exit))
            {
                well.top = strip.At;
                well.height = strip.Body.style.height;
                well.left = strip.Exit == ScorebugPopupExit.Right ? Metrics.Width : -strip.Depth;
                well.width = strip.Depth;
                return;
            }
            well.left = strip.At;
            well.width = strip.Length;
            well.top = strip.Exit == ScorebugPopupExit.Up ? -strip.Depth : Mathf.Max(0f, Metrics.PopupSlideTo);
            well.height = strip.Depth;
        }

        private float _wellShift;

        /// <summary>
        /// Carries every popup that leaves by the strip's edge out to the far side of the strip.
        /// The wells rather than the popups: a popup is clipped to its well, so moving the well is
        /// what makes it come out from under the strip and not from under the bug.
        /// </summary>
        private void ShiftWells(float by)
        {
            if (by == _wellShift) return;
            _wellShift = by;
            foreach (VisualElement child in scoreboardContainer.Children())
                if (child.name == PopupWellName) ShiftWell(child);
        }

        private void ShiftWell(VisualElement well)
        {
            float by = well.ClassListContains(SidewaysWellClass) ? 0f : _wellShift;
            well.style.translate = new StyleTranslate(new Translate(0f, by));
        }

        // ---------------- what is written in them ----------------

        private void DrawStrips()
        {
            RulesetCall call = _call ?? _delayedCall;
            bool panel = _parts != null && _parts.NoticePanel != null;
            if (panel) DrawPanelNotice(call);

            foreach (InfoStrip strip in _strips)
            {
                // Beside a column a call goes in the tab of the team it is on. One that is on
                // nobody in particular goes in the first.
                bool here = call != null && !panel && (strip.Team == PlayerTeam.None || strip.Team == call.Team
                    || (call.Team == PlayerTeam.None && strip.Team == PlayerTeam.Blue));

                string key = here ? CallKey(call) : PenaltyKey(strip.Team);
                if (key == strip.Key) continue;
                strip.Key = key;

                if (key.Length == 0) { strip.Target = 0f; continue; }

                DropBody(strip);
                VisualElement body = here ? CallBody(call, strip) : PenaltyBody(strip);
                strip.Body = body;
                strip.Well.Add(body);
                Style.ShapePopup(body, config, strip.Exit);

                // Pinned to the far edge of the well, so that the well opening looks like the
                // strip coming out of the bug.
                bool sideways = ScorebugMetrics.IsSideways(strip.Exit);
                body.style.position = Position.Absolute;
                if (strip.Exit == ScorebugPopupExit.Down) body.style.bottom = 0f;
                else if (strip.Exit == ScorebugPopupExit.Up) body.style.top = 0f;
                else if (strip.Exit == ScorebugPopupExit.Left) body.style.left = 0f;
                else body.style.right = 0f;
                strip.Target = sideways ? strip.Length : body.style.height.value.value;

                ScorebugTextOutline.ApplyToTree(body, config);
                MemeText.Dress(body, config);
            }
        }

        private void DropBody(InfoStrip strip)
        {
            if (strip.Body == null) return;
            _penaltyClocks.RemoveAll(clock => strip.Body.Contains(clock.Key));
            strip.Body.RemoveFromHierarchy();
            strip.Body = null;
        }

        private static string CallKey(RulesetCall call)
        {
            return "call " + call.Kind + call.Team + call.Title + call.Number;
        }

        /// <summary>Which penalties a strip is showing, or empty for none: everything but the time.</summary>
        private string PenaltyKey(PlayerTeam team)
        {
            string key = "";
            foreach (RulesetPenalty p in _penalties)
                if (team == PlayerTeam.None || p.Team == team) key += p.Team + p.Position + p.Number + ";";
            return key;
        }

        private Color FurnitureFill { get { return ScorebugStyle.Hex(config.periodBoxColorHex, new Color(0.1f, 0.1f, 0.1f, 1f)); } }
        private Color FurnitureText { get { return ScorebugStyle.Hex(config.periodTextColorHex, Color.white); } }

        /// <summary>The strip with the clocks in it.</summary>
        private VisualElement PenaltyBody(InfoStrip strip)
        {
            if (strip.Team != PlayerTeam.None)
            {
                VisualElement tab = PenaltyHalf(strip.Team, strip.Length, strip.Exit == ScorebugPopupExit.Left);
                tab.style.height = PenaltyRows(strip.Team) * StripRow;
                return tab;
            }

            int blue = PenaltyRows(PlayerTeam.Blue), red = PenaltyRows(PlayerTeam.Red);
            float height = Mathf.Max(blue, red) * StripRow;
            var body = ScorebugStyle.Box(strip.Length, height, Color.clear);
            body.style.flexDirection = FlexDirection.Row;
            body.style.overflow = Overflow.Hidden;

            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
            {
                float half = strip.Length / 2f;
                VisualElement side = (team == PlayerTeam.Blue ? blue : red) > 0
                    ? PenaltyHalf(team, half, team == PlayerTeam.Red)
                    : PowerPlayHalf(team, half);
                side.style.height = height;
                body.Add(side);
            }
            return body;
        }

        private int PenaltyRows(PlayerTeam team)
        {
            int rows = 0;
            foreach (RulesetPenalty p in _penalties) if (p.Team == team) rows++;
            return Mathf.Min(rows, StripMaxRows);
        }

        /// <summary>One team's penalties, a row each: who, and how long is left.</summary>
        private VisualElement PenaltyHalf(PlayerTeam team, float width, bool barOnRight)
        {
            var half = ScorebugStyle.Box(width, StripRow, ScorebugStyle.Faded(FurnitureFill, config));
            half.style.flexDirection = FlexDirection.Column;
            half.style.justifyContent = Justify.FlexStart;
            half.style.overflow = Overflow.Hidden;
            half.Add(TeamBar(team, barOnRight));

            int rows = 0;
            for (int i = 0; i < _penalties.Count && rows < StripMaxRows; i++)
            {
                RulesetPenalty p = _penalties[i];
                if (p.Team != team) continue;
                rows++;

                var row = ScorebugStyle.Box(width, StripRow, Color.clear);
                row.style.flexDirection = FlexDirection.Row;
                row.style.paddingLeft = 9f;
                row.style.paddingRight = 9f;

                string name = NameOfPlayer(team, p.Number);
                Label who = StripText("#" + p.Number + " " + (string.IsNullOrEmpty(name) ? p.Position : name.ToUpperInvariant()),
                    11, FurnitureText, false);
                who.style.flexGrow = 1f;
                who.style.flexShrink = 1f;
                who.style.flexBasis = 0f;
                who.style.unityTextAlign = TextAnchor.MiddleLeft;
                Label clock = StripText(Clock(p.SecondsLeft), 12, FurnitureText, true);
                clock.style.marginLeft = 6f;

                row.Add(who);
                row.Add(clock);
                half.Add(row);
                _penaltyClocks.Add(new KeyValuePair<Label, int>(clock, i));
            }
            return half;
        }

        /// <summary>The other half of the strip, for the team with the extra man.</summary>
        private VisualElement PowerPlayHalf(PlayerTeam team, float width)
        {
            var half = ScorebugStyle.Box(width, StripRow, ScorebugStyle.Faded(GetTeamColor(team), config));
            half.style.overflow = Overflow.Hidden;
            half.Add(StripText("POWER PLAY", width < 110f ? 9 : 11, GetTeamTextColor(team), true));
            return half;
        }

        /// <summary>A thin bar in a team's colour down one end of its strip.</summary>
        private VisualElement TeamBar(PlayerTeam team, bool onRight)
        {
            var bar = new VisualElement();
            bar.style.position = Position.Absolute;
            bar.style.top = 0f;
            bar.style.bottom = 0f;
            bar.style.width = 4f;
            if (onRight) bar.style.right = 0f;
            else bar.style.left = 0f;
            bar.style.backgroundColor = ScorebugStyle.Faded(GetTeamColor(team), config);
            bar.pickingMode = PickingMode.Ignore;
            return bar;
        }

        /// <summary>
        /// The strip with a call in it: filled with the team's colour once it is official, and in
        /// the bug's own dark tone with the team at its ends while it is only an arm in the air.
        /// </summary>
        private VisualElement CallBody(RulesetCall call, InfoStrip strip)
        {
            bool official = call.Team != PlayerTeam.None
                && (call.Kind == RulesetCallKind.Called || call.Kind == RulesetCallKind.Penalty
                    || call.Kind == RulesetCallKind.NoGoal);
            bool twoLines = strip.Length < NoticeOneLineWidth;

            Color fill = official ? GetTeamColor(call.Team) : FurnitureFill;
            Color text = official ? GetTeamTextColor(call.Team) : FurnitureText;

            var body = ScorebugStyle.Box(strip.Length, twoLines ? NoticeRow * 1.7f : NoticeRow,
                ScorebugStyle.Faded(fill, config));
            body.style.overflow = Overflow.Hidden;
            if (!official && call.Team != PlayerTeam.None)
            {
                body.Add(TeamBar(call.Team, false));
                body.Add(TeamBar(call.Team, true));
            }
            WriteCall(body, call, twoLines, text, text, 12, 11);
            return body;
        }

        /// <summary>A call written into a block, on one line or two.</summary>
        private void WriteCall(VisualElement into, RulesetCall call, bool twoLines, Color titleColor, Color detailColor,
            int titleSize, int detailSize, bool names = true)
        {
            into.style.flexDirection = twoLines ? FlexDirection.Column : FlexDirection.Row;
            into.style.alignItems = Align.Center;
            into.style.justifyContent = Justify.Center;
            into.style.paddingLeft = 8f;
            into.style.paddingRight = 8f;

            Label title = StripText(TitleOf(call), titleSize, titleColor, true);
            into.Add(title);

            string detail = DetailOf(call, names);
            if (detail.Length == 0) return;
            Label who = StripText(detail, detailSize, detailColor, false);
            who.style.flexShrink = 1f;
            who.style.maxWidth = Length.Percent(100f);
            if (!twoLines) who.style.marginLeft = 10f;
            into.Add(who);
        }

        private static string TitleOf(RulesetCall call)
        {
            switch (call.Kind)
            {
                case RulesetCallKind.Delayed: return "DELAYED " + call.Title;
                case RulesetCallKind.WavedOff: return call.Title + " WAVED OFF";
                case RulesetCallKind.Called: return (string.IsNullOrEmpty(call.Note) ? "" : call.Note + " ") + call.Title;
                default: return call.Title;
            }
        }

        private string DetailOf(RulesetCall call, bool names)
        {
            bool noTeam = call.Team == PlayerTeam.None;
            if (call.Number < 0) return noTeam ? "" : GetTeamName(call.Team).Trim().ToUpperInvariant();

            string text = noTeam ? "" : ScorebugStyle.Abbreviation(config, call.Team == PlayerTeam.Blue).ToUpperInvariant();
            if (text.Length > 0) text += " ";
            text += "#" + call.Number;
            if (names) text += " " + (call.Name ?? "").ToUpperInvariant();
            if (call.Seconds > 0) text += "  " + Clock(call.Seconds);
            if (call.Kind == RulesetCallKind.FaceoffViolation && !string.IsNullOrEmpty(call.Note))
                text += "  " + call.Note;
            return text;
        }

        /// <summary>
        /// Text for the strip: the scorebug's font with none of the room the game's theme puts
        /// round a label, and cut short with dots rather than running out of the strip.
        /// </summary>
        private Label StripText(string text, int size, Color color, bool bold)
        {
            Label label = ScorebugStyle.Text(text, size, color, GetUIFont(), TextAnchor.MiddleCenter, bold);
            ScorebugStyle.Tighten(label);
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.flexShrink = 0f;
            return label;
        }

        /// <summary>
        /// A call in the panel the style keeps for them, over whatever is usually in it.
        /// </summary>
        private void DrawPanelNotice(RulesetCall call)
        {
            string key = call == null ? "" : CallKey(call);
            if (key == _panelKey) return;
            _panelKey = key;

            if (_panelNotice != null) _panelNotice.RemoveFromHierarchy();
            _panelNotice = null;
            if (_parts.NoticeReplaces != null)
                _parts.NoticeReplaces.style.visibility = call == null ? Visibility.Visible : Visibility.Hidden;
            if (call == null)
            {
                HideLogoUnderNotice();
                return;
            }

            var notice = new VisualElement();
            notice.style.position = Position.Absolute;
            notice.style.left = 0f;
            notice.style.right = 0f;
            notice.style.top = 0f;
            notice.style.bottom = 0f;
            notice.pickingMode = PickingMode.Ignore;
            WriteCall(notice, call, _parts.NoticeTwoLines, _parts.NoticeColor, _parts.NoticeColor,
                _parts.NoticeSize, Mathf.Max(8, _parts.NoticeSize - 1), _parts.NoticeNames);
            _parts.NoticePanel.Add(notice);
            _panelNotice = notice;
            HideLogoUnderNotice();
            ScorebugTextOutline.ApplyToTree(notice, config);
            MemeText.Dress(notice, config);
        }

        /// <summary>
        /// The league logo out of the way of a call written where it sits. Asked again whenever
        /// the logo is made, which a rebuild does after the call is already up.
        /// </summary>
        private void HideLogoUnderNotice()
        {
            if (leagueLogo == null || !_parts.NoticeReplacesLeagueLogo) return;
            leagueLogo.style.visibility = _panelNotice != null ? Visibility.Hidden : Visibility.Visible;
        }

        // ---------------- for the TESTS buttons ----------------

        private const float SampleSeconds = 20f;
        private int _sampleCall;

        /// <summary>Shows the next in a run of made-up calls, one per press.</summary>
        public void TestRulesetCall()
        {
            string[] lines =
            {
                "OFFSIDE BLUE TEAM", "OFFSIDE BLUE TEAM CALLED",
                "ICING RED TEAM", "ICING RED TEAM CALLED OFF",
                "Penalty #11 Sample Player, 120 seconds for Tripping on #7 Somebody",
                "GOALIE INTERFERENCE RED TEAM CALLED"
            };
            _calls.Clear();
            _call = null;
            RulesetCall call = RulesetMessages.Parse(lines[_sampleCall % lines.Length]);
            if (call.Kind == RulesetCallKind.Penalty && TeamOfPlayer(call.Number, call.Name) == PlayerTeam.None)
                call.Team = PlayerTeam.Red;
            _sampleCall++;
            AddCall(call);
        }

        /// <summary>
        /// Runs three made-up penalties for twenty seconds, one of which ends on the way: both
        /// teams short, then a power play. Pressed again, takes them off.
        /// </summary>
        public void TestPenaltyClocks()
        {
            if (_samplePenalties.Count > 0)
            {
                _samplePenalties.Clear();
                _penalties.Clear();
                return;
            }
            _sampleUntil = Time.unscaledTime + SampleSeconds;
            _nextPenaltyPoll = 0f;
            _samplePenalties.Add(new RulesetPenalty { Team = PlayerTeam.Blue, Position = "LW", Number = 11, SecondsLeft = 103f });
            _samplePenalties.Add(new RulesetPenalty { Team = PlayerTeam.Blue, Position = "RD", Number = 4, SecondsLeft = 64f });
            _samplePenalties.Add(new RulesetPenalty { Team = PlayerTeam.Red, Position = "C", Number = 87, SecondsLeft = 9f });
        }
    }
}
