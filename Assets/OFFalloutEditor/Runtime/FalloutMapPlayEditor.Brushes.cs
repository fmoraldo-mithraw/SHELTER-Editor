using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The round brushes for objects, Spray and Erase objects, and the Black edge tool: clicks, marks, keys and settings.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly Color SprayMark = new Color(0.55f, 0.9f, 1f, 0.55f), EraseMark = new Color(1f, 0.25f, 0.2f, 0.75f);
        private readonly ObjectSpray spray = new ObjectSpray();
        private readonly ObjectEraser eraser = new ObjectEraser();
        /// <summary>The numbers of the prototypes the spray mixes. Empty: it takes the picked object.</summary>
        private readonly List<int> sprayMix = new List<int>();
        private readonly HashSet<int> erasedHexes = new HashSet<int>();
        private int erasedCount;
        private bool edgeAsLine, edgeOtherSide;
        private int edgeRows = 1;
        private BlackEdge blackEdge;
        private ProtoDatabase blackEdgeOf;
        private (int, int, bool, bool, int) edgeFor;
        private List<BlackEdge.Piece> edgePieces = new List<BlackEdge.Piece>();
        private List<int> brushMarks = new List<int>();
        private (int, int) brushMarksFor = (-1, 0);

        private bool IsBrushTool { get { return tool == ToolMode.Spray || tool == ToolMode.Eraser || tool == ToolMode.BlackEdge; } }

        /// <summary>What the spray puts down: the mix, or else the object picked last.</summary>
        private List<ProtoInfo> SprayPieces()
        {
            if (protos == null) return new List<ProtoInfo>();
            var mix = sprayMix.Where(pid => protos.TryGet(pid, out _)).Select(pid => protos.ByPid[pid]).ToList();
            if (mix.Count == 0 && ObjectSpray.Takes(selectedProto, protos)) mix.Add(selectedProto);
            return mix;
        }

        /// <summary>The tool for an object that was just picked: Spray stays when it can use it.</summary>
        private ToolMode ToolForPicked(ProtoInfo p) { return tool == ToolMode.Spray && ObjectSpray.Takes(p, protos) ? ToolMode.Spray : ToolMode.Object; }

        private void BrushDown(int hex)
        {
            if (tool == ToolMode.BlackEdge) { edgeFor = default; return; }
            if (protos == null) { statusMessage = "Load the game folder first."; return; }
            if (tool == ToolMode.Spray) { spray.Begin(map, activeElevation, protos); SprayAt(hex); return; }
            erasedHexes.Clear();
            erasedCount = 0;
            eraser.Walls = canvas.ShowWalls; eraser.Things = canvas.ShowObjects; eraser.Critters = canvas.ShowCritters;
            eraser.ScrollBlockers = canvas.ShowScrollBlockers; eraser.WallBlockers = canvas.ShowWallBlockers; eraser.ExitGrids = canvas.ShowExitGrids;
            EraseAt(hex, hex);
        }

        private void BrushDrag(int from, int to)
        {
            if (protos == null) return;
            if (tool == ToolMode.Spray && spray.Due(to)) SprayAt(to);
            else if (tool == ToolMode.Eraser) EraseAt(from, to);
        }

        private void BrushUp()
        {
            if (tool == ToolMode.BlackEdge) LayBlackEdge(toolStartHex, toolEndHex);
        }

        private void SprayAt(int hex)
        {
            List<ProtoInfo> pieces = SprayPieces();
            if (pieces.Count == 0)
            {
                statusMessage = "Pick a plant, a stone, an item or a critter in the strip under the map first. Walls, doors and ladders cannot be sprayed.";
                return;
            }
            int put = spray.Dab(map, activeElevation, hex, pieces, toolRandom, SprayOne);
            if (put > 0) { canvasDirty = true; MarkDirtyAs("Spray"); }
            statusMessage = spray.Placed > 0 ? "Sprayed " + spray.Placed + (spray.Placed == 1 ? " object." : " objects.")
                : "No free place here" + (spray.OnlyFloor ? ": the spray needs a floor." : ".");
        }

        /// <summary>One sprayed object with its blockers. Returns the hexes they take, or null when the map is full.</summary>
        private IEnumerable<int> SprayOne(ProtoInfo piece, int hex, int turn)
        {
            if (SceneryFill.FreeIds(map) <= 0) { statusMessage = "The map has no room for more objects."; return null; }
            List<MapObject> list = map.Objects[activeElevation];
            MapObject o = MapObjectFactory.CreateFromProto(map, piece, hex, activeElevation, turn, true);
            list.Add(o);
            int blockers = Mathf.Max(0, AddBlockersFor(o)), at = list.IndexOf(o);
            return list.Skip(at - blockers).Take(blockers).Select(b => b.Tile).ToList();
        }

        private void EraseAt(int from, int to)
        {
            var fresh = new HashSet<int>(HexLattice.Line(from, to).SelectMany(eraser.Reach).Where(erasedHexes.Add));
            List<MapObject> gone = eraser.Under(map, activeElevation, fresh, protos);
            foreach (MapObject o in gone)
            {
                if (!BuildingTemplate.IsBlocker(protos, o.Pid)) RemoveBlockersOf(o);
                map.RemoveObject(o);
                if (selectedObject == o) selectedObject = null;
                if (transferTarget == o) transferTarget = null;
            }
            erasedCount += gone.Count;
            if (gone.Count > 0) MarkDirtyAs("Erase objects");
            string spares = eraser.Spares();
            statusMessage = "Erased " + erasedCount + (erasedCount == 1 ? " object." : " objects.") + (spares.Length > 0 ? " Hidden, so they stay: " + spares + "." : "");
        }

        private BlackEdge EdgeOfGame()
        {
            if (protos == null || canvas.Art == null) return null;
            if (blackEdgeOf != protos) { blackEdgeOf = protos; blackEdge = BlackEdge.Find(protos, canvas.Art); }
            return blackEdge;
        }

        private List<BlackEdge.Piece> EdgePieces(int from, int to)
        {
            BlackEdge edge = EdgeOfGame();
            if (edge == null) return new List<BlackEdge.Piece>();
            var key = (from, to, edgeAsLine, edgeOtherSide, edgeRows);
            if (key.Equals(edgeFor)) return edgePieces;
            edgeFor = key;
            return edgePieces = edgeAsLine ? edge.Line(from, to, BlackEdge.MiddleOf(map, activeElevation), edgeOtherSide, edgeRows) : edge.Round(from, to, edgeRows);
        }

        private void LayBlackEdge(int from, int to)
        {
            if (EdgeOfGame() == null) { statusMessage = BlackEdge.Missing; return; }
            if (from == to) { statusMessage = edgeAsLine ? "Drag a line: the black goes on its outer side." : "Drag a box: the black goes all round it."; return; }
            int laid = BlackEdge.Lay(map, activeElevation, EdgePieces(from, to));
            if (laid > 0) MarkDirtyAs("Black edge");
            statusMessage = laid == 0 ? "The black edge lies there already." : "Laid " + laid + (laid == 1 ? " black piece." : " black pieces.");
        }

        /// <summary>The hexes a brush reaches, also before the click, and the black pieces a drag will lay.</summary>
        private void DrawBrushMarks(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || !IsBrushTool || hoverTile < 0) return;
            if (tool == ToolMode.BlackEdge)
            {
                if (!mapToolDragging || toolStartHex < 0 || EdgeOfGame() == null) return;
                foreach (BlackEdge.Piece p in EdgePieces(toolStartHex, toolEndHex))
                    canvas.DrawGhost(canvasRect, p.Hex, blackEdge.ArtOf(p.Proto), thumbs.ForObject(canvas.Art, p.Proto.Fid, 0), new Color(1f, 1f, 1f, 0.75f));
                canvas.DrawHexMarks(canvasRect, new[] { toolStartHex, toolEndHex }, new Color(1f, 0.85f, 0.2f, 0.9f));
                return;
            }
            int radius = tool == ToolMode.Spray ? spray.Spread : eraser.Size - 1;
            if (brushMarksFor != (hoverTile, radius))
            {
                brushMarksFor = (hoverTile, radius);
                brushMarks = HexLattice.Disc(hoverTile, radius).ToList();
            }
            canvas.DrawHexMarks(canvasRect, brushMarks, tool == ToolMode.Spray ? SprayMark : EraseMark);
        }

        /// <summary>Makes the brush in hand larger or smaller. "many" changes how much the spray puts down. False for tools without a size.</summary>
        private bool ResizeBrush(int by, bool many)
        {
            string now;
            if (tool == ToolMode.Spray && many) { spray.Recount(by); now = spray.Count + " at once"; }
            else if (tool == ToolMode.Spray) { spray.Resize(by); now = "spread " + spray.Spread; }
            else if (tool == ToolMode.Eraser) { eraser.Resize(by); now = "size " + eraser.Size; }
            else if (tool == ToolMode.Erase || tool == ToolMode.Road || tool == ToolMode.Cave)
            {
                brushSize = Mathf.Clamp(brushSize + by, 1, 5);
                now = "size " + brushSize;
            }
            else return false;
            statusMessage = ToolNames[(int)tool] + ": " + now + ".";
            return true;
        }

        /// <summary>[ and ] change the size of a brush, { and } how many. The letter counts, not the key, so it works on every keyboard.</summary>
        private void HandleBrushKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || GUIUtility.keyboardControl != 0 || map == null) return;
            int at = "[]{}".IndexOf(e.character);
            if (e.character != 0 && at >= 0 && ResizeBrush(at % 2 == 0 ? -1 : 1, at > 1)) e.Use();
        }

        private void DrawSpraySettings()
        {
            spray.Spread = IntSlider("Spread (hexes)", spray.Spread, 1, ObjectSpray.MaxSpread);
            spray.Count = IntSlider("How many at once", spray.Count, 1, ObjectSpray.MaxCount);
            spray.OnlyFloor = GUILayout.Toggle(spray.OnlyFloor, Tip(" Only where there is a floor"));
            spray.TurnCritters = GUILayout.Toggle(spray.TurnCritters, Tip(" Turn critters by chance"));
            Mini(sprayMix.Count > 0 ? "It takes one of these by chance:" : ObjectSpray.Takes(selectedProto, protos) ? "It sprays: " + selectedProto.Name : "Pick something in the strip under the map.");
            for (int i = 0; i < sprayMix.Count; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(protos != null && protos.TryGet(sprayMix[i], out ProtoInfo p) ? p.DisplayLabel : "0x" + sprayMix[i].ToString("X8"), miniStyle);
                GUILayout.FlexibleSpace();
                bool drop = GUILayout.Button(Tip("x", "Out of the mix"), GUILayout.Width(24));
                GUILayout.EndHorizontal();
                if (drop) { sprayMix.RemoveAt(i); GUIUtility.ExitGUI(); }
            }
            GUI.enabled = ObjectSpray.Takes(selectedProto, protos) && !sprayMix.Contains(selectedProto.Pid);
            if (GUILayout.Button(Tip("Add picked object to the mix"))) { sprayMix.Add(selectedProto.Pid); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
        }

        private void DrawEraserSettings()
        {
            eraser.Size = IntSlider("Brush size (hexes)", eraser.Size, 1, ObjectEraser.MaxSize);
            Mini("Hide a layer above the map, such as Walls, and the eraser leaves it alone. Exit grids and blockers go only while their Show switch is on.");
        }

        private void DrawBlackEdgeSettings()
        {
            edgeAsLine = Pick("edgeshape", edgeAsLine ? 1 : 0, new[] { "All round a box", "One line" }, 0) == 1;
            if (edgeAsLine) edgeOtherSide = GUILayout.Toggle(edgeOtherSide, Tip(" Black on the other side"));
            edgeRows = IntSlider("Rows of black", edgeRows, 1, 4);
            if (protos != null && EdgeOfGame() == null) Box(BlackEdge.Missing);
        }
    }
}
