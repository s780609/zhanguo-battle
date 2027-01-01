using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    /// <summary>攻城零件的模型檔：三角形上限、尺寸、接縫、走道、門洞。尺寸的出處是 docs/siege/models.md，做法在 docs/models.md。</summary>
    public class SiegePartTests
    {
        private static double Height(int level) => level == 1 ? 5 : level == 2 ? 7.5 : 10;
        private static readonly int[] Levels = { 1, 2, 3 };
        private static readonly string[] Joined = { "wall", "wallgap", "gate", "tower" };
        private static readonly string[] Town = { "housea", "houseb", "granary", "hall", "drum" };
        private static double Half(string kind) => kind == "gate" ? 10 : kind == "tower" ? 5 : 6;

        /// <summary>每種零件三級精細度的三角形上限。</summary>
        private static readonly (string Kind, int[] Most)[] Budget =
        {
            ("wallgap", new[] { 1500, 500, 120 }), ("wall", new[] { 1500, 500, 120 }), ("gatewreck", new[] { 800, 300, 80 }), ("gate", new[] { 6000, 2000, 400 }),
            ("tower", new[] { 3500, 1200, 250 }), ("corner", new[] { 3500, 1200, 300 }), ("ramp", new[] { 900, 300, 80 }), ("laddercart", new[] { 2500, 800, 200 }), ("ladder", new[] { 800, 300, 80 }),
            ("ramlog", new[] { 800, 300, 80 }), ("ramrope", new[] { 200, 80, 30 }), ("ram", new[] { 2500, 800, 200 }), ("leaf", new[] { 800, 300, 80 }),
            ("house", new[] { 1200, 400, 100 }), ("granary", new[] { 1200, 400, 100 }), ("hall", new[] { 3000, 1000, 250 }), ("drum", new[] { 2500, 800, 200 }),
        };

        private static IEnumerable<string> Files() => Levels.SelectMany(n => Joined.Concat(new[] { "corner", "ramp", "ladder" }).Select(k => k + n)).Concat(new[] { "leaf", "leafworn", "gatewreck", "laddercart", "ram", "ramlog", "ramrope" }).Concat(Town);

        private static readonly Dictionary<string, List<MeshData>> Cache = new Dictionary<string, List<MeshData>>();

        /// <summary>三級精細度，由細到粗。</summary>
        private static List<MeshData> Load(string name)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(name, out List<MeshData> got)) return got;
                string p = Path.Combine(AppContext.BaseDirectory, $"siege-{name}.bytes");
                Assert.That(File.Exists(p), $"沒有 siege-{name}.bytes");
                List<List<MeshData>> lods = ModelFile.Read(File.ReadAllBytes(p));
                Assert.That(lods.Select(l => l.Count), Is.All.EqualTo(1), name);
                return Cache[name] = lods.Select(l => l[0]).ToList();
            }
        }

        private static IEnumerable<(V3 A, V3 B, V3 C, V3 N)> Tris(MeshData m)
        {
            for (int i = 0; i < m.P.Count; i += 3) yield return (m.P[i], m.P[i + 1], m.P[i + 2], m.N[i] + m.N[i + 1] + m.N[i + 2]);
        }

        private static (V3 Min, V3 Max) Box(MeshData m) => (new V3(m.P.Min(p => p.X), m.P.Min(p => p.Y), m.P.Min(p => p.Z)), new V3(m.P.Max(p => p.X), m.P.Max(p => p.Y), m.P.Max(p => p.Z)));

        /// <summary>三角形有沒有一部分在這個長方體裡：逐面裁切，剩得下面積就是有。</summary>
        private static bool Inside((V3 A, V3 B, V3 C, V3 N) t, V3 min, V3 max)
        {
            var poly = new List<V3> { t.A, t.B, t.C };
            double Get(V3 p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
            for (int axis = 0; axis < 3; axis++)
                for (int side = 0; side < 2; side++)
                {
                    double at = Get(side == 0 ? min : max, axis), sign = side == 0 ? 1 : -1;
                    var kept = new List<V3>();
                    for (int i = 0; i < poly.Count; i++)
                    {
                        V3 a = poly[i], b = poly[(i + 1) % poly.Count];
                        double da = (Get(a, axis) - at) * sign, db = (Get(b, axis) - at) * sign;
                        if (da >= 0) kept.Add(a);
                        if (da >= 0 != db >= 0) kept.Add(a + (b - a) * (da / (da - db)));
                    }
                    poly = kept;
                    if (poly.Count < 3) return false;
                }
            return true;
        }

        private static void Clear(string name, V3 min, V3 max, string what)
        {
            List<MeshData> lods = Load(name);
            for (int l = 0; l < lods.Count; l++)
                Assert.That(Tris(lods[l]).Where(t => Inside(t, min, max)).Select(t => $"({t.A.X:0.00},{t.A.Y:0.00},{t.A.Z:0.00})").Take(3), Is.Empty, $"{name} 第 {l} 級：{what}");
        }

        /// <summary>射線打到的第一個面：距離、是不是正面。</summary>
        private static (double At, bool Front) Hit(MeshData[] meshes, V3 from, V3 dir)
        {
            double best = double.MaxValue; bool front = true;
            foreach (MeshData m in meshes)
                for (int i = 0; i < m.P.Count; i += 3)
                {
                    V3 a = m.P[i], e = m.P[i + 1] - a, f = m.P[i + 2] - a, h = V3.Cross(dir, f);
                    double d = V3.Dot(e, h);
                    if (Math.Abs(d) < 1e-12) continue;
                    V3 s = from - a; double u = V3.Dot(s, h) / d;
                    if (u < 0 || u > 1) continue;
                    V3 q = V3.Cross(s, e); double v = V3.Dot(dir, q) / d;
                    if (v < 0 || u + v > 1) continue;
                    double at = V3.Dot(f, q) / d;
                    if (at > 1e-6 && (at < best - 1e-6 || at < best + 1e-6 && d > 0)) { best = Math.Min(at, best); front = d > 0; }
                }
            return (best, front);
        }

        private static MeshData Moved(MeshData m, double z)
        {
            var o = new MeshData();
            o.Add(m);
            for (int i = 0; i < o.P.Count; i++) o.P[i] += new V3(0, 0, z);
            return o;
        }

        /// <summary>x 和 z 對調：城角接側面那道牆的時候用。對調會翻面，三角形的順序跟著反過來。</summary>
        private static MeshData Crossed(MeshData m)
        {
            var o = new MeshData();
            o.Add(m);
            for (int i = 0; i < m.P.Count; i++)
            {
                int j = i - i % 3 + (3 - i % 3) % 3;
                o.P[i] = new V3(m.P[j].Z, m.P[j].Y, m.P[j].X); o.N[i] = new V3(m.N[j].Z, m.N[j].Y, m.N[j].X); o.C[i] = m.C[j];
            }
            return o;
        }

        [TestCaseSource(nameof(Files))]
        public void Every_part_has_three_levels_within_its_budget(string name)
        {
            int[] most = Budget.First(b => name.StartsWith(b.Kind, StringComparison.Ordinal)).Most;
            List<MeshData> lods = Load(name);
            Assert.That(lods.Count, Is.EqualTo(3));
            for (int l = 0; l < 3; l++) Assert.That(lods[l].P.Count / 3, Is.InRange(1, most[l]), $"第 {l} 級");
            Assert.That(lods.SelectMany(m => m.Part).Distinct().Count(), Is.EqualTo(1), "只有一個零件編號");
        }

        [TestCaseSource(nameof(Files))]
        public void Faces_point_the_way_their_normals_say(string name)
        {
            foreach (MeshData m in Load(name))
                foreach ((V3 a, V3 b, V3 c, V3 n) in Tris(m))
                    Assert.That(V3.Dot(V3.Cross(b - a, c - a), n), Is.GreaterThan(0), $"({a.X:0.00},{a.Y:0.00},{a.Z:0.00})");
        }

        // 範圍：x、y、z 各是最小、最大，和允許的誤差
        [TestCase("leaf", -.2, .2, 0, 4.2, 0, 3.2, .12)]
        [TestCase("leafworn", -.2, .2, 0, 4.2, 0, 3.2, .12)]
        [TestCase("gatewreck", -2, 2, 0, .5, -3, 3, .42)]
        [TestCase("laddercart", -2, 2, 0, 1.4, -1.2, 1.2, .2)]
        [TestCase("ladder1", -.1, .25, -.1, 6.7, -.9, .9, .05)]
        [TestCase("ladder2", -.1, .25, -.1, 9.5, -.9, .9, .05)]
        [TestCase("ladder3", -.1, .25, -.1, 12.2, -.9, .9, .05)]
        [TestCase("ram", -3.5, 3.5, 0, 3.4, -1.6, 1.6, .15)]
        [TestCase("ramlog", -3.75, 3.75, -.3, .3, -.6, .6, .12)]
        [TestCase("ramrope", -.04, .04, -1.63, .16, -.32, .32, .02)]
        public void Sizes_match_the_list(string name, double x0, double x1, double y0, double y1, double z0, double z1, double near)
        {
            (V3 min, V3 max) = Box(Load(name)[0]);
            Assert.That(new[] { min.X, max.X, min.Y, max.Y, min.Z, max.Z }, Is.EqualTo(new[] { x0, x1, y0, y1, z0, z1 }).Within(near));
        }

        /// <summary>城裡的房子：佔地連屋簷算在內，往地下多伸一點，地不平才不會露縫。</summary>
        [TestCase("housea", 5, 8, 4.2)]
        [TestCase("houseb", 6, 12, 5)]
        [TestCase("granary", 5, 5, 4.5)]
        [TestCase("hall", 12, 24, 11)]
        [TestCase("drum", 4, 4, 4.5)]
        public void Buildings_fit_their_plot(string name, double deep, double wide, double high)
        {
            for (int l = 0; l < 3; l++)
            {
                (V3 min, V3 max) = Box(Load(name)[l]);
                Assert.That(new[] { min.X, max.X, min.Z, max.Z }, Is.EqualTo(new[] { -deep / 2, deep / 2, -wide / 2, wide / 2 }).Within(l < 2 ? .4 : .55), $"第 {l} 級");
                Assert.That(max.Y, Is.EqualTo(high).Within(l < 2 ? .15 : .45), $"第 {l} 級");
                Assert.That(min.Y, Is.InRange(-1, -.3), $"第 {l} 級");
            }
        }

        /// <summary>接縫：兩端的斷面和同一級、同一精細度的 wall 一模一樣，位置和顏色都要，畫面上才看不出來。</summary>
        [Test, Combinatorial]
        public void Ends_match_the_wall([ValueSource(nameof(Joined))] string kind, [ValueSource(nameof(Levels))] int level)
        {
            string Key(V3 p, Rgb c) => $"{p.X:0.000} {p.Y:0.000} {Math.Round(c.R * 255)} {Math.Round(c.G * 255)} {Math.Round(c.B * 255)}";
            HashSet<string> Profile(MeshData m, double z) => Enumerable.Range(0, m.P.Count).Where(i => Math.Abs(m.P[i].Z - z) < 1e-4).Select(i => Key(m.P[i], m.C[i])).ToHashSet();
            List<MeshData> lods = Load(kind + level), wall = Load("wall" + level);
            double half = Half(kind);
            for (int l = 0; l < 3; l++)
            {
                HashSet<string> want = Profile(wall[l], -6);
                Assert.That(want.Count, Is.GreaterThan(8));
                foreach (double end in new[] { -half, half }) Assert.That(Profile(lods[l], end), Is.EquivalentTo(want), $"第 {l} 級，z = {end}");
                if (kind != "gate" && kind != "tower") continue;      // 屋簷也不能伸過接縫
                Assert.That(lods[l].P.Max(p => Math.Abs(p.Z)), Is.LessThanOrEqualTo(half + 1e-4));
            }
        }

        /// <summary>城角：兩個接口（z = -5 朝 +x、x = -5 朝 +z）都和 wall 的斷面一模一樣，屋簷不伸過接縫，佔地是 -5 到 +7。</summary>
        [TestCaseSource(nameof(Levels))]
        public void The_corner_joins_two_walls(int level)
        {
            string Key(V3 p, Rgb c) => $"{p.X:0.000} {p.Y:0.000} {Math.Round(c.R * 255)} {Math.Round(c.G * 255)} {Math.Round(c.B * 255)}";
            HashSet<string> Profile(MeshData m, double z) => Enumerable.Range(0, m.P.Count).Where(i => Math.Abs(m.P[i].Z - z) < 1e-4).Select(i => Key(m.P[i], m.C[i])).ToHashSet();
            for (int l = 0; l < 3; l++)
            {
                MeshData m = Load("corner" + level)[l];
                HashSet<string> want = Profile(Load("wall" + level)[l], -6);
                Assert.That(Profile(m, -5), Is.EquivalentTo(want), $"第 {l} 級，正面");
                Assert.That(Profile(Crossed(m), -5), Is.EquivalentTo(want), $"第 {l} 級，側面");
                (V3 min, V3 max) = Box(m);
                Assert.That(Math.Min(min.X, min.Z), Is.EqualTo(-5).Within(1e-4)); Assert.That(new[] { max.X, max.Z }, Is.EqualTo(new[] { 7.0, 7.0 }).Within(.3));
            }
        }

        /// <summary>城角的走道：從正面的牆走進來，在樓下面轉彎，走到側面的牆，一路平的，沒有東西擋著。</summary>
        [TestCaseSource(nameof(Levels))]
        public void The_walkway_turns_the_corner(int level)
        {
            double h = Height(level);
            Clear("corner" + level, new V3(-2.66, h + .03, -5), new V3(2.46, h + 2.3, 2.46), "走道上有東西");
            Clear("corner" + level, new V3(-5, h + .03, -2.66), new V3(2.46, h + 2.3, 2.46), "走道上有東西");
            foreach (MeshData m in Load("corner" + level))
                for (double x = -4.9; x < 2.5; x += .45)
                    for (double z = -4.9; z < 2.5; z += .45)
                        if (x > -2.6 || z > -2.6) Assert.That(h + 2 - Hit(new[] { m }, new V3(x, h + 2, z), new V3(0, -1, 0)).At, Is.EqualTo(h).Within(.03), $"({x},{z})");
        }

        /// <summary>斷面：地面半寬 4、走道半寬 3，女牆 1.4 高，矮欄 0.5 高。</summary>
        [TestCaseSource(nameof(Levels))]
        public void The_wall_has_the_agreed_section(int level)
        {
            double h = Height(level);
            for (int l = 0; l < 3; l++)
            {
                var ray = new[] { Load("wall" + level)[l] };
                double top = l < 2 ? 2.75 : 2.99;      // 遠看的牆垛只有外面那一片直立，往裡斜下去
                double At(V3 from, V3 dir) => Hit(ray, from, dir).At;
                Assert.That(10 - At(new V3(10, .35, 1), new V3(-1, 0, 0)), Is.EqualTo(4 - .35 / h).Within(.08), "牆腳");
                Assert.That(10 - At(new V3(10, h - .3, 1), new V3(-1, 0, 0)), Is.EqualTo(3).Within(.12), "牆頂");
                Assert.That(20 - At(new V3(top, 20, 0), new V3(0, -1, 0)), Is.EqualTo(h + 1.4).Within(.05), "牆垛");
                Assert.That(20 - At(new V3(2.75, 20, 1), new V3(0, -1, 0)), Is.EqualTo(h + .5).Within(.05), "垛口");
                Assert.That(20 - At(new V3(-2.85, 20, 1), new V3(0, -1, 0)), Is.EqualTo(h + .5).Within(.05), "矮欄");
                Assert.That(20 - At(new V3(0, 20, 1), new V3(0, -1, 0)), Is.EqualTo(h).Within(.01), "走道");
            }
        }

        /// <summary>走道淨寬 x = -2.7 到 +2.5，2.3 公尺高以內沒有東西，地面一路平的。</summary>
        [Test, Combinatorial]
        public void The_walkway_is_flat_and_nothing_stands_in_it([ValueSource(nameof(Joined))] string kind, [ValueSource(nameof(Levels))] int level)
        {
            double h = Height(level), half = Half(kind);
            Clear(kind + level, new V3(-2.66, h + .03, -half), new V3(2.46, h + 2.3, half), "走道上有東西");
            foreach (MeshData m in Load(kind + level))
                for (double x = -2.6; x < 2.5; x += .5)
                    for (double z = -half + .1; z < half; z += .45)
                        Assert.That(h + 2 - Hit(new[] { m }, new V3(x, h + 2, z), new V3(0, -1, 0)).At, Is.EqualTo(h).Within(.03), $"({x},{z})");
        }

        [TestCaseSource(nameof(Levels))]
        public void The_gap_lets_people_step_off_the_ramp(int level)
        {
            double h = Height(level);
            Clear("wallgap" + level, new V3(-3.1, h + .03, -1.45), new V3(-2.5, h + 2.3, 1.45), "缺口還有矮欄");
        }

        [TestCaseSource(nameof(Levels))]
        public void The_doorway_goes_straight_through(int level) => Clear("gate" + level, new V3(-6, .06, -3.19), new V3(6, 4.19, 3.19), "門洞裡有東西");

        /// <summary>馬道：從地面直直升到走道高，頂上的平臺一直平到走道邊。</summary>
        [TestCaseSource(nameof(Levels))]
        public void The_ramp_climbs_to_the_walkway(int level)
        {
            double h = Height(level);
            foreach (MeshData m in Load("ramp" + level))
            {
                var ray = new[] { m };
                foreach (double x in new[] { -6.5, -5.5, -4.5 })
                    for (double z = .2; z < 2 * h; z += .37)
                        Assert.That(30 - Hit(ray, new V3(x, 30, z), new V3(0, -1, 0)).At, Is.EqualTo(z / 2).Within(.06), $"坡面 ({x},{z})");
                foreach (double x in new[] { -6.5, -5, -3.5, -3.05 })
                    for (double z = 2 * h + .1; z < 2 * h + 2.7; z += .4)
                        Assert.That(30 - Hit(ray, new V3(x, 30, z), new V3(0, -1, 0)).At, Is.EqualTo(h).Within(.03), $"平臺 ({x},{z})");
                for (double z = .3; z < 2 * h; z += .5)      // 坡面一直填到牆身，中間不留溝
                    Assert.That(30 - Hit(ray, new V3(-4 + z / 2 / h - .02, 30, z), new V3(0, -1, 0)).At, Is.EqualTo(z / 2).Within(.06), $"牆邊 {z}");
            }
        }

        /// <summary>梯子架在車上靠著同一級的牆，斜 66 度：梯頂剛好搭過女牆，梯身不穿進牆裡。</summary>
        [TestCaseSource(nameof(Levels))]
        public void The_ladder_just_tops_the_parapet(int level)
        {
            double top = Height(level) + 1.4, tilt = 66 * Math.PI / 180, c = Math.Cos(tilt), s = Math.Sin(tilt);
            MeshData m = Load("ladder" + level)[0];
            double length = m.P.Max(p => p.Y);
            Assert.That(1 + length * s - top, Is.InRange(.3, 1.3), "梯頂比女牆高多少");
            double reach = (top - 1) / s * c;      // 梯子中線碰到女牆外緣（x = 3）時，轉軸離牆多遠
            double nose = Load("laddercart")[0].P.Max(p => p.X) - 1.6;      // 車頭比轉軸還往前多少
            Assert.That(3 + reach - nose, Is.GreaterThan(4), "車身要在牆腳外面");
        }

        [Test]
        public void Two_leaves_shut_the_doorway()
        {
            foreach (MeshData m in Load("leaf"))
            {
                var ray = new[] { m };
                for (double y = .1; y < 4.2; y += .31)
                    for (double z = .05; z < 3.2; z += .29)
                        foreach (int side in new[] { -1, 1 }) Assert.That(Hit(ray, new V3(side * 5, y, z), new V3(-side, 0, 0)).Front && Hit(ray, new V3(side * 5, y, z), new V3(-side, 0, 0)).At < 5.2, $"({y},{z})");
            }
        }

        /// <summary>快破的門：靠門縫那一邊破了一個洞，看得過去；門軸那一邊還是好的。</summary>
        [Test]
        public void The_worn_leaf_has_a_hole_in_it()
        {
            foreach (MeshData m in Load("leafworn"))
            {
                int through = 0;
                for (double y = 1.3; y < 2.2; y += .1)
                    for (double z = 2.5; z < 3.1; z += .1)
                        if (Hit(new[] { m }, new V3(5, y, z), new V3(-1, 0, 0)).At == double.MaxValue) through++;
                Assert.That(through, Is.GreaterThan(20), "洞");
                for (double y = .1; y < 4.1; y += .3)
                    for (double z = .1; z < 1.5; z += .3) Assert.That(Hit(new[] { m }, new V3(5, y, z), new V3(-1, 0, 0)).At, Is.LessThan(5.2), $"({y},{z})");
            }
        }

        /// <summary>碎木上面人要走得過去：最高不超過 0.6，也不會陷進地裡看不到。</summary>
        [Test]
        public void The_wreck_lies_low()
        {
            foreach (MeshData m in Load("gatewreck"))
            {
                (V3 min, V3 max) = Box(m);
                Assert.That(max.Y, Is.InRange(.15, .6)); Assert.That(min.Y, Is.InRange(-.15, .05));
            }
        }

        /// <summary>旗臺：臺面 1 公尺高，插旗的石座在 (1.25, 1.45, 1.25)。</summary>
        [Test]
        public void The_drum_terrace_holds_a_flag()
        {
            foreach (MeshData m in Load("drum"))
            {
                double Top(double x, double z) => 20 - Hit(new[] { m }, new V3(x, 20, z), new V3(0, -1, 0)).At;
                Assert.That(Top(1.25, 1.25), Is.EqualTo(1.45).Within(.02));
                Assert.That(Top(1.25, -1.25), Is.EqualTo(1).Within(.02));
            }
        }

        /// <summary>一級城沒有城樓，門上兩邊各一個旗杆座，座口在 (3.24, 5.58, ±4.6)。</summary>
        [Test]
        public void The_small_gate_has_two_flag_sockets()
        {
            foreach (MeshData m in Load("gate1"))
                foreach (double z in new[] { -4.6, 4.6 })
                    Assert.That(20 - Hit(new[] { m }, new V3(3.24, 20, z), new V3(0, -1, 0)).At, Is.EqualTo(5.58).Within(.02));
        }

        /// <summary>撞木吊在脊樑下 1.3 公尺（原點在 (0, 1.7, 0)），前後各盪 0.8，一路都不碰到車。</summary>
        [Test]
        public void The_log_swings_free()
        {
            double thick = Load("ramlog")[0].P.Where(p => Math.Abs(p.Z) < .35).Max(p => Math.Abs(p.Y)) + .02;
            for (double x = -.8; x <= .81; x += .2)
            {
                double y = 3 - Math.Sqrt(1.3 * 1.3 - x * x);
                foreach (MeshData m in Load("ram"))
                    Assert.That(Tris(m).Where(t => Inside(t, new V3(x - 3.75, y - thick, -thick), new V3(x + 3.75, y + thick, thick))), Is.Empty, $"盪到 {x:0.0}");
            }
        }

        /// <summary>人和鏡頭會在的空地：城外、城內、走道上、門洞裡。單獨一件的零件回傳空的，改從四面八方看。</summary>
        private static List<(V3 Min, V3 Max)> OpenAir(string kind, double h)
        {
            var at = new List<(V3, V3)>();
            if (kind == "ramp") at.Add((new V3(-30, .3, -20), new V3(-7.7, 25, 2 * h + 20)));
            if (Town.Contains(kind) || kind == "gatewreck")      // 立在地上的：四周和上面
            {
                (V3 min, V3 max) = Box(Load(kind)[0]);
                at.Add((new V3(max.X + .3, .1, -25), new V3(25, 20, 25)));
                at.Add((new V3(-25, .1, -25), new V3(min.X - .3, 20, 25)));
                at.Add((new V3(-25, .1, max.Z + .3), new V3(25, 20, 25)));
                at.Add((new V3(-25, .1, -25), new V3(25, 20, min.Z - .3)));
            }
            if (kind == "corner")      // 城外兩面、城內（兩道牆夾著的那一角）、走道
            {
                at.Add((new V3(7.7, .3, -25), new V3(30, 25, 30))); at.Add((new V3(-25, .3, 7.7), new V3(30, 25, 30)));
                at.Add((new V3(-25, .3, -25), new V3(-5, 25, -5)));
                at.Add((new V3(-2.4, h + .4, -5), new V3(2.3, h + 2.1, 2.3))); at.Add((new V3(-5, h + .4, -2.4), new V3(2.3, h + 2.1, 2.3)));
            }
            if (!Joined.Contains(kind)) return at;
            at.Add((new V3(kind == "gate" ? 6.4 : kind == "tower" ? 7.7 : 4.4, .3, -25), new V3(30, 25, 25)));
            at.Add((new V3(-30, .3, -25), new V3(kind == "gate" ? -6.4 : -5, 25, 25)));
            at.Add((new V3(-2.4, h + .4, -Half(kind)), new V3(2.3, h + 2.1, Half(kind))));
            if (kind == "gate") at.Add((new V3(-6, .3, -3), new V3(6, 4, 3)));
            return at;
        }

        /// <summary>從空地上的任何位置看過去，先看到的都是正面：沒有破洞，也沒有漏做的面。接縫的兩邊接上一長排城牆再看。</summary>
        [TestCaseSource(nameof(Files))]
        public void Nothing_shows_through(string name)
        {
            bool numbered = char.IsDigit(name[name.Length - 1]);
            string kind = numbered ? name.Substring(0, name.Length - 1) : name, level = numbered ? name.Substring(name.Length - 1) : "";
            double h = numbered ? Height(level[0] - '0') : 0;
            List<(V3 Min, V3 Max)> air = OpenAir(kind, h);
            for (int l = 0; l < 3; l++)
            {
                MeshData m = Load(name)[l];
                var all = new List<MeshData> { m };
                if (kind == "ramp") all.AddRange(new[] { -18, -6, 6, 18, 30, 42 }.Select(o => Moved(Load((o == 6 ? "wallgap" : "wall") + level)[l], 2 * h - 4.5 + o)));
                if (kind == "corner")
                    foreach (double z in new[] { -11.0, -23, -35 }) { MeshData w = Moved(Load("wall" + level)[l], z); all.Add(w); all.Add(Crossed(w)); }
                if (Joined.Contains(kind)) all.AddRange(Enumerable.Range(0, 4).SelectMany(i => new[] { -1, 1 }.Select(s => Moved(Load("wall" + level)[l], s * (Half(kind) + 6 + 12 * i)))));
                MeshData[] scene = all.ToArray();
                (V3 min, V3 max) = Box(m);
                if (air.Count > 0) min = new V3(min.X, .05, min.Z);
                double size = Math.Max(max.X - min.X, Math.Max(max.Y - min.Y, max.Z - min.Z));
                var r = new Random(7);
                V3 In(V3 a, V3 b) => new V3(a.X + (b.X - a.X) * r.NextDouble(), a.Y + (b.Y - a.Y) * r.NextDouble(), a.Z + (b.Z - a.Z) * r.NextDouble());
                int bad = 0, seen = 0; string first = "";
                for (int i = 0; i < 2000; i++)
                {
                    V3 at = In(min, max), eye;
                    if (air.Count > 0) eye = In(air[i % air.Count].Min, air[i % air.Count].Max);
                    else
                    {
                        double turn = r.NextDouble() * Math.PI * 2, up = -.95 + 1.9 * r.NextDouble(), flat = Math.Sqrt(1 - up * up);
                        eye = at + new V3(Math.Cos(turn) * flat, up, Math.Sin(turn) * flat) * (size * 2);
                    }
                    V3 dir = (at - eye).Normalized;
                    (double d, bool front) = Hit(scene, eye, dir);
                    if (d == double.MaxValue) continue;
                    V3 p = eye + dir * d;
                    if (air.Count > 0 && p.Y < .02) continue;      // 地面以下的部分看不到
                    seen++;
                    if (!front) { bad++; if (first == "") first = $"({p.X:0.00},{p.Y:0.00},{p.Z:0.00})，眼睛在 ({eye.X:0.0},{eye.Y:0.0},{eye.Z:0.0})"; }
                }
                Assert.That(seen, Is.GreaterThan(600));
                Assert.That(bad, Is.LessThan(1 + seen / 1000), $"{name} 第 {l} 級看到背面：{first}");      // 射線剛好擦過邊線的誤差
            }
        }
    }
}
