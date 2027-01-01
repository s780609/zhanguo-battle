using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 把攻城零件（Resources/Art/siege-*.bytes）照 Fort 排成一座城：城牆、城門、敵樓、馬道，和城裡的房子。
    /// 只算資料，不碰引擎。零件的尺寸和擺法見 docs/models.md「攻城零件」。
    /// </summary>
    public sealed class FortArt
    {
        /// <summary>一個擺好的零件。Face 是正面朝哪裡，和士兵的朝向同一種角度；Flip 是沿牆方向翻面。</summary>
        public readonly struct Put
        {
            public readonly string Part;
            public readonly double X, Z, Face;
            public readonly bool Flip;
            public Put(string part, double x, double z, double face, bool flip = false) { Part = part; X = x; Z = z; Face = face; Flip = flip; }
        }

        /// <summary>合在一起畫的一塊城，由近到遠三種精細度。</summary>
        public sealed class Lot { public double X, Z; public Block[] Levels; }

        /// <summary>坊的邊長、坊和坊的間隔。</summary>
        public const double Ward = 27, Lane = 4;
        private const int Size = 48;

        private readonly Fort f;
        private readonly Lehmer r;
        public readonly List<Put> Puts = new List<Put>();
        /// <summary>院子裡種樹的地方。</summary>
        public readonly List<(double X, double Z)> Yards = new List<(double, double)>();

        public FortArt(Map map)
        {
            f = map.Fort;
            r = new Lehmer(map.Seed % 9973 + 31);
            foreach ((string kind, double x) in f.Pieces) Puts.Add(new Put("siege-" + kind + f.Level, x, f.Z, f.Facing));
            foreach (Stair s in f.Ramps)
            {
                // 零件的 +z 是往上走的方向；朝向城外時 +z 在世界裡是 -x（守方在北）或 +x
                double up = Math.Sign(s.X - s.Path[0].X);
                Puts.Add(new Put("siege-ramp" + f.Level, s.Path[0].X, f.Z, f.Facing, up * f.Out > 0));
            }
            Round();
            Puts.Add(new Put("siege-drum", f.FlagX, f.FlagZ, f.Facing));
            Town();
        }

        /// <summary>這座城要用到的檔，包括會動的那些。遊戲讀檔要在主執行緒，所以先列出來。</summary>
        public static IEnumerable<string> Files(Fort f) =>
            new[] { "wall", "wallgap", "gate", "tower", "corner", "ramp", "ladder" }.Select(k => $"siege-{k}{f.Level}")
            .Concat(new[] { "leaf", "leafworn", "gatewreck", "laddercart", "ram", "ramlog", "ramrope", "housea", "houseb", "granary", "hall", "drum" }.Select(k => "siege-" + k));

        /// <summary>會動的零件這一刻擺在哪裡。位置是 Unity 的座標；先繞自己的 z 轉 Roll，再繞 y 轉 Yaw（弧度）。</summary>
        public struct Moved
        {
            public string Part;
            public bool Flip;
            public double X, Y, Z, Yaw, Roll;
        }

        /// <summary>門軸在城門的哪裡；梯子的轉軸在車上哪裡、平放時和立好時離水平多少；撞木的繩子多長、盪多遠、掛在哪裡。</summary>
        private const double HingeX = 1.96, HingeZ = 3.2, PivotX = 1.6, PivotY = 1, Flat = 172, Lean = 66, Rope = 1.3, RopeY = 3, RopeX = 1.9, Sway = 38;
        private const double Rad = Math.PI / 180;

        /// <summary>城門。open 是開了幾成，shake 是剛挨撞時門板抖多少（弧度）。</summary>
        public static IEnumerable<Moved> Doors(Fort f, Gate g, double shake)
        {
            Moved At(string part, double x, double z, double turn, bool flip)
            {
                double c = Math.Cos(f.Facing), s = Math.Sin(f.Facing);
                return new Moved { Part = part, Flip = flip, X = f.Gate + x * c - z * s, Z = -(f.Z + x * s + z * c), Yaw = f.Facing + turn };
            }
            if (g.Broken) { yield return At("siege-gatewreck", -1, 0, 0, false); yield break; }
            string leaf = g.Hp < g.Full * .5 ? "siege-leafworn" : "siege-leaf";
            double a = g.Open * Math.PI / 2 * .97 + shake;
            yield return At(leaf, HingeX, -HingeZ, a, false);
            yield return At(leaf, HingeX, HingeZ, -a, true);
        }

        /// <summary>城上插旗的地方（畫面座標）：城門兩邊是大旗，敵樓兩旁是小旗，最後一面在中央旗臺。</summary>
        public static List<(V3 Foot, bool Grand)> Flags(Fort f)
        {
            var list = new List<(V3, bool)>();
            double c = Math.Cos(f.Facing), s = Math.Sin(f.Facing);
            void Add(double ox, double oz, double x, double y, double z, bool grand) => list.Add((new V3(ox + x * c - z * s, y, -(oz + x * s + z * c)), grand));
            foreach (int side in new[] { -1, 1 })
                if (f.Level == 1) Add(f.Gate, f.Z, 3.24, 5.58, side * 4.6, true); else Add(f.Gate, f.Z, 1.9, f.Top, side * 8.9, true);
            foreach (double t in f.Towers)
                foreach (int side in new[] { -1, 1 })
                    if (f.At(t + side * 5.8, f.Z) == Core.Ward.Wall) Add(t, f.Z, 1.9, f.Top, side * 5.8, false);
            Add(f.FlagX, f.FlagZ, 1.25, 1.45, 1.25, true);
            return list;
        }

        /// <summary>雲梯車、衝車。x、z、a 是車的位置和朝向（規則的座標），ground 是腳下多高。</summary>
        public static IEnumerable<Moved> Machine(Engine e, int level, double x, double z, double a, double ground)
        {
            double c = Math.Cos(a), s = Math.Sin(a);
            Moved On(string part, double dx, double y, double roll) => new Moved { Part = part, X = x + dx * c, Y = ground + y, Z = -(z + dx * s), Yaw = a, Roll = roll };
            if (e.Ram)
            {
                double w = Sway * Rad * Math.Max(-1, Math.Min(1, e.Swing));
                yield return On("siege-ram", 0, 0, 0);
                yield return On("siege-ramlog", Rope * Math.Sin(w), RopeY - Rope * Math.Cos(w), 0);
                yield return On("siege-ramrope", RopeX, RopeY, w);
                yield return On("siege-ramrope", -RopeX, RopeY, w);
                yield break;
            }
            yield return On("siege-laddercart", 0, 0, 0);
            double up = e.Up * e.Up * (3 - 2 * e.Up);
            yield return On("siege-ladder" + level, PivotX, PivotY, (Flat + (Lean - Flat) * up - 90) * Rad);
        }

        private double Any(double a, double b) => a + r.Next() * (b - a);

        /// <summary>o 是離牆多遠，turn 是從朝城外的方向再轉多少個直角。</summary>
        private void House(string part, double x, double o, int turn) => Puts.Add(new Put("siege-" + part, x, f.ZOf(o), f.Facing + turn * Math.PI / 2 + Any(-.03, .03)));

        /// <summary>兩側和後面的牆，四個城角接起來。只是背景，打不到那裡。</summary>
        private void Round()
        {
            double w0 = f.Pieces.Min(p => p.X) - Joint(f.Pieces.OrderBy(p => p.X).First().Kind), w1 = f.Pieces.Max(p => p.X) + Joint(f.Pieces.OrderBy(p => p.X).Last().Kind);
            string wall = "siege-wall" + f.Level, tower = "siege-tower" + f.Level, corner = "siege-corner" + f.Level;
            double back = 0;
            foreach (int way in new[] { -1, 1 })
            {
                double x = (way < 0 ? w0 : w1) + Corner * way, side = way > 0 ? 0 : Math.PI;
                bool flip = way * f.Out > 0;
                Puts.Add(new Put(corner, x, f.Z, f.Facing, flip));
                back = Row(-Corner, 13, (o, kind) => Puts.Add(new Put(kind, x, f.ZOf(o), side)), wall, tower) - Corner;
                Puts.Add(new Put(corner, x, f.ZOf(back), f.Facing + Math.PI, !flip));
            }
            west = w0 - Corner; east = w1 + Corner; rear = back;
            double at = w1;
            while (at > w0 + .01)      // 後牆和正面一樣寬，照正面的零件倒著排回來，接縫才對得上
            {
                (string kind, double x) = f.Pieces.First(p => Math.Abs(p.X + Joint(p.Kind) - at) < .01);
                at -= 2 * Joint(kind);
                if (kind == "gate") { Puts.Add(new Put(tower, x + Fort.TowerHalf, f.ZOf(back), f.Facing + Math.PI)); Puts.Add(new Put(tower, x - Fort.TowerHalf, f.ZOf(back), f.Facing + Math.PI)); }
                else Puts.Add(new Put(kind == "tower" ? tower : wall, x, f.ZOf(back), f.Facing + Math.PI));
            }
        }

        /// <summary>在四面牆的外面多遠，負的是城裡。正面就是 Fort.O。</summary>
        public double Beyond(double x, double z) => Math.Max(f.O(z), Math.Max(Math.Max(west - x, x - east), rear - f.O(z)));
        private double west, east, rear;

        /// <summary>城角中心到接縫多遠。</summary>
        private const double Corner = 5;
        private static double Joint(string kind) => kind == "gate" ? Fort.GateHalf : kind == "tower" ? Fort.TowerHalf : 6;

        /// <summary>從 o 往城後排 n 個零件，每三段牆一座敵樓，傳回排到哪裡。</summary>
        private static double Row(double o, int n, Action<double, string> put, string wall, string tower)
        {
            for (int i = 0; i < n; i++)
            {
                bool t = i % 4 == 3;
                double half = t ? Fort.TowerHalf : 6;
                put(o - half, t ? tower : wall);
                o -= half * 2;
            }
            return o;
        }

        /// <summary>廣場兩側一坊一坊的民居，廣場盡頭是官署。</summary>
        private void Town()
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 4; j++)
                        Block(side, Fort.Plaza + 1 + i * (Ward + Lane), -Fort.Half - Fort.Street - 1 - j * (Ward + Lane));
            House("hall", f.Gate, -130, 0);
            for (int side = -1; side <= 1; side += 2)
                for (double at = 21; Math.Abs(f.Gate + side * at) < Fort.Plaza - 5; at += 13.5)
                {
                    double x = f.Gate + side * at;
                    House("houseb", x, -121.5, 0);
                    if (r.Next() < .5) House("granary", x + Any(-2, 2), -131.5, 0); else Yards.Add((x, f.ZOf(-131.5)));
                    House("housea", x, -142, 2);
                }
        }

        /// <summary>一坊：前排面街，後排背對，兩側各一間，中間是院子。x 是靠廣場那一邊離中線多遠。</summary>
        private void Block(int side, double near, double front)
        {
            double At(double d) => side * (near + d);
            int inward = side * f.Out > 0 ? 1 : 3;      // 正面朝廣場
            House("houseb", At(6.5), front - 3.2, 0);
            if (r.Next() < .6) House("houseb", At(20.5), front - 3.2, 0); else { House("housea", At(17.5), front - 2.8, 0); if (r.Next() < .6) House("granary", At(24), front - 3, 0); }
            double back = front - Ward;
            for (int i = 0; i < 3; i++) if (i == 0 || r.Next() < .88) House("housea", At(4.5 + i * 9), back + 2.8, 2);
            House(r.Next() < .6 ? "houseb" : "housea", At(3.3), front - 14, inward);
            if (r.Next() < .8) House("housea", At(Ward - 2.8), front - 14, inward + 2);
            Yards.Add((At(Any(11, 14)), f.ZOf(front - Any(11, 15))));
            if (r.Next() < .45) House("granary", At(Any(16, 18.5)), front - Any(12.5, 15), inward); else Yards.Add((At(Any(17, 20)), f.ZOf(front - Any(11, 16))));
        }

        /// <summary>沿牆翻面的同一個零件。</summary>
        public static MeshData Flipped(MeshData m)
        {
            var o = new MeshData();
            V3 Z(V3 v) => new V3(v.X, v.Y, -v.Z);
            for (int i = 0; i < m.P.Count; i += 3)
                foreach (int k in new[] { i, i + 2, i + 1 }) { o.P.Add(Z(m.P[k])); o.N.Add(Z(m.N[k])); o.C.Add(m.C[k]); }
            return o;
        }

        /// <summary>一個零件的三級模型。</summary>
        public static MeshData[] Load(string part, bool flip, Func<string, byte[]> read) =>
            ModelFile.Read(read(part)).Select(l => flip ? Flipped(l[0]) : l[0]).ToArray();

        /// <summary>把不會動的零件按位置併成一塊一塊。</summary>
        public List<Lot> Build(Func<string, byte[]> read, int threads = 1)
        {
            var models = Puts.Select(p => (p.Part, p.Flip)).Distinct().ToDictionary(k => k, k => Load(k.Part, k.Flip, read));
            var lots = Puts.GroupBy(p => ((int)Math.Floor(p.X / Size), (int)Math.Floor(f.O(p.Z) / Size + .5))).Select(g => g.ToArray()).ToArray();
            var all = new Lot[lots.Length];
            Parallel.For(0, lots.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads) }, i =>
            {
                Put[] l = lots[i];
                var lot = new Lot { X = l.Average(p => p.X), Z = l.Average(p => p.Z), Levels = new Block[3] };
                for (int level = 0; level < 3; level++)
                {
                    var v = new Vtx[l.Sum(p => models[(p.Part, p.Flip)][level].P.Count)];
                    int at = 0;
                    foreach (Put p in l) at = Packing.Plant(v, at, models[(p.Part, p.Flip)][level], new Spot { X = p.X, Z = p.Z, Turn = -p.Face, Size = 1, Tall = 1, Tint = new Rgb(1, 1, 1) });
                    lot.Levels[level] = new Block(v);
                }
                all[i] = lot;
            });
            return all.ToList();
        }
    }
}
