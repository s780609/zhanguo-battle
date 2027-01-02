using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    /// <summary>大地圖的城和關（WUZ6）：三角形上限、尺寸、方向、貼圖座標、能拿掉的屋舍。需求在 docs/strategy-map/models.md，格式在 docs/models.md。</summary>
    public class RealmKitTests
    {
        private sealed class Lod
        {
            public V3[] P, N;
            public (double U, double V)[] Uv;
            public byte[] Sky, Sun, Kind;       // Kind：0 一般、2 自己發亮、3 田（照季節換列）、4 貼地的面（2 到 4 不投影子）、7 浮在水面（高低從水面量）
            public int[] Index;
            public int Dyed;            // 從第幾個索引開始是國色的
            public (double X, double Z, int First, int Count)[] Parts;
        }

        private static readonly string[] Kinds = { "capital", "city" };
        private static readonly Dictionary<string, double> Out = new Dictionary<string, double> { ["capital"] = 5.28, ["city"] = 3.62 };      // 城牆外面的腳，從中心量
        private static readonly double[] Tall = { .75, 1, 1.3, 1.6 };

        private static IEnumerable<string> Walls() => Kinds.SelectMany(k => Enumerable.Range(0, 4).Select(n => $"{k}-wall{n}"));
        private static readonly string[] Inner = { "capital", "city1", "city2", "city3" };
        private static IEnumerable<string> Suburbs() => Kinds.SelectMany(k => new[] { 1, 2 }.Select(n => $"suburb-{k}{n}"));
        private static IEnumerable<string> Files() => Walls().Concat(Inner).Concat(Suburbs()).Concat(new[] { "pass" }).Concat(Sites()).Concat(Country);
        private static readonly string[] SiteKinds = { "grain", "iron", "salt", "well", "horse", "wood" };
        private static readonly string[] Hamlets = { "hamlet1", "hamlet2", "hamlet3" }, Country = { "camp", "hamlet1", "hamlet2", "hamlet3", "ferry" };
        private static IEnumerable<string> Sites() => SiteKinds.SelectMany(k => Enumerable.Range(0, 3).Select(n => k + n));

        private static byte[] File(string name)
        {
            string p = Path.Combine(AppContext.BaseDirectory, name + ".bytes");
            Assert.That(System.IO.File.Exists(p), $"沒有 {name}.bytes");
            return System.IO.File.ReadAllBytes(p);
        }

        private static Lod[] Load(string name)
        {
            using var r = new BinaryReader(new MemoryStream(File("realm-" + name)));
            Assert.That(new string(r.ReadChars(4)), Is.EqualTo("WUZ6"), name);
            double unit = r.ReadSingle();
            var lods = new Lod[r.ReadInt32()];
            for (int l = 0; l < lods.Length; l++)
            {
                int n = r.ReadInt32(), plain = r.ReadInt32(), dyed = r.ReadInt32(), parts = r.ReadInt32();
                var o = lods[l] = new Lod { P = new V3[n], N = new V3[n], Uv = new (double, double)[n], Sky = new byte[n], Sun = new byte[n], Kind = new byte[n], Dyed = plain, Parts = new (double, double, int, int)[parts] };
                for (int i = 0; i < parts; i++) o.Parts[i] = (r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32());
                for (int i = 0; i < n; i++)
                {
                    o.P[i] = new V3(r.ReadInt16() * unit, r.ReadInt16() * unit, r.ReadInt16() * unit);
                    o.N[i] = new V3(r.ReadSByte() / 127.0, r.ReadSByte() / 127.0, r.ReadSByte() / 127.0);
                    o.Sky[i] = Math.Max(r.ReadByte(), Math.Max(r.ReadByte(), r.ReadByte())); o.Sun[i] = r.ReadByte(); o.Kind[i] = r.ReadByte();
                    o.Uv[i] = (r.ReadUInt16() / 8192.0, r.ReadUInt16() / 65535.0);
                }
                o.Index = Enumerable.Range(0, plain + dyed).Select(_ => (int)r.ReadUInt16()).ToArray();
            }
            Assert.That(r.BaseStream.Position, Is.EqualTo(r.BaseStream.Length), name + " 的長度");
            return lods;
        }

        private static int Count(string name, int lod) => Load(name)[lod].Index.Length / 3;

        /// <summary>整座城加起來：近看照需求的上限，遠看大約四分之一。</summary>
        [Test]
        public void Triangles_stay_in_budget()
        {
            Assert.Multiple(() =>
            {
                for (int n = 0; n < 4; n++)
                {
                    Assert.That(Count("capital", 0) + Count($"capital-wall{n}", 0), Is.LessThanOrEqualTo(15000), $"都城 {n} 級");
                    Assert.That(Count("capital", 1) + Count($"capital-wall{n}", 1), Is.LessThanOrEqualTo(4500), $"都城 {n} 級，遠");
                    for (int c = 1; c <= 3; c++)
                    {
                        Assert.That(Count("city" + c, 0) + Count($"city-wall{n}", 0), Is.LessThanOrEqualTo(8000), $"一般城 {c} {n} 級");
                        Assert.That(Count("city" + c, 1) + Count($"city-wall{n}", 1), Is.LessThanOrEqualTo(2400), $"一般城 {c} {n} 級，遠");
                    }
                }
                foreach (string s in Suburbs()) { Assert.That(Count(s, 0), Is.LessThanOrEqualTo(3000), s); Assert.That(Count(s, 1), Is.LessThanOrEqualTo(1300), s + "，遠"); }
                Assert.That(Count("pass", 0), Is.LessThanOrEqualTo(4000)); Assert.That(Count("pass", 1), Is.LessThanOrEqualTo(1000));
            });
        }

        [TestCaseSource(nameof(Files))]
        public void Faces_point_the_way_their_normals_say(string name)
        {
            foreach (Lod o in Load(name))
            {
                Assert.That(o.N.Select(n => Math.Sqrt(V3.Dot(n, n))), Is.All.InRange(.97, 1.03), name);
                int wrong = 0;
                for (int i = 0; i < o.Index.Length; i += 3)
                {
                    V3 a = o.P[o.Index[i]], b = o.P[o.Index[i + 1]], c = o.P[o.Index[i + 2]], n = V3.Cross(b - a, c - a).Normalized;
                    for (int k = 0; k < 3; k++) if (V3.Dot(n, o.N[o.Index[i + k]]) < .3) { wrong++; break; }
                }
                Assert.That(wrong, Is.LessThanOrEqualTo(o.Index.Length / 3 / 200), name);      // 旗布捲起來的地方可以有幾個
            }
        }

        /// <summary>每個三角形只用圖集的一列：v 不跨列，上下就不會沾到別的材料。列的邊界和 art-source/realm/atlas.py 一樣。</summary>
        [TestCaseSource(nameof(Files))]
        public void Every_triangle_stays_in_one_row_of_the_atlas(string name)
        {
            double[] edge = { 192, 320, 384, 480, 608, 656, 752, 800, 824, 856, 984, 1024, 1216, 1280, 1376, 1472, 1568, 1664, 1728, 1824, 1872, 1936, 1968, 2000, 2048 };
            foreach (Lod o in Load(name))
                for (int i = 0; i < o.Index.Length; i += 3)
                {
                    int[] row = Enumerable.Range(0, 3).Select(k => Array.FindIndex(edge, e => o.Uv[o.Index[i + k]].V * 2048 < e)).ToArray();
                    Assert.That(row[0] >= 0 && row[0] == row[1] && row[1] == row[2], $"{name} 第 {i / 3} 個三角形");
                    Assert.That(row[0] == 11, Is.EqualTo(i >= o.Dyed), $"{name}：旗布都是國色，別的都不是");
                    byte kind = o.Kind[o.Index[i]];
                    Assert.That(Enumerable.Range(1, 2).All(k => o.Kind[o.Index[i + k]] == kind) && (row[0] == 14 ? kind == 3 : row[0] == 23 ? kind == 2 : kind == 0 || kind == 4 || kind == 7), $"{name}：只有田會換季、只有爐火會發亮，田都先指著春天那一列");
                }
        }

        [TestCaseSource(nameof(Walls))]
        public void Walls_grow_with_the_level(string name)
        {
            string kind = name.Split('-')[0]; int level = name[^1] - '0'; double wide = kind == "capital" ? 11 : 7.5;
            foreach (Lod o in Load(name))
            {
                V3[] solid = o.Index.Take(o.Dyed).Select(i => o.P[i]).ToArray();
                Assert.That(solid.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z))) * 2, Is.InRange(wide - .4, wide + .15), name + " 的寬");
                Assert.That(solid.Min(p => p.Y), Is.EqualTo(-2).Within(.01), name + " 往地下伸");
                Assert.That(solid.Count(p => Math.Abs(p.Y - Tall[level]) < .002 && Math.Abs(p.X) < Out[kind] - 1 && Math.Abs(p.X) > 1), Is.GreaterThan(7), name + " 的牆高");
                Assert.That(o.Index.Length, Is.GreaterThan(o.Dyed), name + " 要有旗");
            }
        }

        /// <summary>四座城門都走得過去：門洞裡沒有東西，只有地面。</summary>
        [TestCaseSource(nameof(Walls))]
        public void Gates_are_open(string name)
        {
            double r = Out[name.Split('-')[0]];
            foreach (Lod o in Load(name))
                for (int i = 0; i < o.Index.Length; i += 3)
                {
                    V3 m = (o.P[o.Index[i]] + o.P[o.Index[i + 1]] + o.P[o.Index[i + 2]]) * (1 / 3.0);
                    if (m.Y < .05 || m.Y > .42) continue;
                    double side = Math.Min(Math.Abs(m.X), Math.Abs(m.Z)), far = Math.Max(Math.Abs(m.X), Math.Abs(m.Z));
                    Assert.That(side < .15 && far > r - 1.2, Is.False, $"{name} 門洞裡 {m.X:F2} {m.Y:F2} {m.Z:F2}");
                }
        }

        /// <summary>城裡和城牆是分開的檔：最厚的 3 級牆也碰不到屋子。</summary>
        [TestCaseSource(nameof(Inner))]
        public void The_town_fits_inside_the_thickest_wall(string name)
        {
            string kind = name.StartsWith("city") ? "city" : "capital";
            double face = Out[kind] - 1.6 * .16 * 1.6 - .52;            // 3 級牆裡面的腳
            foreach (Lod o in Load(name))
            {
                V3[] high = o.Index.Select(i => o.P[i]).Where(p => p.Y > .1).ToArray();
                Assert.That(high.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z))), Is.InRange(face - .5, face), name);
                Assert.That(high.Max(p => p.Y), name == "capital" ? Is.InRange(2.2, 3.2) : Is.InRange(.7, 1.3), name + " 最高的地方");
            }
        }

        [TestCaseSource(nameof(Suburbs))]
        public void Every_homestead_outside_can_be_left_out(string name)
        {
            double r = Out[name.Contains("city") ? "city" : "capital"];
            Lod[] o = Load(name);
            Assert.That(o[1].Parts.Select(p => (p.X, p.Z)), Is.EqualTo(o[0].Parts.Select(p => (p.X, p.Z))), name + " 遠近兩級是同一批屋舍");
            Assert.That(o[0].Parts.Length, name.EndsWith("1") ? Is.InRange(25, 70) : Is.InRange(70, 130), name);
            foreach (Lod l in o)
            {
                Assert.That(l.Parts.Sum(p => p.Count), Is.EqualTo(l.Index.Length), name + " 每個三角形都屬於某一戶");
                foreach (var p in l.Parts)
                {
                    Assert.That(Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) - r, Is.InRange(.9, 3.3), name);
                    Assert.That(p.First % 3 + p.Count % 3, Is.Zero);
                    foreach (int i in l.Index.Skip(p.First).Take(p.Count))
                    {
                        V3 q = l.P[i];
                        Assert.That(Math.Abs(q.X - p.X) < .9 && Math.Abs(q.Z - p.Z) < .9, name + " 屋子離自己的中心太遠");
                        Assert.That(Math.Min(Math.Abs(q.X), Math.Abs(q.Z)), Is.GreaterThan(.2), name + " 擋到城門外的路");
                        Assert.That(Math.Max(Math.Abs(q.X), Math.Abs(q.Z)), Is.GreaterThan(r + .25), name + " 碰到馬面或角樓");
                    }
                }
            }
        }

        [Test]
        public void The_pass_is_a_gate_four_wide_two_deep()
        {
            foreach (Lod o in Load("pass"))
            {
                V3[] solid = o.Index.Take(o.Dyed).Select(i => o.P[i]).Where(p => p.Y > .1).ToArray();
                Assert.That(solid.Max(p => p.X) - solid.Min(p => p.X), Is.EqualTo(4).Within(.3));
                Assert.That(solid.Max(p => p.Z) - solid.Min(p => p.Z), Is.EqualTo(2).Within(.35));
                Assert.That(solid.Max(p => p.Y), Is.EqualTo(3.5).Within(.3));
                Assert.That(o.P.Min(p => p.Y), Is.EqualTo(-2).Within(.01));
                Assert.That(o.P.Any(p => Math.Abs(Math.Abs(p.X) - 2) < .01 && p.Y > 1.5), "兩頭的牆直上直下，接得上山壁");
            }
        }

        /// <summary>資源地放在 6.4 × 6.4 裡、最高 2.5。等級越高東西越多，一眼看得出來；0 級只有一點痕跡。</summary>
        [TestCaseSource(nameof(SiteKinds))]
        public void Sites_fit_their_square_and_grow_with_the_level(string kind)
        {
            var made = new double[3];
            for (int n = 0; n < 3; n++)
            {
                Lod[] l = Load(kind + n);
                Assert.That(l[0].Index.Length / 3, Is.LessThanOrEqualTo(3000), kind + n); Assert.That(l[1].Index.Length / 3, Is.LessThanOrEqualTo(1000), kind + n + "，遠");
                foreach (Lod o in l)
                {
                    Assert.That(o.P.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z))), Is.InRange(1.2, 3.25), kind + n + " 的寬");
                    Assert.That(o.P.Max(p => p.Y), Is.InRange(.02, 2.5), kind + n + " 的高");
                    Assert.That(o.P.Min(p => p.Y), Is.InRange(-.5, -.1), kind + n + " 往地下伸一點，坡上才不會懸空");
                    Assert.That(o.Parts, Is.Empty);
                }
                for (int i = 0; i < l[0].Index.Length; i += 3) { V3 a = l[0].P[l[0].Index[i]]; made[n] += Math.Sqrt(Square(V3.Cross(l[0].P[l[0].Index[i + 1]] - a, l[0].P[l[0].Index[i + 2]] - a))) / 2; }
            }
            Assert.That(made[1], Is.GreaterThan(made[0] * 1.15), kind + " 1 級比 0 級大"); Assert.That(made[2], Is.GreaterThan(made[1] * 1.2), kind + " 2 級比 1 級大");
        }

        private static double Square(V3 a) => V3.Dot(a, a);

        /// <summary>第三批：圍城營 6 × 6、村落 2 × 2、渡口 3 × 2。村落全圖有幾千個，遠看只能一百面上下。</summary>
        [TestCase("camp", 3000, 750, 2.7, 3.1, 1.3, 2.5)]
        [TestCase("hamlet1", 800, 110, .9, 1.15, .25, .7)]
        [TestCase("hamlet2", 800, 110, .9, 1.15, .25, .7)]
        [TestCase("hamlet3", 800, 110, .9, 1.15, .25, .7)]
        [TestCase("ferry", 1500, 380, 1.3, 1.6, .3, 1.2)]
        public void Camps_hamlets_and_ferries_keep_their_size_and_budget(string name, int near, int far, double wideLow, double wideHigh, double tallLow, double tallHigh)
        {
            Lod[] l = Load(name);
            Assert.That(l[0].Index.Length / 3, Is.InRange(near / 3, near), name); Assert.That(l[1].Index.Length / 3, Is.LessThanOrEqualTo(far), name + "，遠");
            foreach (Lod o in l)
            {
                Assert.That(o.P.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z))), Is.InRange(wideLow, wideHigh), name + " 的寬");
                Assert.That(o.Index.Take(o.Dyed).Max(i => o.P[i].Y), Is.InRange(tallLow, tallHigh), name + " 的高");
                Assert.That(o.P.Where((p, i) => o.Kind[i] != 7).Min(p => p.Y), Is.InRange(-1.3, -.2), name + " 往地下伸，坡上才不會懸空");
                Assert.That(o.Index.Length > o.Dyed, Is.EqualTo(name == "camp"), name + "：只有圍城營有染國色的旗");
                Assert.That(o.Parts, Is.Empty);
            }
        }

        /// <summary>圍城營四面都是木柵，只有朝南、朝北的營門走得進去；望樓比木柵高得多。</summary>
        [Test]
        public void The_camp_is_closed_except_for_its_two_gates()
        {
            foreach (Lod o in Load("camp"))
                for (int side = 0; side < 4; side++)
                {
                    var open = Enumerable.Repeat(true, 48).ToArray();      // 沿著這一面，從 -2.4 到 2.4 一格 .1，柵那麼高的地方有沒有東西
                    for (int i = 0; i < o.Dyed; i += 3)
                    {
                        V3[] t = { o.P[o.Index[i]], o.P[o.Index[i + 1]], o.P[o.Index[i + 2]] };
                        double Out(V3 p) => side switch { 0 => -p.Z, 1 => p.Z, 2 => -p.X, _ => p.X };
                        double Along(V3 p) => side < 2 ? p.X : p.Z;
                        if (t.Any(p => Out(p) < 2.45) || t.Max(p => p.Y) < .3 || t.Min(p => p.Y) > .25) continue;
                        for (int k = 0; k < 48; k++) if (t.Min(Along) <= -2.3 + k * .1 && t.Max(Along) >= -2.4 + k * .1) open[k] = false;
                    }
                    int gap = open.Count(x => x);
                    Assert.That(gap, side < 2 ? Is.InRange(5, 10) : Is.EqualTo(0), $"第 {side} 面");
                    if (side < 2) Assert.That(open.Skip(21).Take(6), Is.All.True, "營門在正中間");
                }
        }

        /// <summary>三種村子要認得出不一樣：大小不同，至少一種有跟著季節變的菜畦。</summary>
        [Test]
        public void The_three_hamlets_differ()
        {
            var all = Hamlets.Select(h => Load(h)[0]).ToArray();
            Assert.That(all.Select(o => o.Index.Length).Distinct().Count(), Is.EqualTo(3));
            Assert.That(all.Count(o => o.Kind.Contains((byte)3)), Is.GreaterThanOrEqualTo(1));
        }

        /// <summary>渡口：原點在岸邊，碼頭朝 +z 伸進水裡，樁打到水底；兩條船貼著水面，船裡比水高，不會看起來進水。</summary>
        [Test]
        public void The_ferry_reaches_into_the_water_and_its_boats_float()
        {
            foreach (Lod o in Load("ferry"))
            {
                V3[] boats = o.P.Where((p, i) => o.Kind[i] == 7).ToArray(), dock = o.P.Where((p, i) => o.Kind[i] == 0).ToArray();
                Assert.That(boats.Any(p => p.X < -.3) && boats.Any(p => p.X > .3), "碼頭兩邊各一條船");
                Assert.That(boats.Min(p => p.Z), Is.GreaterThan(.1), "船在水上，不在岸上");
                Assert.That(boats.Min(p => p.Y), Is.InRange(-.12, -.02), "船底吃水一點點");
                Assert.That(dock.Where(p => p.Y > .05 && p.Y < .3).Max(p => p.Z), Is.InRange(1, 1.3), "碼頭伸多遠");
                Assert.That(dock.Where(p => p.Z > .5).Min(p => p.Y), Is.LessThan(-.8), "樁");
                // 船裡朝上的大片底板在水面上
                for (int i = 0; i < o.Index.Length; i += 3)
                {
                    int a = o.Index[i], b = o.Index[i + 1], c = o.Index[i + 2];
                    if (o.Kind[a] == 7 && o.N[a].Y > .9) Assert.That(Math.Min(o.P[a].Y, Math.Min(o.P[b].Y, o.P[c].Y)), Is.GreaterThan(.008), "船裡進水");
                    Assert.That(o.Kind[a] == 7, Is.EqualTo(o.Kind[b] == 7 && o.Kind[c] == 7));
                }
            }
        }

        [Test]
        public void Only_fields_change_with_the_season_and_furnaces_glow_toward_the_south()
        {
            foreach (string s in Sites())
                foreach (Lod o in Load(s))
                {
                    Assert.That(o.Kind.Any(k => k == 3), Is.EqualTo(s == "grain1" || s == "grain2"), s + " 的田");
                    bool fire = s[^1] > '0' && (s.StartsWith("iron") || s.StartsWith("salt") || s.StartsWith("well"));
                    Assert.That(Enumerable.Range(0, o.P.Length).Any(i => o.Kind[i] == 2 && o.N[i].Z < -.8), Is.EqualTo(fire), s + " 的爐火要朝南，鏡頭才看得到");
                }
        }

        [Test]
        public void The_atlas_is_one_colour_sheet_and_one_normal_sheet()
        {
            byte[] color = File("realmatlas"), normal = File("realmatlasnormal");
            Assert.That(color.Length, Is.EqualTo(2048 * 1024 * 3)); Assert.That(normal.Length, Is.EqualTo(2048 * 1024 * 3));
            for (int i = 0; i < normal.Length; i += 3 * 997) Assert.That(Math.Sqrt(Enumerable.Range(0, 3).Sum(k => Math.Pow(normal[i + k] / 127.5 - 1, 2))), Is.InRange(.97, 1.03));
            for (int i = 984 * 1024 * 3; i < 1024 * 1024 * 3; i += 3 * 97) Assert.That(Math.Abs(color[i] - color[i + 1]) + Math.Abs(color[i + 1] - color[i + 2]), Is.LessThan(6), "旗布要是灰階，遊戲才染得上國色");
        }

        // 立體的樹還沒用到，收在 art-source，不跟遊戲一起打包；打包的機器不抓那個資料夾，就沒得測
        private static void NeedTrees() { if (!System.IO.File.Exists(Path.Combine(AppContext.BaseDirectory, "realmtreeatlas.bytes"))) Assert.Ignore("沒有抓 art-source/realm/trees"); }

        /// <summary>沒用到的立體樹不在 Resources 裡，才不會白白打包四 MB。</summary>
        [Test]
        public void Spare_trees_are_not_shipped()
        {
            string d = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(d, "Assets"))) d = Path.GetDirectoryName(d.TrimEnd(Path.DirectorySeparatorChar));
            Assert.That(Directory.GetFiles(Path.Combine(d, "Assets/Resources/Art"), "realm-tree-*").Concat(Directory.GetFiles(Path.Combine(d, "Assets/Resources/Art"), "realmtreeatlas*")), Is.Empty);
        }

        private static readonly string[] Trees = { "tree-huai", "tree-yang", "tree-song", "tree-zhu" };

        /// <summary>立體的樹：面數、高度、站在原點、葉子的種類（落葉 1、常綠 5），貼圖座標不出自己那一格。</summary>
        [TestCaseSource(nameof(Trees))]
        public void Trees_stay_in_budget_and_in_their_own_atlas(string name)
        {
            NeedTrees();
            Lod[] lods = Load(name);
            bool sheds = name is "tree-huai" or "tree-yang";
            Assert.That(lods.Select(o => o.Index.Length / 3), Is.EqualTo(lods.Select((o, i) => Math.Min(o.Index.Length / 3, i == 0 ? 600 : 150))), "面數");
            byte[] atlas = File("realmtreeatlas");
            Assert.That(atlas.Length, Is.EqualTo(1024 * 1024 * 4));
            double Cover(double u, double v) { int n = 0; for (int y = 0; y < 256; y += 4) for (int x = 0; x < 256; x += 4) if (atlas[(((int)(v * 4) * 256 + y) * 1024 + (int)(u * 4) * 256 + x) * 4 + 3] > 97) n++; return n / 4096.0; }
            foreach (Lod o in lods)
            {
                Assert.That(o.P.Max(p => p.Y), Is.InRange(2.5, 4.2)); Assert.That(o.P.Min(p => p.Y), Is.InRange(-.2, .05));
                Assert.That(o.P.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z))), Is.LessThan(2.2));
                Assert.That(o.Dyed, Is.EqualTo(o.Index.Length), "樹不染國色");
                Assert.That(o.Kind.Distinct().OrderBy(k => k), Is.EqualTo(new byte[] { 0, (byte)(sheds ? 1 : 5) }));
                for (int i = 0; i < o.Index.Length; i += 3)
                {
                    var t = new[] { o.Index[i], o.Index[i + 1], o.Index[i + 2] };
                    if (o.Kind[t[0]] == 0) { Assert.That(t.Select(k => (int)(o.Uv[k].V * 16)).Distinct().Count(), Is.EqualTo(1)); Assert.That(o.Uv[t[0]].V, Is.GreaterThan(.75)); continue; }
                    double u = t.Average(k => o.Uv[k].U), v = t.Average(k => o.Uv[k].V);
                    Assert.That(t.Select(k => ((int)(o.Uv[k].U * 4), (int)(o.Uv[k].V * 4))).Distinct().Count(), Is.EqualTo(1));
                    Assert.That(v, sheds ? Is.LessThan(.25) : Is.InRange(.25, .5));
                }
            }
            // 四格葉子都有東西；會落葉的，往上半張圖是枯枝：有，但比葉子疏
            for (int c = 0; c < 2; c++)
            {
                double u = (name is "tree-yang" or "tree-zhu" ? 2 : 0) / 4.0 + c / 4.0, v = sheds ? 0 : .25, leaf = Cover(u, v);
                Assert.That(leaf, Is.InRange(.15, .8));
                if (sheds) Assert.That(Cover(u, v + .5), Is.InRange(.05, leaf * .8));
            }
        }

        /// <summary>遠看的板子圖：五格，每格都有樹、碰不到左右的邊（不然會沾到隔壁），樹根在最下面。</summary>
        [Test]
        public void Tree_boards_fill_their_cells_without_touching_the_next()
        {
            byte[] b = File("realmtree");
            Assert.That(b.Length, Is.EqualTo(1280 * 512 * 4));
            byte A(int cell, int x, int y) => b[(y * 1280 + cell * 256 + x) * 4 + 3];
            for (int c = 0; c < 5; c++)
            {
                int on = 0;
                for (int y = 0; y < 256; y++) { Assert.That(Math.Max(A(c, 0, y), A(c, 255, y)), Is.LessThan(40), $"第 {c} 格"); for (int x = 0; x < 256; x++) if (A(c, x, y) > 107) { on++; } }
                Assert.That(on / 65536.0, Is.InRange(.12, .75), $"第 {c} 格");
                Assert.That(Enumerable.Range(0, 256).Max(x => A(c, x, 250)), Is.GreaterThan(107), $"第 {c} 格的樹根");
            }
        }
    }
}
