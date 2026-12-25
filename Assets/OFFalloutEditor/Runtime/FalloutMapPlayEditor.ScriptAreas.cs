using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Script area tool: draws, moves and lists the areas of hexes where a script runs.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        private static readonly Color AreaMark = new Color(0.8f, 0.45f, 1f, 0.55f), AreaPicked = new Color(0.9f, 0.6f, 1f, 1f);
        private const int UsualReach = 3;
        /// <summary>The number of the picked area, or -1.</summary>
        private int selArea = -1;
        private bool areaMoving;
        private Vector2 areaListScroll;

        private MapScriptRecord PickedArea { get { return map == null || selArea < 0 ? null : ScriptAreas.Find(map, selArea); } }

        /// <summary>Mouse down with the tool: picks the area under the mouse; its middle can be dragged. Elsewhere a new one starts.</summary>
        private void AreaDown(int hex)
        {
            MapScriptRecord z = ScriptAreas.At(map, hex, activeElevation);
            areaMoving = z != null;
            selArea = z == null ? -1 : z.Sid;
            if (z != null) statusMessage = "Script area at hex " + ScriptAreas.HexOf(z) + ". Drag its middle to move it.";
        }

        private void AreaUp()
        {
            int from = toolStartHex, to = toolEndHex;
            if (from < 0 || to < 0) return;
            MapScriptRecord z = PickedArea;
            if (areaMoving)
            {
                areaMoving = false;
                if (z == null || from == to || ScriptAreas.HexOf(z) != from) return;
                ScriptAreas.Move(z, to, activeElevation);
                MarkDirtyAs("Script area");
                statusMessage = "Moved the script area to hex " + to + ".";
                return;
            }
            z = ScriptAreas.Add(map, from, activeElevation, from == to ? UsualReach : ScriptAreas.Steps(from, to));
            selArea = z.Sid;
            MarkDirtyAs("Script area");
            statusMessage = "New script area, " + z.Radius + " hexes to every side. Say on the left what happens in it.";
        }

        private void DrawScriptAreaPanel()
        {
            List<MapScriptRecord> here = ScriptAreas.On(map, activeElevation).ToList();
            GUILayout.Space(6);
            Bold("Script areas on elevation " + activeElevation + ": " + here.Count);
            if (here.Count > 0)
            {
                areaListScroll = GUILayout.BeginScrollView(areaListScroll, GUILayout.Height(Mathf.Min(150f, here.Count * 26f + 6f)));
                foreach (MapScriptRecord a in here)
                {
                    GUIContent name = Tip("Hex " + ScriptAreas.HexOf(a) + ": " + AreaScriptName(a), "Area row");
                    if (!GUILayout.Button(name, a.Sid == selArea ? accentStyleButton : GUI.skin.button)) continue;
                    selArea = a.Sid;
                    canvas.CenterOnHex(ScriptAreas.HexOf(a));
                    canvasDirty = true;
                }
                GUILayout.EndScrollView();
            }
            MapScriptRecord z = PickedArea;
            if (z == null || ScriptAreas.LevelOf(z) != activeElevation) return;
            GUILayout.BeginVertical(boxStyle);
            int hex = IntField("Middle hex", ScriptAreas.HexOf(z)), reach = IntSlider("Hexes to every side", z.Radius, 0, ScriptAreas.MostReach), line = IntField("scripts.lst line", z.Index);
            if (hex != ScriptAreas.HexOf(z) && hex >= 0 && hex < MapConstants.HexCount) { ScriptAreas.Move(z, hex, activeElevation); MarkDirtyAs("Script area"); }
            if (reach != z.Radius) { z.Radius = ScriptAreas.Clamp(reach); MarkDirtyAs("Script area"); }
            if (line != z.Index && line >= -1) { ScriptAreas.SetScript(z, line); MarkDirtyAs("Script area"); }
            Mini(z.Index < 0 ? "It has no script yet, so nothing happens in it." : "Script: " + AreaScriptName(z));
            if (CanScriptPlaces && GUILayout.Button(Tip("What happens here..."), accentStyleButton, GUILayout.Height(26)))
            {
                OpenPlaceUses(ScriptHome.Area, z.Sid);
                GUIUtility.ExitGUI();
            }
            if (gameFs == null) Mini("Load the game folder to say what happens in it.");
            else if (gameFs.IsFallout1) Mini("For Fallout 1, type the line of a script the game has.");
            if (GUILayout.Button(Tip("Delete area")))
            {
                ScriptAreas.Remove(map, z);
                selArea = -1;
                MarkDirtyAs("Script area");
                statusMessage = "Deleted the script area.";
                GUIUtility.ExitGUI();
            }
            GUILayout.EndVertical();
        }

        private string AreaScriptName(MapScriptRecord z)
        {
            return z.Index < 0 ? "no script" : protos?.ScriptName(z.Index) ?? "line " + z.Index;
        }

        /// <summary>Areas show while their tool is in use, and with the Show switch.</summary>
        private void DrawAreas(Rect canvasRect)
        {
            if (map == null || Event.current.type != EventType.Repaint || tool != ToolMode.Zone && !showAreas) return;
            foreach (MapScriptRecord z in ScriptAreas.On(map, activeElevation))
            {
                bool picked = z.Sid == selArea && tool == ToolMode.Zone;
                int hex = ScriptAreas.HexOf(z);
                if (picked && areaMoving && mapToolDragging && toolStartHex == hex && toolEndHex >= 0) hex = toolEndHex;
                canvas.DrawHexMarks(canvasRect, ScriptAreas.Edge(hex, z.Radius), picked ? AreaPicked : AreaMark);
                canvas.DrawHexMarks(canvasRect, new[] { hex }, AreaPicked);
            }
            if (!mapToolDragging || tool != ToolMode.Zone || areaMoving || toolStartHex < 0) return;
            int reach = toolStartHex == toolEndHex ? UsualReach : ScriptAreas.Steps(toolStartHex, toolEndHex);
            canvas.DrawHexMarks(canvasRect, ScriptAreas.Edge(toolStartHex, reach), AreaPicked);
        }

        private bool showAreas;
    }
}
