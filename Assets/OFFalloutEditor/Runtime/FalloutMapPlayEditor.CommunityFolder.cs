using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Community art from a folder: heads, critters, scenery, walls and tiles that the user downloaded with the browser.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void AddHeadsFrom(string folder)
        {
            var added = new List<string>();
            var problems = new List<string>();
            var pictures = new List<(string file, byte[] frm)>();
            foreach (string f in Directory.GetFiles(folder).Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".frm",
                StringComparison.OrdinalIgnoreCase)))
                try
                {
                    byte[] data = File.ReadAllBytes(f);
                    if (f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        SheetPicture p = SheetPicture.Decode(data);
                        data = HeadImport.FromPicture(p.Pixels, p.Width, p.Height, canvas.Art.PaletteArgb);
                    }
                    string bad = HeadImport.Problem(data);
                    if (bad != null) problems.Add(Path.GetFileName(f) + ": " + bad); else pictures.Add((f, data));
                }
                catch (Exception ex) { problems.Add(Path.GetFileName(f) + ": " + ex.Message); }
            if (pictures.Count == 0) { FinishCommunity(added, problems, ""); return; }
            string text = CommunityArt.Notice + "\n\nThis adds " + pictures.Count + " heads: twelve files for each in art\\heads of " + gameFs.WriteFolder + ", and a line at the end of heads.lst. This cannot be undone here.";
            ShowConfirm("Add " + pictures.Count + " talking heads?", text, () => WhenGameEditsMayGo(() =>
            {
                try
                {
                    List<int> lines = HeadImport.Write(gameFs, pictures);
                    CommunityInstall.Note(gameFs, all => { for (int i = 0; i < lines.Count; i++) all.Note(ArtSource.Heads, ArtSources.Head, lines[i],
                        Path.GetFileName(pictures[i].file)); });
                    added.AddRange(pictures.Select(p => p.file));
                }
                catch (Exception ex) { problems.Add(ex.Message); }
                FinishCommunity(added, problems, "You find them at Choose head...");
            }));
        }

        private void AddArtFrom(string folder)
        {
            FolderArt found;
            try
            {
                found = FolderArt.Look(folder);
                bool Is(ProtoInfo p, ObjectType t) { return p != null && PidUtil.TypeOf(p.Pid) == (int)t && (t == ObjectType.Wall
                    || (p.Subtype ?? 5) == 5 && !BuildingTemplate.IsBlocker(protos, p.Pid)); }
                ProtoInfo Like(ObjectType t) { return Is(selectedProto, t) ? selectedProto : protos.Catalog.FirstOrDefault(p => Is(p, t)); }
                found.Prepare(gameFs, Like(ObjectType.Scenery), Like(ObjectType.Wall));
            }
            catch (Exception ex) { ShowMessage("Could not read the folder", ex.Message); return; }
            var added = new List<string>();
            if (found.Critters.Count + found.Pictures.Count == 0) { FinishCommunity(added, found.Left, ""); return; }
            string text = CommunityArt.Notice + "\n\nThis adds " + found.Critters.Count + " critters and " + found.Pictures.Count + " other pictures ("
                + found.Pictures.Count(p => p.Kind == Tileset.Tile) + " tiles, " + found.Pictures.Count(p => p.Kind == Tileset.Wall) + " walls) to " + gameFs.WriteFolder
                + ". Their lines go to the end of the game's lists. This cannot be undone here.";
            ShowConfirm("Add this art?", text, () => WhenGameEditsMayGo(() => { AddFound(found, added); FinishCommunity(added, found.Left, "You find it in the strip under the map."); }));
        }

        private void AddFound(FolderArt found, List<string> added)
        {
            foreach (string stand in found.Critters)
                try
                {
                    string name = Path.GetFileNameWithoutExtension(stand);
                    int pid = CommunityInstall.AddCritter(gameFs, protos, stand, name.Substring(0, name.Length - 2), "");
                    CommunityInstall.Note(gameFs, all => all.Note(ArtSource.Archive, ArtSources.Object, pid, name));
                    added.Add(name);
                }
                catch (Exception ex) { found.Left.Add(Path.GetFileName(stand) + ": " + ex.Message); }
            if (found.Pictures.Count == 0) return;
            try
            {
                List<(string kind, int number)> lines = ArtImport.NumbersOf(gameFs, found.Pictures);
                ArtImport.Write(gameFs, new ArtNames(protos, canvas.Art), found.Pictures);
                CommunityInstall.Note(gameFs, all => { for (int i = 0; i < lines.Count; i++) all.Note(ArtSource.Archive, lines[i].kind,
                    lines[i].number, found.Pictures[i].Source); });
                added.AddRange(found.Pictures.Select(p => p.Source));
            }
            catch (Exception ex) { found.Left.Add(ex.Message); }
        }
    }
}
