using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of Community art, the sources, and the favorites.</summary>
    internal static class UiTipsCommunity
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Community art..."] = "Download critters that other people made, or add heads, scenery and tiles from a folder. They stand in your lists beside those of the game.",
            ["Sources"] = "Choose which art the lists show: that of the game, or that of each place it was downloaded from.",
            ["Source:Game and mods"] = "The art of the game, your mods, and what you made yourself.",
            ["Source:Rotators"] = "Critters and moves collected by the Rotators, such as black armor, a centipede and a blue assault bot.",
            ["Source:Hero Appearance"] = "The looks of the Hero Appearance mod, here as critters for your maps.",
            ["Source:Talking heads"] = "Heads for dialogues that you added from a folder. They do not move.",
            ["Source:FRM archives"] = "Critters, scenery, walls and tiles that you added from a folder.",
            ["Source:Sonora"] = "Fallout: Sonora, a game made with the engine of Fallout 2. Its critters, scenery, walls, floors and heads.",
            ["Source:Nevada"] = "Fallout of Nevada. Its critters, scenery, walls, floors and heads.",
            ["Source:Resurrection"] = "Fallout 1.5: Resurrection. Its critters, scenery, walls, floors and heads.",
            ["Source:Other games"] = "Any other game made with the engine of Fallout 2.",
            ["Get other game"] = "Find this game on your computer, or download it, and add everything your game does not have. It asks once.",
            ["Choose its folder..."] = "Use the copy of the game in this folder.",
            ["Everything my maps use"] = "Tick every file your maps need, also those of other mods, with the lists they stand in, and leave out added art that nothing uses.",
            ["Strip:Favorites"] = "The objects you marked. Right click a picture in the strip to put it in or take it out.",
            ["I use it for myself, and ask the authors before I share it"] = "Tick this first. The art is not free to share just because it can be downloaded.",
            ["Tick all shown"] = "Tick everything in the list that is not in the game yet, also the moves that change critters of the game.",
            ["Tick new critters"] = "Tick only the new critters. The critters of the game stay as they are.",
            ["Tick none"] = "Take all ticks away.",
            ["Download and add"] = "Load the ticked ones from GitHub and put them into your game. It asks first.",
            ["Stop download"] = "Stop after the file that is loading now. What was added stays.",
            ["Community row"] = "Show its picture and who made it.",
            ["Open community page"] = "Open this page in your browser.",
            ["Add heads from a folder..."] = "Make a talking head of every PNG and FRM picture in a folder.",
            ["Add art from a folder..."] = "Add the critters, scenery, walls and tiles in a folder and the folders in it.",
        };
    }
}
