using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Work on a screen of its own that is not a map, such as quests or a dialogue. One list of these answers all three questions: what is
    /// lost when the program closes, what is lost when other game files are read, and what autosave keeps.
    /// </summary>
    public sealed class OpenWork
    {
        /// <summary>What it is, as a sentence names it: "the quests".</summary>
        public Func<string> What;
        public Func<bool> Unsaved;
        /// <summary>It belongs to the game files that are open now, and goes when others are read.</summary>
        public bool OfGame;
        /// <summary>The files autosave writes, by name.</summary>
        public readonly List<KeyValuePair<string, Func<byte[]>>> Copies = new List<KeyValuePair<string, Func<byte[]>>>();

        public OpenWork(string what, Func<bool> unsaved, bool ofGame = false) : this(() => what, unsaved, ofGame) { }

        public OpenWork(Func<string> what, Func<bool> unsaved, bool ofGame = false) { What = what; Unsaved = unsaved; OfGame = ofGame; }

        public OpenWork Copy(string file, Func<byte[]> data)
        {
            Copies.Add(new KeyValuePair<string, Func<byte[]>>(file, data));
            return this;
        }

        /// <summary>What is not saved, by name. Only what belongs to the open game files, when asked for.</summary>
        public static List<string> Names(IEnumerable<OpenWork> all, bool onlyOfGame = false)
        {
            return all.Where(w => (w.OfGame || !onlyOfGame) && w.Unsaved()).Select(w => w.What()).ToList();
        }

        /// <summary>
        /// Writes a copy of all that is not saved, and removes the copies of what is saved by now. Work that cannot be written does not stop the
        /// rest; the answer says why it could not.
        /// </summary>
        public static List<string> Keep(IEnumerable<OpenWork> all, string dir)
        {
            var problems = new List<string>();
            foreach (OpenWork w in all)
            {
                try
                {
                    bool unsaved = w.Unsaved();
                    foreach (var copy in w.Copies)
                    {
                        string path = Path.Combine(dir, copy.Key);
                        byte[] data = unsaved ? copy.Value() : null;
                        if (data != null) SafeFile.Write(path, data, false);
                        else if (File.Exists(path)) File.Delete(path);
                    }
                }
                catch (Exception ex) { problems.Add(w.What() + ": " + ex.Message); }
            }
            return problems;
        }
    }
}
