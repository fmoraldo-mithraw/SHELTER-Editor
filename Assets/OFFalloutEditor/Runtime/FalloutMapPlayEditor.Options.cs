using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Options screen: UI size and whether the start screen shows at start.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool optionsOpen;
        private bool optionsReturnToIntro;
        private Vector2 optionsScroll;

        private void OpenOptions(bool fromIntro = false)
        {
            showIntroAtStart = PlayerPrefs.GetInt(PrefShowIntro, 1) != 0;
            optionsReturnToIntro = fromIntro;
            optionsOpen = true;
        }

        private void DrawOptions()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back")))
            {
                optionsOpen = false;
                if (optionsReturnToIntro) { optionsReturnToIntro = false; OpenIntro(); }
                GUIUtility.ExitGUI();
            }
            Divider();
            GUILayout.Label("Options", accentStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top), panelStyle);
            optionsScroll = GUILayout.BeginScrollView(optionsScroll);
            Wrap("Settings for the editor itself. They are saved at once.");
            GUILayout.Space(8);
            Section("UI size");
            GUILayout.BeginHorizontal();
            DrawUiSize();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Wrap("Make all text, buttons and panels bigger or smaller. The map stays sharp.");
            GUILayout.Space(8);
            Section("Start screen");
            bool show = GUILayout.Toggle(showIntroAtStart, Tip("Show the start screen at start"));
            if (show != showIntroAtStart)
            {
                showIntroAtStart = show;
                PlayerPrefs.SetInt(PrefShowIntro, show ? 1 : 0);
            }
            Wrap("Turn this off to go straight to the editor. Open the start screen again with the Start screen button.");
            GUILayout.Space(8);
            Section("Game folder");
            GUILayout.Label(gameFs == null ? "None yet. Choose the folder that holds master.dat to see the game's art and maps."
                : gameFolder + "\n" + (protos == null ? 0 : protos.LoadedFileCount) + " prototypes, " + gameFs.ModNames.Count + " mods", miniWrap);
            if (GUILayout.Button(Tip(gameFs == null ? "Choose the folder..." : "Change folder...", "Game Folder..."), gameFs == null ? accentStyleButton : GUI.skin.button)) OpenFolderDialog();
            Wrap("The Fallout folder the editor reads maps, art and prototypes from.");
            DrawLanguage();
            GUILayout.Space(8);
            Section("Keybindings");
            Wrap("These keys work in the editor. They are fixed for now.");
            GUILayout.Label(
                "Esc — Stop the drag; else put the tool away and go back to Select\n" +
                EditorKeys.ToolLines() +
                "I — Take what is under the mouse: the object to place, or the tile for the floor and roof tools\n" +
                "Home — Show the whole map; + and - — Zoom\n" +
                "Arrow keys — Move the view (not while an area is selected)\n" +
                "Page Up and Page Down — Next or previous elevation\n" +
                "Ctrl+N — New map; Ctrl+O — Open Map...; Ctrl+S — Save\n" +
                "Ctrl+Z — Undo\n" +
                "Ctrl+Y or Ctrl+Shift+Z — Redo\n" +
                "Ctrl+C — Copy the area selection (Area tool)\n" +
                "Ctrl+V — Paste (when a copy exists; also Area tool)\n" +
                "Ctrl+D — Duplicate the area selection (Area tool)\n" +
                "Delete — Delete the area selection (Area tool)\n" +
                "Arrow keys — Move the area selection one hex (Area tool)\n" +
                "R — Turn the area selection (Area tool); rotate the object to place\n" +
                "[ and ] — Smaller or larger brush (Spray, Eraser, Erase, Road, Cave)\n" +
                "{ and } — Fewer or more at once (Spray)\n" +
                "Ctrl+Shift+T — Reopen the last closed tab\n" +
                "Ctrl+Shift+S — Save all\n" +
                "T — Test the map from the mouse hex\n" +
                "F1 — Help\n" +
                "Ctrl+Q — Quit", miniWrap);
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }
    }
}