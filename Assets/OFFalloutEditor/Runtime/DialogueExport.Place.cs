using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The script of an area of hexes or of a whole map. Unlike the uses of an object, every rule that passes happens.</summary>
    public static partial class DialogueExport
    {
        /// <summary>Timers of ours start here, so that they do not meet those of an old script.</summary>
        private const int FirstTimer = 7100, MoveTimer = FirstTimer + 50;
        /// <summary>
        /// The game also opens the map when a saved game is loaded. The player did not arrive then.
        /// </summary>
        private const string NotLoading = "(metarule(22, 0) == 0)";

        private static string WritePlace(DialogueGraph g)
        {
            var sb = new StringBuilder();
            var t = new DialogueTexts(g);
            SceneryScript s = g.Uses;
            List<string> procedures = PlaceRules.Procedures(s).ToList();
            sb.Append("/*\r\n   ").Append(s.Name).Append(" - what happens in ").Append(DialogueTexts.Clean(s.Title).Replace("*/", ""))
                .Append("\r\n   Written by S.H.E.L.T.E.R.. Messages are in ").Append(s.Name.ToUpperInvariant()).Append(".MSG.\r\n*/\r\n\r\n");
            sb.Append("#define NAME (").Append(g.ScriptIndex + 1).Append(")   // line in scripts.lst\r\n\r\nvariable item_obj;\r\nvariable item_count;\r\nvariable rules_now;\r\nvariable map_opened := 0;\r\n");
            ExtraVariables(g, sb);
            sb.Append("\r\nprocedure start;\r\n");
            foreach (string p in procedures) sb.Append("procedure ").Append(p).Append(";\r\n");
            foreach (string p in procedures.Where(p => Keeps(s, p))) sb.Append("procedure " + GamePrefix).Append(p).Append(";\r\n");
            foreach (SceneryRule r in s.Rules) sb.Append("procedure Rule").Append(r.Id).Append(";\r\n");
            if (s.Light != MapLight.Leave) sb.Append("procedure MapLight;\r\n");
            ExtraProcedures(g, sb);
            sb.Append("\r\nprocedure start begin\r\nend\r\n");
            foreach (string p in procedures) WritePlaceProcedure(g, sb, p);
            foreach (string p in procedures.Where(p => Keeps(s, p))) sb.Append("\r\nprocedure " + GamePrefix).Append(p).Append(" begin\r\nend\r\n");
            foreach (SceneryRule r in s.Rules) WriteRule(g, sb, t, r);
            if (s.Light != MapLight.Leave) WriteLight(s, sb);
            ExtraBodies(g, sb, t);
            return sb.ToString();
        }

        /// <summary>What the script did before comes first; then all rules are asked, and after that those that passed happen.</summary>
        private static void WritePlaceProcedure(DialogueGraph g, StringBuilder sb, string procedure)
        {
            SceneryScript s = g.Uses;
            bool timed = procedure == "timed_event_p_proc";
            List<SceneryRule> rules = s.Rules.Where(r => ProcedureOf(r.Start) == procedure).ToList();
            sb.Append("\r\nprocedure ").Append(procedure).Append(" begin\r\n");
            if (Keeps(s, procedure))
            {
                string ours = "((fixed_param >= " + FirstTimer + ") and (fixed_param < " + (FirstTimer + 100) + "))";
                sb.Append(timed ? "   if (" + ours + " == 0) then call " : "   call ").Append(GamePrefix).Append(procedure).Append(";\r\n");
            }
            if (!timed && s.Light != MapLight.Leave && procedure != "map_exit_p_proc") sb.Append("   call MapLight;\r\n");
            if (procedure == "map_enter_p_proc") foreach (SceneryRule r in PlaceRules.Waiting(s)) WriteWait(g, sb, r);
            if (timed)
                foreach (SceneryRule r in s.Rules.Where(PlaceRules.MovesOnArrival))
                    sb.Append("   if (fixed_param == ").Append(MoveTimer + r.Id).Append(") then move_to(dude_obj, ").Append(r.Hex).Append(", ").Append(r.Level).Append(");\r\n");
            // The game also runs this while the map opens, more than once, and forgets then where a rule sends the player. So the rules wait a second.
            bool update = procedure == "map_update_p_proc" && rules.Count > 0;
            if (update) sb.Append("   if (game_time >= (map_opened + 10)) then begin\r\n");
            if (rules.Count > 0) sb.Append("   rules_now := 0;\r\n");
            foreach (SceneryRule r in rules)
            {
                List<string> tests = PlaceTests(g, r);
                string yes = "rules_now := (rules_now bwor " + Flag(r.Id) + ");\r\n";
                sb.Append(tests.Count == 0 ? "   " + yes : "   if (" + string.Join(" and ", tests) + ") then " + yes);
            }
            // The wait is over, whether the rule passes or not.
            if (timed) foreach (SceneryRule r in rules) sb.Append("   if (fixed_param == ").Append(FirstTimer + r.Id).Append(") then ").Append(Remember(g, WaitSlot(g, r), "0")).Append("\r\n");
            foreach (SceneryRule r in rules) sb.Append("   if ((rules_now bwand ").Append(Flag(r.Id)).Append(") != 0) then call Rule").Append(r.Id).Append(";\r\n");
            if (update) sb.Append("   end\r\n");
            // Last, because a rule can let time pass.
            if (procedure == "map_enter_p_proc" && s.Rules.Any(r => r.Start == RuleStart.EveryMinute)) sb.Append("   map_opened := game_time;\r\n");
            sb.Append("end\r\n");
        }

        private static int WaitSlot(DialogueGraph g, SceneryRule r) { return 1 + PlaceRules.Pausing(g.Uses).Count + PlaceRules.Waiting(g.Uses).IndexOf(r); }

        /// <summary>
        /// Starts the timer of a rule. A map's script gets a new number whenever the map is opened, so a timer of a saved game finds nobody: after
        /// loading, the script sets it again for the time that is left.
        /// </summary>
        private static void WriteWait(DialogueGraph g, StringBuilder sb, SceneryRule r)
        {
            int slot = WaitSlot(g, r), id = FirstTimer + r.Id;
            string over = Remembered(g, slot);
            sb.Append("   if (" + NotLoading + ") then ").Append(Remember(g, slot, "(game_time + " + r.Seconds * 10 + ")")).Append("\r\n");
            sb.Append("   if (" + over + " > game_time) then add_timer_event(self_obj, (" + over + " - game_time), " + id + ");\r\n");
            sb.Append("   else if (" + over + " != 0) then add_timer_event(self_obj, 1, " + id + ");\r\n");
        }

        private static string ProcedureOf(RuleStart s)
        {
            return s == RuleStart.Enters ? "map_enter_p_proc" : s == RuleStart.EveryMinute ? "map_update_p_proc" : s == RuleStart.Leaves ? "map_exit_p_proc"
                : s == RuleStart.AWhileAfter ? "timed_event_p_proc" : "spatial_p_proc";
        }

        private static List<string> PlaceTests(DialogueGraph g, SceneryRule r)
        {
            var tests = new List<string>();
            if (r.Start == RuleStart.WalksIn) tests.Add("(source_obj == dude_obj)");
            if (r.Start == RuleStart.Enters) tests.Add(NotLoading);
            if (r.Start == RuleStart.AWhileAfter) tests.Add("(fixed_param == " + (FirstTimer + r.Id) + ") and (" + Remembered(g, WaitSlot(g, r)) + " != 0)");
            if (r.Once) tests.Add("((" + Remembered(g, 0) + " bwand " + Flag(r.Id) + ") == 0)");
            if (r.After != 0) tests.Add("((" + Remembered(g, 0) + " bwand " + Flag(r.After) + ") != 0)");
            int pause = PlaceRules.Pausing(g.Uses).IndexOf(r);
            if (pause >= 0) tests.Add("((" + Remembered(g, pause + 1) + " == 0) or ((game_time - " + Remembered(g, pause + 1) + ") >= " + r.Pause * 600 + "))");
            if (r.When.Count > 0) tests.Add(All(r.When));
            return tests;
        }

        /// <summary>One of the numbers the script remembers, counted from 0.</summary>
        private static string Remembered(DialogueGraph g, int slot)
        {
            return g.Uses.Home == ScriptHome.Map ? "map_var(" + (g.Uses.Memory + slot) + ")" : "local_var(" + (g.DoneVar + slot) + ")";
        }

        private static string Remember(DialogueGraph g, int slot, string value)
        {
            return g.Uses.Home == ScriptHome.Map ? "set_map_var(" + (g.Uses.Memory + slot) + ", " + value + ");" : "set_local_var(" + (g.DoneVar + slot) + ", " + value + ");";
        }

        /// <summary>The light of the game's own outdoor maps: 40 at night, 100 by day, and an hour of dawn and of dusk.</summary>
        private static void WriteLight(SceneryScript s, StringBuilder sb)
        {
            sb.Append("\r\n// The light of the map\r\nprocedure MapLight begin\r\n");
            if (s.Light == MapLight.Always) sb.Append("   set_light_level(").Append(Math.Max(0, Math.Min(100, s.LightLevel))).Append(");\r\n");
            else
                sb.Append("   if ((game_time_hour >= 600) and (game_time_hour < 700)) then set_light_level((game_time_hour - 600) + 40);\r\n")
                    .Append("   else if ((game_time_hour >= 700) and (game_time_hour < 1800)) then set_light_level(100);\r\n")
                    .Append("   else if ((game_time_hour >= 1800) and (game_time_hour < 1900)) then set_light_level(100 - (game_time_hour - 1800));\r\n")
                    .Append("   else set_light_level(40);\r\n");
            sb.Append("end\r\n");
        }
    }
}
