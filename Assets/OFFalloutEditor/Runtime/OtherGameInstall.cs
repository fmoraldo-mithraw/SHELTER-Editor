using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Puts everything new of another game into the open one. The pictures and prototypes are written first and every list once, at
    /// the end, so a stop half way leaves the game as it was, and the old lists stay in their .bak files.
    /// </summary>
    public sealed class OtherGameInstall
    {
        private const int CritterType = (int)ObjectType.Critter << 24, PerStep = 40;

        private readonly OtherGame from;
        private readonly GameFileSystem fs;
        private readonly ProtoDatabase db;
        private readonly ArtSource source;
        public int Critters, Pictures, Heads;

        public OtherGameInstall(OtherGame from, GameFileSystem fs, ProtoDatabase db, ArtSource source)
        {
            this.from = from; this.fs = fs; this.db = db; this.source = source;
        }

        public IEnumerator<string> Run()
        {
            // First of all: these stop when the open mod is hidden by another.
            fs.NeedVisible(CharacterImport.ArtList, CharacterImport.ProtoList, CharacterImport.Texts, HeadImport.List, ArtSources.File);
            var notes = new List<(string kind, int number, string id)>();
            foreach (string step in AddCritters(notes)) yield return step;
            Note(notes);
            FolderArt.Prepare(from.Pictures, fs, null, null, from.Left);
            var numbers = ArtImport.NumbersOf(fs, from.Pictures);
            foreach (int done in ArtImport.Steps(fs, null, from.Pictures, null)) if (done % PerStep == 0) yield return "Adding picture " + done + " of " + from.Pictures.Count;
            Pictures = from.Pictures.Count;
            for (int i = 0; i < numbers.Count; i++) notes.Add((numbers[i].kind, numbers[i].number, from.IdOf(from.Pictures[i].Kind, from.Pictures[i].Source)));
            Note(notes);
            foreach (string step in AddHeads(notes)) yield return step;
            Note(notes);
        }

        /// <summary>Written after every part, so that what is in the lists always has its note.</summary>
        private void Note(List<(string kind, int number, string id)> notes)
        {
            if (notes.Count == 0) return;
            CommunityInstall.Note(fs, all => { foreach (var n in notes) all.Note(source, n.kind, n.number, n.id); });
            notes.Clear();
        }

        private IEnumerable<string> AddCritters(List<(string, int, string)> notes)
        {
            string[] arts = ProtoDatabase.SplitLines(fs.ReadFile(CharacterImport.ArtList)),
                protos = ProtoDatabase.SplitLines(fs.ReadFile(CharacterImport.ProtoList));
            var used = new HashSet<string>(arts.Select(CommunityInstall.First));
            var names = new HashSet<string>(protos.Select(CommunityInstall.First));
            var ids = new HashSet<int>(MsgFile.Read(fs.ReadFile(CharacterImport.Texts)).Keys);
            List<string> artLines = new List<string>(), protoLines = new List<string>();
            var texts = new Dictionary<int, string>();
            var likes = new Dictionary<string, ProtoInfo>();
            int done = 0;
            foreach (OtherGame.Critter c in from.Critters)
            {
                yield return "Adding critter " + ++done + " of " + from.Critters.Count + ": " + c.Title;
                Dictionary<string, byte[]> files = FilesOf(c);
                if (files == null) continue;
                string art = c.Art.Length == 6 && !used.Contains(c.Art) ? c.Art : CommunityInstall.FreeArt(used, CommunityInstall.SortOf(c.Art));
                used.Add(art);
                string sort = c.Art.PadRight(6, '0').Substring(0, 4);
                if (!likes.TryGetValue(sort, out ProtoInfo like)) likes[sort] = like = CommunityInstall.LikeFor(fs, db, c.Art.PadRight(6, '0'));
                if (like == null) throw new InvalidOperationException("The game has no critter to copy the behaviour of.");
                foreach (var f in files) GameList.Write(fs, "art/critters/" + art + f.Key, f.Value, false, false);
                int line = protos.Length + protoLines.Count + 1, text = line * 100;
                while (ids.Contains(text) || ids.Contains(text + 1)) text += 100;
                ids.Add(text);
                byte[] pro = (byte[])fs.ReadFile("proto/critters/" + like.FileName).Clone();
                FrmPicture.Be(pro, 0x00, CritterType | line, 4);
                FrmPicture.Be(pro, 0x04, text, 4);
                FrmPicture.Be(pro, 0x08, CritterType | (arts.Length + artLines.Count), 4);
                FrmPicture.Be(pro, 0x1C, -1, 4);
                int number = line;
                while (names.Contains(number.ToString("00000000") + ".pro")) number++;
                string file = number.ToString("00000000") + ".pro";
                names.Add(file);
                GameList.Write(fs, "proto/critters/" + file, pro, true, true);
                artLines.Add(art + "," + CharacterImport.AliasLine(fs, like.Fid & 0xFFF) + "," + (files.ContainsKey("at.frm") || files.ContainsKey("at.fr0") ? 1 : 0));
                protoLines.Add(file);
                texts[text] = CharacterImport.Plain(ArtImport.Writable(c.Title, c.Art));
                texts[text + 1] = "";
                notes.Add((ArtSources.Object, CritterType | line, from.IdOf("critter", c.Art)));
            }
            Critters = protoLines.Count;
            if (Critters == 0) yield break;
            GameList.SetTexts(fs, CharacterImport.Texts, texts);
            GameList.Append(fs, CharacterImport.ArtList, artLines);
            GameList.Append(fs, CharacterImport.ProtoList, protoLines);
        }

        /// <summary>All moves of a critter. Those the game cannot do without are made when the other game lacks them.</summary>
        private Dictionary<string, byte[]> FilesOf(OtherGame.Critter c)
        {
            var files = new Dictionary<string, byte[]>();
            foreach (string f in c.Files)
            {
                byte[] data = from.Fs.ReadFile("art/critters/" + c.Art + f);
                if (data == null || data.Length > SpriteSheet.MaxFile || FrmAnimation.Read(data) == null) { from.Left.Add(c.Art + f + " is damaged or too large"); continue; }
                files[f] = data;
            }
            bool Has(string code) { return files.ContainsKey(code + ".frm") || files.ContainsKey(code + ".fr0"); }
            if (!Has("aa")) { from.Left.Add(c.Art + ": its standing picture is damaged"); return null; }
            if (CritterCodes.All.Where(m => m.Needed).All(m => Has(m.Code))) return files;
            var p = new CharacterProject();
            foreach (var f in files) p.Files.Add(new CharacterFile { Name = f.Key, Picture = p.Keep(f.Value) });
            return new CharacterSet(p, null, id => null, code => null).Files();
        }

        private IEnumerable<string> AddHeads(List<(string, int, string)> notes)
        {
            string[] lines = ProtoDatabase.SplitLines(fs.ReadFile(HeadImport.List));
            var used = new HashSet<string>(lines.Select(CommunityInstall.First));
            var added = new List<string>();
            foreach (OtherGame.Head h in from.Heads)
            {
                yield return "Adding the head " + h.Name;
                string name = used.Contains(h.Name) ? HeadImport.NameFor(used, h.Name) : h.Name;
                used.Add(name);
                foreach (string f in h.Files) GameList.Write(fs, "art/heads/" + name + f, from.Fs.ReadFile("art/heads/" + h.Name + f), false, false);
                notes.Add((ArtSources.Head, lines.Length + added.Count, from.IdOf("head", h.Name)));
                added.Add(name + "," + h.Fidgets);
            }
            Heads = added.Count;
            if (added.Count > 0) GameList.Append(fs, HeadImport.List, added);
        }
    }
}
