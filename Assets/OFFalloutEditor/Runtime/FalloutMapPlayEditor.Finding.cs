using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Finding art: favorites, the file names of the pictures, and switches for the places art comes from.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefFavorites = "OFFalloutEditor.Play.Favorites", PrefSources = "OFFalloutEditor.Play.ArtSourcesHidden";
        private static readonly Color FavoriteMark = new Color(1f, 0.82f, 0.25f, 1f);
        private RecentList favorites;
        private readonly Dictionary<int, string> pictureNames = new Dictionary<int, string>();
        private GameArt pictureNamesOf;
        private ArtSources sources;
        private GameFileSystem sourcesOf;
        private int sourceMask = -1;
        private bool sourcesShown;

        private RecentList Favorites
        {
            get { return favorites ?? (favorites = new RecentList(PlayerPrefs.GetString(PrefFavorites, ""), RecentList.MostFavorites)); }
        }

        private void ToggleFavorite(ProtoInfo p)
        {
            bool now = Favorites.Toggle(p.Pid);
            PlayerPrefs.SetString(PrefFavorites, Favorites.Text);
            statusMessage = now ? p.Name + " is a favorite now. Find it under Favorites." : p.Name + " is no favorite any more.";
        }

        /// <summary>The name of the picture file of an object, such as fen2001.</summary>
        private string ArtNameOf(ProtoInfo p)
        {
            if (pictureNamesOf != canvas.Art) { pictureNames.Clear(); pictureNamesOf = canvas.Art; }
            if (p == null || canvas.Art == null) return "";
            if (pictureNames.TryGetValue(p.Fid, out string name)) return name;
            return pictureNames[p.Fid] = Path.GetFileNameWithoutExtension(canvas.Art.ResolveObjectArt(p.Fid) ?? "").ToLowerInvariant();
        }

        private ArtSources Sources
        {
            get
            {
                if (sources == null || sourcesOf != gameFs) { sources = ArtSources.Load(gameFs); sourcesOf = gameFs; }
                return sources;
            }
        }

        private int SourceMask
        {
            get
            {
                if (sourceMask < 0) sourceMask = ArtSources.All & ~PlayerPrefs.GetInt(PrefSources, 0);
                return sourceMask;
            }
        }

        private int SourcesInRow { get { return Mathf.Clamp(Mathf.FloorToInt((UiWidth - sidePanelWidth - 150f) / 118f), 3, ArtSources.Count); } }
        /// <summary>What the open switches take in the strip.</summary>
        private float SourcesHeight { get { return sourcesShown ? 24f * Mathf.CeilToInt(ArtSources.Count / (float)SourcesInRow) : 0f; } }

        private bool ShowsSource(ArtSource s) { return ArtSources.Shows(SourceMask, s); }
        private bool ShowsObject(int pid) { return ShowsSource(Sources.OfObject(pid)); }

        /// <summary>One switch for every place art comes from.</summary>
        private void DrawSourceSwitches(int perRow)
        {
            for (int i = 0; i < ArtSources.Count; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < Mathf.Min(ArtSources.Count, i + perRow); k++)
                {
                    bool on = ShowsSource((ArtSource)k), now = GUILayout.Toggle(on, Tip(ArtSources.Labels[k], "Source:" + ArtSources.Labels[k]));
                    if (now == on) continue;
                    sourceMask = SourceMask ^ 1 << k;
                    PlayerPrefs.SetInt(PrefSources, ArtSources.All & ~sourceMask);
                    stripPage = 0;
                }
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>What decides which objects the strip shows, so that it is worked out again only after a change.</summary>
        private string StripFilterKey()
        {
            string own = stripCategory == StripCategory.Recent ? Recent.Text : stripCategory == StripCategory.Favorites ? Favorites.Text : "";
            return "|" + SourceMask + "|" + (gameFs == null ? 0 : gameFs.GetHashCode()) + "|" + own;
        }

        private bool StripFinds(ProtoInfo p, string search)
        {
            if (!ShowsObject(p.Pid)) return false;
            if (search.Length == 0) return true;
            string text = p.Name + " " + p.EnglishName + " " + p.SubtypeName + " " + ((uint)p.Pid).ToString("X8");
            return text.ToLowerInvariant().Contains(search) || ArtNameOf(p).Contains(search);
        }

        /// <summary>A yellow corner on the cell of a favorite. Right click puts it in or out.</summary>
        private void DrawFavoriteCell(Rect cell, ProtoInfo p, Event e)
        {
            if (e.type == EventType.Repaint && Favorites.Items.Contains(p.Pid)) DrawRect(new Rect(cell.xMax - 14f, cell.y + 4f, 10f, 10f), FavoriteMark);
            if (e.type != EventType.MouseDown || e.button != 1 || !cell.Contains(e.mousePosition)) return;
            ToggleFavorite(p);
            e.Use();
        }
    }
}
