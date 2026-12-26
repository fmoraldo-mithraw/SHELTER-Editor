using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the Fence tool, the recent objects and the elevation buttons.</summary>
    internal static class UiTipsFences
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Tool:Draw fence"] = "Drag a box: a fence goes all round it, with corners and, if you like, a gate. It can also draw one straight fence.",
            ["Pick:fenceshape"] = "A whole enclosure draws all four sides at once. One straight fence follows a row or a column.",
            ["Pick:fencegate"] = "Leave an opening in the middle of one side. The back is at the top of the screen, the front at the bottom.",
            ["Pick:fencedoor"] = "What closes the gate: nothing, the door you picked last in the strip, or a door that stands in such a fence on the game's maps.",
            ["Pick:fencestyle"] = "The kinds of fence that stand on the maps of your game.",
            ["Gate width (hexes)"] = "How wide the opening is. A short side makes it narrower, so that a piece stays at each corner.",
            ["Use the picked object"] = "Build it from the object picked in the strip under the map, such as sandbags, barrels or stones.",
            ["One every (hexes)"] = "1 puts one on every hex. More leaves gaps that people can walk through.",
            ["Learn fences from the game maps (a few seconds)"] = "Read which fence pieces the game puts beside each other. This is kept for the next start.",
            ["Strip:Recent"] = "The objects you placed last, the newest first. They stay after a new start.",
            ["Elev:0"] = "Show elevation 0, the ground floor of most maps. Page Up and Page Down change it too.",
            ["Elev:1"] = "Show elevation 1. Brackets mean that the map does not have it yet.",
            ["Elev:2"] = "Show elevation 2. Brackets mean that the map does not have it yet.",
        };
    }
}
