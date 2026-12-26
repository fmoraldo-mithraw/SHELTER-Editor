using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The Move tool: press on an object and drag to move it. Its picture follows the hex under the mouse; on release the move is
    /// one Undo step and the blockers of the object go along, as with the Tile field. Select itself never moves anything.
    /// Also the buttons on the map bar: the three tools that pick and move things, and two that turn the selected object.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor
    {
        /// <summary>The object the mouse was pressed on, until the button is let go.</summary>
        private MapObject dragObject;
        /// <summary>The hex it stood on when it was pressed.</summary>
        private int dragFromTile = -1;
        private Vector2 dragDownAt;
        /// <summary>The mouse went far enough from where it was pressed: the object follows it.</summary>
        private bool objectDragging;

        private bool ObjectDragArmed { get { return dragObject != null; } }

        private static readonly ToolMode[] QuickTools = { ToolMode.Select, ToolMode.Move, ToolMode.Area };
        private static readonly string[] QuickToolLabels = { "Select", "Move", "Select area" };

        /// <summary>On the map bar, beside the name of the tool: Select, Move and Select area, the active one lit, and the two turn buttons.</summary>
        private void DrawQuickTools()
        {
            for (int i = 0; i < QuickTools.Length; i++)
            {
                bool on = tool == QuickTools[i];
                bool now = GUILayout.Toggle(on, Tip(QuickToolLabels[i], "Tool:" + ToolNames[(int)QuickTools[i]]), tabStyle,
                    GUILayout.Width(QuickToolLabels[i].Length * 6.2f + 16f));
                if (now && !on)
                {
                    DropObjectDrag();
                    tool = QuickTools[i];
                    canvasDirty = true;
                    // The side panel shows another tool now: this pass must not go on with the old layout.
                    GUIUtility.ExitGUI();
                }
            }
            GUILayout.Space(6);
            bool was = GUI.enabled;
            GUI.enabled = was && CanTurnSelected();
            if (GUILayout.Button(Tip("< Turn", "Turn:left"), GUILayout.Width(58))) TurnSelected(-1);
            if (GUILayout.Button(Tip("Turn >", "Turn:right"), GUILayout.Width(58))) TurnSelected(1);
            GUI.enabled = was;
        }

        private MapObject turnAsked;
        private int turnAskedFid;
        private bool turnAnswer;

        /// <summary>
        /// A critter always turns. Scenery and items turn when the picture of one direction differs from the next; a wall never does.
        /// The pictures are compared once for an object, not at every pass.
        /// </summary>
        private bool CanTurnSelected()
        {
            MapObject o = selectedObject;
            if (o == null || map == null || canvas == null || canvas.Art == null || !map.Objects[o.Elevation].Contains(o)) return false;
            if (o == turnAsked && o.Fid == turnAskedFid) return turnAnswer;
            turnAsked = o;
            turnAskedFid = o.Fid;
            if (o.ObjectType == ObjectType.Wall) return turnAnswer = false;
            if (o.ObjectType == ObjectType.Critter) return turnAnswer = true;
            FrmFrame a = canvas.Art.GetObjectFrame(o.Fid, 0, 0), b = canvas.Art.GetObjectFrame(o.Fid, 1, 0);
            if (a == null || b == null) return turnAnswer = false;
            bool same = a == b || a.Width == b.Width && a.Height == b.Height && System.Linq.Enumerable.SequenceEqual(a.Pixels, b.Pixels);
            return turnAnswer = !same;
        }

        /// <summary>One step of 60 degrees, with the blockers, as one Undo step.</summary>
        private void TurnSelected(int by)
        {
            MapObject o = selectedObject;
            if (o == null || !CanTurnSelected()) return;
            DropObjectDrag();
            int to = ((o.Rotation + by) % 6 + 6) % 6;
            ChangeWithBlockers(o, () => o.Rotation = to);
            canvasDirty = true;
        }

        /// <summary>After a left press with Move: remembers the object under the mouse, when it is the selected one.</summary>
        private void ArmObjectDrag(Rect canvasRect, Vector2 mouse)
        {
            DropObjectDrag();
            if (tool != ToolMode.Move || selectedObject == null || map == null) return;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out int hexX, out int hexY)) return;
            if (ObjectAt(tile) != selectedObject) return;
            dragObject = selectedObject;
            dragFromTile = selectedObject.Tile;
            dragDownAt = mouse;
            objectDragging = false;
        }

        /// <summary>
        /// While the button is down. The object is only shown at the new hex: nothing is marked as changed, so no Undo step is made
        /// before the release, and its blockers still lie where it stood.
        /// </summary>
        private void ObjectDragTo(Rect canvasRect, Vector2 mouse)
        {
            if (dragObject == null) return;
            if (!objectDragging)
            {
                // A small move of the hand during a click is not a drag.
                if ((mouse - dragDownAt).sqrMagnitude < 36f) return;
                objectDragging = true;
            }
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out int hexX, out int hexY)) return;
            if (tile == dragObject.Tile) return;
            dragObject.Tile = tile;
            canvasDirty = true;
            statusMessage = "Moving " + ObjectName(dragObject) + " to hex " + tile + ". Let go to put it down.";
        }

        /// <summary>
        /// On release, and before anything else is pressed: makes the move a real one, or forgets a press that was only a click.
        /// The object first goes back to where it stood, so that the Undo step and the search for its blockers start from there.
        /// </summary>
        private void DropObjectDrag()
        {
            MapObject o = dragObject;
            int from = dragFromTile;
            bool moved = objectDragging;
            dragObject = null;
            dragFromTile = -1;
            objectDragging = false;
            if (o == null || !moved || map == null || !map.Objects[o.Elevation].Contains(o)) return;
            int to = o.Tile;
            o.Tile = from;
            if (to != from) ChangeWithBlockers(o, () => o.Tile = to);
            canvasDirty = true;
        }
    }
}
