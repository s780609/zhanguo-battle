using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>大地圖的城和關怎麼由模型檔拼起來、放到地上。模型檔本身的規格在 RealmKitTests。</summary>
    public class RealmTownTests
    {
        private static RealmLand L => RealmLandTests.L;
        internal static readonly Dictionary<string, RealmKit> Kits = RealmKit.Files.ToDictionary(n => n, n => RealmKit.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, n + ".bytes"))));
        private static readonly Func<double, double, bool> Any = (x, z) => true, None = (x, z) => false;

        private static RealmKit.Shape Build(IEnumerable<string> files, int level, double x, double z, double turn, Func<double, double, bool> free) => RealmKit.Build(files.Select(f => Kits[f]), level, L, x, z, turn, free);
        private static Place Spot(string name) => Atlas.Places.First(p => p.Name == name);

        [Test]
        public void Only_the_banners_take_the_realm_colour([ValueSource(typeof(RealmKit), nameof(RealmKit.Files))] string file)
        {
            foreach (RealmKit.Level o in Kits[file].Levels)
            {
                bool Cloth(RealmKit.Vertex v) => v.V * 2048 > 985 && v.V * 2048 < 1023;      // 圖集 984 到 1024 這一列是旗布
                Assert.That(o.I.Length % 3, Is.Zero);
                Assert.That(o.I.Max(), Is.LessThan(o.V.Length));
                Assert.That(o.V.Where(Cloth).Select(v => v.Kind), Is.All.EqualTo(RealmKit.Dye));
                Assert.That(o.V.Where(v => !Cloth(v)).Select(v => v.Kind), Is.All.Not.EqualTo(RealmKit.Dye));
                Assert.That(o.V.Select(v => v.N0), Is.All.EqualTo(0));
            }
        }

        [Test]
        public void The_atlas_is_the_size_the_game_reads([Values("realmatlas", "realmatlasnormal")] string file) =>
            Assert.That(new FileInfo(Path.Combine(AppContext.BaseDirectory, file + ".bytes")).Length, Is.EqualTo(RealmKit.SkinWide * RealmKit.SkinHigh * 3));

        [Test]
        public void Every_kind_of_town_has_its_files()
        {
            foreach (bool capital in new[] { false, true })
                for (int wall = 0; wall <= 3; wall++)
                    for (int size = 0; size <= 2; size++)
                        for (int seed = 0; seed < 60; seed++)
                        {
                            string[] f = RealmKit.Town(capital, wall, seed, size);
                            Assert.That(f, Is.SubsetOf(RealmKit.Files));
                            Assert.That(f.Length, Is.EqualTo(size == 0 ? 2 : 3));
                        }
            string[] city = Atlas.Places.Where(p => p.Kind == PlaceKind.City).Select(p => RealmKit.Town(false, 1, p.Id, 0)[1]).ToArray();
            foreach (var g in city.GroupBy(c => c)) Assert.That(g.Count(), Is.GreaterThan(city.Length / 6), g.Key + " 太少，每座城看起來會一樣");
            Assert.That(city.Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void A_bigger_town_spills_over_its_walls([Values] bool capital, [Values(0, 1)] int level)
        {
            int had = 0;
            for (int size = 0; size <= 2; size++)
            {
                RealmKit.Shape m = Build(RealmKit.Town(capital, 1, 3, size), level, 1000, 700, 0, Any);
                Assert.That(m.I.Length, Is.GreaterThan(had), $"第 {size} 級");
                Assert.That(m.I.Max(i => Math.Max(Math.Abs(m.V[i].X), Math.Abs(m.V[i].Z))), Is.LessThanOrEqualTo(RealmProps.TownWide(capital)));
                had = m.I.Length;
            }
            Assert.That(Build(RealmKit.Town(capital, 1, 3, 2), level, 1000, 700, 0, None).I.Length, Is.EqualTo(Build(RealmKit.Town(capital, 1, 3, 0), level, 1000, 700, 0, Any).I.Length), "城外不能蓋的地方就不蓋");
        }

        /// <summary>每一點都跟著地面高低，原點放在 (x, z) 的地面上；模型的 +z 朝北。</summary>
        [Test]
        public void A_town_follows_the_ground()
        {
            Place p = Spot("咸陽");
            RealmKit.Level flat = Kits["realm-capital-wall2"].Levels[0];
            RealmKit.Shape on = Build(new[] { "realm-capital-wall2" }, 0, p.X, p.Z, 0, Any);
            double foot = L.Stand(p.X, p.Z);
            for (int i = 0; i < flat.V.Length; i += 7)
                Assert.That(on.V[i].Y, Is.EqualTo(flat.V[i].Y + L.Stand(p.X + flat.V[i].X, p.Z - flat.V[i].Z) - foot).Within(1e-3));
            Assert.That((on.Low.X, on.High.X), Is.EqualTo((on.V.Min(v => v.X), on.V.Max(v => v.X)))); Assert.That((on.Low.Y, on.High.Y), Is.EqualTo((on.V.Min(v => v.Y), on.V.Max(v => v.Y))));
        }

        /// <summary>關順著路的方向轉：位置、法線一起轉，轉完正面還是朝外。</summary>
        [Test]
        public void The_pass_turns_to_face_the_road()
        {
            Place p = Spot("函谷");
            RealmKit.Level a = Kits["realm-pass"].Levels[0];
            RealmKit.Shape b = Build(new[] { RealmKit.Pass }, 0, p.X, p.Z, Math.PI / 2, Any);      // +z 轉到 +x
            for (int i = 0; i < a.V.Length; i += 5)
            {
                Assert.That((b.V[i].X, b.V[i].Z), Is.EqualTo((a.V[i].Z, -a.V[i].X)).Using<(float, float)>((s, t) => Math.Abs(s.Item1 - t.Item1) + Math.Abs(s.Item2 - t.Item2) < 1e-3));
                Assert.That(Math.Abs(b.V[i].Nx - a.V[i].Nz) + Math.Abs(b.V[i].Nz + a.V[i].Nx) + Math.Abs(b.V[i].Ny - a.V[i].Ny), Is.LessThanOrEqualTo(2));
            }
        }

        /// <summary>關站在路口上，路從門洞穿過去，不會從旁邊繞過。</summary>
        [Test]
        public void Every_pass_stands_across_its_road()
        {
            Assert.Multiple(() =>
            {
                foreach (Place p in Atlas.Places.Where(p => !p.Town))
                {
                    (double x, double z, double turn) = RealmKit.Gate(L, p.X, p.Z);
                    Assert.That(M.Hyp(x - p.X, z - p.Z), Is.LessThan(2.5), p.Name);
                    // 轉成關自己的座標：前後三公里內，路離中線多遠
                    double c = Math.Cos(turn), s = Math.Sin(turn);
                    int ahead = 0, behind = 0;
                    foreach ((float X, float Z)[] r in L.Roads)
                        foreach ((float X, float Z) q in r)
                        {
                            double dx = q.X - x, dz = z - q.Z, side = dx * c - dz * s, far = dx * s + dz * c;
                            if (M.Hyp(dx, dz) > 2.2 || Math.Abs(side) > 1.3) continue;
                            if (far > .3) ahead++; else if (far < -.3) behind++;
                        }
                    Assert.That((ahead > 0, behind > 0), Is.EqualTo((true, true)), p.Name + " 的門沒有對著路");
                }
            });
        }

        private static readonly Yield[] Yields = { Yield.Grain, Yield.Iron, Yield.Salt, Yield.Horse, Yield.Wood };

        [Test]
        public void Every_resource_has_a_model_for_each_level([ValueSource(nameof(Yields))] Yield kind)
        {
            for (int level = 0; level <= 2; level++) Assert.That(RealmKit.Files, Does.Contain(RealmKit.Site(kind, level, "臨淄")));
            Assert.That(RealmKit.Site(Yield.Salt, 1, "成都"), Is.EqualTo("realm-well1"));
            Assert.That(RealmKit.Site(Yield.Salt, 2, "江州"), Is.EqualTo("realm-well2"));
            Assert.That(RealmKit.Site(Yield.Salt, 2, "即墨"), Is.EqualTo("realm-salt2"));
        }

        /// <summary>種類要讀得到：田會跟著四季換、爐火會亮，而且都不投影子。</summary>
        [Test]
        public void Fields_and_furnaces_are_marked()
        {
            bool Has(string file, float kind) => Kits[file].Levels.All(o => o.V.Any(v => v.Kind == kind));
            Assert.That(new[] { "realm-grain0", "realm-grain1", "realm-grain2" }.Select(f => Has(f, RealmKit.Field)), Is.EqualTo(new[] { false, true, true }));
            Assert.That(new[] { "realm-iron0", "realm-iron1", "realm-iron2" }.Select(f => Has(f, RealmKit.Glow)), Is.EqualTo(new[] { false, true, true }));
            Assert.That(Has("realm-capital", RealmKit.Flat));
        }

        /// <summary>船浮在水面上，不管碼頭那裡的岸有多高；碼頭照舊貼著地。</summary>
        [Test]
        public void Boats_float_and_the_pier_stands([Values(0, 1)] int level)
        {
            RealmKit.Level flat = Kits[RealmKit.Ferry].Levels[level];
            Assert.That(flat.V.Count(v => v.Kind == RealmKit.Afloat), Is.InRange(20, flat.V.Length / 2));
            foreach ((double x, double z, double turn) in RealmFerries.Spots(L))
            {
                RealmKit.Shape on = Build(new[] { RealmKit.Ferry }, level, x, z, turn, Any);
                double foot = L.Stand(x, z);
                for (int i = 0; i < flat.V.Length; i += 3)
                    Assert.That(on.V[i].Y + foot, Is.EqualTo(flat.V[i].Y + (flat.V[i].Kind == RealmKit.Afloat ? 0 : L.Stand(x + on.V[i].X, z - on.V[i].Z))).Within(1e-3));
            }
        }

        [Test]
        public void Resources_follow_the_ground_and_keep_to_their_square()
        {
            foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites)
            {
                string file = RealmKit.Site(s.Value.Kind, 2, Atlas.Places[s.Key].Name);
                RealmKit.Level flat = Kits[file].Levels[0];
                RealmKit.Shape on = Build(new[] { file }, 0, s.Value.X, s.Value.Z, 0, Any);
                double foot = L.Stand(s.Value.X, s.Value.Z);
                for (int i = 0; i < flat.V.Length; i += 9)
                    Assert.That(on.V[i].Y, Is.EqualTo(flat.V[i].Y + L.Stand(s.Value.X + flat.V[i].X, s.Value.Z - flat.V[i].Z) - foot).Within(1e-3), file);
                Assert.That(Math.Max(Math.Max(on.High.X, -on.Low.X), Math.Max(on.High.Z, -on.Low.Z)), Is.LessThanOrEqualTo(RealmProps.SiteWide + .1), file);
            }
        }

        /// <summary>真的地圖上：城外的屋舍不在水裡、不壓到路，也不會拿到一戶都不剩。</summary>
        [Test]
        public void Homesteads_keep_off_water_and_roads()
        {
            var near = new List<(float X, float Z)>();
            Assert.Multiple(() =>
            {
                foreach (Place p in Atlas.Places.Where(p => p.Town))
                {
                    Func<double, double, bool> free = RealmKit.Free(L, p.X, p.Z);
                    RealmKit.Level o = Kits[RealmKit.Town(p.Kind == PlaceKind.Capital, 1, p.Id, 2)[2]].Levels[0];
                    var kept = o.Parts.Where(k => free(k.X, k.Z)).ToList();
                    foreach (var k in kept)
                    {
                        Assert.That(L.Height(p.X + k.X, p.Z - k.Z), Is.GreaterThan(.1), p.Name);
                        foreach ((float X, float Z)[] r in L.Roads)
                            foreach ((float X, float Z) q in r) if (M.Hyp(q.X - p.X - k.X, q.Z - p.Z + k.Z) < .5) Assert.Fail($"{p.Name} 城外的屋子壓到路");
                    }
                    Assert.That(kept.Count, Is.GreaterThan(o.Parts.Length / 3), p.Name + " 城外幾乎沒有屋子");
                }
            });
        }
    }
}
