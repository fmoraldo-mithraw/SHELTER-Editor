using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One critter that can be downloaded: all its moves, or some more moves for a critter of the game.</summary>
    public sealed class CommunitySet
    {
        public ArtSource Source;
        public string Id = "", Title = "", Author = "", Folder = "", Stem = "", Ending = "", Address = "";
        /// <summary>It only adds or replaces moves of a critter that the game has.</summary>
        public bool OnlyMoves;
        public int Kilobytes;
        /// <summary>The names of its files, as they are written there.</summary>
        public List<string> Files = new List<string>();

        /// <summary>The six letters of the critter.</summary>
        public string Art { get { return Stem.TrimStart('_').ToLowerInvariant(); } }
        public string Url(string file) { return Address + Folder + "/" + file; }
        /// <summary>The standing picture, or the first one there is.</summary>
        public string Picture { get { return Files.FirstOrDefault(f => f.ToLowerInvariant().EndsWith("aa.frm", StringComparison.Ordinal)) ?? Files[0]; } }
    }

    /// <summary>
    /// The list of critters other people made and published. The list has only names of files, the art itself stays where its
    /// authors put it, and is fetched when the user asks for it.
    /// </summary>
    public static class CommunityArt
    {
        public const string Resource = "CommunityArt";
        public const string Notice = "This art was made by other people, partly out of the art of Fallout. The places it comes from do not say under which terms it may be used. "
            + "Take it for your own use. Before you share a mod, a map pack or pictures with it, ask its authors.";

        /// <summary>Places that do not let a program in. Their files are downloaded with the browser and taken from a folder.</summary>
        public static readonly (ArtSource source, string label, string page)[] Pages =
        {
            (ArtSource.Heads, "Static talking heads", "https://www.nma-fallout.com/threads/static-talking-heads-for-modders.221099/"),
            (ArtSource.Sonora, "Fallout: Sonora, English version", "https://cambragol.github.io/Fallout-Sonora/download/"),
            (ArtSource.Nevada, "Fallout of Nevada", "https://fallout-nevada.ru"),
            (ArtSource.Resurrection, "Fallout 1.5: Resurrection", "https://resurrection.cz/en/download/"),
            (ArtSource.Archive, "FRM archive of No Mutants Allowed", "http://archive.nma-fallout.com/downloads.php?do=cat&id=53"),
            (ArtSource.Archive, "Tools and formats at fodev.net", "https://fodev.net/files/fo2/")
        };

        /// <summary>Whole games that can be fetched by the editor: the address of the .zip and its size in MB.</summary>
        public static readonly Dictionary<ArtSource, (string url, int size)> Games = new Dictionary<ArtSource, (string, int)>
        {
            [ArtSource.Sonora] = ("https://github.com/cambragol/Fallout-Sonora-English/releases/download/1.16.4/Fallout_Sonora_1.16.4E.zip", 1735)
        };

        /// <summary>Sources that are another game. Everything new in it comes in at once.</summary>
        public static bool IsGame(ArtSource s) { return s >= ArtSource.Sonora; }

        public static List<CommunitySet> Read(string text)
        {
            var sets = new List<CommunitySet>();
            var from = ArtSource.Rotators;
            string address = "";
            foreach (string line in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string[] p = line.Split('|');
                if (p[0] == "R" && p.Length == 4)
                {
                    from = p[1] == "hero" ? ArtSource.Hero : ArtSource.Rotators;
                    // One fixed version, so that the names always fit.
                    address = "https://raw.githubusercontent.com/" + p[2] + "/" + p[3] + "/";
                }
                if (p[0] != "S" || p.Length != 10) continue;
                var s = new CommunitySet
                {
                    Source = from, Address = address, Id = p[1], Title = p[2], Author = p[3], Folder = p[4], Stem = p[5], Ending = p[6],
                    OnlyMoves = p[7] == "add", Kilobytes = int.Parse(p[8], CultureInfo.InvariantCulture)
                };
                foreach (string move in p[9].Split(' ')) s.Files.AddRange(FilesOf(s, move));
                sets.Add(s);
            }
            return sets;
        }

        /// <summary>"aa" is one file, "ba*" one for each of the six sides, "=name.frm" a file with another name.</summary>
        private static IEnumerable<string> FilesOf(CommunitySet s, string move)
        {
            if (move.StartsWith("=", StringComparison.Ordinal)) return new[] { move.Substring(1) };
            if (!move.EndsWith("*", StringComparison.Ordinal)) return new[] { s.Stem + move + s.Ending };
            string stem = s.Stem + move.TrimEnd('*') + s.Ending.Substring(0, 3);
            return Enumerable.Range(0, 6).Select(i => stem + i);
        }
    }
}
