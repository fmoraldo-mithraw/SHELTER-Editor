using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for what a new town leaves alone: houses that are there, and land without ground.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTownStays(ProtoDatabase db, BuildingTemplate style, StreetStyles streets)
        {
            List<string> kinds = streets.Kinds();
            FalloutMap map = FalloutMap.CreateNew("OLD.MAP", FalloutGame.Fallout2);
            for (int s = 0; s < MapConstants.SquareCount; s++) map.Tiles[0][s] = (uint)MapConstants.NoTile << 16 | 5u;
            style.Stamp(map, 0, db, 91, 61, 121, 87);
            uint[] roofs = map.Tiles[0].Select(t => t >> 16).ToArray();
            TownGround ground = TownGround.Of(map, 0, db);
            // Without its roof the rooms still count as a house, because walls close them in.
            FalloutMap open = map.Clone();
            for (int s = 0; s < MapConstants.SquareCount; s++) open.Tiles[0][s] = (uint)MapConstants.NoTile << 16 | open.Tiles[0][s] & 0xFFFFu;
            bool inside = ground.Houses.Contains(TownPlan.Cell(52, 36)) && TownGround.Of(open, 0, db).Houses.Contains(TownPlan.Cell(52, 36));
            string faults = "";
            for (int seed = 1; seed <= 60; seed++)
            {
                var wish = new TownWish { Seed = seed, Size = 1, Ruined = 0, Main = kinds[0], Side = kinds[2], Styles = { style } };
                TownPlan plan = TownPlanner.Make(wish, streets.Squares, ground);
                if (TownFaults(plan, ground) is string f && f.Length > 0) faults += seed + ": " + f + "; ";
                FalloutMap built = map.Clone();
                TownBuilder.Build(built, 0, db, plan, streets, null, seed);
                int lost = Enumerable.Range(0, roofs.Length).Count(s => (roofs[s] & 0x0FFF) > MapConstants.NoTile && built.Tiles[0][s] >> 16 != roofs[s]);
                if (lost > 0) faults += seed + ": " + lost + " roof squares changed; ";
            }
            Check(inside && faults.Length == 0, "Town: a house that stands there keeps its rooms and its roof in 60 towns " + faults);

            var small = FalloutMap.CreateNew("SMALL.MAP", FalloutGame.Fallout2);
            bool Middle(int v) { return v >= 35 && v < 65; }
            for (int c = 0; c < MapConstants.SquareCount; c++)
                if (Middle(c % 100) && Middle(c / 100)) small.Tiles[0][TownPlan.Mirror(c)] = (uint)MapConstants.NoTile << 16 | 5u;
            TownGround bare = TownGround.Of(small, 0, db);
            var one = new TownWish { Seed = 4, Size = 1, Main = kinds[0], Side = "", Styles = { style } };
            TownPlan tight = TownPlanner.Make(one, streets.Squares, bare);
            Check(tight.Paved.Count > 0 && !tight.Paved.Any(bare.Bare.Contains) && tight.Lots.Count > 0, "Town: streets end where the ground ends (" + tight.Paved.Count + " squares, " + tight.Lots.Count + " lots)");
            TownPlan ways = TownPlanner.Make(one, streets.Squares, new TownGround());
            Check(ways.Streets.Count == 1 && ways.Streets[0].kind == kinds[0], "Town: with No street for the side streets, only the main street is paved");
        }
    }
}
