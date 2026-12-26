using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>A mod that works by itself: art that was added and is not used stays out, and everything that is used comes along.</summary>
    public sealed partial class ModScan
    {
        /// <summary>
        /// Community art brings thousands of files. Only those that a map, a script or a random encounter uses keep their tick.
        /// </summary>
        private void JudgeAdded()
        {
            ArtSources added = ArtSources.Load(fs);
            var things = added.Added.Where(a => a.kind != ArtSources.Moves).ToList();
            if (things.Count == 0) return;
            Dictionary<int, string> named = NamedInTexts(new HashSet<int>(things.Where(a => a.kind == ArtSources.Object).Select(a => a.number)));
            foreach (var a in things)
            {
                IEnumerable<string> files = a.kind == ArtSources.Tile ? new[] { refs.OfTile(a.number) } : a.kind == ArtSources.Head
                    ? refs.OfHead(a.number) : refs.OfObject(a.number);
                string user = a.kind == ArtSources.Object && named.TryGetValue(a.number, out string by) ? by : null;
                foreach (string rel in files)
                {
                    if (!byRel.TryGetValue(rel, out ModFile f)) continue;
                    f.From = ArtSources.Labels[(int)a.source];
                    if (user != null) f.UsedBy.Add(user);
                }
            }
            foreach (ModFile f in Files.Where(f => f.From.Length > 0))
            {
                f.Why = "From " + f.From + ", added through Community art.";
                f.Warn = "";
                f.On = KeepAdded || f.UsedBy.Count > 0;
                if (!f.On) f.Warn = "Nothing in your mod uses it.";
            }
        }

        /// <summary>The added things that scripts and random encounters name by their number, with the file that does.</summary>
        private Dictionary<int, string> NamedInTexts(HashSet<int> pids)
        {
            var found = new Dictionary<int, string>();
            foreach (ModFile s in Files.Where(f => f.Kind == ModKind.Script && f.On).ToList())
            {
                byte[] d = s.Read(fs);
                // In a compiled script a number stands behind the command that puts it on the stack.
                for (int i = 0; i + 5 < d.Length; i += 2)
                {
                    if (d[i] != 0xC0 || d[i + 1] != 0x01) continue;
                    int number = d[i + 2] << 24 | d[i + 3] << 16 | d[i + 4] << 8 | d[i + 5];
                    if (pids.Contains(number)) found[number] = s.Name;
                }
            }
            byte[] world = fs.ReadFile("data/worldmap.txt");
            if (world == null) return found;
            foreach (Match m in Regex.Matches(Encoding.GetEncoding(28591).GetString(world), @"pid:\s*(\d+)", RegexOptions.IgnoreCase))
                if (int.TryParse(m.Groups[1].Value, out int pid) && pids.Contains(pid)) found[pid] = "worldmap.txt";
            return found;
        }

        /// <summary>
        /// Ticks every file that the ticked maps and scripts use, whoever brings it, and the lists and names those files need. A map
        /// behind an exit counts as used, so what it uses comes too.
        /// </summary>
        public void TickAllUsed()
        {
            bool more = true;
            while (more)
            {
                var on = new HashSet<string>(Files.Where(f => f.On).Select(f => f.Name)) { "worldmap.txt" };
                List<ModFile> used = Files.Where(f => !f.On && f.UsedBy.Any(on.Contains)).ToList();
                foreach (ModFile f in used) f.On = true;
                more = used.Count > 0;
            }
            foreach (string rel in Files.Where(f => f.On && !f.AtRoot).SelectMany(f => NeededLists(f.Rel)).Distinct().ToList())
            {
                if (byRel.TryGetValue(rel, out ModFile list)) { list.On = true; continue; }
                // The lists of the original game are on every computer. Those of a mod are not.
                if (fs.OwnerOf(rel, out string mod) != FileOwner.Mod) continue;
                var f = new ModFile { Rel = rel, Kind = ModFile.KindOf(rel), Size = -1, Mod = mod, Foreign = true, On = true };
                f.Why = "In " + mod + ". It holds the numbers or names of files your maps use.";
                f.Warn = "This is a file of the mod " + mod + ". It is somebody else's work: ask before you share it.";
                Add(f);
            }
        }

        private IEnumerable<string> NeededLists(string rel)
        {
            string[] p = rel.Split('/');
            if (rel.EndsWith(".int", StringComparison.Ordinal)) yield return "scripts/scripts.lst";
            if (p.Length != 3 || p[0] != "art" && p[0] != "proto" || rel.EndsWith(".lst", StringComparison.Ordinal)) yield break;
            yield return p[0] + "/" + p[1] + "/" + p[1] + ".lst";
            string names = p[0] == "art" ? null : p[1] == "critters" ? "crit" : p[1] == "scenery" ? "scen" : p[1] == "items" ? "item" : p[1] == "walls" ? "wall" : null;
            if (names != null) yield return fs.PlaceOf("text/english/game/pro_" + names + ".msg");
        }
    }
}
