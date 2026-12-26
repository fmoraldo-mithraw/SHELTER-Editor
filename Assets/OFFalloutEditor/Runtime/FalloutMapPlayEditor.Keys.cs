using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keys for tools, files and the view, the size of what is being dragged, the elevation buttons and the objects placed last.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefRecentObjects = "OFFalloutEditor.Play.RecentObjects";
        /// <summary>How far an arrow key moves the view.</summary>
        private const float PanStep = 90f;
        private RecentList recentObjects;
        private RecentList Recent { get { return recentObjects ?? (recentObjects = new RecentList(PlayerPrefs.GetString(PrefRecentObjects, ""))); } }

        private void RememberPlaced(int pid) { if (Recent.Add(pid)) PlayerPrefs.SetString(PrefRecentObjects, Recent.Text); }

        private string NoSprites()
        {
            if (stripSearch.Length > 0) return "No sprites match.";
            return stripCategory == StripCategory.Recent ? "What you place on the map comes here."
                : stripCategory == StripCategory.Favorites ? "Right click a picture in the strip to make it a favorite." : "Nothing here. Look at the switches under Sources.";
        }

        private bool MouseBusy { get { return buildDragging || mapToolDragging || painting || panning || GroupDragging || ObjectDragArmed; } }

        /// <summary>The button of a tool. Its tooltip also names the key.</summary>
        private GUIContent ToolButton(ToolMode t)
        {
            GUIContent c = Tip(ShortToolName(t), "Tool:" + ToolNames[(int)t]);
            string letter = EditorKeys.LetterOf(t.ToString());
            return letter == null ? c : new GUIContent(c.text, c.tooltip + " Key: " + letter + ".");
        }

        private void HandleEditorKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || GUIUtility.keyboardControl != 0 || map == null || e.alt) return;
            // An open list closes with Esc by itself.
            if (e.keyCode == KeyCode.Escape && (historyOpen || tabListOpen)) return;
            if (e.control || e.command ? !e.shift && FileKey(e.keyCode) : EditorKey(e.keyCode, e.character)) e.Use();
        }

        private bool FileKey(KeyCode key)
        {
            if (MouseBusy) return false;
            if (key == KeyCode.S) { SaveCurrent(); return true; }
            // A cave module is closed with < Back first.
            if (moduleEdit != null) return false;
            if (key == KeyCode.O) OpenMapDialog();
            else if (key == KeyCode.N) ConfirmDiscardThen(() => { CreateMap(newMapGame); OfferGround(); });
            else return false;
            return true;
        }

        private bool EditorKey(KeyCode key, char letter)
        {
            if (key == KeyCode.Escape) { StopOrPutAway(); return true; }
            if (MouseBusy) return false;
            string wanted = EditorKeys.ToolOf(key);
            if (wanted != null) { TakeTool((ToolMode)Enum.Parse(typeof(ToolMode), wanted)); return true; }
            if (letter == '+' || letter == '-') { ZoomFromMiddle(letter == '+' ? 1.25f : 0.8f); return true; }
            switch (key)
            {
                case KeyCode.I: TakeUnderMouse(); return true;
                case KeyCode.Home: canvas.RequestFit(); canvasDirty = true; return true;
                case KeyCode.PageUp: ShowElevation(activeElevation + 1); return true;
                case KeyCode.PageDown: ShowElevation(activeElevation - 1); return true;
                case KeyCode.LeftArrow: PanView(PanStep, 0f); return true;
                case KeyCode.RightArrow: PanView(-PanStep, 0f); return true;
                case KeyCode.UpArrow: PanView(0f, PanStep); return true;
                case KeyCode.DownArrow: PanView(0f, -PanStep); return true;
                default: return false;
            }
        }

        private void PanView(float x, float y)
        {
            canvas.PanByGui(GetCanvasRectForZoom(), new Vector2(x, y));
            canvasDirty = true;
        }

        private void ZoomFromMiddle(float by)
        {
            Rect r = GetCanvasRectForZoom();
            canvas.ZoomAt(r, r.center, canvas.Zoom * by);
            canvasDirty = true;
        }

        private void TakeTool(ToolMode wanted)
        {
            tool = wanted;
            canvasDirty = true;
            statusMessage = "Tool: " + ToolNames[(int)tool] + ".";
            // The settings of these stand in the Build tab.
            if (tool == ToolMode.Select || tool == ToolMode.Move || tool == ToolMode.Object || tool == ToolMode.Delete) return;
            pendingTab = SideTab.Build;
            hasPendingTab = true;
        }

        /// <summary>Tools that change the map only when the mouse button goes up, so a drag can still be stopped.</summary>
        private bool CanStopDrag
        {
            get
            {
                return tool == ToolMode.Fence || tool == ToolMode.FillRect || tool == ToolMode.Street || tool == ToolMode.ExitGrid
                    || tool == ToolMode.BlackEdge || tool == ToolMode.Cave;
            }
        }

        private void StopOrPutAway()
        {
            if (buildDragging || (mapToolDragging && CanStopDrag))
            {
                buildDragging = mapToolDragging = false;
                caveStroke.Clear();
                statusMessage = "Stopped. The map did not change.";
                return;
            }
            if (MouseBusy || tool == ToolMode.Select) return;
            tool = ToolMode.Select;
            canvasDirty = true;
            statusMessage = "Tool: Select.";
        }

        /// <summary>Makes the thing under the mouse the one to place, or the tile under it the brush.</summary>
        private void TakeUnderMouse()
        {
            if (hoverTile < 0 || protos == null) { statusMessage = "Point at something on the map first."; return; }
            MapObject o = UsesTileBrush || !map.HasElevation(activeElevation) ? null : ObjectAt(hoverTile);
            if (o != null && !BuildingTemplate.IsBlocker(protos, o.Pid) && protos.TryGet(o.Pid, out ProtoInfo p))
            {
                selectedProto = p;
                placeRotation = o.Rotation;
                FenceStyle same = fenceStyles == null ? null : fenceStyles.FirstOrDefault(s => s.Pieces.Contains(o.Pid));
                if (tool == ToolMode.Fence && !fenceOfPicked && same != null) { fenceStyle = same; statusMessage = "Fence: " + same.Label + "."; return; }
                if (tool != ToolMode.Fence) tool = ToolForPicked(p);
                canvasDirty = true;
                statusMessage = "Took " + p.Name + ". Click a hex to place one more.";
                return;
            }
            if (!map.HasElevation(activeElevation)) return;
            bool roof = tool == ToolMode.Roof || ((tool == ToolMode.Fill || tool == ToolMode.FillRect) && toolOnRoof);
            int square = tool == ToolMode.Roof && hoverSqX >= 0 ? hoverSqY * MapConstants.SquareWidth + hoverSqX : HexShift.SquareOf(hoverTile);
            uint tiles = map.Tiles[activeElevation][square];
            brushArtId = (int)((roof ? tiles >> 16 : tiles) & 0x0FFF);
            if (!UsesTileBrush) tool = ToolMode.Floor;
            statusMessage = "Brush: tile " + brushArtId + " " + protos.TileName(brushArtId) + ". Click or drag on the map to paint.";
        }

        /// <summary>Goes to another elevation. An object selected on the old one is let go.</summary>
        private void ShowElevation(int level)
        {
            level = Mathf.Clamp(level, 0, MapConstants.ElevationCount - 1);
            if (level == activeElevation) return;
            activeElevation = level;
            if (selectedObject != null && selectedObject.Elevation != level) selectedObject = null;
            statusMessage = "Elevation " + level + (map.HasElevation(level) ? "." : ": this map does not have it yet.");
            RefreshCanvas();
        }

        private void DrawElevationButtons()
        {
            if (map == null) return;
            GUILayout.Label("Elevation", miniStyle, GUILayout.Width(58));
            var names = Enumerable.Range(0, MapConstants.ElevationCount).Select(i => Tip(map.HasElevation(i) ? i.ToString() : "(" + i + ")", "Elev:" + i)).ToArray();
            int picked = GUILayout.SelectionGrid(activeElevation, names, names.Length, tabStyle, GUILayout.Width(96));
            if (!MouseBusy) ShowElevation(picked);
        }

        /// <summary>How big the thing under the mouse gets, or an empty text when nothing is being dragged.</summary>
        private string DragSize()
        {
            if (buildDragging && selectedStyle != null && !selectedStyle.IsTent && buildDragStart >= 0 && buildDragEnd >= 0)
            {
                int ax = BuildingGeometry.Hx(buildDragStart), ay = BuildingGeometry.Hy(buildDragStart);
                int bx = BuildingGeometry.Hx(buildDragEnd), by = BuildingGeometry.Hy(buildDragEnd);
                if (tool == ToolMode.WallLine) return Mathf.Max(Mathf.Abs(bx - ax), Mathf.Abs(by - ay)) + 1 + " hexes";
                selectedStyle.Snap(ax, ay, bx, by, out _, out _, out int w, out int h);
                return w + " x " + h + " hexes";
            }
            if (!mapToolDragging) return "";
            if (tool == ToolMode.Fence)
            {
                FencePlan plan = FencePlanOf(toolStartHex, toolEndHex);
                if (plan == null) return FenceProblem() != null ? "" : "too small";
                return fenceAsLine ? Mathf.Max(plan.Path.Wide, plan.Path.Deep) + " hexes" : plan.Path.Wide + " x " + plan.Path.Deep + " hexes";
            }
            if (tool == ToolMode.ExitGrid) return LineHexes(toolStartHex, toolEndHex).Count + " hexes";
            if ((tool != ToolMode.FillRect && tool != ToolMode.Street) || toolStartSquare < 0 || toolEndSquare < 0) return "";
            int across = Mathf.Abs(toolStartSquare % 100 - toolEndSquare % 100) + 1, down = Mathf.Abs(toolStartSquare / 100 - toolEndSquare / 100) + 1;
            return tool == ToolMode.Street ? Mathf.Max(across, down) + " squares" : across + " x " + down + " squares";
        }

        private void DrawDragSize(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint) return;
            string size = DragSize();
            if (size.Length == 0) return;
            Vector2 at = Event.current.mousePosition;
            float width = overlaySmallStyle.CalcSize(new GUIContent(size)).x + 14f;
            float left = Mathf.Clamp(at.x + 18f, canvasRect.x, canvasRect.xMax - width);
            var box = new Rect(left, Mathf.Clamp(at.y + 18f, canvasRect.y, canvasRect.yMax - 23f), width, 23f);
            DrawRect(box, new Color(0f, 0f, 0f, 0.72f));
            GUI.Label(new Rect(box.x + 6f, box.y + 1f, box.width - 8f, 21f), size, overlaySmallStyle);
        }
    }
}
