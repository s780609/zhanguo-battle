using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>大地圖怎麼一塊一塊畫：三角形的順序、遠近粗細、樹照遠近變疏、路的長條。</summary>
    public class RealmMeshTests
    {
        private static RealmLand L => RealmLandTests.L;
        private const int Row = RealmMesh.Cols + 1;

        private static (double X, double Y, double Z) At(int v) => (v % RealmMesh.Points % Row, v < RealmMesh.Points ? 0 : -1, -(v % RealmMesh.Points / Row));

        /// <summary>三角形的正面朝哪裡（Unity 順時針是正面），長度是面積的兩倍。</summary>
        private static (double X, double Y, double Z) Face(int a, int b, int c)
        {
            (double X, double Y, double Z) p = At(a), q = At(b), r = At(c);
            double ux = q.X - p.X, uy = q.Y - p.Y, uz = q.Z - p.Z, vx = r.X - p.X, vy = r.Y - p.Y, vz = r.Z - p.Z;
            return (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
        }

        [Test]
        public void The_land_is_cut_into_whole_slabs()
        {
            Assert.That((L.W - 1) % RealmMesh.Cols, Is.Zero); Assert.That((L.H - 1) % RealmMesh.Rows, Is.Zero);
            foreach (int e in RealmMesh.Every) { Assert.That(RealmMesh.Cols % e, Is.Zero); Assert.That(RealmMesh.Rows % e, Is.Zero); }
            Assert.That(RealmMesh.Points * 2, Is.LessThan(65536), "編號要裝得進兩個位元組");
        }

        [Test]
        public void Every_level_covers_the_slab_once_and_faces_up([ValueSource(nameof(Levels))] int every)
        {
            ushort[] ix = RealmMesh.Weave(every);
            double top = 0; int walls = 0;
            for (int i = 0; i < ix.Length; i += 3)
            {
                (double X, double Y, double Z) n = Face(ix[i], ix[i + 1], ix[i + 2]);
                if (new[] { ix[i], ix[i + 1], ix[i + 2] }.All(v => v < RealmMesh.Points)) { Assert.That(n.Y, Is.EqualTo(every * every)); top += n.Y / 2; }
                else walls++;
            }
            Assert.That(top, Is.EqualTo(RealmMesh.Cols * RealmMesh.Rows));
            Assert.That(walls, Is.EqualTo((RealmMesh.Cols + RealmMesh.Rows) * 2 / every * 2), "裙邊");
        }
        private static int[] Levels => RealmMesh.Every;

        /// <summary>裙邊要朝外，從隔壁那塊的縫裡看過來才看得到。</summary>
        [Test]
        public void Skirts_face_outwards()
        {
            ushort[] ix = RealmMesh.Weave(2);
            for (int i = 0; i < ix.Length; i += 3)
            {
                int[] t = { ix[i], ix[i + 1], ix[i + 2] };
                if (t.All(v => v < RealmMesh.Points)) continue;
                (double X, double Y, double Z) n = Face(t[0], t[1], t[2]);
                double x = t.Average(v => At(v).X) - RealmMesh.Cols / 2.0, z = t.Average(v => At(v).Z) + RealmMesh.Rows / 2.0;
                Assert.That(n.Y, Is.Zero);
                Assert.That(Math.Abs(n.X) > 0 ? n.X * x : n.Z * z, Is.GreaterThan(0));
            }
        }

        [Test]
        public void Far_ground_is_coarser()
        {
            Assert.That(new[] { 0.0, 150, 300, 550, 1400 }.Select(RealmMesh.Level), Is.EqualTo(new[] { 0, 0, 1, 1, 2 }));
        }

        [Test]
        public void Trees_thin_out_with_distance_and_the_lone_ones_go_first()
        {
            RealmLand.Tree[] t = RealmWoods.Plant(L, 552, 828, RealmMesh.Cols);
            Assert.That(t.Length, Is.GreaterThan(3000), "秦嶺上要有樹");
            Assert.That(t.Zip(t.Skip(1), (a, b) => RealmWoods.Order(a.Seed) <= RealmWoods.Order(b.Seed)), Is.All.True, "照先後排好");
            Assert.That(RealmWoods.Upto(t, 0), Is.EqualTo(t.Length)); Assert.That(RealmWoods.Upto(t, RealmWoods.Near), Is.EqualTo(t.Length));
            Assert.That(RealmWoods.Upto(t, RealmWoods.Thin) / (double)t.Length, Is.EqualTo(RealmWoods.Least).Within(.06));
            Assert.That(RealmWoods.Upto(t, RealmWoods.Gone), Is.Zero);
            for (int d = 0; d < 600; d += 20) Assert.That(RealmWoods.Upto(t, d + 20), Is.LessThanOrEqualTo(RealmWoods.Upto(t, d)));
            // 林子外面零星的樹拉遠了只剩一粒黑點，先收掉
            RealmLand.Tree[] plain = RealmWoods.Plant(L, 1104, 644, RealmMesh.Cols);
            double Wood(RealmLand.Tree p) => L.Cover[((int)Math.Round(p.Z / 2) * L.CoverW + (int)Math.Round(p.X / 2)) * 4] / 255.0;
            Assert.That(plain.Count(p => Wood(p) < .2), Is.GreaterThan(20), "平原上也要有幾棵");
            Assert.That(plain.Where(p => Wood(p) < .2).Min(p => RealmWoods.Order(p.Seed)), Is.GreaterThan(RealmWoods.Least + .2));
        }

        [Test]
        public void Roads_run_from_town_to_town_on_the_ground()
        {
            Assert.That(L.Roads.Count, Is.EqualTo(Atlas.Roads.Count()));
            int wet = 0, all = 0;
            foreach (((int a, int b, _), (float X, float Z)[] r) in Atlas.Roads.Zip(L.Roads, (x, y) => (x, y)))
            {
                Place p = Atlas.Places[a], q = Atlas.Places[b];
                Assert.That(M.Hyp(r[0].X - p.X, r[0].Z - p.Z), Is.LessThan(8), p.Name); Assert.That(M.Hyp(r[r.Length - 1].X - q.X, r[r.Length - 1].Z - q.Z), Is.LessThan(8), q.Name);
                for (int i = 1; i < r.Length; i++) Assert.That(M.Hyp(r[i].X - r[i - 1].X, r[i].Z - r[i - 1].Z), Is.LessThan(1.1), p.Name + "到" + q.Name + "斷掉了");
                all += r.Length; wet += r.Count(k => L.Height(k.X, k.Z) < 0);
            }
            Assert.That(wet / (double)all, Is.LessThan(.06), "過河的地方才會在水裡");
        }

        [Test]
        public void A_road_is_a_strip_as_wide_as_asked()
        {
            RealmRoads.Edge[] e = RealmRoads.Strips(new List<(float X, float Z)[]> { new[] { (0f, 0f), (0f, 1f), (1f, 2f) }, new[] { (5f, 5f), (6f, 5f) } }, out int[] from);
            Assert.That(from, Is.EqualTo(new[] { 0, 6, 10 }));
            Assert.That(e.Select(v => v.Side), Is.EqualTo(new[] { -1f, 1, -1, 1, -1, 1, -1, 1, -1, 1 }));
            Assert.That(e.Select(v => M.Hyp(v.Dx, v.Dz)), Is.All.EqualTo(1).Within(1e-6));
            Assert.That(Math.Abs(e[0].Dz), Is.LessThan(1e-6), "往旁邊展開，不是往前");
            Assert.That(e[4].Far, Is.EqualTo(1 + Math.Sqrt(2)).Within(1e-5)); Assert.That(e[6].Far, Is.Zero);
        }
    }
}
