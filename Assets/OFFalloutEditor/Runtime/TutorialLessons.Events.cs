namespace OFFalloutEditor
{
    /// <summary>The lesson about things that happen by themselves: script areas and the map's own script.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Events()
        {
            return new[]
            {
                new TutorialLesson("events", "Traps and events", "Something happens when the player walks in, arrives or leaves.", "scriptareas", Folder(), Practice(),
                    new TutorialStep("Draw a script area", "The game runs a script when somebody walks into it. Nobody sees it in the game. This lesson needs Fallout 2.", "tool:Zone", "areas", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Script area* in the *Build* tab.",
                        "Drag from the middle outwards. The bright hexes show how far it reaches.",
                        "Let go. The area stands in the list on the left, and it has no script yet."),
                    new TutorialStep("Say what happens in it", "You write no script. You choose what happens, and when.", "tool:Zone", "arearules", StepRule.On).Do(
                        "Closed it? *Show me* picks the tool again. Click the area to pick it.",
                        "In the panel on the left, click *What happens here...*."),
                    new TutorialStep("Write the first rule", "A line for the player and a result make a small event.", "").Do(
                        "At *The player reads*, type something, such as: You hear a click.",
                        "Under *Also*, click *Add result* and choose *Explosion* or *An enemy appears and attacks*.",
                        "Click *Pick the hex on the map...*, click a hex, then click *Done*. Then click *Next*."),
                    new TutorialStep("Give it a chance", "A roll lets a careful player see the trap in time.", "").Do(
                        "Under *Roll*, choose *Needs a skill roll*, then the skill Traps.",
                        "Write what the player reads when it fails, and move the bad results there with *Add result*. Then click *Next*."),
                    new TutorialStep("Put it in the game", "The editor writes the script, compiles it and gives it to the area.", "", "areasgiven", StepRule.Up).Do(
                        "The first time, click *Find sslc.exe...* on the left and choose sfall's script compiler.",
                        "Click *Put it in the game* at the top, then *OK*.",
                        "Click *< Back* and save the map, so that it keeps the script."),
                    new TutorialStep("Open the script of the map", "A map can also do something when the player arrives, after a while, or on the way out.", "maptab", "maprules", StepRule.On).Do(
                        "Click *Show me*. The *Map* tab opens.",
                        "Click *What happens on this map...*. It works like the rules of an area."),
                    new TutorialStep("Let it get dark at night", "Without a script that sets the light, a map is bright at midnight too.", "").Do(
                        "On the left, under *Light*, choose *Follows the time of day*.",
                        "*Put it in the game* writes the script. Or click *< Back* to leave it.",
                        "Then click *Next*."),
                    new TutorialStep("See your map at night", "Lamps, fires and windows only show their light in the dark.", "map", "night", StepRule.On).Do(
                        "Click *Show me* to see the map.",
                        "In the row above the map, at Show, click *Night*. Click it again for day.",
                        "In the *Map* tab, under *View*, *Light, percent* makes it darker or brighter.")),
                new TutorialLesson("endings", "Endings and holodisks", "Write a text for the Pip-Boy, and a picture for the end of the game.", "endings", Folder(),
                    new TutorialStep("Open the list of holodisks", "A holodisk is a text the player finds and reads. This lesson needs Fallout 2.", "holodisks", "endings", StepRule.On).Do(
                        "Click *Show me*. On the map you find it in the *Dialogue* tab: *Endings and holodisks...*",
                        "At the top of the list on the left, *Holodisks* is chosen."),
                    new TutorialStep("Make a holodisk", "It gets a variable of its own. The player has it when that is not 0.", "holodisks", "disks", StepRule.Up).Do(
                        "Click *Show me* if needed.",
                        "Click *New holodisk* at the top."),
                    new TutorialStep("Write it", "Long lines are broken as in the Pip-Boy, and you see its pages below.", "", "storywords", StepRule.Change).Do(
                        "On the right, type a name at *Name in the Pip-Boy*.",
                        "Click into the big field below *Text* and write."),
                    new TutorialStep("Make an ending", "At the end, the game shows each picture whose variable has the right number.", "endings", "slides", StepRule.Up).Do(
                        "Click *Show me*, or click *Endings* above the list on the left.",
                        "Click *New ending* at the top."),
                    new TutorialStep("Give it a picture and words", "The narrator's words stand below the picture.", "", "storywords", StepRule.Change).Do(
                        "On the right, click *Choose picture...* and pick one. *Add my own picture...* takes a PNG of 640 x 480.",
                        "Type into the field below *The narrator says*."),
                    new TutorialStep("Save", "Old files are kept, and the game knows the new variables in a new game.", "", "storysaved", StepRule.On).Do(
                        "Is something missing? The editor says what, and saves nothing.",
                        "Click *Save to game folder* at the top, then *OK*."),
                    new TutorialStep("Let it happen in the game", "A dialogue, a script area or a map script sets the variable.", "").Do(
                        "There, click *Add result* and choose *Set global*.",
                        "At *Find*, type NEW_DISK or NEW_ENDING, click your variable and set it to 1.",
                        "The result *The game ends* shows the endings. Then click *Next*.")),
            };
        }
    }
}
