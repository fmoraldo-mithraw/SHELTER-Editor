using System;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem
    {
        /// <summary>The file as the game and its mods bring it, without the copy in the write folder. Null when only that one has it.</summary>
        public byte[] ReadUnderData(string relativePath)
        {
            string rel = Localized(relativePath), english = PlainPath(relativePath);
            return UnderData(rel) ?? (rel == english ? null : UnderData(english));
        }

        private byte[] UnderData(string rel)
        {
            string data = System.IO.Path.GetFullPath(WriteFolder).TrimEnd('\\', '/');
            foreach (IFileSource source in sources)
            {
                if (source is LooseSource loose && string.Equals(loose.Dir, data, StringComparison.OrdinalIgnoreCase)) continue;
                byte[] found = source.Read(rel);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>True when only the write folder has the file in this language. An English one below does not count.</summary>
        public bool OnlyInDataFolder(string relativePath) { return InDataFolder(relativePath) && UnderData(Localized(relativePath)) == null; }

        /// <summary>True when the write folder itself has the file.</summary>
        public bool InDataFolder(string relativePath) { return System.IO.File.Exists(GameList.PathOf(this, relativePath)); }
    }
}
