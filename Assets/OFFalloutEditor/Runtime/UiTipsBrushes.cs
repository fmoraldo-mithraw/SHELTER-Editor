using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the object brushes, the black edge, front and behind, and the pictures the editor saves.</summary>
    internal static class UiTipsBrushes
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Tool:Spray objects"] = "Click or drag to scatter plants, stones, rubbish, items or critters round the mouse. Nothing lands on another object.",
            ["Tool:Erase objects"] = "Click or drag to delete all objects under a round brush. It takes only what you can see: hide a layer to keep it.",
            ["Tool:Black edge"] = "Drag a box: black goes all round it, as at the edge of the game's caves, and hides the ragged end of the floor.",
            ["Spread (hexes)"] = "How far from the mouse the objects land. The keys [ and ] change it too.",
            ["How many at once"] = "How many objects each handful has. The keys { and } change it too.",
            ["Only where there is a floor"] = "Leave out hexes without a floor tile, where the map is black.",
            ["Turn critters by chance"] = "Each critter looks to another side. Off: all look the same way.",
            ["Add picked object to the mix"] = "The spray takes one of the mix by chance. Pick the next object in the strip under the map and add it too.",
            ["Out of the mix"] = "The spray no longer uses this one.",
            ["Brush size (hexes)"] = "How wide the eraser is. 1 is a single hex. The keys [ and ] change it too.",
            ["Pick:edgeshape"] = "All round a box lays four sides at once. One line is for a single side.",
            ["Black on the other side"] = "The black lies away from the middle of the map. Tick this to turn it round.",
            ["Rows of black"] = "One row is 160 pixels wide at the sides. Take more when you still see floor outside the black.",
            ["Make this label..."] = "Add this picture to the game and give it to this place. It asks first.",
            ["To front"] = "Draw this object over everything it overlaps.",
            ["Forward"] = "Draw this object over the next one that covers it, such as a radio that a table hides.",
            ["Backward"] = "Draw this object behind the next one that it covers.",
            ["To back"] = "Draw this object behind everything it overlaps.",
            ["Pick:picturesize"] = "Full size has every pixel of the game and can be 8000 pixels wide. Half is good for most uses.",
            ["Save a picture of the map..."] = "Save this whole elevation as a PNG picture. It shows what you see now: the Hide switches and the Night switch count.",
            ["Save its moves as sprite sheets..."] = "Save every move of this critter as PNG pictures that you can paint over, and take back in New character.",
        };
    }
}
