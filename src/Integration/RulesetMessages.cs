// RulesetMessages.cs - reads the Ruleset mod's calls out of the chat.
//
// oomtm450's Ruleset is a server mod: it watches for offsides, icings, high sticks, goalie
// interference and penalties, and announces every one of them as a system line in the chat. Those
// lines are the whole of what this needs. They are sent to everybody, they are the same on every
// server that runs the mod, and reading them needs nothing referenced - with no Ruleset on the
// server the lines simply never come.
//
// Ruleset's own client half keeps the delayed and the waved-off ones out of the chat, since it draws
// a referee for those. So they are read as they arrive, before it throws them away.
//
// Only system lines are ever handed in here (see Scoreboard_ClientMod.Chat_Arriving_Prefix), so a
// player typing "ICING BLUE TEAM CALLED" in the chat does not get it onto anybody's scorebug.
//
// The penalty clocks are not in the chat. RulesetPenalties has those.

using System.Globalization;
using System.Text.RegularExpressions;

namespace CustomScoreboard.Integration
{
    internal enum RulesetCallKind
    {
        /// <summary>An arm is up: the play goes on until it is called or waved off.</summary>
        Delayed,
        WavedOff,
        Called,
        Penalty,
        PenaltyOver,
        NoGoal,
        OwnGoal,
        FaceoffViolation,
        PlayDead
    }

    /// <summary>One line of the referee's, taken apart.</summary>
    internal sealed class RulesetCall
    {
        public RulesetCallKind Kind;

        /// <summary>What was called, in capitals: "OFFSIDE", "TRIPPING".</summary>
        public string Title;

        /// <summary>The team it was called on, or None when the line does not say.</summary>
        public PlayerTeam Team;

        /// <summary>The player it is about, by number and name. Minus one for a team call.</summary>
        public int Number = -1;
        public string Name;

        /// <summary>Length of a penalty, or zero.</summary>
        public int Seconds;

        /// <summary>Anything more there is to say: "INTENTIONAL", or "2/3" for faceoff violations.</summary>
        public string Note;

        /// <summary>Whether a call answers a delayed one: the same rule on the same team.</summary>
        public bool Settles(RulesetCall delayed)
        {
            return delayed != null && delayed.Title == Title && delayed.Team == Team;
        }
    }

    internal static class RulesetMessages
    {
        private const RegexOptions Options = RegexOptions.CultureInvariant;

        // "OFFSIDE BLUE TEAM", then "... CALLED OFF" or "INTENTIONAL OFFSIDE BLUE TEAM CALLED BY #9 Ref".
        private static readonly Regex Call = new Regex(
            @"^(INTENTIONAL )?(OFFSIDE|ICING|HIGH STICK|GOALIE INTERFERENCE|OUT OF BOUNDS|PENALTY)"
            + @"(?: (BLUE|RED) TEAM)?(?: (CALLED OFF|CALLED))?(?: BY #\d+ .*)?$", Options);

        // "Penalty #11 Name (served by #4 Other), 120 seconds for Tripping on #7 Third, called by #9 Ref".
        private static readonly Regex Penalty = new Regex(
            @"^Penalty #(\d+) (.+?)(?: \(served by #\d+ .+?\))?, (\d+) seconds for ([A-Za-z ]+?)"
            + @"(?: on #\d+ .+?)?(?:, called by #\d+ .+)?$", Options);

        private static readonly Regex Over = new Regex(@"^PENALTY #(\d+) (.+) OVER$", Options);

        private static readonly Regex Violation = new Regex(
            @"^Faceoff Violation: #(\d+) (.+) touched puck before ice! .*\((\d+/\d+)\)$", Options);

        private static readonly Regex Frozen = new Regex(
            @"^PENALTY: #(\d+) (.+) has \d+ faceoff violations!", Options);

        private static readonly Regex Disallowed = new Regex(
            @"^#\d+ .+ DISALLOWED (BLUE|RED) TEAM GOAL$", Options);

        private static readonly Regex OwnGoal = new Regex(@"^OWN GOAL BY #(\d+) (.+)$", Options);

        private static readonly Regex Dead = new Regex(@"^#(\d+) (.+) CALLED THE PLAY DEAD$", Options);

        /// <summary>
        /// The call in a system line, or null when it is not one of Ruleset's - or is one that
        /// says again what the line before it already said.
        /// </summary>
        public static RulesetCall Parse(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            line = line.Trim();

            Match m = Call.Match(line);
            if (m.Success)
            {
                var call = new RulesetCall
                {
                    Title = m.Groups[2].Value,
                    Team = TeamOf(m.Groups[3].Value),
                    Kind = m.Groups[4].Value == "CALLED" ? RulesetCallKind.Called
                        : m.Groups[4].Success ? RulesetCallKind.WavedOff
                        : RulesetCallKind.Delayed
                };
                // An intentional offside is only known to be one when it is called, and has to
                // go on answering the delayed call that came first.
                if (m.Groups[1].Success) call.Note = "INTENTIONAL";
                return call;
            }

            m = Penalty.Match(line);
            if (m.Success)
            {
                var call = Player(RulesetCallKind.Penalty, m.Groups[4].Value.ToUpperInvariant(), m);
                int seconds;
                if (int.TryParse(m.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out seconds))
                    call.Seconds = seconds;
                return call;
            }

            m = Over.Match(line);
            if (m.Success) return Player(RulesetCallKind.PenaltyOver, "PENALTY OVER", m);

            m = Violation.Match(line);
            if (m.Success)
            {
                var call = Player(RulesetCallKind.FaceoffViolation, "FACEOFF VIOLATION", m);
                call.Note = m.Groups[3].Value;
                return call;
            }

            m = Frozen.Match(line);
            if (m.Success) return Player(RulesetCallKind.FaceoffViolation, "FACEOFF PENALTY", m);

            m = Disallowed.Match(line);
            if (m.Success)
                return new RulesetCall
                {
                    Kind = RulesetCallKind.NoGoal, Title = "NO GOAL", Team = TeamOf(m.Groups[1].Value)
                };

            m = OwnGoal.Match(line);
            if (m.Success) return Player(RulesetCallKind.OwnGoal, "OWN GOAL", m);

            m = Dead.Match(line);
            if (m.Success) return Player(RulesetCallKind.PlayDead, "PLAY DEAD", m);

            return null;
        }

        private static RulesetCall Player(RulesetCallKind kind, string title, Match m)
        {
            int number;
            if (!int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out number))
                number = -1;
            return new RulesetCall
            {
                Kind = kind, Title = title, Team = PlayerTeam.None, Number = number, Name = m.Groups[2].Value
            };
        }

        private static PlayerTeam TeamOf(string word)
        {
            return word == "BLUE" ? PlayerTeam.Blue : word == "RED" ? PlayerTeam.Red : PlayerTeam.None;
        }
    }
}
