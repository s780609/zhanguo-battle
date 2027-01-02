using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>
    /// 大地圖有貼圖的模型（WUZ6，格式見 docs/models.md）：讀檔，和把城牆、城裡、城外拼成一座城、貼著地面放好。
    /// 一單位一公里，+z 朝北。每一級精細度各是一份，0 是近看的。
    /// </summary>
    public sealed class RealmKit
    {
        /// <summary>一個頂點 32 位元組，和 Kit.Model 的排法一樣。Sun 是曬得到多少太陽，Kind 是種類：檔裡的數字（見 docs/models.md），或 Dye。</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Vertex
        {
            public float X, Y, Z;
            public sbyte Nx, Ny, Nz, N0;
            public byte R, G, B, Sun;
            public float U, V, Kind;
        }

        /// <summary>一級精細度。Parts 是可以單獨拿掉的屋舍：中心點、從第幾個索引開始、幾個。</summary>
        public sealed class Level { public Vertex[] V; public int[] I; public (float X, float Z, int First, int Count)[] Parts; }

        /// <summary>放好了、只差交給顯示卡的模型。</summary>
        public sealed class Shape { public Vertex[] V; public int[] I; public V3 Low, High; }

        public readonly Level[] Levels;
        private RealmKit(Level[] levels) => Levels = levels;

        public const string Pass = "realm-pass", Camp = "realm-camp", Ferry = "realm-ferry";
        /// <summary>村子三種，輪流放。</summary>
        public static readonly string[] Hamlets = { "realm-hamlet1", "realm-hamlet2", "realm-hamlet3" };
        /// <summary>頂點的種類：爐火、田、貼地的面、染國色的旗布、浮在水面上的船。</summary>
        public const float Glow = 2, Field = 3, Flat = 4, Dye = 6, Afloat = 7;

        /// <summary>圖集 realmatlas 的寬和高。</summary>
        public const int SkinWide = 1024, SkinHigh = 2048;

        /// <summary>要用到的每一個模型檔。</summary>
        public static readonly string[] Files = new[] { "capital", "city" }.SelectMany(k => Enumerable.Range(0, 4).Select(n => $"realm-{k}-wall{n}").Concat(new[] { $"realm-suburb-{k}1", $"realm-suburb-{k}2" }))
            .Concat(new[] { "realm-capital", "realm-city1", "realm-city2", "realm-city3", Pass, Camp, Ferry }).Concat(Hamlets)
            .Concat(from k in new[] { "grain", "iron", "salt", "well", "horse", "wood" } from n in Enumerable.Range(0, 3) select $"realm-{k}{n}").ToArray();

        /// <summary>資源地用哪個檔。巴蜀不靠海，鹽是從井裡打上來的。</summary>
        public static string Site(Yield kind, int level, string town) => $"realm-{(kind == Yield.Salt && Wells(town) ? "well" : kind.ToString().ToLowerInvariant())}{level}";

        public static bool Wells(string town) => town == "成都" || town == "江州";

        /// <summary>一座城由哪幾個檔拼成：城牆、城裡、城外。一般城的屋子有三種排法，照編號輪流。</summary>
        public static string[] Town(bool capital, int wall, int seed, int size)
        {
            string kind = capital ? "capital" : "city";
            var o = new List<string> { $"realm-{kind}-wall{wall}", capital ? "realm-capital" : "realm-city" + (1 + seed % 3) };
            if (size > 0) o.Add($"realm-suburb-{kind}{size}");
            return o.ToArray();
        }

        public static RealmKit Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (new string(r.ReadChars(4)) != "WUZ6") throw new InvalidDataException("大地圖模型檔的格式不對，見 docs/models.md");
                float unit = r.ReadSingle();
                var levels = new Level[r.ReadInt32()];
                for (int l = 0; l < levels.Length; l++)
                {
                    int n = r.ReadInt32(), plain = r.ReadInt32(), dyed = r.ReadInt32();
                    var o = levels[l] = new Level { V = new Vertex[n], I = new int[plain + dyed], Parts = new (float, float, int, int)[r.ReadInt32()] };
                    for (int i = 0; i < o.Parts.Length; i++) o.Parts[i] = (r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32());
                    for (int i = 0; i < n; i++)
                    {
                        var v = new Vertex { X = r.ReadInt16() * unit, Y = r.ReadInt16() * unit, Z = r.ReadInt16() * unit, Nx = r.ReadSByte(), Ny = r.ReadSByte(), Nz = r.ReadSByte(), R = r.ReadByte(), G = r.ReadByte(), B = r.ReadByte(), Sun = r.ReadByte() };
                        v.Kind = r.ReadByte();
                        v.U = r.ReadUInt16() / 8192f; v.V = r.ReadUInt16() / 65535f;
                        o.V[i] = v;
                    }
                    for (int i = 0; i < o.I.Length; i++) o.I[i] = r.ReadUInt16();
                    for (int i = plain; i < o.I.Length; i++) o.V[o.I[i]].Kind = Dye;
                }
                return new RealmKit(levels);
            }
        }

        /// <summary>
        /// 把幾個模型疊在同一個原點、轉 turn（+z 往 +x 轉）、每一點跟著地面高低走，合成一個。原點放在 (x, z) 的地面上。
        /// free 說可以拿掉的那幾戶能不能留（模型座標）。
        /// </summary>
        public static Shape Build(IEnumerable<RealmKit> kits, int level, RealmLand land, double x, double z, double turn, Func<double, double, bool> free)
        {
            var all = new List<Vertex>(); var ix = new List<int>();
            foreach (RealmKit k in kits) k.Lay(level, land, x, z, turn, 0, land.Stand(x, z), 0, free, all, ix);
            return Whole(all, ix);
        }

        /// <summary>一塊地上許多個小模型合成一個，原點在 (x0, z0) 的海平面。</summary>
        public static Shape Scatter(IEnumerable<(RealmKit Kit, double X, double Z, double Turn)> many, int level, RealmLand land, double x0, double z0)
        {
            var all = new List<Vertex>(); var ix = new List<int>();
            foreach ((RealmKit k, double x, double z, double turn) in many) k.Lay(level, land, x, z, turn, x - x0, 0, z0 - z, (_, __) => true, all, ix);
            return Whole(all, ix);
        }

        // 放在規則座標 (x, z)，寫進去的是減掉原點的位置：往東多 dx、往北多 dz、低 foot
        private void Lay(int level, RealmLand land, double x, double z, double turn, double dx, double foot, double dz, Func<double, double, bool> free, List<Vertex> all, List<int> ix)
        {
            Level o = Levels[level];
            double c = Math.Cos(turn), s = Math.Sin(turn);
            int from = all.Count;
            foreach (Vertex q in o.V)
            {
                Vertex v = q;
                double px = q.X * c + q.Z * s, pz = q.Z * c - q.X * s;
                v.Nx = (sbyte)Math.Round(q.Nx * c + q.Nz * s); v.Nz = (sbyte)Math.Round(q.Nz * c - q.Nx * s);
                v.Y = (float)(q.Y + (q.Kind == Afloat ? 0 : land.Stand(x + px, z - pz)) - foot);      // 水面是 0，船不跟著岸高低
                v.X = (float)(px + dx); v.Z = (float)(pz + dz);
                all.Add(v);
            }
            if (o.Parts.Length == 0) ix.AddRange(o.I.Select(i => i + from));
            foreach ((float px, float pz, int first, int count) in o.Parts)
                if (free(px, pz)) for (int i = first; i < first + count; i++) ix.Add(o.I[i] + from);
        }

        private static Shape Whole(List<Vertex> all, List<int> ix)
        {
            if (all.Count == 0) return new Shape { V = new Vertex[0], I = new int[0] };
            float lx = float.MaxValue, ly = lx, lz = lx, hx = float.MinValue, hy = hx, hz = hx;
            foreach (Vertex v in all) { lx = Math.Min(lx, v.X); ly = Math.Min(ly, v.Y); lz = Math.Min(lz, v.Z); hx = Math.Max(hx, v.X); hy = Math.Max(hy, v.Y); hz = Math.Max(hz, v.Z); }
            return new Shape { V = all.ToArray(), I = ix.ToArray(), Low = new V3(lx, ly, lz), High = new V3(hx, hy, hz) };
        }

        private const double Verge = .6;      // 屋子的中心離路至少多遠
        private const double Bank = .1;       // 水面是 0。河谷裡的城只比水高一兩百公尺，定太高整座城外都蓋不了

        /// <summary>(x, z) 這座城的城外，哪裡能蓋屋子（模型座標）：不在水裡，不壓到路。</summary>
        public static Func<double, double, bool> Free(RealmLand land, double x, double z)
        {
            const double most = 12;
            var near = new List<(double Ax, double Az, double Bx, double Bz)>();
            foreach ((float X, float Z)[] r in land.Roads)
                for (int i = 0; i + 1 < r.Length; i++)
                    if (Math.Min(M.Hyp(r[i].X - x, r[i].Z - z), M.Hyp(r[i + 1].X - x, r[i + 1].Z - z)) < most) near.Add((r[i].X - x, z - r[i].Z, r[i + 1].X - x, z - r[i + 1].Z));
            return (px, pz) => land.Height(x + px, z - pz) > Bank && near.All(e =>
            {
                double dx = e.Bx - e.Ax, dz = e.Bz - e.Az, t = M.Clamp(((px - e.Ax) * dx + (pz - e.Az) * dz) / Math.Max(1e-9, dx * dx + dz * dz), 0, 1);
                return M.Hyp(e.Ax + dx * t - px, e.Az + dz * t - pz) >= Verge;
            });
        }

        /// <summary>
        /// (x, z) 這座關實際站在哪裡、朝哪邊（turn 見 Build）：路都接在附近的一點，關就放在那一點，
        /// 門對著夾角最大的兩條路，讓路從門洞穿過去。
        /// </summary>
        public static (double X, double Z, double Turn) Gate(RealmLand land, double x, double z)
        {
            const double reach = 3, along = 2.5;
            var ends = new List<(double X, double Z, double Dx, double Dz)>();
            foreach ((float X, float Z)[] r in land.Roads)
                foreach (bool back in new[] { false, true })
                {
                    (float X, float Z)[] q = back ? r.Reverse().ToArray() : r;
                    if (M.Hyp(q[0].X - x, q[0].Z - z) > reach) continue;
                    (float X, float Z) far = q.FirstOrDefault(p => M.Hyp(p.X - q[0].X, p.Z - q[0].Z) >= along);
                    double l = M.Hyp(far.X - q[0].X, far.Z - q[0].Z);
                    ends.Add((q[0].X, q[0].Z, (far.X - q[0].X) / l, (far.Z - q[0].Z) / l));
                }
            if (ends.Count < 2) return (x, z, 0);
            var (a, b) = (from p in ends from q in ends where !p.Equals(q) orderby p.Dx * q.Dx + p.Dz * q.Dz select (p, q)).First();
            return ((a.X + b.X) / 2, (a.Z + b.Z) / 2, Math.Atan2(a.Dx - b.Dx, b.Dz - a.Dz));
        }

        /// <summary>三個位元組一點的圖補成四個，顯示卡才收。</summary>
        public static byte[] Opaque(byte[] rgb)
        {
            var o = new byte[rgb.Length / 3 * 4];
            for (int i = 0, k = 0; k < o.Length; i += 3, k += 4) { o[k] = rgb[i]; o[k + 1] = rgb[i + 1]; o[k + 2] = rgb[i + 2]; o[k + 3] = 255; }
            return o;
        }
    }
}
