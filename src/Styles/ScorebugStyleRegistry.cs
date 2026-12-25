// ScorebugStyleRegistry.cs - the registered scorebug layouts, keyed by the id stored in the
// config file. Classic is first and is the fallback: an id this build does not know (a config
// written by a newer build, a hand-edited file, a typo in a shared pack) resolves to classic and
// says so once, rather than throwing or leaving the user with no scorebug at all.

using System.Collections.Generic;
using UnityEngine;

namespace CustomScoreboard.UI
{
    public static class ScorebugStyleRegistry
    {
        /// <summary>The default style, and the fallback for an id nothing matches.</summary>
        public static readonly ScorebugStyle Classic = new ClassicScorebugStyle();

        /// <summary>The id written into a fresh config.</summary>
        public const string DefaultId = "classic";

        private static readonly List<ScorebugStyle> _all = new List<ScorebugStyle>
        {
            Classic,
            new CenterClockScorebugStyle(),
            new StackedScorebugStyle(),
            new VerticalScorebugStyle(),
            new CompactScorebugStyle(),
            new PillScorebugStyle(),
            new MinimalScorebugStyle(),
            new TouchlineScorebugStyle(),
            new HoopsScorebugStyle(),
            new ShieldScorebugStyle(),
            new GridironScorebugStyle(),
            new BallparkScorebugStyle(),
            new GlassScorebugStyle(),
            new PrimetimeScorebugStyle(),
            new NetworkScorebugStyle(),
            new FadeScorebugStyle()
        };

        private static Dictionary<string, ScorebugStyle> _byId;

        /// <summary>Every registered style, in the order the STYLE picker lists them.</summary>
        public static IList<ScorebugStyle> All { get { return _all; } }

        private static Dictionary<string, ScorebugStyle> ById
        {
            get
            {
                if (_byId == null)
                {
                    _byId = new Dictionary<string, ScorebugStyle>(System.StringComparer.OrdinalIgnoreCase);
                    foreach (var style in _all) _byId[style.Id] = style;
                }
                return _byId;
            }
        }

        // One warning per unknown id, not one per rebuild: a config naming a style this build does
        // not have would otherwise log on every colour change for the whole session.
        private static readonly HashSet<string> _warned = new HashSet<string>();

        /// <summary>
        /// The style for an id. Never null: an empty, missing or unknown id gives classic.
        /// </summary>
        public static ScorebugStyle Resolve(string styleId)
        {
            if (string.IsNullOrEmpty(styleId)) return Classic;

            ScorebugStyle style;
            if (ById.TryGetValue(styleId, out style)) return style;

            if (_warned.Add(styleId))
            {
                Debug.LogWarning("[Scoreboard] Unknown scorebug style \"" + styleId
                    + "\"; using " + Classic.DisplayName + ". Pick one under the STYLES tab.");
            }
            return Classic;
        }

        /// <summary>Display names, in picker order.</summary>
        public static List<string> DisplayNames()
        {
            var names = new List<string>(_all.Count);
            foreach (var style in _all) names.Add(style.DisplayName);
            return names;
        }

        /// <summary>The style a display name belongs to, or classic.</summary>
        public static ScorebugStyle ByDisplayName(string displayName)
        {
            if (!string.IsNullOrEmpty(displayName))
                foreach (var style in _all)
                    if (style.DisplayName == displayName) return style;
            return Classic;
        }

        /// <summary>
        /// The display names of every style that draws a feature, for telling the user which
        /// styles a disabled row belongs to.
        /// </summary>
        public static string StylesWith(ScorebugFeature feature)
        {
            var names = new List<string>();
            foreach (var style in _all)
                if (style.Supports(feature)) names.Add(style.DisplayName);
            return names.Count == 0 ? "no styles" : string.Join(", ", names.ToArray());
        }
    }
}
