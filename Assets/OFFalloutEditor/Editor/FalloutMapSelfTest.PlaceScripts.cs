using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for scripts of areas and of whole maps: the rules, what the compiled script does, and the map's variables.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A made-up game for the script of an area or a map.</summary>
        private sealed class PlaceWorld
        {
            public readonly Dictionary<int, int> Locals = new Dictionary<int, int>(), MapVars = new Dictionary<int, int>();
            public readonly List<string> Did = new List<string>();
            public int Time = 302400, Hour = 1200, Timer;
            public bool Player = true, RollWorks = true, Loading;
            private readonly ScriptPlayer play;

            public PlaceWorld(byte[] script, byte[] msg)
            {
                Dictionary<int, string> words = Words(DialogueDocument.Read("A.MSG", msg));
                play = new ScriptPlayer(ScriptCode.Read(script), 1, 1, n => "") { World = (name, a) => Answer(name, a, words) };
            }

            public string Do(string procedure) { Did.Clear(); play.Do(procedure); return string.Join("; ", Did); }

            private object Answer(string name, List<object> a, Dictionary<int, string> words)
            {
                int I(int i) { return a[i] is int n ? n : 0; }
                int Of(Dictionary<int, int> d) { return d.TryGetValue(I(0), out int v) ? v : 0; }
                switch (name)
                {
                    case "dude_obj": return "<dude>";
                    case "self_obj": return "<self>";
                    case "source_obj": return Player ? "<dude>" : "<dog>";
                    case "fixed_param": return Timer;
                    case "game_time": return Time;
                    case "game_time_hour": return Hour;
                    case "metarule": return I(0) == 22 && Loading ? 1 : 0;
                    case "local_var": return Of(Locals);
                    case "map_var": return Of(MapVars);
                    case "set_local_var": Locals[I(0)] = I(1); return 0;
                    case "set_map_var": MapVars[I(0)] = I(1); return 0;
                    case "roll_vs_skill": return 1;
                    case "is_success": return RollWorks ? 1 : 0;
                    case "message_str": return words[I(1)];
                    case "game_time_advance": Time += I(0); Did.Add("game_time_advance " + a[0]); return 0;
                    case "display_msg": Did.Add("says " + a[0]); return 0;
                    case "tile_contains_pid_obj": return "<" + string.Join(",", a) + ">";
                    case "create_object_sid": Did.Add("makes " + string.Join(",", a)); return "<new>";
                    default: Did.Add((name + " " + string.Join(",", a)).Trim()); return 0;
                }
            }
        }

        /// <summary>A trap that is noticed with a roll, a door that opens for a dog too, and a guard who comes again after ten minutes.</summary>
        private static SceneryScript TrapArea()
        {
            SceneryScript s = PlaceRules.Create(ScriptHome.Area, "Old corridor", "AOLDCOR1");
            SceneryRule trap = s.Rules[0], door = PlaceRules.AddTo(s), guard = PlaceRules.AddTo(s);
            trap.Check = CheckKind.SkillRoll; trap.CheckRef = 11; trap.Says = "You see the wire."; trap.FailSays = "Click.";
            trap.Fails.Add(new DialogueAction { Kind = ActionKind.Explosion, Ref = 20, Extra = 1, Value = 20100 });
            trap.Results.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = 25 });
            door.Start = RuleStart.AnyoneWalksIn;
            door.Results.Add(new DialogueAction { Kind = ActionKind.ObjectOpens, Ref = 0x02000010, Extra = 0, Value = 500 });
            guard.Once = false; guard.Pause = 10; guard.After = trap.Id;
            guard.Results.Add(new DialogueAction { Kind = ActionKind.EnemyAppears, Ref = 0x01000005, Extra = 0, Value = 700 });
            return s;
        }

        private static SceneryScript StoryMap()
        {
            SceneryScript s = PlaceRules.Create(ScriptHome.Map, "the map TOWN", "MTOWN1");
            SceneryRule first = s.Rules[0], later = PlaceRules.AddTo(s), often = PlaceRules.AddTo(s), leaves = PlaceRules.AddTo(s);
            first.Says = "You smell smoke."; first.Goes = PlayerGoes.Hex; first.Hex = 20105; first.Level = 1;
            later.Start = RuleStart.AWhileAfter; later.Seconds = 20; later.Says = "A shot rings out."; later.Once = false; later.Pause = 0;
            often.Start = RuleStart.EveryMinute; often.Once = false; often.Pause = 60; often.Says = "The wind howls.";
            leaves.Start = RuleStart.Leaves; leaves.Results.Add(new DialogueAction { Kind = ActionKind.SetGlobal, Ref = 9, Value = 1 });
            s.Light = MapLight.TimeOfDay;
            return s;
        }

        private static void TestPlaceScripts()
        {
            SceneryScript trap = TrapArea(), town = StoryMap();
            Check(trap.Problems().Count == 0 && town.Problems().Count == 0, "Place scripts: a trap and a town have no problems (" + string.Join("; ", trap.Problems().Concat(town.Problems())) + ")");
            SceneryScript bad = StoryMap();
            bad.Rules[0].Goes = PlayerGoes.Map; bad.Rules[0].Map = 3; bad.Rules[1].Seconds = 0; bad.Rules[3].Results[0].Kind = ActionKind.WorldMap;
            Check(bad.Problems().Count == 3, "Place scripts: leaving while the map opens, no wait, and leaving twice are found (" + string.Join("; ", bad.Problems()) + ")");
            Check(trap.Copy().Rules[0].Fails.Count == 1 && trap.Copy().Home == ScriptHome.Area && trap.LocalSlots == 2 && town.LocalSlots == 0, "Place scripts: a copy is whole, and a map script asks for no local variables");
            TestMapVars();
            TestAreaTool();
            TestPlaceRefused();
            TestPlaceTabs();
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) { Lines.Add("INFO set OF_SSLC to also test the scripts of areas and maps"); return; }
            string dir = TinyGame(Path.Combine(Path.GetTempPath(), "of_place_" + Guid.NewGuid().ToString("N")), "scripts/scripts.lst", "obj_dude.int    ; player # local_vars=0\r\n");
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                {
                    TestAreaPlayed(fs, sslc, trap);
                    TestMapPlayed(fs, sslc, town);
                    TestPlaceKeeps(fs, sslc);
                    TestPlaceMoves(fs, sslc);
                    TestPlaceOpening(fs, sslc);
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static PlaceWorld PlayPlace(GameFileSystem fs, string sslc, SceneryScript s)
        {
            string report = s.Export(fs, sslc, out bool compiled), name = s.Name.ToLowerInvariant();
            if (!compiled) { Check(false, "Place scripts: " + s.Name + " compiles: " + report); return null; }
            return new PlaceWorld(fs.ReadFile("scripts/" + name + ".int"), fs.ReadFile("text/english/dialog/" + name + ".msg"));
        }

        private static void TestAreaPlayed(GameFileSystem fs, string sslc, SceneryScript s)
        {
            const string enter = "spatial_p_proc";
            PlaceWorld w = PlayPlace(fs, sslc, s);
            if (w == null) return;
            w.Player = false;
            string dog = w.Do(enter);
            w.Player = true; w.RollWorks = false;
            string caught = w.Do(enter), next = w.Do(enter), soon = w.Do(enter);
            w.Time += 10 * 600;
            string back = w.Do(enter);
            Check(dog == "obj_open <500,0,33554448>" && caught == "says Click.; explosion 20100,1,20" && next == "makes 16777221,700,0,-1; attack_setup <new>,<dude>" && soon == "" && back == next,
                "Script area: anyone opens the door, the trap goes off once, and the enemy comes after it, again ten minutes later (" + string.Join(" | ", dog, caught, next, soon, back) + ")");
            PlaceWorld lucky = PlayPlace(fs, sslc, s);
            string seen = lucky.Do(enter);
            int room = DialogueSetup.LocalsOf(DialogueSetup.Lines(fs)[s.ScriptIndex]);
            Check(seen == "says You see the wire.; give_exp_points 25; obj_open <500,0,33554448>" && room == 2,
                "Script area: with a good roll the trap is seen, and the script list has room for what it remembers (" + seen + ", " + room + ")");
        }

        private static void TestMapPlayed(GameFileSystem fs, string sslc, SceneryScript s)
        {
            FalloutMap map = FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2);
            map.GlobalVars.Add(7);
            MapVars.Reserve(fs, map, s);
            PlaceWorld w = PlayPlace(fs, sslc, s);
            if (w == null) return;
            w.Hour = 630;
            string first = w.Do("map_enter_p_proc"), again = w.Do("map_enter_p_proc");
            // The game forgets the timers of a map when it is loaded, so the script sets this one again for the time that is left.
            w.Loading = true; w.Time += 50;
            string loaded = w.Do("map_enter_p_proc"), opening = w.Do("map_update_p_proc");
            w.Loading = false; w.Hour = 2200; w.Timer = 7102; w.Time += 200;
            string timer = w.Do("timed_event_p_proc") + w.Do("timed_event_p_proc");
            w.Loading = true;
            string over = w.Do("map_enter_p_proc");
            w.Loading = false; w.Time += 10; w.Timer = 7151;
            string moved = w.Do("timed_event_p_proc"), wind = w.Do("map_update_p_proc"), calm = w.Do("map_update_p_proc"), left = w.Do("map_exit_p_proc");
            string arrives = "set_light_level 70; add_timer_event <self>,200,7102; says You smell smoke.; override_map_start 105,100,1,0; add_timer_event <self>,1,7151";
            Check(first == arrives && again == "set_light_level 70; add_timer_event <self>,200,7102"
                && loaded == "set_light_level 70; add_timer_event <self>,150,7102" && opening == "set_light_level 70" && over == "set_light_level 40" && moved == "move_to <dude>,20105,1" && timer == "says A shot rings out." && wind == "set_light_level 40; says The wind howls." && calm == "set_light_level 40" && left == "set_global_var 9,1",
                "Map script: arriving, a while later, every hour, leaving and the light all work, and loading a saved game is no arrival (" + string.Join(" | ", first, again, loaded, opening, timer, over, moved, wind, calm, left) + ")");
            Check(map.GlobalVars.Count == 4 && map.GlobalVars[0] == 7 && s.Memory == 1 && w.MapVars.Count == 3 && w.Locals.Count == 0, "Map script: it remembers in variables of its own at the end of the map's list");
        }

        /// <summary>An area and a map that had a script: the old one goes on, and comes first.</summary>
        private static void TestPlaceKeeps(GameFileSystem fs, string sslc)
        {
            string dir = Path.Combine(fs.DataFolder, "scripts"), ssl = Path.Combine(fs.DataFolder, "oldmap.ssl");
            File.WriteAllText(ssl, "procedure start;\r\nprocedure map_enter_p_proc;\r\nprocedure timed_event_p_proc;\r\nprocedure start begin end\r\n"
                + "procedure map_enter_p_proc begin\r\n   display_msg(\"old\"); set_light_level(55);\r\nend\r\nprocedure timed_event_p_proc begin\r\n   display_msg(\"old timer\");\r\nend\r\n");
            DialogueExport.RunCompiler(sslc, ssl, Path.Combine(dir, "oldmap.int"), out _);
            File.AppendAllText(Path.Combine(dir, "scripts.lst"), "oldmap.int ; x # local_vars=0\r\n");
            SceneryScript s = StoryMap();
            s.Name = "MTOWN2"; s.BaseName = "oldmap"; s.Memory = 0; s.Light = MapLight.Leave;
            PlaceWorld w = PlayPlace(fs, sslc, s);
            if (w == null) return;
            string enter = w.Do("map_enter_p_proc");
            w.Timer = 1;
            string old = w.Do("timed_event_p_proc");
            w.Timer = 7102;
            string own = w.Do("timed_event_p_proc");
            string both = "says old; set_light_level 55; add_timer_event <self>,200,7102; says You smell smoke.; override_map_start 105,100,1,0; add_timer_event <self>,1,7151";
            Check(enter == both && old == "says old timer" && own == "says A shot rings out.",
                "Map script: a map that had a script keeps it, and the timers of both stay apart (" + string.Join(" | ", enter, old, own) + ")");
        }

        /// <summary>The tool: draws, picks, moves, and one Undo each; then the script goes to the area and to the map.</summary>
        private static void TestAreaTool()
        {
            string dir = TinyGame(Path.Combine(Path.GetTempPath(), "of_areas_" + Guid.NewGuid().ToString("N")), "scripts/scripts.lst", "obj_dude.int    ; player # local_vars=0\r\nother.int ; x\r\n");
            int mid = BuildingGeometry.Tile(60, 60), far = BuildingGeometry.Tile(90, 90);
            int edge = HexLattice.Ring1(HexLattice.Ring1(mid).First()).Last(h => ScriptAreas.Steps(mid, h) == 2);
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                using (EditorHand hand = EmptyEditor(fs, ProtoDatabase.Load(fs), null))
                {
                    void Drag(int from, int to)
                    {
                        hand.Get<MapHistory>("history").BreakGroup();
                        hand.Set("toolStartHex", from); hand.Set("toolEndHex", to);
                        hand.Call("AreaDown", from); hand.Call("AreaUp"); hand.Call("CommitPendingEdit");
                    }
                    List<MapScriptRecord> All() { return hand.Map.Scripts[(int)ScriptType.Spatial]; }
                    hand.SetTool("Zone");
                    Drag(mid, edge);
                    MapScriptRecord z = All()[0];
                    bool drawn = z.Radius == 2 && ScriptAreas.HexOf(z) == mid && ScriptAreas.Hexes(z).Count == 19 && ScriptAreas.Edge(mid, 2).Count() == 12;
                    bool error = MapValidator.Validate(hand.Map, CompatibilityOptions.None, null, hand.Get<List<EdgeBlock>>("edges"))
                        .Any(i => i.Severity == IssueSeverity.Error && i.Message.Contains("script area"));
                    Drag(edge, edge);
                    bool picked = All().Count == 1 && hand.Get<int>("selArea") == z.Sid;
                    Drag(mid, far);
                    bool moved = All().Count == 1 && ScriptAreas.HexOf(All()[0]) == far;
                    hand.Undo();
                    Check(drawn && error && picked && moved && ScriptAreas.HexOf(All()[0]) == mid, "Script area: the tool draws, picks and moves it, Undo takes one step back, and an area without a script is an error (" + drawn + error + picked + moved + ")");
                    hand.Call("OpenPlaceUses", ScriptHome.Area, z.Sid);
                    SceneryScript uses = hand.Get<SceneryScript>("uses");
                    bool open = hand.Get<bool>("usesOpen") && uses.Home == ScriptHome.Area && uses.Name == "ANEWMA1" && uses.BaseName == "";
                    uses.ScriptIndex = 1;
                    hand.Call("GiveUsesScript");
                    hand.Call("OpenPlaceUses", ScriptHome.Map, -1);
                    hand.Get<SceneryScript>("uses").ScriptIndex = 1;
                    hand.Call("GiveUsesScript");
                    bool given = ScriptAreas.Find(hand.Map, z.Sid).Index == 1 && hand.Map.ScriptIndex == 2;
                    hand.Call("OpenPlaceUses", ScriptHome.Map, -1);
                    Check(open && given && hand.Get<SceneryScript>("uses").BaseName == "other", "Script area and map script: each gets its script, and one that was there is kept when it is opened again (" + open + given + ")");
                    hand.Set("gameFs", null);
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        /// <summary>The game takes the variables of a map from its .gam file when there is one.</summary>
        private static void TestMapVars()
        {
            string dir = TinyGame(Path.Combine(Path.GetTempPath(), "of_mapvars_" + Guid.NewGuid().ToString("N")), "maps/town.gam", "// notes\r\nMAP_GLOBAL_VARS:\r\n\r\n//MVAR_NO := 1;\r\nMVAR_ONE  :=1; // (0)\r\nMVAR_TWO  :=0;\r\n");
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                {
                    FalloutMap map = FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2);
                    SceneryScript s = StoryMap();
                    MapVars.Reserve(fs, map, s);
                    int listed = MapVars.Count(fs, map), at = s.Memory;
                    SceneryRule more = PlaceRules.AddTo(s);
                    more.Once = false; more.Pause = 5;
                    MapVars.Reserve(fs, map, s);
                    Check(listed == 5 && at == 2 && s.Memory == 2 && MapVars.Count(fs, map) == 6 && map.GlobalVars.Count == 6, "Map variables: a .gam file of the game gets room too, and a script that needs more keeps its place");
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
