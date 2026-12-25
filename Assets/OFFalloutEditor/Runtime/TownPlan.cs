using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What to ask of a new town.</summary>
    public sealed class TownWish
    {
        public static readonly string[] Sizes = { "Village", "Small town", "Town" };
        public int Seed = 1, Size = 1;
        /// <summary>In percent: places beside the streets that are built on, and how many of those hold a ruin.</summary>
        public int Full = 85, Ruined = 20;
        /// <summary>The hex in the middle of the town.</summary>
        public int Middle = BuildingGeometry.Tile(100, 100);
        /// <summary>The kinds of street, by the name the street tool has for them. Empty: open ground between the houses.</summary>
        public string Main = "", Side = "";
        /// <summary>The house styles. The first is used most.</summary>
        public readonly List<BuildingTemplate> Styles = new List<BuildingTemplate>();
        public IList<RuinFragments.Fragment> Ruins = new RuinFragments.Fragment[0];
    }

    /// <summary>
    /// Where the streets, houses and ruins of a town stand. Nothing is built yet. Everything is counted in cells: a cell is one floor square, and
    /// cells go to the right and down as on the screen, while the squares of a map count to the left.
    /// </summary>
    public sealed class TownPlan
    {
        public const int Size = MapConstants.SquareWidth;

        /// <summary>A place for a house or a ruin.</summary>
        public sealed class Lot
        {
            public int X, Y, W, H;
            /// <summary>The wall that looks at the street, as the building styles number them.</summary>
            public int Street;
            /// <summary>One of these is set.</summary>
            public BuildingTemplate Style;
            public RuinFragments.Fragment Ruin;
            public IEnumerable<int> Cells(int around = 0)
            {
                for (int y = Y - around; y < Y + H + around; y++)
                    for (int x = X - around; x < X + W + around; x++)
                        if (Inside(x, y)) yield return Cell(x, y);
            }
        }

        public readonly List<(string kind, int from, int to)> Streets = new List<(string, int, int)>();
        /// <summary>The cells of the streets with their sidewalks.</summary>
        public readonly HashSet<int> Paved = new HashSet<int>();
        public readonly List<Lot> Lots = new List<Lot>();

        public static int Cell(int x, int y) { return y * Size + x; }
        public static bool Inside(int x, int y) { return x >= 0 && y >= 0 && x < Size && y < Size; }
        /// <summary>The square of a cell, and the cell of a square: the same sum both ways.</summary>
        public static int Mirror(int at) { return at / Size * Size + Size - 1 - at % Size; }
        public static int CellOfHex(int tile) { return Cell(BuildingGeometry.Hx(tile) / 2, BuildingGeometry.Hy(tile) / 2); }

        public int Houses { get { return Lots.Count(l => l.Style != null); } }
        public int Ruins { get { return Lots.Count(l => l.Ruin != null); } }
    }
}
