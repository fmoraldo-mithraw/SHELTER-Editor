using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>World map editor: the label of a place in the town list, seen before it is made.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private WorldLocation labelFor;
        private string labelWords = "", labelSeen, labelProblem;
        private Texture2D labelPicture;
        private int labelsMade;

        private void DrawTownLabel(WorldLocation l)
        {
            if (canvas.Art == null || canvas.Art.PaletteArgb == null) return;
            if (labelFor != l) { labelFor = l; labelWords = l.Name; }
            GUILayout.Space(6);
            Bold("Name in the town list");
            labelWords = TextField("Words", labelWords);
            string key = (gameFs.GameRoot ?? "") + "|" + labelWords;
            if (key != labelSeen) ShowLabel(key);
            if (labelProblem != null) { Box(labelProblem); return; }
            Rect at = GUILayoutUtility.GetRect(TownLabel.Width * 3f, TownLabel.Height * 3f, GUILayout.ExpandWidth(false));
            if (labelPicture != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(at, labelPicture);
            if (GUILayout.Button(Tip("Make this label..."))) { AskTownLabel(l); GUIUtility.ExitGUI(); }
        }

        private void ShowLabel(string key)
        {
            labelSeen = key;
            if (labelPicture != null) Destroy(labelPicture);
            labelPicture = null;
            labelProblem = TownLabel.Problem(labelWords);
            if (labelProblem != null) return;
            var frame = new FrmFrame { Width = TownLabel.Width, Height = TownLabel.Height,
                Pixels = TownLabel.Draw(labelWords, gameFs, canvas.Art.PaletteArgb) };
            labelPicture = SpriteThumbnails.FromFrame(frame, canvas.Art.PaletteArgb);
            labelPicture.filterMode = FilterMode.Point;
        }

        private void AskTownLabel(WorldLocation l)
        {
            string words = labelWords;
            ShowConfirm("Make this label?", "This writes a picture and one line at the end of art\\intrface\\intrface.lst in:\n" + gameFs.WriteFolder
                + "\n\nThen " + l.Name + " uses it. Save to game folder keeps that.", () => MakeTownLabel(l, words));
        }

        private void MakeTownLabel(WorldLocation l, string words)
        {
            try
            {
                l.TownmapLabelArt = TownLabel.Add(gameFs, words, canvas.Art.PaletteArgb);
                worldDirty = true;
                labelsMade++;
                statusMessage = "Label " + l.TownmapLabelArt + " made for " + l.Name + ".";
            }
            catch (Exception ex) { ShowMessage("Could not make the label", ex.Message); }
        }
    }
}
