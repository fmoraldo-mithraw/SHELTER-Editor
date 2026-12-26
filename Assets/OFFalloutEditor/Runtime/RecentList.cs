using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The prototypes placed last, the newest first, as one line of text to keep.</summary>
    public sealed class RecentList
    {
        public const int Most = 24;

        public readonly List<int> Items = new List<int>();

        public string Text { get { return string.Join(",", Items.Select(i => i.ToString(CultureInfo.InvariantCulture))); } }

        public RecentList(string text)
        {
            foreach (string part in (text ?? "").Split(','))
                if (Items.Count < Most && int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid)
                    && !Items.Contains(pid)) Items.Add(pid);
        }

        /// <summary>Puts one in front. False when it stood there already.</summary>
        public bool Add(int pid)
        {
            if (Items.Count > 0 && Items[0] == pid) return false;
            Items.Remove(pid);
            Items.Insert(0, pid);
            if (Items.Count > Most) Items.RemoveRange(Most, Items.Count - Most);
            return true;
        }
    }
}
