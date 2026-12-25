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
            // Endings and holodisks
            ["Endings and holodisks..."] = "Change how the game ends, what the narrator says at a death, and the texts the player reads in the Pip-Boy.",
            ["Story back"] = "Back to the map. Unsaved changes stay here until you save or reload.",
            ["Story:Endings"] = "The pictures and words at the end of the game.",
            ["Story:Deaths"] = "What the narrator says when the player dies.",
            ["Story:Holodisks"] = "Texts that the player finds and reads in the Pip-Boy.",
            ["New ending"] = "Add a picture with words after the selected one. It gets a new global variable.",
            ["New death"] = "Add a line for the narrator at the end of the list.",
            ["New holodisk"] = "Add a text for the Pip-Boy. It gets a new global variable.",
            ["Story delete"] = "Take the selected one out of the list.",
            ["Story up"] = "Move it up. Endings are shown in this order.",
            ["Story down"] = "Move it down. Endings are shown in this order.",
            ["Story save"] = "Write the lists, the texts and new variables into the game folder. Old files are kept as .bak.",
            ["New variable"] = "Make a new global variable for this. It is written with the next save.",
            ["Shown when it is"] = "The ending is shown when the variable has exactly this number at the end of the game.",
            ["Choose picture..."] = "Pick one of the game's pictures of 640 x 480. The first time, the editor looks through all of them.",
            ["Add my own picture..."] = "Put a PNG picture of 640 x 480 into the game and use it here.",
            ["Find picture"] = "Shows only pictures with these letters in their name.",
            ["Pick:storyway"] = "Which way the wide desert picture moves.",
            ["Narrator file"] = "The name of the text file and of the sound of the voice, up to 8 letters. Endings with the same name share their text.",
            ["Use this name"] = "Take the typed name. When that file has a text already, the editor shows it and asks first.",
            ["Keep the old name"] = "Forget the typed name.",
            ["Only while a variable is low"] = "Say this line only as long as a global variable is below a number.",
            ["Fits while it is below"] = "The line fits as long as the variable is below this number.",
            ["Place that is known"] = "The line fits only when the player knows this place of the world map.",
            ["Place not yet known"] = "The line fits only as long as the player does not know this place.",
            ["Pick:storyknown"] = "A place of the world map that must be known.",
            ["Pick:storyhidden"] = "A place of the world map that must not be known yet.",
            ["Player level, at least"] = "The line fits only from this level on.",
            ["Weight (0 to 100)"] = "How often this line is picked, compared with the others that fit.",
            ["Name in the Pip-Boy"] = "The name in the list of holodisks.",
            ["Page back"] = "Show the page before.",
            ["Next page"] = "Show the next page.",
        };
    }
}
