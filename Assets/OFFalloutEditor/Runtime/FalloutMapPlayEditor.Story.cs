using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The screen for the endings of the game, what the narrator says at a death, and the holodisks of the Pip-Boy. StoryBook does the work.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] StorySides = { "Endings", "Deaths", "Holodisks" };
        /// <summary>The game takes this line of the list for one special death in Modoc, whatever stands there.</summary>
        private const int ModocDeath = 12;
        private bool storyOpen, storyDirty;
        private StoryBook story;
        private EndingPictures endingPictures;
        private int storySide, selStory = -1;
        private string storySearch = "";
        private Vector2 storyListScroll, storyEditScroll;

        private void OpenStory()
        {
            if (gameFs == null) { ShowMessage("Endings and holodisks", "Load the game folder first: these texts live in the game data."); return; }
            if (gameFs.IsFallout1) { ShowMessage("Endings and holodisks", "Fallout 1 keeps its endings and holodisks inside the program, so they cannot be changed. This screen is for Fallout 2."); return; }
            if (gameNames == null) gameNames = GameNames.Load(gameFs);
            // The texts can have changed on the disk, as with Replace all. Work that is not saved stays.
            try { if (story == null || !storyDirty) LoadStory(); }
            catch (Exception ex) { ShowMessage("Could not read the endings and holodisks", ex.Message); return; }
            storyOpen = true;
        }

        private void LoadStory()
        {
            story = StoryBook.Load(gameFs);
            UseEndingPictures();
            selStory = -1;
            storyDirty = false;
        }

        /// <summary>The pictures are read from the open game files, so other files need another list.</summary>
        private void UseEndingPictures()
        {
            endingPictures = new EndingPictures(gameFs);
            ForgetEndingPictures();
        }

        private void ForgetStory()
        {
            story = null;
            storyDirty = storyOpen = false;
            selStory = -1;
            ForgetEndingPictures();
        }

        private IReadOnlyList<StoryRow> StoryRows
        {
            get { return storySide == 0 ? story.Slides : storySide == 1 ? story.Deaths : (IReadOnlyList<StoryRow>)story.Disks; }
        }

        /// <summary>A side of the screen that scrolls, as in the quest editor.</summary>
        private Vector2 BeginStoryScroll(Vector2 at)
        {
            return GUILayout.BeginScrollView(at, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
        }

        private void DrawStory()
        {
            IReadOnlyList<StoryRow> rows = StoryRows;
            if (selStory >= rows.Count) selStory = -1;
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back", "Story back")) && !VoiceWaits()) storyOpen = false;
            Divider();
            if (GUILayout.Button(Tip(storySide == 0 ? "New ending" : storySide == 1 ? "New death" : "New holodisk"))) { if (!VoiceWaits()) NewStoryRow(); GUIUtility.ExitGUI(); }
            GUI.enabled = selStory >= 0;
            if (GUILayout.Button(Tip("Delete", "Story delete"))) { AskDeleteStoryRow(); GUIUtility.ExitGUI(); }
            GUI.enabled = selStory > 0;
            if (GUILayout.Button(Tip("Up", "Story up"))) { MoveStoryRow(-1); GUIUtility.ExitGUI(); }
            GUI.enabled = selStory >= 0 && selStory < rows.Count - 1;
            if (GUILayout.Button(Tip("Down", "Story down"))) { MoveStoryRow(1); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Save to game folder", "Story save"))) { SaveStory(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Reload"))) { ConfirmLose(storyDirty, "endings and holodisks have", ReloadStory); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Export as a mod..."))) { OpenModExport(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            GUILayout.Label(rows.Count + " " + StorySides[storySide].ToLowerInvariant(), accentStyle);
            if (storyDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, listW = Mathf.Clamp(UiWidth * 0.38f, 300f, 520f);
            GUILayout.BeginArea(new Rect(0, top, listW, UiHeight - top));
            DrawStoryList(rows);
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(listW + 4f, top, UiWidth - listW - 4f, UiHeight - top));
            storyEditScroll = BeginStoryScroll(storyEditScroll);
            DrawStoryEdit();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawStoryList(IReadOnlyList<StoryRow> rows)
        {
            storyListScroll = BeginStoryScroll(storyListScroll);
            int side = GUILayout.Toolbar(storySide, UiTips.Tips(StorySides, "Story:"));
            if (side != storySide && VoiceWaits()) GUIUtility.ExitGUI();
            if (side != storySide) { storySide = side; selStory = -1; openChoiceKey = null; GUIUtility.ExitGUI(); }
            storySearch = TextField("Find", storySearch);
            string s = (storySearch ?? "").Trim().ToLowerInvariant();
            for (int i = 0; i < rows.Count; i++)
            {
                string text = StoryRowText(rows[i], i);
                if (s.Length > 0 && !(text + " " + rows[i].Words + " " + gameNames.Global(rows[i].Gvar)).ToLowerInvariant().Contains(s)) continue;
                if (!GUILayout.Button(text.Length > 70 ? text.Substring(0, 70) + "..." : text, i == selStory ? accentStyleButton : GUI.skin.button)) continue;
                if (i != selStory && VoiceWaits()) GUIUtility.ExitGUI();
                selStory = i;
                openChoiceKey = null;
                GUIUtility.ExitGUI();
            }
            if (rows.Count == 0) Mini("Nothing here yet.");
            GUILayout.EndScrollView();
        }

        private string StoryRowText(StoryRow r, int i)
        {
            string first = r.Words.Split('\n')[0];
            if (r is Holodisk h) return h.Name.Trim().Length > 0 ? h.Name : "(no name)";
            string said = first.Length > 0 ? first : "(no text) " + StoryBook.VoiceOf(r);
            return i + 1 + ". " + (r is EndingSlide s ? gameNames.Global(s.Gvar).Replace("GVAR_", "") + " is " + s.Value + ": " : "") + said;
        }

        private void NewStoryRow()
        {
            if (storySide == 0)
            {
                var made = new EndingSlide { Gvar = AddGlobalVariable("GVAR_NEW_ENDING_"), Art = FirstEndingPicture(), Voice = story.FreeVoice(gameFs, "end_") };
                story.Slides.Insert(selStory < 0 ? story.Slides.Count : selStory + 1, made);
            }
            else if (storySide == 1) story.Deaths.Add(new DeathEnding { Gvar = -1, Value = 0, Voice = story.FreeVoice(gameFs, "dead_") });
            else story.Disks.Add(new Holodisk { Gvar = AddGlobalVariable("GVAR_NEW_DISK_"), Name = "New holodisk" });
            selStory = storySide == 0 && selStory >= 0 ? selStory + 1 : StoryRows.Count - 1;
            storyDirty = true;
        }

        private int FirstEndingPicture()
        {
            EndingSlide near = selStory >= 0 ? story.Slides[selStory] : story.Slides.LastOrDefault();
            return near != null && endingPictures.Problem(near.Art) == null ? near.Art : endingPictures.Fitting().FirstOrDefault();
        }

        private void AskDeleteStoryRow()
        {
            int at = selStory, side = storySide;
            void Go()
            {
                if (side == 0) StoryBook.Delete(story.Slides, at, ref story.SlidesEnd);
                else if (side == 1) StoryBook.Delete(story.Deaths, at, ref story.DeathsEnd);
                else StoryBook.Delete(story.Disks, at, ref story.DisksEnd);
                selStory = -1;
                storyDirty = true;
            }
            string what = side == 1 && at <= ModocDeath ? " The game takes line " + (ModocDeath + 1) + " of this list for a special death in Modoc. After this another line stands there." : "";
            ShowConfirm("Delete this one?", "\"" + StoryRowText(StoryRows[at], at) + "\" goes out of the list when you save. Its texts stay in the game folder." + what, Go);
        }

        private void MoveStoryRow(int by)
        {
            if (storySide == 0) StoryBook.Move(story.Slides, selStory, by);
            else if (storySide == 1) StoryBook.Move(story.Deaths, selStory, by);
            else StoryBook.Move(story.Disks, selStory, by);
            selStory += by;
            storyDirty = true;
        }

        private void ReloadStory()
        {
            // Variables that were added for a quest stay for as long as the quests are not saved.
            if (!questsDirty) { gameNames = GameNames.Load(gameFs); addedGlobals.Clear(); }
            LoadStory();
        }

        private List<string> StoryProblems(StoryBook book) { return book.Problems(gameNames.Globals.Count, endingPictures); }

        private void SaveStory()
        {
            try
            {
                if (VoiceWaits()) return;
                List<string> issues = story.NewProblems(StoryBook.Load(gameFs), gameNames.Globals.Count, endingPictures);
                if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues.Take(20))); return; }
                if (addedGlobals.Count > 0) gameFs.NeedVisible("data/vault13.gam");
                List<string> files = story.Save(gameFs);
                string variables = WriteNewVariables();
                int at = selStory;
                LoadStory();
                selStory = at;
                if (files.Count == 0 && variables.Length == 0) { ShowMessage("Nothing to save", "The game folder already has all of this."); return; }
                ShowMessage("Endings and holodisks saved", "Wrote in " + gameFs.WriteFolder + ":\n" + string.Join("\n", files.Select(f => "- " + f.Replace('/', '\\')).ToArray())
                    + "\nFiles that were already there are kept as .bak, .bak.2 and so on (up to 5 copies)." + variables);
            }
            catch (Exception ex) { ShowMessage("Could not save the endings and holodisks", ex.Message); }
        }
    }
}
