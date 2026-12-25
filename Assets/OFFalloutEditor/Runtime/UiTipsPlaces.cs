using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of script areas, map scripts, picking a hex and the language of the texts; UiTips adds them to its list.</summary>
    internal static class UiTipsPlaces
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Tool:Script area"] = "Drag to draw an area where something happens when somebody walks in, such as a trap.",
            ["Show:Script areas"] = "Show the areas where a script runs. The game never draws them.",
            ["Show:Night"] = "Draw the map as dark as it is at night, with the light of its lamps, as in the game. The Map tab sets how dark.",
            ["Show the map at night"] = "Draw the map as dark as it is at night, with the light of its lamps.",
            ["Area row"] = "Pick this area and show it on the map.",
            ["Delete area"] = "Take this area off the map. Its script stays in the game.",
            ["What happens here..."] = "Say what happens when somebody walks into this area. The editor writes the script.",
            ["What happens on this map..."] = "Say what happens when the player arrives, stays or leaves, and set the light. The editor writes the map's script.",
            ["Add a rule"] = "One more thing that can happen.",
            ["Delete rule"] = "Take the open one out of the list. Undo brings it back.",
            ["Rule up"] = "Let this one happen before the others.",
            ["Place once"] = "It happens one time in the whole game. Without the tick it can happen again after some minutes.",
            ["Pick:placestart"] = "When this rule is looked at.",
            ["Pick:maplight"] = "Whether the map is dark at night, always as bright, or left alone.",
            ["Pick the hex on the map..."] = "Click the hex on the open map in place of typing its number.",
            ["Pick:textlanguage"] = "Which translation of the game's texts the editor reads and writes.",
            ["Pick:textletters"] = "Which alphabet the texts are stored in. Change it when you see wrong letters.",
            ["Take the selected object"] = "Use the object that is selected on the map.",
        };
    }
}
