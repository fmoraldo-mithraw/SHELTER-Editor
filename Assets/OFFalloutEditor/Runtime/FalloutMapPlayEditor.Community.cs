using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace OFFalloutEditor
{
    /// <summary>The Community art screen: critters to download into the game, and art from a folder.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool communityOpen, communityAgreed;
        private List<CommunitySet> communitySets;
        private readonly HashSet<string> communityPicked = new HashSet<string>();
        private ArtSource communityTab = ArtSource.Rotators;
        private Vector2 communityScroll;
        private string communitySearch = "", communityState = "";
        private CommunityDownload communityLoad;
        private bool communityBusy, communityStop;
        private CommunitySet communityShown;
        private Texture2D communityPicture;
        private int communityAsked;

        private static string CommunityFolder { get { return Path.Combine(Application.temporaryCachePath, "CommunityArt"); } }

        private void OpenCommunity()
        {
            if (gameFs == null || protos == null || canvas.Art == null)
            {
                ShowMessage("Load the game folder first", "The art goes into your game. Choose your Fallout folder in Options... > Game folder");
                return;
            }
            if (gameFs.IsFallout1) { ShowMessage("Fallout 2 only", "New critters can only be added to Fallout 2."); return; }
            if (communitySets == null)
            {
                var list = Resources.Load<TextAsset>(CommunityArt.Resource);
                communitySets = CommunityArt.Read(list == null ? "" : list.text);
            }
            communityOpen = true;
        }

        private void CloseCommunity()
        {
            communityOpen = false;
            communityShown = null;
            DropCommunityPicture();
        }

        private void DropCommunityPicture()
        {
            communityAsked++;
            if (communityPicture != null) DestroyImmediate(communityPicture);
            communityPicture = null;
        }

        private void DrawCommunity()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            GUI.enabled = !communityBusy;
            if (GUILayout.Button(Tip("< Back to the map"))) { CloseCommunity(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            GUILayout.Label("Community art", accentStyle);
            GUILayout.FlexibleSpace();
            if (communityBusy && GUILayout.Button(Tip("Stop", "Stop download"))) { communityStop = true; if (otherDownload != null) otherDownload.Abort();
                if (communityLoad != null) communityLoad.Stopped = true; }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f, side = Mathf.Clamp(UiWidth * 0.28f, 240f, 380f);
            GUILayout.BeginArea(new Rect(0, top, UiWidth - side - 6f, UiHeight - top), panelStyle);
            GUILayout.Label(CommunityArt.Notice, wrapStyle);
            GUI.enabled = !communityBusy;
            communityAgreed = GUILayout.Toggle(communityAgreed, Tip("I use it for myself, and ask the authors before I share it"));
            ArtSource[] tabs =
            {
                ArtSource.Rotators, ArtSource.Hero, ArtSource.Sonora, ArtSource.Nevada, ArtSource.Resurrection, ArtSource.Other, ArtSource.Heads,
                    ArtSource.Archive
            };
            int at = Array.IndexOf(tabs, communityTab);
            GUIContent[] names = tabs.Select(s => Tip(ArtSources.Labels[(int)s], "Source:" + ArtSources.Labels[(int)s])).ToArray();
            int picked = GUILayout.SelectionGrid(at, names, 4, tabStyle);
            GUI.enabled = true;
            if (picked != at) { communityTab = tabs[picked]; communityScroll = Vector2.zero; GUIUtility.ExitGUI(); }
            if (CommunityArt.IsGame(communityTab)) DrawOtherGame();
            else if (communityTab == ArtSource.Heads || communityTab == ArtSource.Archive) DrawCommunityFolder(); else DrawCommunitySets();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(UiWidth - side, top, side, UiHeight - top), panelStyle);
            DrawCommunitySide(side);
            KeepTip(); GUILayout.EndArea();
        }

        private List<CommunitySet> CommunityList()
        {
            string s = communitySearch.Trim().ToLowerInvariant();
            return communitySets.Where(c => c.Source == communityTab && (s.Length == 0 || (c.Title + " " + c.Author + " "
                + c.Art).ToLowerInvariant().Contains(s))).ToList();
        }

        private void DrawCommunitySets()
        {
            communitySearch = TextField("Search", communitySearch);
            List<CommunitySet> shown = CommunityList();
            communityScroll = GUILayout.BeginScrollView(communityScroll);
            foreach (CommunitySet c in shown)
            {
                GUILayout.BeginHorizontal();
                bool there = Sources.Has(c.Id);
                GUI.enabled = !there && !communityBusy;
                bool was = communityPicked.Contains(c.Id), now = GUILayout.Toggle(was, "", GUILayout.Width(20));
                GUI.enabled = true;
                if (now != was) { if (now) communityPicked.Add(c.Id); else communityPicked.Remove(c.Id); }
                if (GUILayout.Button(Tip(c.Title, "Community row"), c == communityShown ? accentStyleButton : GUI.skin.button)) { ShowCommunity(c); GUIUtility.ExitGUI(); }
                GUILayout.Label(there ? "in the game" : c.Kilobytes / 1000f >= 1f ? (c.Kilobytes / 1000) + " MB" : c.Kilobytes + " KB", miniStyle, GUILayout.Width(84));
                GUILayout.EndHorizontal();
            }
            if (shown.Count == 0) Mini("Nothing has that name.");
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            GUI.enabled = !communityBusy;
            if (GUILayout.Button(Tip("Tick all shown"))) communityPicked.UnionWith(shown.Where(c => !Sources.Has(c.Id)).Select(c => c.Id));
            if (GUILayout.Button(Tip("Tick new critters"))) communityPicked.UnionWith(shown.Where(c => !c.OnlyMoves && !Sources.Has(c.Id)).Select(c => c.Id));
            if (GUILayout.Button(Tip("Tick none"))) communityPicked.Clear();
            GUI.enabled = !communityBusy && communityAgreed && communityPicked.Count > 0;
            int size = communitySets.Where(c => communityPicked.Contains(c.Id)).Sum(c => c.Kilobytes) / 1000;
            if (GUILayout.Button(Tip("Download and add " + communityPicked.Count + " (" + size + " MB)...", "Download and add"), accentStyleButton)) AskCommunity(size);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawCommunityFolder()
        {
            bool heads = communityTab == ArtSource.Heads;
            GUILayout.Space(8);
            Wrap("These places do not let the editor in. Open the page, download what you like with your browser, and unpack it into a folder of its own.");
            foreach (var p in CommunityArt.Pages.Where(p => p.source == communityTab))
                if (GUILayout.Button(Tip(p.label, "Open community page"))) Application.OpenURL(p.page);
            GUILayout.Space(8);
            Wrap(heads ? "Then choose that folder. Every PNG and FRM picture in it becomes a talking head that does not move. You find them at Choose head..."
                : "Then choose that folder. Critters keep all their moves. Pictures of " + FrmPicture.TileWidth + " x " + FrmPicture.TileHeight
                    + " become floor tiles, a folder with wall in its name gives walls, and all others become scenery.");
            if (!heads) Mini("New scenery and walls work like the object picked in the strip, if it is of that kind: it decides what they block.");
            GUI.enabled = communityAgreed && !communityBusy;
            if (GUILayout.Button(heads ? Tip("Add heads from a folder...") : Tip("Add art from a folder..."), accentStyleButton))
                StartPicker(PickerMode.GameFolder, "Choose the folder with the pictures", DefaultMapDir(), "", folder => { if (heads) AddHeadsFrom(folder); else AddArtFrom(folder); });
            GUI.enabled = true;
        }

        private void DrawCommunitySide(float width)
        {
            if (communityState.Length > 0) Box(communityState);
            if (communityBusy && otherDownload != null) DrawProgress(width, otherDownload.downloadProgress);
            if (communityBusy && communityLoad != null)
            {
                DrawProgress(width, communityLoad.Done / (float)Mathf.Max(1, communityLoad.Set.Files.Count));
            }
            Section("Show in the lists");
            Mini("These switches also stand under Sources in the strip under the map.");
            DrawSourceSwitches(1);
            if (communityShown == null) { Mini("Click a name on the left to see its picture."); return; }
            Section("Picture");
            Bold(communityShown.Title);
            Mini("By " + communityShown.Author + ". " + communityShown.Files.Count + " files.");
            Wrap(communityShown.OnlyMoves ? "More or better moves for the critter " + communityShown.Art + " of the game. Every critter with that look gets them. No new critter comes in."
                : "A new critter. You find it under Critters.");
            if (communityPicture != null) GUILayout.Label(communityPicture);
        }

        private void DrawProgress(float width, float part)
        {
            Rect bar = GUILayoutUtility.GetRect(width - 30f, 12f);
            DrawRect(bar, ThemeEdge);
            DrawRect(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(part), bar.height), ThemeAccent);
        }

        private void ShowCommunity(CommunitySet set)
        {
            communityShown = set;
            DropCommunityPicture();
            StartCoroutine(FetchCommunityPicture(set, communityAsked));
        }

        private IEnumerator FetchCommunityPicture(CommunitySet set, int asked)
        {
            using (UnityWebRequest ask = UnityWebRequest.Get(set.Url(set.Picture)))
            {
                ask.timeout = 30;
                ask.SetRequestHeader("User-Agent", "SHELTER-Editor");
                yield return ask.SendWebRequest();
                if (asked != communityAsked || canvas.Art == null) yield break;
                FrmAnimation a = ask.result == UnityWebRequest.Result.Success ? FrmAnimation.Read(ask.downloadHandler.data) : null;
                if (a == null) communityState = "Could not load the picture: " + ask.error;
                else communityPicture = SpriteThumbnails.FromFrame(a.Dirs[2][0], canvas.Art.PaletteArgb);
            }
        }

        private void AskCommunity(int size)
        {
            List<CommunitySet> sets = communitySets.Where(c => communityPicked.Contains(c.Id)).ToList();
            int moves = sets.Count(s => s.OnlyMoves);
            string text = CommunityArt.Notice + "\n\nClose the game first. This loads " + size + " MB and writes into " + gameFs.WriteFolder + ":\n"
                + "- the pictures in art\\critters\n"
                + (sets.Count > moves ? "- " + (sets.Count - moves) + " new critters: a line for each at the end of the two critter lists, and their names. No old line moves\n" : "")
                + (moves > 0 ? "- " + moves + " sets of moves for critters of the game. Files that are in the folder already are kept as .bak\n" : "")
                + "\nThis cannot be undone here.";
            ShowConfirm("Download and add " + sets.Count + "?", text, () => WhenGameEditsMayGo(() => StartCoroutine(LoadCommunity(sets))));
        }

        private IEnumerator LoadCommunity(List<CommunitySet> sets)
        {
            communityBusy = true;
            communityStop = false;
            var added = new List<string>();
            var problems = new List<string>();
            for (int i = 0; i < sets.Count && !communityStop; i++)
            {
                CommunitySet s = sets[i];
                communityState = (i + 1) + " of " + sets.Count + ": loading " + s.Title;
                communityLoad = new CommunityDownload(s, CommunityFolder);
                yield return communityLoad.Run();
                if (communityLoad.Error.Length > 0) { if (!communityStop) problems.Add(s.Title + ": " + communityLoad.Error); continue; }
                communityState = (i + 1) + " of " + sets.Count + ": adding " + s.Title;
                yield return null;
                try
                {
                    AddCommunity(s, communityLoad, problems);
                    added.Add(s.Title);
                    communityPicked.Remove(s.Id);
                    communityLoad.Clear();
                }
                catch (Exception ex) { problems.Add(s.Title + ": " + ex.Message); }
            }
            communityBusy = false;
            communityLoad = null;
            FinishCommunity(added, problems, "You find new critters under Critters.");
        }

        private void AddCommunity(CommunitySet s, CommunityDownload load, List<string> problems)
        {
            if (s.OnlyMoves)
            {
                CommunityInstall.AddMoves(gameFs, s.Art, s.Files.Select(load.PathOf), problems);
                CommunityInstall.Note(gameFs, all => all.Note(s.Source, ArtSources.Moves, 0, s.Id));
                return;
            }
            int pid = CommunityInstall.AddCritter(gameFs, protos, load.PathOf(s.Picture), s.Title, "Made by " + s.Author + ".");
            CommunityInstall.Note(gameFs, all => all.Note(s.Source, ArtSources.Object, pid, s.Id));
        }

        /// <summary>Reads the game again, so that the new things are in every list, and says what happened.</summary>
        private void FinishCommunity(List<string> added, List<string> problems, string where)
        {
            sources = null;
            if (added.Count > 0) ReloadGameFolder();
            communityState = added.Count == 0 ? "Nothing was added." : "Added " + added.Count + ". " + where;
            string wrong = problems.Count == 0 ? "" : "\n\nNot added, or left out:\n" + string.Join("\n", problems.Take(12)) + (problems.Count > 12 ? "\n... and " + (problems.Count - 12) + " more." : "");
            ShowMessage("Community art", communityState + wrong);
        }
    }
}
