using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    public enum Land : byte { Plain, Hill, Peak, River, Sea, Road, Trail, Ferry }

    /// <summary>大地圖的細網格，只給規則用。一格 10 公里，編號是 列 × W + 行。</summary>
    public sealed class Terrain
    {
        public const double Cell = 10;
        /// <summary>離城超過這麼多行軍點就沒有國家管。</summary>
        private const double Hold = 350;

        public readonly int W, H;
        public readonly Land[] Lands;
        /// <summary>這一格有沒有樹林。林裡的路照走，其他地方更難走。</summary>
        public readonly bool[] Wood;
        /// <summary>這一格歸哪座城管（Place.Id），荒野是 -1。</summary>
        public readonly int[] Region;

        private static readonly Lazy<Terrain> Made = new Lazy<Terrain>(() => new Terrain());
        public static Terrain Shared => Made.Value;

        private Terrain()
        {
            (double x1, double z1) = Atlas.Km(Atlas.East, Atlas.South);
            W = (int)Math.Ceiling(x1 / Cell); H = (int)Math.Ceiling(z1 / Cell);
            Lands = new Land[W * H];
            (double X, double Z)[] sea = Km(Atlas.Sea), shore = Km(Atlas.Liaodong);
            var hills = Atlas.Hills.Select(h => (At: Atlas.Km(h.Lon, h.Lat), h.R)).ToArray();
            var ridges = Atlas.Ridges.Select(r => (r.Half, Line: Km(r.Line))).ToArray();
            for (int c = 0; c < Lands.Length; c++)
            {
                (double x, double z) = Center(c);
                if (Inside(sea, x, z) && !Inside(shore, x, z)) Lands[c] = Land.Sea;
                else if (ridges.Any(r => Near(r.Line, x, z) <= r.Half)) Lands[c] = Land.Peak;
                else if (hills.Any(h => M.Hyp(x - h.At.X, z - h.At.Z) <= h.R)) Lands[c] = Land.Hill;
            }
            foreach (var river in Atlas.Rivers)
            {
                (double X, double Z)[] p = Km(river);
                for (int i = 1; i < p.Length; i++) foreach (int c in Line(p[i - 1], p[i])) if (Lands[c] != Land.Sea) Lands[c] = Land.River;
            }
            foreach ((int a, int b, Way way) in Atlas.Roads.OrderByDescending(r => r.Way != Way.Flat))      // 平路最後畫，重疊時走好走的
                foreach (int c in Line((Atlas.Places[a].X, Atlas.Places[a].Z), (Atlas.Places[b].X, Atlas.Places[b].Z)))
                    Lands[c] = way == Way.Water || Lands[c] == Land.River || Lands[c] == Land.Ferry || Lands[c] == Land.Sea ? Land.Ferry : way == Way.Mountain ? Land.Trail : Land.Road;
            foreach (Place p in Atlas.Places)
            {
                int c = At(p.X, p.Z);
                Lands[c] = Land.Road;
                if (p.Town) foreach (int n in Around(c)) if (Lands[n] == Land.Peak) Lands[n] = Land.Hill;      // 城外要有地方可以圍
            }
            Wood = new bool[W * H];
            var woods = Atlas.Woods.Select(h => (At: Atlas.Km(h.Lon, h.Lat), h.R)).ToArray();
            for (int c = 0; c < Lands.Length; c++)
            {
                if (Lands[c] == Land.Sea || Lands[c] == Land.River) continue;
                (double x, double z) = Center(c);
                double ragged = 1 + .16 * M.Sin(x * .071 + z * .043) + .12 * M.Sin(x * .031 - z * .087);      // 林邊不是正圓
                Wood[c] = woods.Any(h => M.Hyp(x - h.At.X, z - h.At.Z) <= h.R * ragged);
            }
            foreach (Place p in Atlas.Places) Wood[At(p.X, p.Z)] = false;
            Region = Regions();
        }

        public int At(double x, double z) => (int)M.Clamp(z / Cell, 0, H - 1) * W + (int)M.Clamp(x / Cell, 0, W - 1);
        public (double X, double Z) Center(int cell) => ((cell % W + .5) * Cell, (cell / W + .5) * Cell);

        /// <summary>在這一格上每走一公里要幾點，走不過去是無限大。</summary>
        public double Cost(int cell)
        {
            switch (Lands[cell])
            {
                case Land.Road: return 1;
                case Land.Trail: return 1.8;
                case Land.Ferry: return 1.5;
                case Land.Plain: return Wood[cell] ? 1 / .5 : 1 / .7;
                case Land.Hill: return Wood[cell] ? 1 / .3 : 1 / .4;
                default: return double.PositiveInfinity;
            }
        }

        /// <summary>四周的八格。</summary>
        internal IEnumerable<int> Around(int c)
        {
            int x = c % W, z = c / W;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                    if ((i != 0 || j != 0) && x + i >= 0 && x + i < W && z + j >= 0 && z + j < H) yield return c + j * W + i;
        }

        private int[] Regions()
        {
            var region = new int[Lands.Length];
            var best = new double[Lands.Length];
            for (int c = 0; c < region.Length; c++) { region[c] = -1; best[c] = Hold; }
            foreach (Place p in Atlas.Places)
                if (p.Town)
                    foreach (KeyValuePair<int, double> e in Marching.Reach(this, At(p.X, p.Z), Hold, _ => Entry.Free))
                        if (e.Value < best[e.Key]) { best[e.Key] = e.Value; region[e.Key] = p.Id; }
            return region;
        }

        private static (double X, double Z)[] Km((double Lon, double Lat)[] p) => p.Select(q => Atlas.Km(q.Lon, q.Lat)).ToArray();

        /// <summary>線經過的格子。上下左右相連，斜著走也穿不過去。</summary>
        private List<int> Line((double X, double Z) a, (double X, double Z) b)
        {
            var list = new List<int>();
            int steps = (int)(M.Hyp(b.X - a.X, b.Z - a.Z) / Cell * 8) + 1, last = -1;
            for (int i = 0; i <= steps; i++)
            {
                double k = i / (double)steps, x = M.Mix(a.X, b.X, k), z = M.Mix(a.Z, b.Z, k);
                if (x < 0 || z < 0 || x >= W * Cell || z >= H * Cell) { last = -1; continue; }
                int c = At(x, z);
                if (c == last) continue;
                if (last >= 0 && c % W != last % W && c / W != last / W) list.Add(last / W * W + c % W);      // 斜跨時補一格
                list.Add(c);
                last = c;
            }
            return list;
        }

        private static double Near((double X, double Z)[] line, double x, double z)
        {
            double best = double.MaxValue;
            for (int i = 1; i < line.Length; i++)
            {
                double dx = line[i].X - line[i - 1].X, dz = line[i].Z - line[i - 1].Z;
                double k = M.Clamp(((x - line[i - 1].X) * dx + (z - line[i - 1].Z) * dz) / (dx * dx + dz * dz), 0, 1);
                best = Math.Min(best, M.Hyp(x - line[i - 1].X - dx * k, z - line[i - 1].Z - dz * k));
            }
            return best;
        }

        private static bool Inside((double X, double Z)[] p, double x, double z)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if (p[i].Z > z != p[j].Z > z && x < (p[j].X - p[i].X) * (z - p[i].Z) / (p[j].Z - p[i].Z) + p[i].X) inside = !inside;
            return inside;
        }
    }
}
