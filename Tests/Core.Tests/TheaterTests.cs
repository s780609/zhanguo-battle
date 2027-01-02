using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Theater;

namespace Zhanguo.Tests
{
    /// <summary>一張天下的試玩：地、路、城、攻守、電腦。</summary>
    [TestFixture]
    public class TheaterTests
    {
        private static Ground land;
        internal static Ground Land => land ??= TheaterSite.Survey(new RealmLand(File.ReadAllBytes(Path.Combine(Drill.Repo(), "Assets/Resources/Art/realm.bytes"))));

        internal static War Fresh(int seed = 5) => new War(Land, new Dice(seed).Next);

        /// <summary>電腦不動的世界，只測玩家這邊。</summary>
        private static War Still(int seed = 5) { War w = Fresh(seed); w.Field.Captains[1] = null; w.Field.Captains[0] = null; return w; }

        private static void Run(War w, double seconds, Func<bool> until = null)
        {
            for (double end = w.T + seconds; w.T < end;) { w.Step(); w.Field.Events.Clear(); if (until != null && until()) return; }
        }

        [Test]
        public void Cities_stand_on_flat_dry_ground()
        {
            foreach (Fort f in Land.Forts)
                for (double x = f.West - 20; x <= f.East + 20; x += 9)
                    for (double o = -Fort.Back - 20; o < 200; o += 9)
                    {
                        if (o > 120 && Math.Abs(x - f.Mid) > 130) continue;      // 城門外擺得開大軍就好，兩邊再遠可以是河灘
                        Assert.That(Math.Abs(Land.Height(x, f.ZOf(o))), Is.LessThan(.3), $"{f.Mid} {x} {o}");
                        Assert.That(Land.Deep(x, f.ZOf(o)), Is.Zero);
                    }
        }

        /// <summary>地面、樹、草走到哪裡都做得出來，每個點都在該在的那一塊附近。</summary>
        [Test]
        public void Every_corner_of_the_world_can_be_drawn()
        {
            var art = new WorldArt(Land);
            void Sane(Block b, double x0, double z0, double size, string what)
            {
                if (b == null) return;
                foreach (Vtx v in b.V)
                    if (float.IsNaN(v.X + v.Y + v.Z + v.Nx) || v.X < x0 - 20 || v.X > x0 + size + 20 || -v.Z < z0 - 20 || -v.Z > z0 + size + 20 || v.Y < -12 || v.Y > 260) { Assert.Fail($"{what} ({v.X}, {v.Y}, {v.Z}) 不在 {x0}, {z0} 這一塊"); return; }
            }
            System.Threading.Tasks.Parallel.For(0, WorldArt.Wide * WorldArt.Deep, k =>
            {
                int i = k % WorldArt.Wide, j = k / WorldArt.Wide;
                (double x, double z) = WorldArt.Corner(i, j);
                Sane(art.Soil(i, j, 20), x, z, WorldArt.Tile, "地"); Sane(art.Stream(i, j), x, z, WorldArt.Tile, "河"); Sane(art.Canopy(i, j), x, z, WorldArt.Tile, "林");
                if (k % 5 != 0) return;
                foreach (WorldArt.Grove g in art.Trees(i, j))
                {
                    Block near = g.Near();
                    Sane(near, g.X - 40, g.Z - 40, WorldArt.Stand, "樹"); Sane(g.Far, g.X - 40, g.Z - 40, WorldArt.Stand, "樹");
                    if (near.V.Length > 400000) Assert.Fail($"一小塊樹有 {near.V.Length} 個點，上傳時畫面會頓");
                }
            });
            System.Threading.Tasks.Parallel.For(-50, 51, i => { for (int j = -35; j <= 35; j += 5) Sane(art.Meadow(i, j), i * WorldArt.Lawn, j * WorldArt.Lawn, WorldArt.Lawn, "草"); });
            for (int level = 0; level <= 3; level++)
                foreach (bool rising in new[] { false, true })
                    for (int k = 0; k < 3; k++) { var p = City.Plot(Land.Forts[0], (Work)k); foreach (V3 v in Estate.Make((Work)k, level, rising, 0x335577, 1).P) Assert.That(Math.Abs(v.X) < p.Rx + 8 && Math.Abs(v.Z) < p.Rz + 8, $"{(Work)k} {level} 級蓋到外面去了：{v.X:0} {v.Z:0}"); }
        }

        [Test]
        public void Roads_join_the_cities_without_swimming()
        {
            Assert.That(Land.Roads.Count, Is.EqualTo(3));
            foreach (var r in Land.Roads)
            {
                Assert.That(r.Max(p => Land.Deep(p.X, p.Z)), Is.LessThan(.5));
                foreach (Fort f in Land.Forts) foreach ((double x, double z) in r) if (Math.Abs(x - f.Gate) > 3) Assert.That(f.Off(x, z), Is.GreaterThan(5));
            }
            Assert.That(Land.Ways.Long(Land.Forts[0].Gate, Land.Forts[0].ZOf(40), Land.Forts[1].Gate, Land.Forts[1].ZOf(40)), Is.InRange(3500, 6000));
        }

