using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Chooses a hex of the open map for a field, on the screen of "Pick on the map...", and takes an object of the map for a result.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        /// <summary>Gets the hex and its level. Set while a hex is picked for a field, not for a way out.</summary>
        private Action<int, int> hexTaken;
        private string hexFor = "";

        private void OpenHexPick(string what, int hex, int level, Action<int, int> taken)
        {
            if (map == null) return;
            hexTaken = taken;
            hexFor = what;
            linkFrom = null;
            linkPicked = new MapLink { Kind = MapLink.LinkKind.ExitGrid, HasMap = true, Map = -1, Hex = -1, Turn = MapLink.UsualTurn };
            linkWarned = null;
            linkFiles.Clear();
            linkSearch = linkNote = "";
            linkCanvas.Art = canvas.Art;
            linkCanvas.ShowRoofs = canvas.ShowRoofs;
            linkCanvas.ShowExitGrids = true;
            linkToWorld = false;
            ShowLinkMap(null);
            if (hex >= 0 && hex < MapConstants.HexCount && map.HasElevation(level))
            {
                SetLinkLevel(level);
                linkPicked.Hex = hex;
                linkCanvas.CenterOnHex(hex);
            }
            linkPickOpen = true;
        }

        private void TakeHex()
        {
            Action<int, int> take = hexTaken;
            int hex = linkPicked.Hex, level = linkPicked.Level;
            CloseLinkPick();
            take(hex, level);
        }

        /// <summary>The button beside a hex that is typed as a number.</summary>
        private void HexButton(string what, int hex, int level, Action<int, int> taken)
        {
            if (map == null || moduleEdit != null) return;
            if (GUILayout.Button(Tip("Pick the hex on the map..."))) { OpenHexPick(what, hex, level, taken); GUIUtility.ExitGUI(); }
        }

        /// <summary>For a result about one object of the map: which one, and the button that takes the selected one.</summary>
        private void DrawPlaced(DialogueAction a)
        {
            ProtoInfo p = null;
            Mini(a.Ref > 0 && protos != null && protos.TryGet(a.Ref, out p) ? "Object: " + p.Name + " at hex " + a.Value : "Select the object on the map first, then come back here.");
            MapObject o = selectedObject;
            if (o == null || map == null || !GUILayout.Button(Tip("Take " + ObjectName(o) + " at hex " + o.Tile, "Take the selected object"))) return;
            a.Ref = o.Pid;
            a.Value = o.Tile;
            a.Extra = o.Elevation;
            graphDirty = true;
        }
    }
}
