using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The Town generator panel in the Build tab. As with Fill the ground, the map itself is the preview: right after a town is built, other
    /// settings put another town in its place, and all of it is one Undo step. Any other edit ends that.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string NoStreet = "No street";
        private static readonly string[] TownMiddles = { "In the middle of the map", "Around the player's start", "Where I look now" };

        private readonly TownWish townWish = new TownWish();
        private bool townOpen, townStale, townWaiting;
        private int townMiddle;
        /// <summary>Where the town that can be replaced stands, and how that place was picked: it stays there when the view moves.</summary>
        private int townAt, townAtFor;
        /// <summary>The picked house styles, by label; empty is the usual one, and no second one.</summary>
        private string townHouse = "", townOther = "", townMain, townSide;
        // The town that can still be replaced: the map before it, its level, and the undo state it made.
        private FalloutMap townBefore;
        private int townLevel, townsBuilt;
        private object townState;

        /// <summary>True while the last edit of the map is a town: the next one may take its place.</summary>
        private bool TownLive
        {
            get { return townBefore != null && !pendingCommit && activeElevation == townLevel && ReferenceEquals(townState, history.State); }
        }
        private bool TownReady { get { return buildingStyles != null && tileBlend != null && ruins != null; } }
        /// <summary>A house nobody can enter is no use, so styles without a door are left out. A tent is open.</summary>
        private List<BuildingTemplate> TownStyles
        {
            get { return (buildingStyles ?? new List<BuildingTemplate>()).Where(s => s.IsTent || s.Doors.Count > 0).ToList(); }
        }

        private void DrawTownPanel()
        {
            GUI.enabled = moduleEdit == null;
            if (GUILayout.Button(Tip(townOpen ? "Close Town generator" : "Town generator...", "Town generator..."))) { townOpen = !townOpen; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (!townOpen || moduleEdit != null) return;
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label("Town generator", accentStyle);
            if (Names == null) Box("Load the game folder first: a town is made of the game's own houses, streets and ruins.");
            else if (!TownReady) DrawTownRead();
            else
            {
                // A slider changes many times in one drag; the map follows when it is let go.
                if (townStale && Event.current.type == EventType.Layout && GUIUtility.hotControl == 0) { townStale = false; if (TownLive) BuildTown(); }
                DrawTownSettings();
            }
            GUILayout.EndVertical();
        }

        private void DrawTownRead()
        {
            Wrap("Puts streets, houses with doors and windows, and ruins on the map. The houses, streets and ruins are the game's own.");
            GUI.enabled = !townWaiting;
            if (GUILayout.Button(Tip("Read the game's houses and streets"), accentStyleButton)) { townWaiting = true; StartCoroutine(ReadTownParts()); }
            GUI.enabled = true;
            Mini(townWaiting ? "Reading the game's maps. This can take a while the first time..." : "The first time takes a while. After that it is quick.");
        }

        /// <summary>Reading the maps stops the picture for a moment, so the note is shown first.</summary>
        private IEnumerator ReadTownParts()
        {
            yield return null;
            yield return null;
            try
            {
                stylesRequested = true;
                EnsureBuildingStyles();
                EnsureTileBlend();
                EnsureRuins();
                PickTownStreets();
            }
            catch (Exception ex) { ShowMessage("Could not read the game's houses and streets", ex.Message); }
            finally { townWaiting = false; }
        }

        /// <summary>The first two streets of the list that differ in width, until the user picks.</summary>
        private void PickTownStreets()
        {
            List<string> kinds = tileBlend == null ? new List<string>() : tileBlend.Streets.Kinds();
            if (townMain == null || townMain.Length > 0 && !kinds.Contains(townMain))
                townMain = kinds.FirstOrDefault(k => !StreetStyles.IsOwn(k)) ?? kinds.FirstOrDefault() ?? "";
            if (townSide != null && (townSide.Length == 0 || kinds.Contains(townSide))) return;
            int Wide(string k) { return tileBlend.Streets.Best(k, 0).Width; }
            townSide = townMain.Length == 0 ? "" : kinds.Where(k => !StreetStyles.IsOwn(k) && Wide(k) < Wide(townMain)).FirstOrDefault() ?? townMain;
        }

        private void DrawTownSettings()
        {
            if (townMain == null || townSide == null) PickTownStreets();
            Changed(ref townWish.Size, Pick("townsize", townWish.Size, TownWish.Sizes, 0));
            Changed(ref townMiddle, Pick("townmiddle", townMiddle, TownMiddles, 0));
            List<string> houses = TownStyles.Select(s => s.Label).ToList();
            if (houses.Count == 0) Mini("No house styles with a door were found. Only ruins are built.");
            else
            {
                if (!houses.Contains(townHouse)) townHouse = houses[0];
                GUILayout.Label(Tip("Most houses"));
                int at = houses.IndexOf(townHouse), other = Mathf.Max(0, houses.IndexOf(townOther) + 1);
                if (Changed(ref at, Pick("townhouse", at, houses.ToArray(), 0))) townHouse = houses[at];
                GUILayout.Label(Tip("Some other houses"));
                if (Changed(ref other, Pick("townother", other, new[] { "The same" }.Concat(houses).ToArray(), 0))) townOther = other == 0 ? "" : houses[other - 1];
            }
            List<string> kinds = new[] { "" }.Concat(tileBlend.Streets.Kinds()).ToList();
            string[] labels = kinds.Select(k => k.Length == 0 ? NoStreet : tileBlend.Streets.Label(k)).ToArray();
            int main = Mathf.Max(0, kinds.IndexOf(townMain)), side = Mathf.Max(0, kinds.IndexOf(townSide));
            GUILayout.Label(Tip("Main street"));
            if (Changed(ref main, Pick("townmain", main, labels, 0))) townMain = kinds[main];
            GUILayout.Label(Tip("Side streets"));
            if (Changed(ref side, Pick("townside", side, labels, 0))) townSide = kinds[side];
            Changed(ref townWish.Full, IntSlider("Built on, %", townWish.Full, 20, 100));
            Changed(ref townWish.Ruined, IntSlider("Ruins, %", townWish.Ruined, 0, 100));
            Changed(ref townWish.Seed, IntField("Town seed", townWish.Seed));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Another town")))
            {
                townWish.Seed = toolRandom.Next(1, 100000);
                GUIUtility.keyboardControl = 0;
                BuildTown();
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(Tip("Build the town"), accentStyleButton)) { BuildTown(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (TownLive) Wrap("Change the settings and this town changes too. Undo takes all of it back. The houses are empty: furnish them with the pictures below the map.");
            else Wrap("Fill the ground first. Nothing is built where something stands. One Undo takes the town back.");
        }

        /// <summary>Takes over a changed setting. A town that is still the last edit follows it.</summary>
        private bool Changed(ref int now, int next)
        {
            if (now == next) return false;
            now = next;
            townStale = true;
            return true;
        }

        private int TownMiddle(FalloutMap of)
        {
            if (townMiddle == 1 && of.EnteringTile >= 0 && of.EnteringElevation == activeElevation) return of.EnteringTile;
            Rect view = lastCanvasRect;
            if (townMiddle == 2 && canvas.ScreenToHex(view, view.center, out int tile, out _, out _)) return tile;
            return BuildingGeometry.Tile(100, 100);
        }

        private void BuildTown()
        {
            if (map == null || !TownReady || moduleEdit != null) return;
            CommitPendingEdit();
            bool again = TownLive;
            FalloutMap before = again ? townBefore : map.Clone();
            FalloutMap was = map;
            try
            {
                List<BuildingTemplate> styles = TownStyles;
                townWish.Styles.Clear();
                foreach (string label in new[] { townHouse, townOther }.Distinct()) townWish.Styles.AddRange(styles.Where(s => s.Label == label).Take(1));
                townWish.Ruins = ruins.Fragments;
                townWish.Main = townMain; townWish.Side = townSide;
                if (!again || townAtFor != townMiddle) { townAt = TownMiddle(before); townAtFor = townMiddle; }
                townWish.Middle = townAt;
                TownPlan plan = TownPlanner.Make(townWish, tileBlend.Streets.Squares, TownGround.Of(before, activeElevation, protos));
                if (plan.Lots.Count == 0) { statusMessage = "No house fits here. Choose another middle, or a map with more free ground."; return; }
                map = again ? before.Clone() : map;
                // Save As gives the map another name without an Undo step.
                map.Name = was.Name;
                TownBuilder built = TownBuilder.Build(map, activeElevation, protos, plan, tileBlend.Streets, ruins, townWish.Seed, BlockRuinEdge);
                MapEdgeFile.EnsureBlocks(edges, map);
                statusMessage = built.Said;
            }
            catch (Exception ex) { map = again ? was : before; RefreshCanvas(); ShowMessage("Could not build the town", ex.Message); return; }
            if (selectedObject != null && !map.Objects[selectedObject.Elevation].Contains(selectedObject)) selectedObject = null;
            dirty = true;
            history.BreakGroup();
            if (again) history.Amend(map, edges); else history.Commit(map, edges, "Town");
            history.BreakGroup();
            townBefore = before;
            townLevel = activeElevation;
            townsBuilt++;
            townState = history.State;
            RefreshCanvas();
        }
    }
}
