using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Where another game is on this computer: beside the open game, and in the usual places for games.</summary>
    public static class OtherGameFinder
    {
        /// <summary>The words in the names of their folders.</summary>
        public static readonly Dictionary<ArtSource, string[]> Words = new Dictionary<ArtSource, string[]>
        {
            [ArtSource.Sonora] = new[] { "sonora" }, [ArtSource.Nevada] = new[] { "nevada" }, [ArtSource.Resurrection] = new[] { "resurrection", "fores" }
        };

        private static readonly string[] Places =
        {
            "", "Games", "GOG Games", "Program Files (x86)", "Program Files", "Program Files (x86)/GOG Galaxy/Games", "Program Files (x86)/Steam/steamapps/common",
            "SteamLibrary/steamapps/common", "Jeux"
        };

        /// <summary>The folder of the game, or null. "also" are more folders to look in.</summary>
        public static string Find(ArtSource source, string gameRoot, params string[] also)
        {
            if (!Words.TryGetValue(source, out string[] words)) return null;
            var roots = new List<string>(also) { gameRoot, Path.GetDirectoryName(gameRoot ?? "") };
            foreach (string drive in Drives()) roots.AddRange(Places.Select(p => Path.Combine(drive, p)));
            foreach (string root in roots.Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string found = Under(root, words, gameRoot);
                if (found != null) return found;
            }
            return null;
        }

        private static IEnumerable<string> Drives()
        {
            try { return DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).Select(d => d.RootDirectory.FullName).ToList(); }
            catch (Exception) { return new string[0]; }
        }

        private static IEnumerable<string> Folders(string dir)
        {
            try { return Directory.Exists(dir) ? Directory.GetDirectories(dir) : new string[0]; }
            catch (Exception) { return new string[0]; }
        }

        private static string Under(string root, string[] words, string gameRoot)
        {
            foreach (string dir in Folders(root).Where(d => words.Any(w => Path.GetFileName(d).IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                string game = GameIn(dir, 2);
                if (game != null && !GameFileSystem.SameFolder(game, gameRoot)) return game;
            }
            return null;
        }

        /// <summary>The folder with master.dat, here or a little deeper: a .zip often has a folder of its own.</summary>
        public static string GameIn(string dir, int deep)
        {
            if (FolderArchive.HasMaster(dir)) return dir;
            return deep == 0 ? null : Folders(dir).Select(d => GameIn(d, deep - 1)).FirstOrDefault(d => d != null);
        }

        /// <summary>Takes only what the editor reads: the archives and the loose data files. No program is unpacked.</summary>
        public static void Unpack(string zip, string to)
        {
            string root = Path.GetFullPath(to) + Path.DirectorySeparatorChar;
            using (ZipArchive all = ZipFile.OpenRead(zip))
                foreach (ZipArchiveEntry e in all.Entries)
                {
                    string name = e.FullName.Replace('\\', '/').ToLowerInvariant();
                    bool wanted = name.EndsWith(".dat", StringComparison.Ordinal) || name.EndsWith(".cfg", StringComparison.Ordinal) || name.Contains("/data/")
                        && !name.Contains("/sound/");
                    if (!wanted || name.EndsWith("/", StringComparison.Ordinal) || name.StartsWith("__macosx", StringComparison.Ordinal)) continue;
                    string path = Path.GetFullPath(Path.Combine(root, e.FullName));
                    if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    e.ExtractToFile(path, true);
                }
        }
    }
}
