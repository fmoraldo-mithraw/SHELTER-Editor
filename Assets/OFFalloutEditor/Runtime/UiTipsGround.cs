using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of Fill the ground; UiTips adds them to its list.</summary>
    internal static class UiTipsGround
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Fill the ground..."] = "Lay a whole floor at once: desert, grass, vault floor, the ground of a game map or your own.",
            ["Ground template"] = "What the ground is made of. Yours have a star before their name.",
            ["Pick:groundtemplate"] = "What the ground is made of. Yours have a star before their name.",
            ["Ground seed"] = "The same number gives the same ground. Another number puts the patches in other places.",
            ["New seed"] = "Another ground of the same kind. Right after a fill, the map changes at once.",
            ["Rough patches, %"] = "How much of the desert is stony ground.",
            ["Only where there is no floor"] = "On: floor you have already stays, and the rest is filled. Off: all floor is replaced. It asks first.",
            ["Fill"] = "Fill the active elevation. Undo takes it back.",
            ["Find map"] = "Type part of a map's file name.",
            ["Elevation to copy"] = "Which elevation of that map to copy the floor from.",
            ["Template name"] = "The name you will see in the template list.",
            ["Save this ground as a template"] = "Keep the floor of this elevation, to use in any map. Roofs and objects are not kept.",
            ["Rename template"] = "Give this template the name in the box.",
            ["Delete template"] = "Delete this template. Maps filled with it stay as they are.",
            ["Town generator..."] = "Put streets, houses and ruins on this map in one go. The panel opens here.",
            ["Read the game's houses and streets"] = "Learn the houses, streets and ruins from the maps of the game. It is kept, so it happens only once.",
            ["Pick:townsize"] = "How big the town is, and how many streets it has.",
            ["Pick:townmiddle"] = "Where the middle of the town is.",
            ["Most houses"] = "The style of most houses. Styles without a door are not in the list.",
            ["Pick:townhouse"] = "The style of most houses. Styles without a door are not in the list.",
            ["Some other houses"] = "A second style for about one house in three.",
            ["Pick:townother"] = "A second style for about one house in three.",
            ["Main street"] = "The kind of street that runs from left to right.",
            ["Pick:townmain"] = "The kind of street that runs from left to right.",
            ["Side streets"] = "The kind of street that crosses the main street.",
            ["Pick:townside"] = "The kind of street that crosses the main street.",
            ["Built on, %"] = "How much of the room beside the streets gets a house or a ruin. Less leaves more gaps.",
            ["Ruins, %"] = "How many of the houses are ruins from the game's city maps.",
            ["Town seed"] = "The same seed and settings always give the same town.",
            ["Another town"] = "Build a town with a new seed. It takes the place of the one you just made.",
            ["Build the town"] = "Put the town on the active elevation. One Undo takes it back.",
            ["Pick:floorpattern"] = "Lay one tile, a floor of the game that repeats, or a pattern of your own from Tilesets."
        };
    }
}
