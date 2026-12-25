using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>In front or behind for the selected object, and the pictures the editor saves: a whole map, and the moves of a critter.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] PictureSizes = { "Full size", "Half size", "Quarter size" };
        private int pictureSize = 1;

        /// <summary>The four buttons that change what covers what.</summary>
        private void DrawDepthButtons(MapObject o)
        {
            if (!ObjectDepth.CanMove(o, protos) || canvas.Art == null) return;
            Mini("Before or behind what it overlaps:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("To front"))) ChangeDepth(o, DepthStep.Front);
            if (GUILayout.Button(Tip("Forward"))) ChangeDepth(o, DepthStep.Forward);
            if (GUILayout.Button(Tip("Backward"))) ChangeDepth(o, DepthStep.Backward);
            if (GUILayout.Button(Tip("To back"))) ChangeDepth(o, DepthStep.Back);
            GUILayout.EndHorizontal();
        }

        private bool IsDrawn(MapObject o)
        {
            if (BuildingTemplate.IsBlocker(protos, o.Pid) || o.ObjectType == ObjectType.Misc) return false;
            return o.ObjectType == ObjectType.Wall ? canvas.ShowWalls : o.ObjectType == ObjectType.Critter ? canvas.ShowCritters : canvas.ShowObjects;
        }

        private void ChangeDepth(MapObject o, DepthStep step)
        {
            var ground = new BlockerGround(map, o.Elevation, protos);
            bool item = o.ObjectType == ObjectType.Item;
            // Nothing goes on a door, a ladder or an exit. An item also needs a hex that the player can reach.
            ObjectDepth plan = ObjectDepth.Plan(map, o, step, x => canvas.Art.GetObjectFrame(x.Fid, x.Rotation, x.Frame), IsDrawn,
                h => ground.Targets.Contains(h) || item && ground.Blocked.Contains(h));
            if (plan.Result == ObjectDepth.Outcome.Already) { statusMessage = ObjectName(o) + " overlaps nothing more on that side."; return; }
            if (plan.Result == ObjectDepth.Outcome.NoHex) { statusMessage = "There is no free hex near " + ObjectName(o) + " where the game would draw it that way."; return; }
            int old = o.Tile;
            StartMapStep();
            MapObject blocker = plan.Apply(map, o, SceneryBlockers.SeeThroughProto(protos));
            EndMapStep();
            statusMessage = ObjectName(o) + " is drawn " + (step == DepthStep.Front || step == DepthStep.Forward ? "further in front" : "further behind") + "."
                + (old == o.Tile ? "" : " It looks the same place, but stands on hex " + o.Tile + " now.") + (blocker == null ? "" : " A blocker keeps hex " + old + " closed.");
        }

        private void DrawMapPictureButton()
        {
            pictureSize = Pick("picturesize", pictureSize, PictureSizes, 0);
            GUI.enabled = canvas.Art != null && map.HasElevation(activeElevation);
            if (GUILayout.Button(Tip("Save a picture of the map..."))) { AskMapPicture(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
        }

        private void AskMapPicture()
        {
            pickerExt = ".PNG";
            string name = MapNaming.BaseName(map.Name).ToLowerInvariant() + (activeElevation > 0 ? "_" + activeElevation : "") + ".png";
            StartPicker(PickerMode.SaveFile, "Save a picture of the map", DefaultMapDir(), name, path =>
            {
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) path += ".png";
                try { SaveMapPicture(path); }
                catch (Exception ex) { ShowMessage("Could not save the picture", ex.Message); }
            });
        }

        private void SaveMapPicture(string path)
        {
            var layers = new MapPicture.Layers
            {
                Walls = canvas.ShowWalls, Roofs = canvas.ShowRoofs, Objects = canvas.ShowObjects, Critters = canvas.ShowCritters,
                Light = canvas.ShowNight ? new MapLighting(map, activeElevation, canvas.NightLevel, protos) : null
            };
            byte[] png = MapPicture.Png(map, activeElevation, canvas.Art, 1f / (1 << pictureSize), layers, out int width, out int height);
            if (png == null) { statusMessage = "Elevation " + activeElevation + " has no floor, so there is nothing to draw."; return; }
            File.WriteAllBytes(path, png);
            statusMessage = "Saved a picture of " + width + " x " + height + " pixels: " + path;
        }

        private void DrawCritterSheetsButton(MapObject o)
        {
            if (gameFs == null || canvas.Art == null || CritterSheets.NameOf(canvas.Art, o.Fid).Length == 0) return;
            if (GUILayout.Button(Tip("Save its moves as sprite sheets..."))) { AskCritterSheets(o); GUIUtility.ExitGUI(); }
        }

        private void AskCritterSheets(MapObject o)
        {
            string critter = CritterSheets.NameOf(canvas.Art, o.Fid);
            StartPicker(PickerMode.GameFolder, "Choose where to put the sprite sheets of " + critter, DefaultMapDir(), "", folder =>
            {
                string into = Path.Combine(folder, critter + "_sheets");
                try
                {
                    List<string> saved = CritterSheets.Save(gameFs, critter, canvas.Art.PaletteArgb, into, out List<string> large);
                    statusMessage = "Saved " + saved.Count + " sprite sheets: " + into;
                    ShowMessage("Sprite sheets saved", saved.Count + " moves of " + critter + " are in:\n" + into + "\n\nEach has a row for every side and a column for every frame. "
                        + "Keep the .json file beside its picture: New character reads the sizes, the foot point and the speed from it."
                        + (large.Count == 0 ? "" : "\n\nToo large for New character, so only to look at: " + string.Join(", ", large) + "."));
                }
                catch (Exception ex) { ShowMessage("Could not save the sprite sheets", ex.Message); }
            });
        }
    }
}
