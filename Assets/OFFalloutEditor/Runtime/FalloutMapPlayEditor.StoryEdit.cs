using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The right side of the screen Endings and holodisks: the fields of one ending, death or holodisk.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly Dictionary<int, Texture2D> endingShown = new Dictionary<int, Texture2D>();
        private string endingSearch = "";
        private int diskPage;
        /// <summary>The narrator file name as it is typed, and the row it is for.</summary>
        private string storyVoice = "";
        private StoryRow storyVoiceFor;

        private void ForgetEndingPictures()
        {
            foreach (Texture2D t in endingShown.Values) if (t != null) Destroy(t);
            endingShown.Clear();
        }

        private void DrawStoryEdit()
        {
            if (selStory < 0)
            {
                DrawStoryAbout();
                List<string> issues = StoryProblems(story);
                Bold(issues.Count == 0 ? "No problems found." : issues.Count + " problem(s):");
                foreach (string issue in issues.Take(40)) Mini("- " + issue);
                return;
            }
            StoryRow r = StoryRows[selStory];
            if (r is EndingSlide s) DrawSlide(s); else if (r is DeathEnding d) DrawDeath(d); else DrawDisk((Holodisk)r);
        }

        private void DrawStoryAbout()
        {
            Bold(StorySides[storySide]);
            if (storySide == 0)
                Box("When the game is won, it goes through this list from top to bottom. It shows each picture whose variable has exactly the number that stands here, while the narrator speaks. "
                    + "Set the variable in a dialogue, a script area or a map script with the result Set global. The result The game ends starts the endings.");
            else if (storySide == 1)
                Box("When the player dies, the narrator says one of these lines. The game picks it by chance from the ones that fit. "
                    + "It counts only the lines that fit, but then takes that place in the whole list, so a line far down is rarely heard.");
            else
                Box("A holodisk is a text that the player can read in the Pip-Boy, under Status. It is there from the moment its variable is not 0. "
                    + "Set the variable in a dialogue, a script area or a map script with the result Set global, or on an object with What items do here.");
            Mini("Click one on the left to change it. The button at the top makes a new one.");
        }

        /// <summary>The variable of a row, a search for another one, and a button for a new one.</summary>
        private void DrawStoryVariable(StoryRow r, string start)
        {
            GUILayout.Label("Variable: " + r.Gvar + "  " + gameNames.Global(r.Gvar), boldStyle);
            int gvar = RefEditor(CondKind.GlobalVar, r.Gvar, "storygvar");
            if (GUILayout.Button(Tip("New variable"), GUILayout.ExpandWidth(false))) gvar = AddGlobalVariable(start);
            if (gvar != r.Gvar) { r.Gvar = gvar; storyDirty = true; }
        }

        private void DrawSlide(EndingSlide s)
        {
            Bold("Ending " + (selStory + 1));
            DrawStoryVariable(s, "GVAR_NEW_ENDING_");
            int value = IntField("Shown when it is", s.Value);
            if (value != s.Value) { s.Value = value; storyDirty = true; }
            GUILayout.Space(6);
            string wrong = endingPictures.Problem(s.Art);
            Mini("Picture " + s.Art + (wrong == null ? ": " + endingPictures.NameOf(s.Art) : ". " + wrong));
            DrawEndingPicture(GUILayoutUtility.GetRect(320f, 240f, GUILayout.ExpandWidth(false)), s.Art);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Choose picture..."))) openChoiceKey = openChoiceKey == "storyart" ? null : "storyart";
            if (GUILayout.Button(Tip("Add my own picture..."))) { AddEndingPicture(s); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (openChoiceKey == "storyart") DrawEndingChoice(s);
            if (s.Art == EndingSlide.Panning)
            {
                Mini("This picture is wider than the screen and moves past.");
                int way = Pick("storyway", s.Direction < 0 ? 1 : 0, new[] { "Moves one way (1)", "Moves the other way (-1)" }, 0);
                if (way != (s.Direction < 0 ? 1 : 0)) { s.Direction = way == 1 ? -1 : 1; storyDirty = true; }
            }
            DrawNarrator(s, StoryTexts.SlideLines(s.Words).Count);
        }

        private void DrawDeath(DeathEnding d)
        {
            Bold("Death " + (selStory + 1));
            if (selStory == ModocDeath) Mini("The game always takes this line of the list for a special death in Modoc.");
            bool asks = GUILayout.Toggle(d.Gvar != -1, Tip(" Only while a variable is low"));
            if (asks != (d.Gvar != -1)) { d.Gvar = asks ? 0 : -1; storyDirty = true; }
            if (d.Gvar != -1)
            {
                DrawStoryVariable(d, "GVAR_NEW_DEATH_");
                int below = IntField("Fits while it is below", d.Value);
                if (below != d.Value) { d.Value = below; storyDirty = true; }
            }
            int known = StoryPlace("Place that is known", "storyknown", d.Known), hidden = StoryPlace("Place not yet known", "storyhidden", d.NotKnown);
            int level = IntField("Player level, at least", d.Level), chance = IntField("Weight (0 to 100)", d.Chance);
            if (known != d.Known || hidden != d.NotKnown || level != d.Level || chance != d.Chance)
            {
                (d.Known, d.NotKnown, d.Level, d.Chance) = (known, hidden, level, chance);
                storyDirty = true;
            }
            DrawNarrator(d, 0);
        }

        /// <summary>A place of the world map, or none (-1).</summary>
        private int StoryPlace(string label, string key, int place)
        {
            int[] ids = new[] { -1 }.Concat(gameNames.Areas.Keys).Concat(new[] { place }).Distinct().ToArray();
            string[] names = ids.Select(i => i == -1 ? "(any)" : gameNames.Areas.TryGetValue(i, out string n) ? n : "Place " + i).ToArray();
            int at = Math.Max(0, Array.IndexOf(ids, place));
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            PickRow(key, names[at], 0);
            GUILayout.EndHorizontal();
            return ids[PickList(key, at, names)];
        }

        /// <summary>The name that is typed counts only after a click: it can be that of a file with a text of its own, which must not get lost.</summary>
        private void DrawVoiceName(StoryRow r, string voice)
        {
            if (!ReferenceEquals(storyVoiceFor, r)) { storyVoiceFor = r; storyVoice = voice; }
            storyVoice = TextField("Narrator file", storyVoice);
            if (!StoryVoiceOpen) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Use this name"))) { AskVoice(r, storyVoice.Trim()); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Keep the old name"))) { storyVoiceFor = null; GUIUtility.keyboardControl = 0; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
        }

        /// <summary>Another name was typed for the narrator file of the open row, and not used yet.</summary>
        private bool StoryVoiceOpen
        {
            get { return storyVoiceFor != null && StoryRows.Contains(storyVoiceFor) && storyVoice != StoryBook.VoiceOf(storyVoiceFor); }
        }

        /// <summary>True, with a message, while a typed name is not used yet: going on would drop it without a word.</summary>
        private bool VoiceWaits()
        {
            if (!StoryVoiceOpen) return false;
            ShowMessage("Finish the narrator file first", "You typed another name at Narrator file. Click Use this name, or Keep the old name.");
            return true;
        }

        private void AskVoice(StoryRow r, string name)
        {
            if (!DialogueDocument.IsValidName(name + ".MSG", out _)) { ShowMessage("Narrator file", "A name has 1 to 8 letters, numbers, _ or -."); return; }
            void Use(string words)
            {
                if (r is EndingSlide s) s.Voice = name; else ((DeathEnding)r).Voice = name;
                r.Words = words;
                storyVoiceFor = null;
                storyDirty = true;
            }
            string there = story.TextAt(name, r, gameFs);
            if (there == null || there == r.Words) { Use(r.Words); return; }
            ShowConfirm("Take over the text of " + name + "?", "The file " + name + " has a text already:\n\n" + (there.Length > 200 ? there.Substring(0, 200) + "..." : there)
                + "\n\nWith this name you get that text here" + (r.Words.Trim().Length > 0 ? " in place of yours" : "") + ". To keep yours, choose a name that is not used.", () => Use(there));
        }

        /// <summary>The text of the narrator and the name of its files.</summary>
        private void DrawNarrator(StoryRow r, int lines)
        {
            GUILayout.Space(6);
            GUILayout.Label("The narrator says");
            // The text goes to the file of the name that counts, so it waits until the typed name does.
            bool waits = StoryVoiceOpen && ReferenceEquals(storyVoiceFor, r);
            GUI.enabled = !waits;
            string words = TextBox("storywords", r.Words, 110f);
            GUI.enabled = true;
            if (waits) Mini("You typed another narrator file. Click Use this name or Keep the old name, then write.");
            else if (words != r.Words) { story.SetWords(r, words); storyDirty = true; }
            string voice = StoryBook.VoiceOf(r);
            DrawVoiceName(r, voice);
            int others = story.Slides.Concat<StoryRow>(story.Deaths).Count(o => o != r && StoryBook.Same(StoryBook.VoiceOf(o), voice));
            if (others > 0) Mini("The same file is used " + others + " more time(s) in these lists. The text changes there too.");
            if (voice.Trim().Length == 0) return;
            bool sound = gameFs.FileExists(StoryBook.SoundOf(voice));
            if (sound) Mini("The game has a voice for it (" + voice.Trim() + ".acm). It plays while the text is shown, so a changed text does not fit the voice any more.");
            else if (lines > 0) Mini("No voice. The text stays for about " + Mathf.CeilToInt(r.Words.Length * 0.08f) + " seconds, in " + lines + " part(s). Players see it only with subtitles on; without them the picture stays for 3 seconds.");
            else Mini("No voice. Players see the text only with subtitles on, and only for 3 seconds.");
            if (!sound) Mini("For a voice, put a sound file of the game's kind here: data\\" + StoryBook.SoundOf(voice).Replace('/', '\\'));
        }

        private void DrawDisk(Holodisk h)
        {
            Bold("Holodisk");
            string name = TextField("Name in the Pip-Boy", h.Name);
            if (name != h.Name) { h.Name = name; storyDirty = true; }
            DrawStoryVariable(h, "GVAR_NEW_DISK_");
            Mini("The player has the holodisk as soon as this variable is not 0.");
            GUILayout.Label("Text (an empty line stays an empty line)");
            string words = TextBox("storydisk", h.Words, 200f);
            if (words != h.Words) { h.Words = words; storyDirty = true; }
            // The game counts 35 lines for a page, and the last one can be empty.
            List<string> lines = StoryTexts.DiskLines(h.Words);
            int pages = lines.Count / StoryTexts.DiskPage + 1;
            diskPage = Mathf.Clamp(diskPage, 0, pages - 1);
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("As in the Pip-Boy: page " + (diskPage + 1) + " of " + pages, boldStyle);
            GUILayout.FlexibleSpace();
            GUI.enabled = diskPage > 0;
            if (GUILayout.Button(Tip("Page back"))) diskPage--;
            GUI.enabled = diskPage < pages - 1;
            if (GUILayout.Button(Tip("Next page"))) diskPage++;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            Box(string.Join("\n", lines.Skip(diskPage * StoryTexts.DiskPage).Take(StoryTexts.DiskPage).Select(l => l == StoryTexts.DiskGap ? "" : l).ToArray()));
        }

        private void DrawEndingPicture(Rect r, int number)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!endingShown.TryGetValue(number, out Texture2D tex))
            {
                uint[] px = endingPictures.Small(number, 2, out int w, out int h);
                if (px != null)
                {
                    tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    // Unity's rows start at the bottom.
                    IEnumerable<uint> upside = Enumerable.Range(0, px.Length).Select(i => px[(h - 1 - i / w) * w + i % w]);
                    tex.SetPixels32(upside.Select(c => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255)).ToArray());
                    tex.Apply();
                }
                endingShown[number] = tex;
            }
            if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit); else DrawRect(r, new Color(0, 0, 0, 0.5f));
        }

        private void DrawEndingChoice(EndingSlide s)
        {
            endingSearch = TextField("Find picture", endingSearch);
            string find = endingSearch.Trim().ToLowerInvariant();
            GUILayout.BeginVertical(boxStyle);
            ruleChoiceScroll = GUILayout.BeginScrollView(ruleChoiceScroll, GUILayout.Height(200f));
            foreach (int i in endingPictures.Fitting().Where(i => find.Length == 0 || endingPictures.NameOf(i).Contains(find)))
                if (GUILayout.Button((i == s.Art ? "> " : "") + i + "  " + endingPictures.NameOf(i))) { s.Art = i; storyDirty = true; }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        /// <summary>The picture goes into the game at once, because an ending needs its number.</summary>
        private void AddEndingPicture(EndingSlide s)
        {
            pickerExt = ".PNG";
            StartPicker(PickerMode.OpenFile, "Add a picture (.png, " + EndingPictures.Width + " x " + EndingPictures.Height + ")", DefaultMapDir(), "", path =>
            {
                try
                {
                    string name = ArtImport.CleanName(Path.GetFileNameWithoutExtension(path));
                    s.Art = endingPictures.Add(name, SheetPicture.Decode(File.ReadAllBytes(path)), canvas.Art.PaletteArgb);
                    storyDirty = true;
                    ShowMessage("Picture added", "The game has it as picture " + s.Art + " (" + name + "), in the game's own colours. Save to game folder writes the ending that shows it.");
                }
                catch (Exception ex) { ShowMessage("Could not add the picture", ex.Message); }
            });
        }
    }
}
