using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>One letter for each tool that is used often.</summary>
    public static class EditorKeys
    {
        /// <summary>Letters that do something else on the map: test, rotate, take what is under the mouse.</summary>
        public static readonly KeyCode[] Taken = { KeyCode.T, KeyCode.R, KeyCode.I };

        /// <summary>The key, the tool as the editor calls it inside, and its name on the button.</summary>
        public static readonly (KeyCode key, string tool, string name)[] Tools =
        {
            (KeyCode.V, "Select", "Select"), (KeyCode.M, "Move", "Move"), (KeyCode.A, "Area", "Select area"), (KeyCode.P, "Object", "Place object"), (KeyCode.X, "Delete", "Delete"),
            (KeyCode.F, "Floor", "Floor"), (KeyCode.B, "Building", "Building"), (KeyCode.W, "WallLine", "Wall"), (KeyCode.D, "Door", "Door"),
            (KeyCode.N, "Window", "Window"), (KeyCode.G, "Fence", "Fence"), (KeyCode.C, "Cave", "Cave"), (KeyCode.S, "Spray", "Spray"),
            (KeyCode.E, "Eraser", "Eraser")
        };

        /// <summary>The tool of a key, or null.</summary>
        public static string ToolOf(KeyCode key) { return Tools.Where(t => t.key == key).Select(t => t.tool).FirstOrDefault(); }

        /// <summary>The letter of a tool, or null.</summary>
        public static string LetterOf(string tool) { return Tools.Where(t => t.tool == tool).Select(t => t.key.ToString()).FirstOrDefault(); }

        /// <summary>The list for the Options screen.</summary>
        public static string ToolLines() { return string.Concat(Tools.Select(t => t.key + " — " + t.name + "\n")); }
    }
}
