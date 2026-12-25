using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What a script of ours belongs to: an object that is used, an area of hexes, or a whole map.</summary>
    public enum ScriptHome { Object, Area, Map }

    /// <summary>When a rule is looked at. The first one is for objects, the next two for areas, the rest for maps.</summary>
    public enum RuleStart { Used, WalksIn, AnyoneWalksIn, Enters, AWhileAfter, EveryMinute, Leaves }

    /// <summary>What the map's script does with the light.</summary>
    public enum MapLight { Leave, TimeOfDay, Always }

    /// <summary>
    /// The parts of a script that belong to an area or a map, where every rule that passes happens. What it remembers is kept in local variables;
    /// a map script has none, because the game refuses them there, so it takes variables of the map.
    /// </summary>
    public static class PlaceRules
    {
        public static readonly RuleStart[] OfArea = { RuleStart.WalksIn, RuleStart.AnyoneWalksIn };
        public static readonly RuleStart[] OfMap = { RuleStart.Enters, RuleStart.AWhileAfter, RuleStart.EveryMinute, RuleStart.Leaves };

        public static string NameOf(RuleStart s)
        {
            switch (s)
            {
                case RuleStart.WalksIn: return "The player walks in";
                case RuleStart.AnyoneWalksIn: return "Anyone walks in";
                case RuleStart.Enters: return "The player arrives";
                case RuleStart.AWhileAfter: return "A while after the player arrives";
                case RuleStart.EveryMinute: return "About every minute";
                case RuleStart.Leaves: return "The player leaves";
                default: return "The object is used";
            }
        }

        public static RuleStart[] StartsOf(ScriptHome home)
        {
            return home == ScriptHome.Area ? OfArea : home == ScriptHome.Map ? OfMap : new[] { RuleStart.Used };
        }

        /// <summary>Rules that wait some minutes before they happen again, each with a number of its own to remember when that was.</summary>
        public static List<SceneryRule> Pausing(SceneryScript s) { return s.Rules.Where(r => s.Home != ScriptHome.Object && !r.Once && r.Pause > 0).ToList(); }

        /// <summary>
        /// Rules that wait after the player arrived. Each remembers when the wait is over, because the game forgets a map's timers when it is loaded.
        /// </summary>
        public static List<SceneryRule> Waiting(SceneryScript s)
        {
            return s.Rules.Where(r => s.Home == ScriptHome.Map && r.Start == RuleStart.AWhileAfter).ToList();
        }

        /// <summary>How many numbers the script has to remember: the rules that worked are flags in one, and each pause and each wait needs one.</summary>
        public static int Slots(SceneryScript s) { return 1 + Pausing(s).Count + Waiting(s).Count; }

        /// <summary>The start of a new script for an area or a map, with one rule.</summary>
        public static SceneryScript Create(ScriptHome home, string title, string name)
        {
            var s = new SceneryScript { Home = home, Title = title, Name = name };
            AddTo(s);
            return s;
        }

        public static SceneryRule AddTo(SceneryScript s)
        {
            SceneryRule r = s.AddRule();
            if (r == null || s.Home == ScriptHome.Object) return r;
            r.Pid = 0;
            r.UsedUp = false;
            r.Start = StartsOf(s.Home)[0];
            return r;
        }

        /// <summary>What stops one rule of an area or a map from working.</summary>
        public static IEnumerable<string> Problems(SceneryScript s, SceneryRule r)
        {
            if (!StartsOf(s.Home).Contains(r.Start)) yield return "choose when it happens.";
            if (r.Start == RuleStart.AWhileAfter && (r.Seconds < 1 || r.Seconds > 3600)) yield return "it can wait 1 to 3600 seconds.";
            if (r.Pause < 0) yield return "the pause cannot be below 0.";
            if (r.Start == RuleStart.Enters && (r.Goes == PlayerGoes.Map || Leaves(r)))
                yield return "the player cannot be sent to another map while this one is still opening. Choose \"" + NameOf(RuleStart.AWhileAfter) + "\".";
            if (r.Start == RuleStart.Leaves && (r.Goes != PlayerGoes.Nowhere || Leaves(r))) yield return "the player is already on the way out, so they cannot be sent anywhere.";
            // The game does these after the script, and by then the next map is open and this one is gone.
            if (r.Start == RuleStart.Leaves && Has(r, ActionKind.EnemyAppears, ActionKind.Explosion, ActionKind.HurtPlayer))
                yield return "a fight, an explosion or a wound would come after the player is gone. Choose another start.";
        }

        private static bool Leaves(SceneryRule r) { return Has(r, ActionKind.GoToMap, ActionKind.WorldMap); }

        /// <summary>The results of a failed roll count only while there is a roll; the screen hides them otherwise.</summary>
        private static bool Has(SceneryRule r, params ActionKind[] kinds)
        {
            return r.Results.Concat(r.Check != CheckKind.None ? r.Fails : new List<DialogueAction>()).Any(a => kinds.Contains(a.Kind));
        }

        /// <summary>The procedures of the game that the rules of an area or a map need.</summary>
        public static IEnumerable<string> Procedures(SceneryScript s)
        {
            bool Any(RuleStart start) { return s.Rules.Any(r => r.Start == start); }
            if (s.Home == ScriptHome.Area) { yield return "spatial_p_proc"; yield break; }
            if (Any(RuleStart.Enters) || Any(RuleStart.AWhileAfter) || Any(RuleStart.EveryMinute) || s.Light != MapLight.Leave) yield return "map_enter_p_proc";
            if (Any(RuleStart.EveryMinute) || s.Light != MapLight.Leave) yield return "map_update_p_proc";
            if (Any(RuleStart.Leaves)) yield return "map_exit_p_proc";
            if (Any(RuleStart.AWhileAfter) || s.Rules.Any(MovesOnArrival)) yield return "timed_event_p_proc";
        }

        /// <summary>
        /// A rule that puts the player on another hex when they arrive. A way in from another map comes after the script, so this has to wait for it.
        /// </summary>
        public static bool MovesOnArrival(SceneryRule r) { return r.Start == RuleStart.Enters && r.Goes == PlayerGoes.Hex; }
    }
}
