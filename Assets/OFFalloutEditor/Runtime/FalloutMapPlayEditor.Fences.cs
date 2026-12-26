using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Fence tool: a whole enclosure or one straight fence with a drag, in a style of the game or from the picked object.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] FenceGateNames = { "No gate", "Gate at the back", "Gate at the front", "Gate on the left", "Gate on the right" };
        private List<FenceStyle> fenceStyles;
        private FenceStyle fenceStyle;
        private bool fenceAsLine, fenceOfPicked;
        private FenceGate fenceGate;
        private int fenceGateWidth = 3, fenceEvery = 1;
        /// <summary>What closes the gate: 0 nothing, 1 the door picked in the strip, then the doors of the style.</summary>
        private int fenceDoorChoice;
        private int fencePickedDoor;
        private FencePlan fencePlan;
        private (int, int, FenceStyle, ProtoInfo, bool, FenceGate, int, int, FenceDoor, object) fencePlanFor;

        /// <summary>Reads the fences of the game's maps, once.</summary>
        private void EnsureFences()
        {
            if (fenceStyles != null || gameFs == null || protos == null || canvas.Art == null) return;
            if (LearnCache.TryLoad("fences2", gameFs, out FenceStyleCache kept) && kept.Styles != null) fenceStyles = kept.Styles;
            else
            {
                fenceStyles = FenceLearner.Learn(gameFs, protos, canvas.Art);
                LearnCache.Save("fences2", gameFs, new FenceStyleCache { Styles = fenceStyles });
            }
            fenceStyle = fenceStyles.FirstOrDefault();
            if (fenceStyle == null) fenceOfPicked = true;
        }

        private void ResetFences()
        {
            fenceStyles = null;
            fenceStyle = null;
            fencePlan = null;
            fencePlanFor = default;
        }

        /// <summary>The picked object, when a row of it makes sense.</summary>
        private ProtoInfo FencePicked()
        {
            if (selectedProto == null || protos == null) return null;
            if (selectedProto.Pid == MapConstants.ExitGridFirstPid || BuildingTemplate.IsDoor(protos, selectedProto.Pid)) return null;
            int type = PidUtil.TypeOf(selectedProto.Pid);
            return type == (int)ObjectType.Wall || ObjectSpray.Takes(selectedProto, protos) ? selectedProto : null;
        }

        /// <summary>Why nothing can be drawn now, or null.</summary>
        private string FenceProblem()
        {
            if (protos == null) return "Load the game folder first.";
            if (fenceOfPicked) return FencePicked() == null ? "Pick a wall, a stone or a barrel in the strip under the map first." : null;
            return fenceStyle == null ? "This game has no fences to copy. Tick Use the picked object." : null;
        }

        private FencePlan FencePlanOf(int from, int to)
        {
            if (map == null || FenceProblem() != null) return null;
            ProtoInfo picked = fenceOfPicked ? FencePicked() : null;
            FenceStyle style = fenceOfPicked ? null : fenceStyle;
            FenceDoor door = fenceAsLine ? null : FenceDoorNow();
            int width = door == null ? fenceGateWidth : door.Length;
            var key = (from, to, style, picked, fenceAsLine, fenceGate, width, fenceEvery * 10 + activeElevation, door, history.State);
            if (key.Equals(fencePlanFor)) return fencePlan;
            fencePlanFor = key;
            FencePath path = fenceAsLine ? FencePath.Line(from, to) : FencePath.BestBox(from, to, style, fenceGate, width);
            fencePlan = path == null ? null
                : picked != null ? FencePlan.Row(map, activeElevation, path, picked, fenceEvery) : FencePlan.Of(map, activeElevation, protos, path, style);
            if (fencePlan != null) fencePlan.Hang(door);
            return fencePlan;
        }

        private void FenceDown() { if (!fenceOfPicked) EnsureFences(); }

        private void DrawFence(int from, int to)
        {
            string problem = FenceProblem();
            if (problem != null) { statusMessage = problem; return; }
            CommitPendingEdit();
            FencePlan plan = FencePlanOf(from, to);
            if (plan == null)
            {
                statusMessage = fenceAsLine ? "Drag a line for the fence." : "Drag a bigger box, away from the edge of the map: the fence goes all round it.";
                return;
            }
            if (SceneryFill.FreeIds(map) < plan.Pieces.Count * 2) { statusMessage = "The map has no room for so many objects."; return; }
            ICollection<int> kind = fenceOfPicked ? new HashSet<int>(plan.Pieces.Select(p => p.pid)) : fenceStyle.Pieces;
            ProtoInfo closer = autoWallBlockers ? BlockerProto() : null;
            FenceLayer.Result put = FenceLayer.Lay(map, activeElevation, protos, plan, kind, closer, o => AddBlockersFor(o), o => RemoveBlockersOf(o));
            fencePlanFor = default;
            if (selectedObject != null && !map.Objects[selectedObject.Elevation].Contains(selectedObject)) selectedObject = null;
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirtyAs("Fence");
            string size = fenceAsLine ? "a fence of " + Mathf.Max(plan.Path.Wide, plan.Path.Deep) + " hexes" : "an enclosure of " + plan.Path.Wide + " x " + plan.Path.Deep + " hexes";
            statusMessage = "Drew " + size + (plan.Path.Gate.Count > 0 ? " with a gate " + plan.Path.Gate.Count + (plan.Path.Gate.Count == 1 ? " hex wide" : " hexes wide") + (put.Doors > 0
                ? " and a door" : "") : "") + ": " + put.Laid + " pieces."
                + AddedBlockers(put.Blockers) + (plan.Walled > 0 ? " It leaves out " + plan.Walled + (plan.Walled == 1 ? " hex" : " hexes") + " with a wall." : "");
        }

        /// <summary>The fence as it will stand, while the mouse button is down.</summary>
        private void DrawFencePreview(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || tool != ToolMode.Fence || !mapToolDragging || toolStartHex < 0) return;
            FencePlan plan = FencePlanOf(toolStartHex, toolEndHex);
            if (plan == null) { canvas.DrawHexMarks(canvasRect, new[] { toolStartHex, toolEndHex }, new Color(1f, 0.3f, 0.2f, 0.9f)); return; }
            canvas.DrawHexMarks(canvasRect, plan.Path.Gate, new Color(0.4f, 1f, 0.4f, 0.9f));
            foreach (var piece in plan.Pieces.Concat(new[] { plan.Door }).Where(p => p.Item1 >= 0).OrderBy(p => p.Item1))
            {
                if (!protos.TryGet(piece.Item2, out ProtoInfo p) || canvas.Art == null) continue;
                FrmFrame frame = canvas.Art.GetObjectFrame(p.Fid, 0, 0);
                canvas.DrawGhost(canvasRect, piece.Item1, frame, thumbs.ForObject(canvas.Art, p.Fid, 0), new Color(1f, 1f, 1f, 0.75f));
            }
        }

        /// <summary>The doors of the style that fit the side of the gate.</summary>
        private List<FenceDoor> FenceDoors()
        {
            bool row = fenceGate == FenceGate.Back || fenceGate == FenceGate.Front;
            if (fenceOfPicked || fenceStyle == null || protos == null) return new List<FenceDoor>();
            return fenceStyle.Doors.Where(d => d.Row == row && protos.TryGet(d.Pid, out _)).ToList();
        }

        private FenceDoor pickedFenceDoor;

        /// <summary>The door to hang now, or null for an open gate.</summary>
        private FenceDoor FenceDoorNow()
        {
            if (fenceGate == FenceGate.None || fenceDoorChoice == 0) return null;
            if (fenceDoorChoice > 1) return FenceDoors().ElementAtOrDefault(fenceDoorChoice - 2);
            if (fencePickedDoor == 0) return null;
            if (pickedFenceDoor == null || pickedFenceDoor.Pid != fencePickedDoor
                || pickedFenceDoor.Length != fenceGateWidth) pickedFenceDoor = FenceDoor.InMiddle(fencePickedDoor, fenceGateWidth);
            return pickedFenceDoor;
        }

        private void DrawFenceDoorSettings()
        {
            List<FenceDoor> doors = FenceDoors();
            var names = new List<string> { "Open gate", "The door picked in the strip" };
            names.AddRange(doors.Select(d => protos.ByPid[d.Pid].Name + " (" + ArtNameOf(protos.ByPid[d.Pid]) + ", " + d.Length + (d.Length == 1 ? " hex)" : " hexes)")));
            fenceDoorChoice = Pick("fencedoor", fenceDoorChoice < names.Count ? fenceDoorChoice : 0, names.ToArray(), 0);
            // A door stays chosen while something else is picked for the fence.
            if (selectedProto != null && protos != null && BuildingTemplate.IsDoor(protos, selectedProto.Pid)) fencePickedDoor = selectedProto.Pid;
            if (fenceDoorChoice == 1)
                Mini(fencePickedDoor != 0 && protos != null && protos.TryGet(fencePickedDoor, out ProtoInfo p) ? "Door: " + p.DisplayLabel : "Pick a door under Scenery in the strip under the map.");
            if (fenceDoorChoice < 2) fenceGateWidth = IntSlider("Gate width (hexes)", fenceGateWidth, FencePath.NarrowestGate, FencePath.WidestGate);
        }

        private void DrawFenceSettings()
        {
            fenceAsLine = Pick("fenceshape", fenceAsLine ? 1 : 0, new[] { "Whole enclosure", "One straight fence" }, 0) == 1;
            if (!fenceAsLine)
            {
                fenceGate = (FenceGate)Pick("fencegate", (int)fenceGate, FenceGateNames, 0);
                if (fenceGate != FenceGate.None) DrawFenceDoorSettings();
            }
            fenceOfPicked = GUILayout.Toggle(fenceOfPicked, Tip(" Use the picked object"));
            if (fenceOfPicked)
            {
                ProtoInfo picked = FencePicked();
                Mini(picked != null ? "It puts down: " + picked.DisplayLabel : "Pick a wall, a stone or a barrel in the strip under the map.");
                fenceEvery = IntSlider("One every (hexes)", fenceEvery, 1, 6);
                return;
            }
            if (fenceStyles == null)
            {
                if (protos == null) Box("Load the Fallout game folder first.");
                else if (GUILayout.Button(Tip("Learn fences from the game maps (a few seconds)"))) { EnsureFences(); GUIUtility.ExitGUI(); }
                return;
            }
            if (fenceStyles.Count == 0) { Box("The maps of this game have no fences to copy. Use the picked object instead."); return; }
            int at = Pick("fencestyle", Mathf.Max(0, fenceStyles.IndexOf(fenceStyle)), fenceStyles.Select(s => s.Label).ToArray(), 0);
            fenceStyle = fenceStyles[at];
            Texture2D picture = protos != null && protos.TryGet(fenceStyle.Sample, out ProtoInfo sample) ? thumbs.ForObject(canvas.Art, sample.Fid, 0) : null;
            if (picture != null) GUILayout.Label(picture, GUILayout.Height(Mathf.Min(96f, picture.height)));
            Mini("The corners, ends and pieces in turn are those of the game's maps. A fence that ends on one of the same kind joins it.");
        }
    }
}
