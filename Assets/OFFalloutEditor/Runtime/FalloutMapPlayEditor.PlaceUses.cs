using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"What happens here..." of a script area and "What happens on this map...": the same screen as for objects, with rules that all can happen.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        private static readonly string[] LightNames = { "Leave the light as it is", "Follows the time of day", "Always the same" };
        private static readonly string[] PlaceGoes = { "Stays where they are", "Goes to a hex on this map", "Goes to another map" };
        /// <summary>The map and the area the open script is for.</summary>
        /// <summary>The map tab the open script of an area or a map belongs to. A name does not do: Save As changes it, and two new maps share it.</summary>
        private MapTab usesTab;
        private MapTab OpenTab { get { return activeTab >= 0 && activeTab < mapTabs.Count ? mapTabs[activeTab] : null; } }
        private int usesSid = -1;

        private bool CanScriptPlaces { get { return gameFs != null && !gameFs.IsFallout1 && protos != null && moduleEdit == null; } }

        /// <summary>The button in the Map tab, under the script number.</summary>
        private void DrawMapScriptButton()
        {
            if (!CanScriptPlaces) return;
            if (GUILayout.Button(Tip("What happens on this map..."), GUILayout.Height(26))) { OpenPlaceUses(ScriptHome.Map, -1); GUIUtility.ExitGUI(); }
        }

        private void OpenPlaceUses(ScriptHome home, int sid)
        {
            if (usesDirty && uses != null && uses.Home == home && usesSid == sid && usesTab == OpenTab) { usesOpen = true; return; }
            ConfirmLose(usesDirty, "script for " + uses?.Title + " has", () => LoadPlaceUses(home, sid));
        }

        private void LoadPlaceUses(ScriptHome home, int sid)
        {
            try
            {
                int line = home == ScriptHome.Map ? map.ScriptIndex - 1 : ScriptAreas.Find(map, sid)?.Index ?? -1;
                string has = line >= 0 ? Path.GetFileNameWithoutExtension(protos.ScriptName(line) ?? "") : "";
                string stem = Path.GetFileNameWithoutExtension(map.Name);
                SceneryScript made = has.Length == 0 ? null : SceneryScript.Load(gameFs, has);
                if (made != null && made.Home != home) made = null;
                if (made != null) made.ScriptIndex = line;
                string title = home == ScriptHome.Map ? "the map " + stem : "an area of the map " + stem;
                uses = made ?? PlaceRules.Create(home, title, SceneryScript.FreeName(stem, DialogueSetup.Lines(gameFs), home == ScriptHome.Map ? "M" : "A"));
                usesHad = made != null ? made.BaseName : has;
                if (made == null) uses.BaseName = usesHad;
                usesOn = null;
                usesSid = sid;
                usesTab = OpenTab;
                usesUndo.Clear();
                usesState = JsonUtility.ToJson(uses);
                usesDirty = dayOpen = false;
                selUse = 0;
                usesOpen = true;
                EnsureRuleData();
            }
            catch (Exception ex) { ShowMessage("Could not open the script", ex.Message); }
        }

        /// <summary>Why the script cannot be given to what it was made for; null when it can.</summary>
        private string UsesLost()
        {
            if (map == null) return "No map is open.";
            if (uses.Home == ScriptHome.Object) return usesOn != null && map.AllTopLevelObjects().Contains(usesOn) ? null : "The object is not on the map any more. Go back and select it again.";
            if (usesTab != OpenTab) return "This script is for another map" + (mapTabs.Contains(usesTab) ? ", " + usesTab.Name + ". Go back to its tab." : " that is closed now.");
            return uses.Home == ScriptHome.Area && ScriptAreas.Find(map, usesSid) == null ? "The area is not on the map any more." : null;
        }

        /// <summary>The script that object, area or map has now; -1 for none.</summary>
        private int UsesLineNow()
        {
            if (uses.Home == ScriptHome.Map) return map.ScriptIndex - 1;
            return uses.Home == ScriptHome.Area ? ScriptAreas.Find(map, usesSid)?.Index ?? -1 : usesOn.ScriptIndex;
        }

        private string UsesOwner() { return uses.Home == ScriptHome.Object ? ObjectName(usesOn) : uses.Home == ScriptHome.Map ? "The map" : "The area"; }

        /// <summary>Gives the finished script to what it is for. The answer goes on the report.</summary>
        private string GiveUsesScript()
        {
            if (UsesLineNow() == uses.ScriptIndex)
            {
                // The script can have become longer, and need more room for what it remembers.
                if (uses.Home == ScriptHome.Area && ScriptAreas.NewRoom(ScriptAreas.Find(map, usesSid))) MarkDirtyAs("Script area");
                return "";
            }
            if (uses.Home == ScriptHome.Object)
            {
                if (usesOn.Sid != -1) map.DetachObjectScript(usesOn);
                SetObjectScript(usesOn, uses.ScriptIndex);
                scriptIndexInput = uses.ScriptIndex.ToString();
            }
            else if (uses.Home == ScriptHome.Map) map.ScriptIndex = uses.ScriptIndex + 1; // The map counts from 1.
            else ScriptAreas.SetScript(ScriptAreas.Find(map, usesSid), uses.ScriptIndex);
            MarkDirtyAs(uses.Home == ScriptHome.Map ? "Map script" : uses.Home == ScriptHome.Area ? "Script area" : "Object script");
            return "\nGave the script to " + (uses.Home == ScriptHome.Object ? ObjectName(usesOn) : uses.Home == ScriptHome.Map ? "the map" : "the area") + ".";
        }

        private void DrawPlaceList()
        {
            GUIStyle bar = theme.verticalScrollbar;
            usesListScroll = GUILayout.BeginScrollView(usesListScroll, false, true, GUIStyle.none, bar, panelStyle, GUILayout.ExpandHeight(true));
            Bold(uses.Home == ScriptHome.Map ? "What happens on this map" : "What happens in this area");
            Mini("Every rule that passes happens, from the top down.");
            for (int i = 0; i < uses.Rules.Count; i++)
            {
                SceneryRule r = uses.Rules[i];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip((i + 1) + ". " + PlaceRules.NameOf(r.Start) + FirstWords(r), "Use row"), i == selUse ? accentStyleButton : GUI.skin.button))
                {
                    selUse = i;
                    openChoiceKey = null;
                    GUIUtility.keyboardControl = 0;
                    GUIUtility.ExitGUI();
                }
                GUI.enabled = i > 0;
                if (GUILayout.Button(Tip("Up", "Rule up"), GUILayout.Width(44)))
                {
                    uses.Rules.RemoveAt(i);
                    uses.Rules.Insert(i - 1, r);
                    selUse = i - 1;
                    GUIUtility.ExitGUI();
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (uses.Home == ScriptHome.Map) DrawMapLight();
            GUILayout.Space(8);
            Bold("Script");
            if (usesHad.Length > 0)
            {
                bool keep = GUILayout.Toggle(uses.BaseName.Length > 0, Tip(" Keep what its script " + usesHad + " does", "Keep old script"));
                uses.BaseName = keep ? usesHad : "";
                Mini(keep ? "It gets a copy of " + usesHad + ". What that one did comes first, then your rules." : "What " + usesHad + " did here no longer happens.");
            }
            bool known = uses.ScriptIndex >= 0;
            GUI.enabled = !known;
            uses.Name = TextField("Name (8 letters)", uses.Name).Trim().ToUpperInvariant();
            GUI.enabled = true;
            if (known) Mini("Line " + uses.ScriptIndex + " of the script list." + (uses.Home == ScriptHome.Area ? " Other areas can have the same script; each remembers for itself." : ""));
            compilerPath = TextField("sslc.exe", compilerPath);
            if (GUILayout.Button(Tip("Find sslc.exe..."))) FindCompiler();
            GUILayout.EndScrollView();
        }

        /// <summary>What the player reads, or else the first result, so that two rules of one kind can be told apart.</summary>
        private string FirstWords(SceneryRule r)
        {
            string s = r.Says.Trim().Length > 0 ? r.Says.Trim() : r.Results.Count > 0 ? DialogueRules.Describe(r.Results[0], gameNames, protos, questBook) : "";
            return s.Length == 0 ? "" : ": " + (s.Length > 30 ? s.Substring(0, 28) + "..." : s);
        }

        private void DrawMapLight()
        {
            GUILayout.Space(8);
            Bold("Light");
            uses.Light = (MapLight)Pick("maplight", (int)uses.Light, LightNames, 0);
            if (uses.Light == MapLight.Always)
            {
                uses.LightLevel = IntSlider("Percent", uses.LightLevel, 0, 100);
                Mini("100 is full day, 40 is the night of the game's outdoor maps. Lamps only show when it is darker.");
            }
            else Mini(uses.Light == MapLight.TimeOfDay ? "Bright by day, dark from 19:00 to 6:00, as on the game's outdoor maps." : "Without a script that sets it, a map is always bright.");
        }

        private void DrawPlaceRule(SceneryRule r)
        {
            string k = "place" + r.Id;
            RuleStart[] starts = PlaceRules.StartsOf(uses.Home);
            Bold("When");
            r.Start = starts[Pick("placestart", Math.Max(0, Array.IndexOf(starts, r.Start)), starts.Select(PlaceRules.NameOf).ToArray(), 0)];
            if (r.Start == RuleStart.AWhileAfter) r.Seconds = IntField("Seconds later", r.Seconds);
            if (r.Start == RuleStart.AnyoneWalksIn) Mini("People and animals count too, also those who live here and pass by.");
            r.Once = GUILayout.Toggle(r.Once, Tip(" Only the first time", "Place once"));
            if (!r.Once) r.Pause = IntField("Minutes until it can happen again", r.Pause);
            if (!r.Once && r.Pause == 0 && uses.Home == ScriptHome.Area) Warn("It happens again at every step inside the area.");
            DrawPlaceAfter(r, k);
            GUILayout.Space(8);
            Bold("Only when");
            DrawConditions(r.When, k);
            GUILayout.Space(8);
            Bold("Roll");
            int roll = Pick(k + "roll", (int)r.Check, UseRolls, 0);
            if (roll != (int)r.Check) { r.Check = (CheckKind)roll; r.CheckRef = 0; }
            if (r.Check != CheckKind.None)
            {
                r.CheckRef = RefEditor(r.Check == CheckKind.SkillRoll ? CondKind.Skill : CondKind.Stat, r.CheckRef, k + "check");
                Number("Modifier", ref r.CheckMod);
                Mini("There is one try: a failed roll counts as done.");
                GUILayout.Label("The player reads this when it fails");
                r.FailSays = TextBox(k + "fail", r.FailSays, 36f);
                GUILayout.Label("And this happens when it fails");
                DrawActions(r.Fails, k + "f");
            }
            GUILayout.Space(8);
            Bold("What happens");
            GUILayout.Label("The player reads");
            r.Says = TextBox(k + "says", r.Says, 36f);
            GUILayout.Label("The player");
            r.Goes = (PlayerGoes)Pick(k + "goes", (int)r.Goes, PlaceGoes, 0);
            if (r.Goes == PlayerGoes.Hex) DrawGoesHex(r);
            else if (r.Goes == PlayerGoes.Map) DrawUseMap(r);
            GUILayout.Label("Also");
            DrawActions(r.Results, k + "r");
        }

        private void DrawPlaceAfter(SceneryRule r, string k)
        {
            List<SceneryRule> others = uses.Rules.Where(o => o != r).ToList();
            if (others.Count == 0) return;
            string[] names = new[] { "From the start" }.Concat(others.Select(o => "Only after: " + (uses.Rules.IndexOf(o) + 1) + ". " + PlaceRules.NameOf(o.Start))).ToArray();
            int after = Pick(k + "after", others.FindIndex(o => o.Id == r.After) + 1, names, 0);
            r.After = after == 0 ? 0 : others[after - 1].Id;
        }

        private void DrawGoesHex(SceneryRule r)
        {
            r.Hex = IntField("Hex", r.Hex);
            r.Level = Mathf.Clamp(IntField("Elevation (0-2)", r.Level), 0, 2);
            HexButton("Where does the player go?", r.Hex, r.Level, (hex, level) => { r.Hex = hex; r.Level = level; });
        }
    }
}
