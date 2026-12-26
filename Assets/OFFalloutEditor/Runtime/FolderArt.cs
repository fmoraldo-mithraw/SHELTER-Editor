using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Art in a folder that the user downloaded: critters by their standing picture, floor tiles by their size, walls by the name of
    /// their folder. Everything else becomes scenery.
    /// </summary>
    public sealed class FolderArt
    {
        /// <summary>More than this at once is a whole game, not a pack.</summary>
        public const int MostPictures = 1500;

        public readonly List<string> Critters = new List<string>();
        public readonly List<NewPicture> Pictures = new List<NewPicture>();
        public readonly List<string> Left = new List<string>();

        public static FolderArt Look(string folder)
        {
            var found = new FolderArt();
            List<string> files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(CharacterSource.IsFrm)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            var moves = new HashSet<string>();
            foreach (string stand in files.Where(f => IsStand(f, files)))
            {
                found.Critters.Add(stand);
                string stem = stand.Substring(0, stand.Length - 6);
                moves.UnionWith(files.Where(f => f.Length == stand.Length && f.StartsWith(stem, StringComparison.OrdinalIgnoreCase)));
            }
            foreach (string f in files.Where(f => !moves.Contains(f)))
            {
                string name = Path.GetFileName(f), at = (Path.GetDirectoryName(f) ?? "").Substring(Math.Min(folder.Length,
                    (Path.GetDirectoryName(f) ?? "").Length)).ToLowerInvariant();
                if (found.Pictures.Count >= MostPictures) { found.Left.Add("more than " + MostPictures + " pictures: choose a smaller folder"); break; }
                if (!name.EndsWith(".frm", StringComparison.OrdinalIgnoreCase)) { found.Left.Add(name + ": a move without its standing picture"); continue; }
                byte[] data = File.ReadAllBytes(f);
                string bad = FrmPicture.Problem(data, false, out int width, out int height);
                if (bad != null) { found.Left.Add(name + ": " + bad); continue; }
                bool tile = width == FrmPicture.TileWidth && height == FrmPicture.TileHeight && !at.Contains("scenery");
                string kind = tile ? Tileset.Tile : at.Contains("wall") ? Tileset.Wall : NewPicture.Scenery;
                found.Pictures.Add(new NewPicture { Source = name, Frm = data, Kind = kind });
            }
            return found;
        }

        /// <summary>A standing picture has at least one more move beside it.</summary>
        private static bool IsStand(string file, List<string> files)
        {
            if (!file.EndsWith("aa.frm", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(file).Length < 12) return false;
            string stem = file.Substring(0, file.Length - 6);
            return files.Any(f => f.Length == file.Length && f != file && f.StartsWith(stem, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Gives every picture a free name and the object it works like. A picture that the game has already is left out.
        /// </summary>
        public void Prepare(GameFileSystem fs, ProtoInfo scenery, ProtoInfo wall) { Prepare(Pictures, fs, scenery, wall, Left); }

        internal static void Prepare(List<NewPicture> pictures, GameFileSystem fs, ProtoInfo scenery, ProtoInfo wall, List<string> left)
        {
            var used = new HashSet<string>();
            var gone = new HashSet<NewPicture>();
            foreach (NewPicture p in pictures)
            {
                string folder = "art/" + ArtImport.FolderOf(p.Kind) + "/", name = ArtImport.CleanName(Path.GetFileNameWithoutExtension(p.Source));
                if (name.Length == 0) name = "pic";
                byte[] now = fs.ReadFile(folder + name + ".frm");
                if (now != null && now.SequenceEqual(p.Frm)) { gone.Add(p); left.Add(p.Source + ": the game has it already"); continue; }
                string free = name;
                for (int n = 2; used.Contains(folder + free) || fs.FileExists(folder + free + ".frm"); n++)
                    free = name.Substring(0, Math.Min(name.Length, 8 - n.ToString().Length)) + n;
                used.Add(folder + free);
                p.Name = free;
                p.LikeIt = p.Kind == Tileset.Wall ? wall : p.Kind == Tileset.Tile ? null : scenery;
            }
            pictures.RemoveAll(gone.Contains);
        }
    }
}
