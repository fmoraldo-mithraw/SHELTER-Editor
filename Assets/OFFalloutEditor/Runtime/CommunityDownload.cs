using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine.Networking;

namespace OFFalloutEditor
{
    /// <summary>Fetches the files of one set into a folder, a few at a time. Files that are there already are not fetched again.</summary>
    public sealed class CommunityDownload
    {
        private const int AtOnce = 6, Tries = 3;

        public readonly CommunitySet Set;
        public readonly string Folder;
        public int Done { get; private set; }
        public string Error { get; private set; } = "";
        public bool Stopped;

        public CommunityDownload(CommunitySet set, string root)
        {
            Set = set;
            Folder = Path.Combine(root, set.Id);
        }

        public string PathOf(string file) { return Path.Combine(Folder, file); }

        /// <summary>Run it as a coroutine. Afterwards Error is empty when every file is there.</summary>
        public IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);
            var waiting = new Queue<(string file, int tries)>(Set.Files.Where(f => !File.Exists(PathOf(f))).Select(f => (f, 0)));
            Done = Set.Files.Count - waiting.Count;
            var running = new List<(UnityWebRequest ask, string file, int tries)>();
            while ((waiting.Count > 0 || running.Count > 0) && !Stopped && Error.Length == 0)
            {
                while (waiting.Count > 0 && running.Count < AtOnce)
                {
                    var next = waiting.Dequeue();
                    UnityWebRequest ask = UnityWebRequest.Get(Set.Url(next.file));
                    ask.timeout = 60;
                    ask.SetRequestHeader("User-Agent", "SHELTER-Editor");
                    ask.SendWebRequest();
                    running.Add((ask, next.file, next.tries));
                }
                yield return null;
                foreach (var r in running.Where(r => r.ask.isDone).ToList())
                {
                    running.Remove(r);
                    string wrong = Take(r.ask, r.file);
                    r.ask.Dispose();
                    if (wrong.Length == 0) Done++;
                    else if (r.tries + 1 < Tries) waiting.Enqueue((r.file, r.tries + 1));
                    else Error = r.file + ": " + wrong;
                }
            }
            foreach (var r in running) { r.ask.Abort(); r.ask.Dispose(); }
            if (Stopped && Error.Length == 0) Error = "Stopped.";
        }

        private string Take(UnityWebRequest ask, string file)
        {
            if (ask.result != UnityWebRequest.Result.Success) return ask.error;
            byte[] data = ask.downloadHandler.data;
            if (FrmAnimation.Read(data) == null) return "it is not an FRM picture.";
            try
            {
                // A file that is only half written is never taken for a whole one.
                File.WriteAllBytes(PathOf(file) + ".part", data);
                File.Move(PathOf(file) + ".part", PathOf(file));
                return "";
            }
            catch (IOException ex) { return ex.Message; }
        }

        /// <summary>Deletes the fetched files: the game has them now.</summary>
        public void Clear()
        {
            try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
