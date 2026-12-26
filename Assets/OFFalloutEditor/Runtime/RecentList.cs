using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Prototypes to find again, the newest first, as one line of text to keep: those placed last, and the favorites.</summary>
    public sealed class RecentList
    {
        public const int Most = 24, MostFavorites = 500;

        private readonly int most;
        public readonly List<int> Items = new List<int>();

        public string Text { get { return string.Join(",", Items.Select(i => i.ToString(CultureInfo.InvariantCulture))); } }

        public RecentList(string text, int most = Most)
        {
            this.most = most;
            foreach (string part in (text ?? "").Split(','))
                if (Items.Count < most && int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid)
                    && !Items.Contains(pid)) Items.Add(pid);
        }

        /// <summary>Puts one in front. False when it stood there already.</summary>
        public bool Add(int pid)
        {
            if (Items.Count > 0 && Items[0] == pid) return false;
            Items.Remove(pid);
            Items.Insert(0, pid);
            if (Items.Count > most) Items.RemoveRange(most, Items.Count - most);
            return true;
        }

        /// <summary>Takes one out, or puts it in when it was not there. True when it is in the list now.</summary>
        public bool Toggle(int pid) { return !Items.Remove(pid) && Add(pid); }
    }
}
