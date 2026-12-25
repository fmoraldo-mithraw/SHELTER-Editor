using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the labels of the town list, on a small made up game.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTownLabel()
        {
            string dir = TinyGame(Path.Combine(Path.GetTempPath(), "of_label_" + Guid.NewGuid().ToString("N")), "art/intrface/intrface.lst", "wm_ncr.frm ; NCR\r\nother.frm\r\n");
            uint[] palette = Enumerable.Range(0, 256).Select(i => 0xFF000000u | (uint)i << 16 | (uint)i << 8 | (uint)Math.Min(255, i + 30)).ToArray();
            try
            {
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                {
                    Check(TownLabel.Plain("  Cité de l\u2019Œuf ") == "CITE DE L'OEUF" && TownLabel.Problem("Cité de l'Abri") == null && TownLabel.Problem("ABCDEFGHIJKLMNOPQ") != null
                        && TownLabel.Problem("Москва").Contains("М") && TownLabel.Problem(" ") != null, "Town label: accents become plain capitals; strange letters and long names are refused");
                    var all = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-/".Select(c => (c, px: TownLabel.Draw(c.ToString(), fs, palette))).ToList();
                    // Only O and 0 may look alike.
                    int kinds = all.Select(l => Convert.ToBase64String(l.px)).Distinct().Count();
                    byte plain = all[0].px[0];
                    bool inside = new[] { "WWWWWWWWWWWW", "SAN FRANCISCO", "BROKEN HILLS" }.Where(w => TownLabel.Problem(w) == null).All(w =>
                    {
                        byte[] px = TownLabel.Draw(w, fs, palette);
                        return Enumerable.Range(0, TownLabel.Height).All(y => px[y * TownLabel.Width] == plain
                            && px[y * TownLabel.Width + TownLabel.Width - 1] == plain);
                    });
                    Check(kinds == all.Count - 1 && inside, "Town label: every letter has a look of its own, and long names stay on the plate (" + kinds + ")");

                    int one = TownLabel.Add(fs, "New Place", palette), two = TownLabel.Add(fs, "New Planet", palette), again = TownLabel.Add(fs, "new place", palette);
                    string[] list = ProtoDatabase.SplitLines(fs.ReadFile("art/intrface/intrface.lst"));
                    byte[] frm = fs.ReadFile("art/intrface/wm_newpl.frm");
                    bool size = FrmPicture.Problem(frm, false, out int w1, out int h1) == null && w1 == TownLabel.Width && h1 == TownLabel.Height;
                    Check(one == 2 && two == 3 && again == 2 && size && list.Length == 4 && list[0].StartsWith("wm_ncr.frm") && list[2] == "wm_newpl.frm" && list[3] == "wm_newp1.frm",
                        "Town label: a new one goes at the end of the list under a free name, and the same one is not added twice (" + string.Join(", ", list) + ")");
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
