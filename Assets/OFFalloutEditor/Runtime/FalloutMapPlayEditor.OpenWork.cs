using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The unsaved work of every screen but the map. A new screen that can hold unsaved work gets a line here, and nowhere else.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<OpenWork> openWork;

        private List<OpenWork> OtherWork { get { return openWork ?? (openWork = ListOpenWork()); } }

        private List<OpenWork> ListOpenWork()
        {
            byte[] Utf8(string text) { return new UTF8Encoding(false).GetBytes(text); }
            return new List<OpenWork>
            {
                new OpenWork("the dialogue", () => graphDirty && graph != null).Copy("dialogue.json", () => Utf8(graph.ToJson())),
                new OpenWork("the quests", () => questsDirty && questBook != null, true)
                    .Copy("quests.txt", () => Utf8(questBook.WriteList()))
                    .Copy("quests.msg", () => { questBook.SyncTexts(); return questBook.QuestTexts.CopyBytes(); }),
                new OpenWork("the endings and holodisks", () => storyDirty && story != null, true).Copy("story.json", () => Utf8(JsonUtility.ToJson(story, true))),
                new OpenWork("the world map", () => worldDirty && worldLocations != null, true).Copy("world_city.txt", () => Utf8(worldLocations.Write())),
                new OpenWork("the random encounters", () => encounterDirty && encounters != null, true)
                    .Copy("worldmap.txt", () => encounters.CopyBytes())
                    .Copy("encounter_texts.txt", () => { string said = encounters.SaidLines(); return said.Length == 0 ? null : Utf8(said); }),
                new OpenWork("the character", () => chrDirty && chr != null).Copy("character.character", () => Utf8(chr.ToJson())),
                new OpenWork("the tileset", () => tilesetDirty && tileset != null).Copy("tileset.json", () => Utf8(tileset.ToJson())),
                new OpenWork("the item or scenery", () => ProtoDirty, true)
                    .Copy("item.pro", () => protoDraft.Raw)
                    .Copy("item.txt", () => Utf8(ProtoDraftWords())),
                new OpenWork("the Fix-Boy recipes", () => fixDirty && fixBook != null, true).Copy("fixboy.txt", () => fixBook.Write()),
                new OpenWork(() => (uses.Day.On ? "the day of " : uses.Home == ScriptHome.Object ? "what items do on " : "what happens in ") + uses.Title, () => usesDirty && uses != null, true)
                    .Copy("uses.json", () => Utf8(JsonUtility.ToJson(uses))),
                new OpenWork("the text lines", TextLinesUnsaved)
                    .Copy("text_lines.msg", () => Utf8("# " + dialogueDoc.Name + "\r\n").Concat(dialogueDoc.CopyBytes()).ToArray())
            };
        }

        private string ProtoDraftWords()
        {
            string number = protoInfo == null ? "?" : (protoInfo.Pid & 0xFFFFFF).ToString(), kind = protoDraft.Type == (int)ObjectType.Item ? "item" : "scenery";
            return "Number " + number + ", " + kind + "\r\nName: " + protoDraft.Name + "\r\nDescription: " + protoDraft.Description + "\r\n";
        }

        /// <summary>Quests, the world map and more are read again with other game files, so unsaved changes in them would be lost: asks first.</summary>
        private void WhenGameEditsMayGo(Action action)
        {
            List<string> lost = OpenWork.Names(OtherWork, true);
            if (lost.Count == 0) { action(); return; }
            ShowConfirm("Discard unsaved changes?", "Not saved, and lost when the game files are read again: " + string.Join(", ", lost) + ". Discard them?", action);
        }
    }
}
