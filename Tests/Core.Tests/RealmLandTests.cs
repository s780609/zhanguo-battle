using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    public class RealmLandTests
    {
        private static string File_()
        {
            string d = TestContext.CurrentContext.TestDirectory;
            while (!Directory.Exists(Path.Combine(d, "Assets"))) d = Path.GetDirectoryName(d);
            return Path.Combine(d, "Assets/Resources/Art/realm.bytes");
        }

        private static readonly Lazy<RealmLand> Lazy = new Lazy<RealmLand>(() => new RealmLand(File.ReadAllBytes(File_())));
        internal static RealmLand L => Lazy.Value;
        internal static RealmLand Fresh() => new RealmLand(File.ReadAllBytes(File_()));
        private static readonly Terrain T = Terrain.Shared;

        [Test]
        public void The_picture_covers_the_whole_map()
        {
            Assert.That(L.Wide, Is.EqualTo(T.W * Terrain.Cell).Within(Terrain.Cell));
            Assert.That(L.Deep, Is.EqualTo(T.H * Terrain.Cell).Within(Terrain.Cell));
        }

        /// <summary>地形檔是另外產生的，改了 Atlas 沒重跑工具，這裡就會發現。</summary>
        [Test]
        public void What_you_see_is_what_you_march_on()
        {
            double Share(Land[] kinds, Func<double, bool> ok)
            {
                int all = 0, good = 0;
                for (int c = 0; c < T.Lands.Length; c++)
                {
                    if (Array.IndexOf(kinds, T.Lands[c]) < 0) continue;
                    all++;
                    double x = (c % T.W + .5) * Terrain.Cell, z = (c / T.W + .5) * Terrain.Cell, top = -9;
                    for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) top = Math.Max(top, L.Height(x + i * 4, z + j * 4));
                    if (ok(top)) good++;
                }
                return good / (double)all;
            }
            Assert.That(Share(new[] { Land.Peak }, h => h > 4), Is.GreaterThan(.9), "山要高");
            Assert.That(Share(new[] { Land.Plain }, h => h > 0 && h < 9), Is.GreaterThan(.9), "平原不能是山或水");
            Assert.That(Share(new[] { Land.Road, Land.Trail }, h => h > 0 && h < 10), Is.GreaterThan(.95), "路要在平地上");
            Assert.That(Share(new[] { Land.Sea }, h => h < 1), Is.GreaterThan(.9), "海要是水");
        }

        [Test]
        public void Towns_stand_on_dry_flat_ground()
        {
            foreach (Place p in Atlas.Places.Where(p => p.Town))
            {
                double[] around = Enumerable.Range(0, 8).Select(k => L.Height(p.X + 3 * Math.Cos(k * Math.PI / 4), p.Z + 3 * Math.Sin(k * Math.PI / 4))).Append(L.Height(p.X, p.Z)).ToArray();
                Assert.That(around.Min(), Is.GreaterThan(0), p.Name + "泡在水裡");
                Assert.That(around.Max() - around.Min(), Is.LessThan(2), p.Name + "蓋在斜坡上");
            }
        }

        /// <summary>函谷關曾經立在黃河裡。</summary>
        [Test]
        public void Passes_stand_on_dry_ground()
        {
            Place[] passes = Atlas.Places.Where(p => !p.Town).ToArray();
            Assert.That(passes, Is.Not.Empty);
            foreach (Place p in passes) Assert.That(Enumerable.Range(0, 8).Select(k => L.Height(p.X + 2 * Math.Cos(k * Math.PI / 4), p.Z + 2 * Math.Sin(k * Math.PI / 4))).Append(L.Height(p.X, p.Z)).Min(), Is.GreaterThan(0), p.Name + "泡在水裡");
        }

        [Test]
        public void Woods_on_the_map_have_trees()
        {
            int n = 0, bare = 0;
            for (int c = 0; c < T.Lands.Length; c += 7)
            {
                if (!T.Wood[c] || T.Lands[c] != Land.Plain && T.Lands[c] != Land.Hill) continue;
                n++;
                if (L.Trees(c % T.W * Terrain.Cell, c / T.W * Terrain.Cell, Terrain.Cell, 1).Count < 8) bare++;
            }
            Assert.That(n, Is.GreaterThan(50)); Assert.That(bare / (double)n, Is.LessThan(.15));
        }

        [Test]
        public void Shade_marks_the_far_side_of_a_mountain()
        {
            byte[] s = L.Shade();
            Assert.That(s.Length, Is.EqualTo(L.W * L.H * 4));
            double dark = Enumerable.Range(0, L.W * L.H).Count(i => s[i * 4] < 128) / (double)(L.W * L.H);
            Assert.That(dark, Is.InRange(.005, .3));
        }

        [Test]
        public void Slopes_say_how_much_higher_the_neighbours_are()
        {
            ushort[] s = L.Slopes();
            double Read(int c) => (s[c] / 65535.0 - .5) * RealmLand.Lean;
            double worst = 0, most = 0;
            for (int j = 1; j < L.H - 1; j += 3)
                for (int i = 1; i < L.W - 1; i += 3)
                {
                    int c = j * L.W + i;
                    double dx = L.High[c - 1] - L.High[c + 1], dz = L.High[c - L.W] - L.High[c + L.W];
                    worst = Math.Max(worst, Math.Max(Math.Abs(Read(c * 2) - dx), Math.Abs(Read(c * 2 + 1) - dz)));
                    most = Math.Max(most, Math.Max(Math.Abs(dx), Math.Abs(dz)));
                }
            Assert.That(most, Is.InRange(2.5, RealmLand.Lean / 2), "最陡的地方要裝得下");
            Assert.That(worst, Is.LessThan(.002));
        }

        [Test]
        public void Borders_are_painted_in_the_colour_of_the_owner()
        {
            var owner = new int[20 * 10];
            for (int c = 0; c < owner.Length; c++) owner[c] = c % 20 < 10 ? 0 : c % 20 < 15 ? 1 : -1;
            byte[] p = RealmBorder.Paint(owner, 20, 10, new[] { 0xff0000, 0x00ff00 }, out int w, out int h);
            Assert.That((w, h), Is.EqualTo((80, 40)));
            int At(int x, int k) => p[(20 * w + x) * 4 + k];
            Assert.That(At(4, 0), Is.EqualTo(255)); Assert.That(At(50, 1), Is.EqualTo(255)); Assert.That(At(76, 0) + At(76, 1) + At(76, 2), Is.Zero, "荒野沒有顏色");
            Assert.That(At(39, 3), Is.GreaterThan(At(30, 3)), "越靠近國界越濃");
            // 兩邊的距離接起來要剛好在國界上變成零，著色器才畫得出一樣寬的線；旁邊是荒野也一樣
            double Km(int x) => (255 - At(x, 3)) / 254.0 * 30;
            Assert.That(Km(39) + Km(40), Is.EqualTo(2.5).Within(.3)); Assert.That(Km(38) - Km(39), Is.EqualTo(2.5).Within(.3));
            Assert.That(Km(59) + Km(60), Is.EqualTo(2.5).Within(.3), "荒野那邊也有距離"); Assert.That(Km(61) - Km(60), Is.EqualTo(2.5).Within(.3));
        }

        [Test]
        public void Rivers_take_the_colour_of_the_nearer_bank()
        {
            // 一排：甲甲 河河 乙乙 荒野荒野；河分給兩岸，荒野不動
            var owner = new[] { 0, 0, -1, -1, 1, 1, -1, -1 };
            var river = new[] { false, false, true, true, false, false, false, false };
            Assert.That(RealmBorder.Banks(owner, river, 8, 1), Is.EqualTo(new[] { 0, 0, 0, 1, 1, 1, -1, -1 }));
        }
    }
}