        [Test]
        public void Rivers_are_deep_except_at_fords()
        {
            foreach (Water r in Ground.Waters)
            {
                foreach ((double x, double z) in r.Fords) Assert.That(Land.Deep(x, z), Is.LessThan(.1), r.Name);
                (double mx, double mz) = r.Line.First(p => Math.Abs(p.X) < 2700 && Math.Abs(p.Z) < 1800 && r.Fords.All(f => M.Hyp(f.X - p.X, f.Z - p.Z) > 80));
                Assert.That(Land.Deep(mx, mz), Is.GreaterThan(.9), r.Name);
                Assert.That(Land.Height(mx, mz), Is.LessThan(Ground.Level - 1));
            }
        }

        [Test]
        public void An_army_marches_out_of_one_city_and_into_another()
        {
            War w = Still();
            foreach (Unit u in w.Field.Units.Where(u => u.Side == 1).ToList()) w.Field.Dismiss(u);
            List<Unit> us = w.Field.Units.Where(u => u.Side == 0).Take(3).ToList();
            int men = us.Sum(u => u.Men.Count);
            // 少梁沒有人守，走到城下就是圍城；改成自己的城，看走不走得進去
            w.Cities[1].GetType().GetProperty("Fort").SetValue(w.Cities[1], w.Cities[1].Fort.Turn(0));
            w.Field.Blocks[1] = w.Cities[1].Fort;
            w.Go(us, w.Cities[1].X, w.Cities[1].Z);
            bool swam = false;
            Run(w, 4000, () => { foreach (Unit u in us) swam |= Land.Deep(u.Cx, u.Cz) > .6; return us.All(u => u.Goal == null); });
            Assert.That(us.All(u => w.Inside(u) == w.Cities[1]), Is.True, string.Join(" ", us.Select(u => $"{u.Cx:0},{u.Cz:0}")));
            Assert.That(swam, Is.False);
            Assert.That(us.Sum(u => u.Men.Count), Is.EqualTo(men));
            foreach (Unit u in us) foreach (Man m in u.Men) Assert.That(M.Hyp(m.X - u.X, m.Z - u.Z), Is.LessThan(30));
        }

        [Test]
        public void Enemies_at_the_gate_send_the_garrison_to_the_wall_and_it_comes_down_again()
        {
            War w = Still();
            City c = w.Cities[1];
            Unit u = w.Field.Units.First(v => v.Side == 0 && v.Type == "ji");
            Drill.Put(u, c.Fort.Gate, c.Fort.ZOf(200), -Math.PI / 2);
            Run(w, 90);
            Assert.That(c.Siege, Is.True);
            Assert.That(w.Field.Units.Where(v => v.Side == 1).SelectMany(v => v.Men).Count(m => m.Up), Is.GreaterThan(60));
            Drill.Put(u, 0, 0, 0); u.Goal = null;
            Run(w, 120);
            Assert.That(w.Field.Fort, Is.Null);
            Assert.That(w.Field.Men.Any(m => m.Up || m.On != null), Is.False);
            Assert.That(w.Field.Units.Where(v => v.Side == 1).All(v => w.Inside(v) != null), Is.True);
        }

        [Test]
        public void Building_and_hiring_take_gold_people_and_time()
        {
            War w = Still();
            City c = w.Cities[0];
            w.Gold[0] = 1000;
            Assert.That(w.Hire(c, "ji"), Is.True);
            Assert.That(w.Field.Units.Where(u => u.General == null).All(u => u.Name == u.T.Name), "牌上只寫兵種，不編號");
            Assert.That(w.CantHire(c, "ruishi"), Does.Contain("兵營"));
            Assert.That(w.Build(c, Work.Market), Is.True);
            Assert.That(w.CantBuild(c, Work.Farm), Is.EqualTo("一次只能蓋一樣"));
            Assert.That(w.Gold[0], Is.EqualTo(1000 - 100 - 500));
            int before = w.Field.Units.Count;
            Run(w, 500);
            Assert.That(w.Field.Units.Count, Is.EqualTo(before + 1));
            Assert.That(c.Built[(int)Work.Market], Is.EqualTo(2));
        }

