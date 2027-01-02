using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>戰場的樹和石頭（field-*.bytes）：面數、尺寸、風、擋路的範圍，從外面看不能有破面。</summary>
    public class FieldKitTests
    {
        private static readonly Dictionary<string, (MeshData Near, MeshData Far)> Cache = new Dictionary<string, (MeshData, MeshData)>();
        private static IEnumerable<string> Files => FieldKit.Files;
        private static bool Stone(string name) => name.Contains("rock") || name.Contains("crag") || name.Contains("scree");

        private static (MeshData Near, MeshData Far) Load(string name)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(name, out var got)) return got;
                string p = Path.Combine(AppContext.BaseDirectory, name + ".bytes");
                Assert.That(File.Exists(p), $"沒有 {name}.bytes");
                return Cache[name] = FieldKit.Read(File.ReadAllBytes(p));
            }
        }

        private static IEnumerable<(string, MeshData)> Both(string name) { var (near, far) = Load(name); yield return ("近", near); yield return ("遠", far); }

        /// <summary>一張圖有七百多棵樹：近的不超過程式捏的那一版的兩倍，遠的不超過原來的。</summary>
        [TestCase("field-pine0", 528, 144)] [TestCase("field-pine1", 696, 144)] [TestCase("field-pine2", 1900, 160)]
        [TestCase("field-leaf0", 1900, 164)] [TestCase("field-leaf1", 1476, 144)] [TestCase("field-leaf2", 1900, 164)] [TestCase("field-willow", 1900, 324)]
        [TestCase("field-bush0", 328, 64)] [TestCase("field-bush1", 456, 64)]
        [TestCase("field-rock0", 640, 80)] [TestCase("field-rock1", 640, 80)] [TestCase("field-rock2", 640, 80)] [TestCase("field-rock3", 1900, 240)]
        [TestCase("field-crag0", 1900, 320)] [TestCase("field-crag1", 1900, 240)] [TestCase("field-crag2", 1900, 320)] [TestCase("field-scree", 500, 120)]
        public void Models_stay_within_budget(string name, int most, int mostFar)
        {
            var (near, far) = Load(name);
            TestContext.Out.WriteLine($"{name} 近 {near.P.Count / 3} 遠 {far.P.Count / 3}");
            Assert.That(near.P.Count / 3, Is.InRange(60, most));
            Assert.That(far.P.Count / 3, Is.InRange(12, mostFar));
            Assert.That(far.P.Count, Is.LessThan(near.P.Count * .55));
        }

        [TestCaseSource(nameof(Files))]
        public void Models_are_well_formed_and_only_sway_above_the_root(string name)
        {
            foreach (var (lod, m) in Both(name))
            {
                string at = name + lod;
                Assert.That(m.N.All(n => Math.Abs(n.Length - 1) < .01), at + " 法線");
                Assert.That(m.Sway.Count, Is.EqualTo(m.P.Count), at);
                Assert.That(m.P.Min(p => p.Y), Is.LessThan(-.02), at + " 要插進土裡，地不平才不會懸空");
                Assert.That(m.P.Min(p => p.Y), Is.GreaterThan(name.Contains("crag") ? -1.3 : -.8), at);
                if (Stone(name)) Assert.That(m.Sway.All(s => s == 0), at + " 石頭不會晃");
                else
                {
                    Assert.That(m.P.Zip(m.Sway, (p, s) => p.Y > .05 || s < .05).All(ok => ok), at + " 根部不能晃");
                    Assert.That(m.Sway.Max(), Is.InRange(.1, 1), at + " 梢頭要會動");
                }
                for (int i = 0; i < m.P.Count; i += 3)
                {
                    V3 n = V3.Cross(m.P[i + 2] - m.P[i + 1], m.P[i] - m.P[i + 1]);
                    Assert.That(n.Length, Is.GreaterThan(1e-9), at + " 沒有面積的三角形");
                }
            }
        }

        [TestCase("field-pine0", 7, 10, 1, 2.6)] [TestCase("field-pine1", 7, 10, 1.4, 2.6)] [TestCase("field-pine2", 7, 10, 2, 4)]
        [TestCase("field-leaf0", 5.6, 8, 2, 3.6)] [TestCase("field-leaf1", 7, 10, 1.6, 3.2)] [TestCase("field-leaf2", 5.6, 8, 2.2, 4)] [TestCase("field-willow", 5, 7.5, 2, 3.6)]
        [TestCase("field-bush0", .7, 1.5, .5, 1.2)] [TestCase("field-bush1", .7, 1.6, .5, 1.3)] [TestCase("field-scree", .08, .35, 1.8, 2.6)]
        public void Sizes_are_right(string name, double low, double high, double slim, double wide)
        {
            foreach (var (lod, m) in Both(name))
            {
                Assert.That(m.P.Max(p => p.Y), Is.InRange(low, high), name + lod + " 高");
                Assert.That(m.P.Max(p => M.Hyp(p.X, p.Z)), Is.InRange(slim, wide), name + lod + " 從中心往外");
            }
            if (Stone(name) || name.Contains("bush")) return;
            // 樹幹在原點：擺樹的位置就是樹幹的位置
            MeshData near = Load(name).Near;
            Assert.That(near.P.Where(p => p.Y < .3).Max(p => M.Hyp(p.X, p.Z)), Is.LessThan(1.1), name);
        }

        /// <summary>遠近交換的時候樹不能忽胖忽瘦。</summary>
        [TestCaseSource(nameof(Files))]
        public void Near_and_far_share_an_outline(string name)
        {
            var (near, far) = Load(name);
            double Wide(MeshData m) => m.P.Where(p => p.Y > .1).Max(p => M.Hyp(p.X, p.Z));
            double wide = Wide(near), tall = near.P.Max(p => p.Y);
            Assert.That(far.P.Max(p => p.Y), Is.EqualTo(tall).Within(tall * .12), "高");
            Assert.That(Wide(far), Is.EqualTo(wide).Within(wide * .15), "寬");
            Rgb Mean(MeshData m)      // 從外面看得到的地方平均是什麼顏色
            {
                double r = 0, g = 0, b = 0;
                int n = 0;
                foreach (var (i, _, _) in Look(m)) for (int k = 0; k < 3; k++) { r += m.C[i + k].R; g += m.C[i + k].G; b += m.C[i + k].B; n++; }
                return new Rgb(r / n, g / n, b / n);
            }
            Rgb p0 = Mean(near), q0 = Mean(far);
            TestContext.Out.WriteLine($"{name} 近 {Look(near).Count()} 遠 {Look(far).Count()}");
            Assert.That(Math.Max(Math.Abs(p0.R - q0.R), Math.Max(Math.Abs(p0.G - q0.G), Math.Abs(p0.B - q0.B))), Is.LessThan(.05), "顏色");
            Assert.That(Look(far).Count(), Is.EqualTo(Look(near).Count()).Within(25).Percent, "看起來有多大一團");
        }

        /// <summary>和 RocksTests 同一把尺：畫出來的石頭要和擋路的範圍一樣大，遠近都是。</summary>
        [Test]
        public void The_solid_part_fits_the_model([Range(0, 6)] int kind)
        {
            const double size = 1.6;
            var r = new Rock(3, 5, size, .7, kind);
            bool crag = kind >= FieldKit.Rocks;
            string name = crag ? $"field-crag{kind - FieldKit.Rocks}" : $"field-rock{kind}";
            double c = Math.Cos(.7), s = Math.Sin(.7), sink = crag ? size * .6 : .15;
            foreach (var (lod, m) in Both(name))
            {
                double most = m.P.Where(p => p.Y * size >= sink + .3).Max(p => r.Gap(3 + (p.X * c + p.Z * s) * size, 5 + (-p.X * s + p.Z * c) * size));
                Assert.That(most, Is.InRange(-.6, .35), name + lod);
                MeshData old = crag ? Scenery.Crag(kind - FieldKit.Rocks) : Scenery.Rock(kind);
                Assert.That(m.P.Max(p => p.Y), Is.EqualTo(old.P.Max(p => p.Y)).Within(.3), name + lod + " 高");
            }
        }

        /// <summary>從四面八方看過去，先碰到的一定是正面：背面不畫，先碰到背面就是看得到洞。</summary>
        [TestCaseSource(nameof(Files))]
        public void There_are_no_holes_from_outside(string name)
        {
            foreach (var (lod, m) in Both(name))
            {
                int hits = 0, holes = 0;
                foreach (var (_, front, _) in Look(m)) { hits++; if (!front) holes++; }
                Assert.That(hits, Is.GreaterThan(60), name + lod);
                Assert.That(holes / (double)hits, Is.LessThan(.004), $"{name}{lod}：{hits} 條視線有 {holes} 條先看到背面");
            }
        }

        /// <summary>從四面八方、三種高度看過去，每條視線先碰到哪個三角形、是不是正面。埋在土裡的不算。</summary>
        private static IEnumerable<(int Tri, bool Front, V3 Hit)> Look(MeshData m)
        {
            double reach = m.P.Max(p => Math.Max(M.Hyp(p.X, p.Z), p.Y)) + .5, mid = m.P.Max(p => p.Y) / 2;
            for (int a = 0; a < 12; a++)
                foreach (double up in new[] { .05, .5, 1.1 })
                {
                    double t = a * Math.PI / 6 + .13;
                    var d = new V3(-Math.Cos(t) * Math.Cos(up), -Math.Sin(up), -Math.Sin(t) * Math.Cos(up));
                    V3 u = V3.Cross(d, new V3(0, 1, 0)).Normalized, w = V3.Cross(u, d);
                    for (int i = -7; i <= 7; i++)
                        for (int j = -7; j <= 7; j++)
                        {
                            V3 o = new V3(0, mid, 0) + u * (i * reach / 7.5 + .017) + w * (j * reach / 7.5 + .013) - d * (reach * 3);
                            int tri = First(m, o, d, out bool front, out V3 hit);
                            if (tri >= 0 && hit.Y > .02) yield return (tri, front, hit);
                        }
                }
        }

        /// <summary>這條視線先碰到哪個三角形（第一個點的編號，沒有是 -1）。柳條是正反兩片貼在一起，同一個距離有正面就算正面。</summary>
        private static int First(MeshData m, V3 o, V3 d, out bool front, out V3 hit)
        {
            double best = 1e9;
            int at = -1;
            front = false;
            for (int i = 0; i < m.P.Count; i += 3)
            {
                V3 a = m.P[i], e = m.P[i + 1] - a, f = m.P[i + 2] - a, p = V3.Cross(d, f), t = o - a;
                double det = Dot(e, p);
                if (Math.Abs(det) < 1e-12) continue;
                double u = Dot(t, p) / det;
                if (u < 0 || u > 1) continue;
                V3 q = V3.Cross(t, e);
                double v = Dot(d, q) / det, k = Dot(f, q) / det;
                if (v < 0 || u + v > 1 || k > best + 1e-6 || Math.Abs(k - best) <= 1e-6 && (front || det < 0)) continue;
                best = k; at = i; front = det > 0;
            }
            hit = o + d * best;
            return at;
        }

        private static byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name + ".bytes"));

        /// <summary>戰場真的用這些模型，而且畫得動：近看的點數有上限，遠看比用程式捏的時候還省。</summary>
        [TestCase("plain")] [TestCase("pass")] [TestCase("river")] [TestCase("maling")] [TestCase("plain:7")] [TestCase("river:5")] [TestCase("pass:3")]
        public void The_field_uses_them(string key)
        {
            var p = new FieldPack(Map.Of(key), 4, Bytes);
            foreach (string name in FieldKit.Files)
            {
                if (name == FieldKit.Willow && !p.Art.Map.HasRiver) continue;
                MeshData near = Load(name).Near, far = Load(name).Far;
                bool Same(MeshData m, MeshData o) => m.P.Count == o.P.Count && m.P[0].Equals(o.P[0]);
                Assert.That(p.Art.Plants.Any(q => Same(q.Mesh, near) || Same(q.Mesh, far)), name);
            }
            long Count(Func<FieldPack.Chunk, long> f) => p.Chunks.Sum(f);
            long all = Count(c => c.Near.V.Length) + p.Land.Sum(b => (long)b.V.Length), most = p.Chunks.Where(c => c.Kind == 0).Max(c => c.Near.V.Length), away = Count(c => c.Kind == 0 ? c.Far.V.Length : 0);
            TestContext.Out.WriteLine($"{key} 全部 {all:N0} 樹石近 {Count(c => c.Kind == 0 ? c.Near.V.Length : 0):N0} 遠 {away:N0} 最多的一塊 {most:N0}");
            Assert.That(all, Is.LessThan(7_500_000));
            Assert.That(away, Is.LessThan(700_000));
        }

        private static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }
}
