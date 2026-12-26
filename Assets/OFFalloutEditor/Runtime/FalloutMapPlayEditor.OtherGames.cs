using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace OFFalloutEditor
{
    /// <summary>
    /// Community art from whole games such as Sonora. One button does it all: it finds the game or downloads it, takes what the open
    /// game does not have, and cleans up.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefOtherGame = "OFFalloutEditor.Play.OtherGame.";
        private const long RoomForGame = 4L << 30;
        private OtherGame otherGame;
        private UnityWebRequest otherDownload;
        /// <summary>Where the game was found for the open tab, looked up once.</summary>
        private string otherFolder = "";
        private ArtSource otherFolderFor = ArtSource.Game;

        private static string Downloads { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); } }

        private string OtherFolder()
        {
            if (otherFolderFor == communityTab) return otherFolder;
            otherFolderFor = communityTab;
            string kept = PlayerPrefs.GetString(PrefOtherGame + communityTab, "");
            if (kept.Length > 0 && FolderArchive.HasMaster(kept)) return otherFolder = kept;
            return otherFolder = OtherGameFinder.Find(communityTab, gameFs.GameRoot, CommunityFolder, Downloads) ?? "";
        }

        private void DrawOtherGame()
        {
            string name = ArtSources.Labels[(int)communityTab], folder = OtherFolder();
            int have = Sources.Added.Count(a => a.source == communityTab);
            bool canLoad = CommunityArt.Games.TryGetValue(communityTab, out var load);
            GUILayout.Space(8);
            Wrap("All critters, scenery, walls, floors and talking heads of this game that yours does not have. They come into your lists as one source.");
            if (have > 0) Bold(have + " things of it are in your game.");
            Wrap(folder.Length > 0 ? "Found here: " + folder : canLoad ? "It is not on this computer. The editor downloads it (" + load.size + " MB) and deletes the download afterwards."
                : communityTab == ArtSource.Other ? "Choose the folder of the game: the one with master.dat." : "It was not found on this computer. Install it first, or choose its folder.");
            GUI.enabled = communityAgreed && !communityBusy;
            bool ready = folder.Length > 0 || canLoad;
            if (ready && GUILayout.Button(Tip(have > 0 ? "Look for more in " + name + "..." : "Get " + name + "...", "Get other game"), accentStyleButton)) AskOtherGame(folder);
            if (GUILayout.Button(Tip("Choose its folder...")))
                StartPicker(PickerMode.GameFolder, "Choose the folder of the game (contains master.dat)", folder.Length > 0 ? folder : DefaultMapDir(), "", UseOtherFolder);
            GUI.enabled = true;
            foreach (var p in CommunityArt.Pages.Where(p => p.source == communityTab))
                if (GUILayout.Button(Tip(p.label, "Open community page"))) Application.OpenURL(p.page);
        }

        private void UseOtherFolder(string folder)
        {
            string game = OtherGameFinder.GameIn(folder, 2);
            if (game == null) { ShowMessage("No game there", "The folder has no master.dat."); return; }
            if (GameFileSystem.SameFolder(game, gameFs.GameRoot)) { ShowMessage("This is your own game", "Choose the folder of the other game."); return; }
            otherFolder = game;
            otherFolderFor = communityTab;
            PlayerPrefs.SetString(PrefOtherGame + communityTab, game);
            AskOtherGame(game);
        }

        private void AskOtherGame(string folder)
        {
            ArtSource source = communityTab;
            string text = CommunityArt.Notice + "\n\nClose the game first. "
                + (folder.Length > 0 ? "The editor reads " + folder + " and changes nothing there. " : "This downloads " + CommunityArt.Games[source].size + " MB. ")
                + "What is new goes into " + gameFs.WriteFolder + ", with its lines at the end of the game's lists. Old numbers stay. This takes a few minutes and cannot be undone here.";
            ShowConfirm("Add " + ArtSources.Labels[(int)source] + "?", text, () => WhenGameEditsMayGo(() => StartCoroutine(GetOtherGame(source, folder))));
        }

        private IEnumerator GetOtherGame(ArtSource source, string folder)
        {
            communityBusy = true;
            communityStop = false;
            var problems = new List<string>();
            string loaded = "";
            if (folder.Length == 0)
            {
                loaded = Path.Combine(CommunityFolder, source.ToString());
                yield return FetchGame(source, loaded, problems);
                folder = problems.Count > 0 || communityStop ? "" : OtherGameFinder.GameIn(loaded, 2) ?? "";
                if (folder.Length == 0 && problems.Count == 0 && !communityStop) problems.Add("The download has no master.dat.");
            }
            OtherGameInstall put = null;
            if (folder.Length > 0)
            {
                string name = ArtSources.Labels[(int)source];
                communityState = name + ": opening";
                yield return null;
                IEnumerator<string> look = null;
                (LetterSet letters, string texts) mine = (GameText.Letters, GameText.Folder), theirs = mine;
                try
                {
                    otherGame = new OtherGame(GameFileSystem.Open(folder), gameFs, source == ArtSource.Other ? Path.GetFileName(folder) : name);
                    // Its names are written in the letters of its own language.
                    UseTextsOf(otherGame.Fs);
                    theirs = (GameText.Letters, GameText.Folder);
                    look = otherGame.Look();
                }
                catch (Exception ex) { problems.Add(ex.Message); }
                GameText.Use(mine.letters, mine.texts);
                while (look != null && !communityStop && StepOther(look, problems, theirs, mine)) yield return null;
                if (problems.Count == 0 && !communityStop)
                {
                    communityState = name + ": making it fit";
                    yield return null;
                    try { otherGame.Fit(); put = new OtherGameInstall(otherGame, gameFs, protos, source); }
                    catch (Exception ex) { problems.Add(ex.Message); }
                    // From here on it is not stopped half way.
                    IEnumerator<string> run = put == null ? null : put.Run();
                    while (run != null && StepOther(run, problems, mine, mine)) yield return null;
                }
                if (otherGame != null) { problems.AddRange(otherGame.Left); otherGame.Dispose(); otherGame = null; }
            }
            if (loaded.Length > 0) DeleteDownload(loaded);
            otherFolderFor = ArtSource.Game;
            communityBusy = false;
            var added = new List<string>();
            if (put != null)
            {
                added.AddRange(Enumerable.Repeat("critter", put.Critters));
                added.AddRange(Enumerable.Repeat("picture", put.Pictures));
                added.AddRange(Enumerable.Repeat("head", put.Heads));
            }
            FinishCommunity(added, problems, put == null ? "" : put.Critters + " critters, " + put.Pictures + " pieces of scenery, walls and floors, " + put.Heads + " heads. They are in all your lists.");
        }

        /// <summary>Works a moment, so that the window stays alive. False when it is done or went wrong.</summary>
        private bool StepOther(IEnumerator<string> work, List<string> problems, (LetterSet letters, string texts) with, (LetterSet letters, string texts) after)
        {
            float until = Time.realtimeSinceStartup + 0.04f;
            GameText.Use(with.letters, with.texts);
            try
            {
                do
                {
                    if (!work.MoveNext()) return false;
                    communityState = work.Current;
                } while (Time.realtimeSinceStartup < until);
                return true;
            }
            catch (Exception ex) { problems.Add(ex.Message); return false; }
            finally { GameText.Use(after.letters, after.texts); }
        }

        private IEnumerator FetchGame(ArtSource source, string to, List<string> problems)
        {
            string zip = to + ".zip";
            try
            {
                Directory.CreateDirectory(to);
                if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(to))).AvailableFreeSpace < RoomForGame) problems.Add("There is not enough room on the disk of " + to + ": it takes 4 GB while it works.");
            }
            catch (Exception ex) { problems.Add(ex.Message); }
            if (problems.Count > 0) yield break;
            communityState = "Downloading " + ArtSources.Labels[(int)source] + ". This can take a while.";
            using (otherDownload = new UnityWebRequest(CommunityArt.Games[source].url, UnityWebRequest.kHttpVerbGET))
            {
                otherDownload.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
                otherDownload.SetRequestHeader("User-Agent", "SHELTER-Editor");
                yield return otherDownload.SendWebRequest();
                if (otherDownload.result != UnityWebRequest.Result.Success && !communityStop) problems.Add("The download failed: " + otherDownload.error);
            }
            otherDownload = null;
            if (problems.Count > 0 || communityStop) yield break;
            communityState = "Unpacking";
            Task unpack = Task.Run(() => OtherGameFinder.Unpack(zip, to));
            while (!unpack.IsCompleted) yield return null;
            if (unpack.IsFaulted) problems.Add("The download could not be unpacked: " + unpack.Exception.InnerException.Message);
        }

        private static void DeleteDownload(string folder)
        {
            try
            {
                if (File.Exists(folder + ".zip")) File.Delete(folder + ".zip");
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
