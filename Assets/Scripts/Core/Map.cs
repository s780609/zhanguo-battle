using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    public struct Bounds2
    {
        public double X0, X1, Z0, Z1;
        public Bounds2(double x0, double x1, double z0, double z1) { X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; }

        /// <summary>離邊界多遠，界內是負的。</summary>
        public double Outside(double x, double z) => Math.Max(Math.Max(X0 - x, x - X1), Math.Max(Z0 - z, z - Z1));
    }

    /// <summary>一片橢圓形的樹林：中心、半寬、半深。</summary>
    public struct Grove
    {
        public double X, Z, Rx, Rz;
        public Grove(double x, double z, double rx, double rz) { X = x; Z = z; Rx = rx; Rz = rz; }
    }

    /// <summary>地圖：高低、道路、樹林、深水。</summary>
    public sealed partial class Map
    {
        /// <summary>自由會戰的戰場大小（從中心到邊界）。界內大致平坦，出了邊界才隆起成山坡。</summary>
        public const double FieldX = 260, FieldZ = 300;

        // 林中：步兵和車騎的速度乘上 WoodFoot、WoodCav；衝鋒加成只剩 WoodChargeK 成，也不再必中；落進林中的箭有 WoodCover 的機會被樹擋掉
        public const double WoodFoot = .85, WoodCav = .5, WoodChargeK = .35, WoodCover = .45;

        /// <summary>Id 是哪一種地形；Key 是完整的名字，隨機的地圖後面還有種子，例如 river:1234。</summary>
        public string Id, Name, Text, Key;
        public int Seed;
        public Grove[] Woods;
        public bool HasRiver;
        /// <summary>攻城地圖的城；其他地圖沒有。一張天下是現在正在攻防的那一座。</summary>
        public Fort Fort;
        /// <summary>淺灘在哪裡，近的在前。</summary>
        public double[] Fords;
        /// <summary>狹道兩側遠處的缺口。</summary>
        public double[] Gaps;
        /// <summary>河道中線、山脊中線偏離 z = 0 多少。</summary>
        public Func<double, double> Stream, Ridge = _ => 0;
        /// <summary>地上畫的路。河中間沒有路的那一段回傳很大的數字。</summary>
        public Func<double, double> Track;
        public Func<double, double> Road = _ => 0;
        public Func<double, double, double> Height;

        /// <summary>有給的話，樹林和深水照這兩個查，不看 Woods 和 Stream（一張天下用）。</summary>
        public Func<double, double, double> Forest, Depth;

        /// <summary>同一塊地，自己一份；城不跟過來。</summary>
        internal Map Copy() { var m = (Map)MemberwiseClone(); m.Fort = null; return m; }

        /// <summary>從上面看得到的那一層有多高：地面，或城牆、馬道的頂。</summary>
        public double Surface(double x, double z) => Fort?.Deck(x, z) ?? Height(x, z);

        public static readonly Dictionary<string, Map> All = Make();
        public static readonly string[] Fields = { "plain", "pass", "river" };

        private static readonly ConcurrentDictionary<string, Map> Drawn = new ConcurrentDictionary<string, Map>();

        /// <summary>
        /// 依名字找地圖：plain 是固定的平原，plain:12 是 12 號種子產生的平原，any:12 連地形也由種子決定。同名的永遠是同一個物件。
        /// siege:12:2 是 12 號種子、二級城牆的攻城地圖，守方在北；siege:12:2:0 是同一座城，守方在南。
        /// </summary>
        public static Map Of(string key)
        {
            int cut = key.IndexOf(':');
            return cut < 0 ? All[key] : Drawn.GetOrAdd(key, k => MapMaker.Make(k.Substring(0, cut), k.Substring(cut + 1).Split(':').Select(int.Parse).ToArray()));
        }

        private static double Wave(double x, double z) => M.Sin(x * .07 + z * .05) + M.Sin(x * .13 - z * .09 + 2) * .6 + M.Sin(z * .21 + x * .03) * .3;

        internal static double Rim(double x, double z) => M.Smooth(4, 62, M.Hyp(Math.Max(0, Math.Abs(x) - FieldX), Math.Max(0, Math.Abs(z) - FieldZ)));

        public double River(double x) => Stream(x);

        /// <summary>1 是淺灘正中，0 是深水。</summary>
        public double FordAt(double x)
        {
            double near = 1e9;
            foreach (double f in Fords) near = Math.Min(near, Math.Abs(x - f));
            return 1 - M.Smooth(13, 18, near);
        }

        /// <summary>馬陵山道的半寬：中段窄、兩頭寬。</summary>
        public static double HalfWidth(double z) => 11 + 16 * M.Smooth(58, 120, Math.Abs(z));

        private static double Bump(double x, double z, double cx, double cz) => 5.5 * M.Exp(-((x - cx) * (x - cx) + (z - cz) * (z - cz)) / 700);

        /// <summary>外圍的緩丘：離中心 r 以外完全沒有影響。</summary>
        private static double Knoll(double x, double z, double cx, double cz, double r, double h) => h * (1 - M.Smooth(0, r, M.Hyp(x - cx, z - cz)));

        private static Dictionary<string, Map> Make()
        {
            var maling = new Map { Id = "maling", Key = "maling", Name = "馬陵", Road = z => 8 * M.Sin(z / 36) + 3 * M.Sin(z / 17 + 1) };
            maling.Track = maling.Road;
            maling.Height = (x, z) =>
            {
                double d = Math.Abs(x - maling.Road(z)), hw = HalfWidth(z), t = M.Smooth(hw, hw + 17, d), n = Wave(x, z);
                return .12 * n + t * (11.5 + n * 1.1) + M.Smooth(68, 130, d) * (24 + n * 5);
            };
            var plain = new Map
            {
                Id = "plain", Key = "plain", Track = z => 9 * M.Sin(z / 40), Name = "平原", Text = "中間左右各有一座小丘，佔高處有利；兩側遠處有樹林和高地。",
                Woods = new[] { new Grove(-106, 12, 19, 58), new Grove(106, -12, 19, 58), new Grove(-24, 21, 15, 12), new Grove(24, -21, 15, 12),
                    new Grove(-215, 60, 24, 42), new Grove(215, -60, 24, 42), new Grove(-80, 215, 38, 18), new Grove(80, -215, 38, 18), new Grove(-200, -215, 28, 34), new Grove(200, 215, 28, 34) },
                Height = (x, z) => Wave(x * .6, z * .6) * .8 + Bump(x, z, -60, -6) + Bump(x, z, 60, 6)
                    + Knoll(x, z, -195, -75, 58, 7) + Knoll(x, z, 195, 75, 58, 7) + Knoll(x, z, 165, -212, 62, 8) + Knoll(x, z, -165, 212, 62, 8) + Rim(x, z) * (16 + Wave(x, z) * 4),
            };
            var pass = new Map
            {
                Id = "pass", Key = "pass", Track = z => 5 * M.Sin(z / 20), Gaps = new double[] { -190, 190 }, Name = "狹道", Text = "中間兩山夾一口，人多也展不開；兩側遠處各有一個缺口，繞得過去但很遠。",
                Woods = new[] { new Grove(-102, 92, 20, 40), new Grove(102, -92, 20, 40), new Grove(102, 92, 20, 40), new Grove(-102, -92, 20, 40), new Grove(-84, 0, 36, 20), new Grove(84, 0, 36, 20),
                    new Grove(-215, 110, 24, 40), new Grove(215, -110, 24, 40), new Grove(215, 110, 24, 40), new Grove(-215, -110, 24, 40), new Grove(-70, 225, 36, 18), new Grove(70, -225, 36, 18) },
                Height = (x, z) =>
                {
                    double k = M.Exp(-(z / 34 * (z / 34))), d = Math.Abs(x - 5 * M.Sin(z / 20)), gap = M.Smooth(10, 26, Math.Abs(Math.Abs(x) - 190));
                    return Wave(x, z) * .25 + k * gap * M.Smooth(15, 34, d) * (13 + Wave(x, z) * 1.3) + Rim(x, z) * 20;
                },
            };
            double[] fords = { -44, 44, -160, 160 };
            Map river = null;
            river = new Map
            {
                Id = "river", Key = "river", Fords = fords, Stream = x => 7 * M.Sin(x / 34), Track = z => (z > 0 ? fords[1] : fords[0]) + M.Sin(z / 22) * 4, Name = "渡河", Text = "中間有兩處淺灘，兩側遠處還有兩處；在深水裡很吃虧。", HasRiver = true,
                Woods = new[] { new Grove(-106, 72, 19, 48), new Grove(106, -72, 19, 48), new Grove(106, 72, 19, 48), new Grove(-106, -72, 19, 48), new Grove(2, 30, 13, 9), new Grove(-2, -30, 13, 9),
                    new Grove(-215, 90, 24, 38), new Grove(215, -90, 24, 38), new Grove(215, 90, 24, 38), new Grove(-215, -90, 24, 38), new Grove(-60, 220, 36, 18), new Grove(60, -220, 36, 18) },
                Height = (x, z) =>
                {
                    double k = 1 - M.Smooth(6, 13, Math.Abs(z - river.River(x)));
                    return (Wave(x * .7, z * .7) * .4 + .5) * (1 - k) - k * (2 - 1.2 * river.FordAt(x)) + Rim(x, z) * (14 + Wave(x, z) * 4);
                },
            };
            return new Dictionary<string, Map> { ["maling"] = maling, ["plain"] = plain, ["pass"] = pass, ["river"] = river };
        }

        /// <summary>林中是 1，林緣漸減到 0。</summary>
        public double Wood(double x, double z)
        {
            double k = 0;
            if (Forest != null) return Forest(x, z);
            if (Woods == null) return 0;
            foreach (Grove g in Woods)
            {
                double d = M.Hyp((x - g.X) / g.Rx, (z - g.Z) / g.Rz);
                if (d < 1.06) k = Math.Max(k, 1 - M.Smooth(.9, 1.06, d));
            }
            return k;
        }

        public double WoodSpeed(UnitType t, double x, double z) => Woods == null ? 1 : 1 - (1 - (t.Cav ? WoodCav : WoodFoot)) * Wood(x, z);

        public static double WoodCharge(double c, double k) => 1 + (c - 1) * (1 - (1 - WoodChargeK) * k);

        /// <summary>1 是深水，0 是岸上或淺灘。</summary>
        public double Deep(double x, double z) => Depth != null ? Depth(x, z) : HasRiver && Math.Abs(z - River(x)) < 9 ? 1 - FordAt(x) : 0;

        /// <summary>目標在對岸時，先繞到最近的淺灘。不用繞就回傳 false。</summary>
        public bool Detour(double x, double z, double gx, double gz, out double vx, out double vz)
        {
            vx = vz = 0;
            if (!HasRiver) return false;
            double s = Math.Sign(z - River(x));
            if (s == Math.Sign(gz - River(gx))) return false;
            double f = 0, least = 1e9;
            foreach (double k in Fords)
            {
                double way = Math.Abs(x - k) + Math.Abs(gx - k);
                if (way <= least) { least = way; f = k; }
            }
            vx = f;
            vz = Math.Abs(x - f) > 6 && Math.Abs(z - River(x)) > 5 ? River(f) + s * 17 : River(f) - s * 16;
            return true;
        }

        /// <summary>沿路向南的朝向。</summary>
        public double RoadAngle(double z) => M.Atan2(1, (Road(z + 2) - Road(z - 2)) / 4);
    }
}
