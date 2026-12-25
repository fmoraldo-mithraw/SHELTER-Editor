using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for what the game cannot do in the script of an area or a map, and for the map such a script belongs to.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The game does a fight, an explosion and a wound after the script, and only the last explosion.</summary>
        private static void TestPlaceRefused()
        {
            int Found(RuleStart start, params ActionKind[] kinds)
            {
                SceneryScript s = PlaceRules.Create(start == RuleStart.WalksIn ? ScriptHome.Area : ScriptHome.Map, "x", "MTEST1");
                s.Rules[0].Start = start;
                foreach (ActionKind k in kinds) s.Rules[0].Results.Add(new DialogueAction { Kind = k, Ref = 5, Extra = 0, Value = 700 });
                return s.Problems().Count(p => p.Contains("Choose another start") || p.Contains("one explosion"));
            }
            ActionKind[] after = { ActionKind.EnemyAppears, ActionKind.Explosion, ActionKind.HurtPlayer };
            bool leaves = after.All(k => Found(RuleStart.Leaves, k) == 1 && Found(RuleStart.Enters, k) == 0);
            Check(leaves && Found(RuleStart.WalksIn, ActionKind.Explosion, ActionKind.Explosion) == 1 && Found(RuleStart.WalksIn, ActionKind.Explosion) == 0,
                "Place scripts: a fight when the player leaves, and two explosions at once, are refused");
        }

        /// <summary>A walk stops before the player is moved, and a long pause does not keep a rule from its first time.</summary>
        private static void TestPlaceMoves(GameFileSystem fs, string sslc)
        {
            SceneryScript s = PlaceRules.Create(ScriptHome.Area, "Hole", "AHOLE1");
            s.Rules[0].Once = false; s.Rules[0].Pause = 1440;
            s.Rules[0].Goes = PlayerGoes.Hex; s.Rules[0].Hex = 20105;
            PlaceWorld w = PlayPlace(fs, sslc, s);
            if (w == null) return;
            string first = w.Do("spatial_p_proc"), soon = w.Do("spatial_p_proc");
            w.Time += 1440 * 600;
            string later = w.Do("spatial_p_proc");
            Check(first == "reg_anim_func 2,<dude>; move_to <dude>,20105,0" && soon == "" && later == first,
                "Script area: the player stops walking before they are moved, and a pause of a day starts after the first time (" + string.Join(" | ", first, soon, later) + ")");
        }

        /// <summary>The open script belongs to the map in its tab: it goes along with Save As, and not to another map of the same name.</summary>
        private static void TestPlaceTabs()
        {
            string dir = TinyGame(Path.Combine(Path.GetTempPath(), "of_placetabs_" + Guid.NewGuid().ToString("N")), "scripts/scripts.lst", "obj_dude.int    ; player # local_vars=0\r\n");
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                using (EditorHand hand = EmptyEditor(fs, ProtoDatabase.Load(fs), null))
                {
                    MapScriptRecord z = ScriptAreas.Add(hand.Map, 20100, 0, 2);
                    hand.Call("MarkDirtyAs", "Script area"); hand.Call("CommitPendingEdit");
                    hand.Call("OpenPlaceUses", ScriptHome.Area, z.Sid);
                    hand.Get<SceneryScript>("uses").Rules[0].Says = "First.";
                    hand.Set("usesDirty", true); hand.Set("usesOpen", false);
                    hand.Map.Name = "TOWN.MAP";
                    hand.Call("OpenPlaceUses", ScriptHome.Area, z.Sid);
                    bool renamed = hand.Get<bool>("usesOpen") && hand.Call("UsesLost") == null;
                    hand.Set("usesOpen", false);
                    hand.Call("CreateMap", FalloutGame.Fallout2);
                    hand.Map.Name = "TOWN.MAP";
                    MapScriptRecord other = ScriptAreas.Add(hand.Map, 20100, 0, 2);
                    hand.Call("OpenPlaceUses", ScriptHome.Area, other.Sid);
                    bool asked = other.Sid == z.Sid && !hand.Get<bool>("usesOpen") && hand.Get<Action>("pendingModalYes") != null && (string)hand.Call("UsesLost") != null;
                    Check(renamed && asked, "Script area: its rules stay with the map after Save As, and do not open for another map of that name (" + renamed + asked + ")");
                    z.LocalVarsOffset = 4; z.LocalVarsCount = 1;
                    ScriptAreas.SetScript(z, 7);
                    Check(z.Index == 7 && z.LocalVarsOffset == -1 && z.LocalVarsCount == 0, "Script area: a new script does not write into the variables of another one");
                    foreach (MapTab t in hand.Get<System.Collections.Generic.List<MapTab>>("mapTabs")) t.Dirty = false;
                    hand.Set("gameFs", null);
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