        [Test]
        public void A_strong_army_storms_the_city_and_it_changes_hands()
        {
            War w = Still(7);
            City c = w.Cities[1];
            w.Field.Captains[1] = w.Minds[1];
            List<Unit> us = w.Field.Units.Where(u => u.Side == 0).ToList();
            for (int i = 0; i < us.Count; i++) Drill.Put(us[i], c.Fort.Gate + (i % 4 - 1.5) * 32, c.Fort.ZOf(190 + i / 4 * 20), -Math.PI / 2);
            Run(w, 75);
            Assert.That(w.Field.Engines.Count, Is.GreaterThan(1), "雲梯沒有造出來");
            var b = new Besieger(w.Field, 0, Skill.Hard) { Among = u => w.Field.Besets(u) };
            w.Field.Captains[0] = b;
            Run(w, 900, () => c.Side == 0);
            Assert.That(c.Side, Is.EqualTo(0));
            Run(w, 150);
            Assert.That(w.Field.Units.Where(u => u.Side == 1 && u.Live).All(u => w.Inside(u) != c), Is.True);
        }

        /// <summary>守軍打散了，有人進城就是攻下來了，不用再等鼓臺；光站在城外不算，空城也要先進得去。</summary>
        [Test]
        public void A_city_without_defenders_falls_when_someone_gets_in()
        {
            War w = Still(7);
            City c = w.Cities[1];
            List<Unit> us = w.Field.Units.Where(u => u.Side == 0).ToList();
            foreach (Unit u in w.Field.Units.Where(u => u.Side == 1 && w.Inside(u) == c).ToList()) w.Field.Dismiss(u);
            for (int i = 0; i < us.Count; i++) Drill.Put(us[i], c.Fort.Gate + (i % 4 - 1.5) * 32, c.Fort.ZOf(190 + i / 4 * 20), -Math.PI / 2);
            Run(w, 20);
            Assert.That(c.Siege && c.Side == 1, "站在城外就拿下了");
            Drill.Put(us[0], c.Fort.Gate, c.Fort.ZOf(-60), -Math.PI / 2);
            Run(w, 3);
            Assert.That(c.Side, Is.EqualTo(0));
        }

        /// <summary>攻防的時候，地圖認得是在打哪座城：士兵才爬得上畫面上的牆，滑鼠才點得到牆頭。收兵以後、換一局以後都不能留著。</summary>
        [Test]
        public void The_map_knows_which_city_is_under_attack()
        {
            War w = Still(7);
            City c = w.Cities[1];
            w.Field.Captains[1] = w.Minds[1];
            List<Unit> us = w.Field.Units.Where(u => u.Side == 0).ToList();
            for (int i = 0; i < us.Count; i++) Drill.Put(us[i], c.Fort.Gate + (i % 4 - 1.5) * 32, c.Fort.ZOf(190 + i / 4 * 20), -Math.PI / 2);
            Assert.That(w.Field.Map.Fort, Is.Null);
            Run(w, 75);
            Assert.That(w.Field.Map.Fort, Is.SameAs(w.Field.Fort));
            Assert.That(w.Field.Map.Surface(c.Fort.Mid + 60, c.Fort.Z), Is.GreaterThan(c.Fort.Top - 1), "點不到牆頭");
            Orders.AllOut(w.Field);
            List<Figure> men = w.Field.Men.Select(m => new Figure(m, w.Field.Map)).ToList();
            bool climbed = false;
            for (int i = 0; i < 150 * 30 && c.Side == 1; i++)
            {
                w.Step(); w.Field.Events.Clear();
                climbed |= w.Field.Men.Any(m => m.On != null && m.On.Ladder && m.H > 1);
                if (i % 3 == 0) foreach (Figure f in men) f.Update(.5, .1, w.Field.T);
            }
            Assert.That(climbed, "沒有人爬雲梯，等於沒有測到");
            Assert.That(new War(Land, () => .5).Field.Map.Fort, Is.Null, "新的一局帶到上一局的城");
        }

        [Test]
        public void Two_computers_play_a_whole_war()
        {
            War w = Fresh(11);
            w.Field.Captains[0] = w.Minds[0] = new Rival(w, 0, Skill.Normal);
            int fights = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double next = 0;
            Run(w, 4800, () =>
            {
                if (w.T >= next) { next += 300; TestContext.Out.WriteLine($"{w.T,6:0} {clock.Elapsed.TotalSeconds,5:0.0}s 金 {w.Gold[0]:0}/{w.Gold[1]:0} 隊 {w.Count(0)}/{w.Count(1)} 人 {w.Field.Men.Count(m => m.U.Side == 0)}/{w.Field.Men.Count(m => m.U.Side == 1)} 城 {string.Join("", w.Cities.Select(c => c.Side))} 圍 {w.Cities.FirstOrDefault(c => c.Siege)?.Name}　{w.Minds[0].State}｜{w.Minds[1].State}"); }
                foreach (News n in w.News) TestContext.Out.WriteLine($"       {w.T:0} {n.Text}");
                w.News.Clear();
                if (w.Field.Units.Any(u => u.Busy > 5)) fights++;
                return w.Won != null;
            });
            Assert.That(fights, Is.GreaterThan(0), "一仗都沒打");
            foreach (Man m in w.Field.Men) Assert.That(double.IsNaN(m.X + m.Z + m.H), Is.False);
        }
    }
}
