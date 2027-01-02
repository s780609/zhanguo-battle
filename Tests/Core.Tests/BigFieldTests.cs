using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>戰場長寬各加一倍，但兩軍起始的距離和行軍時間不變；士兵站得密。</summary>
    public class BigFieldTests
    {
        [Test]
        public void The_field_is_twice_as_long_and_twice_as_wide()
        {
            Bounds2 b = Army.Field("wei", "qin", "plain").Bounds;
            Assert.That((b.X1 - b.X0, b.Z1 - b.Z0), Is.EqualTo((520.0, 600.0)));
        }

        /// <summary>兩軍最前排都離中線六十公尺，和放大前相同；多出來的地方在兩側和背後。</summary>
        [Test]
        public void Armies_still_start_the_same_distance_apart([Values(1500, 2500, 4000)] int budget)
        {
            foreach (string id in States.All.Keys)
                foreach (ArmyPlan a in Army.Field(id, id, "plain", budget).Armies)
                    Assert.That(a.Units.Min(u => Math.Abs(u.Z) - u.D / 2), Is.EqualTo(60).Within(.01), id);
        }

        /// <summary>量下面那幾個秒數時的編制。</summary>
        private static readonly Dictionary<string, Dictionary<string, int>> Then = new Dictionary<string, Dictionary<string, int>>
        {
            ["wei"] = new Dictionary<string, int> { ["dun"] = 1, ["ji"] = 2, ["dao"] = 1, ["wuzu"] = 2, ["nu"] = 2, ["che"] = 1 },
            ["zhao"] = new Dictionary<string, int> { ["dun"] = 1, ["ji"] = 1, ["dao"] = 1, ["qishe"] = 3, ["nu"] = 2, ["qi"] = 1, ["che"] = 1 },
            ["qin"] = new Dictionary<string, int> { ["dun"] = 1, ["ji"] = 1, ["dao"] = 1, ["ruishi"] = 4, ["nu"] = 2, ["che"] = 1 },
            ["chu"] = new Dictionary<string, int> { ["dun"] = 1, ["ji"] = 2, ["dao"] = 2, ["xijia"] = 2, ["nu"] = 2, ["che"] = 1 },
        };

        /// <summary>放大前接戰的秒數，容許差兩成。編制寫死，改價格才不會影響；電腦每次的打法不同，所以看四場的平均。</summary>
        [TestCase("wei", "qin", "plain", 42.1), TestCase("zhao", "chu", "pass", 38), TestCase("zhao", "chu", "river", 34.1)]
        public void Armies_meet_as_soon_as_before(string a, string b, string map, double before)
        {
            double Meet(int seed)
            {
                var w = new Battle(Army.Field(a, b, map, 1500, Then[a], Then[b]), new Random(seed).NextDouble);
                w.Appoint(0, new Commander(w, 0, Skill.Hard));
                while (w.T < 200 && !w.Units.Any(u => u.Touch > 0)) { w.Step(); w.Events.Clear(); }
                return w.T;
            }
            double[] t = Enumerable.Range(5, 4).Select(Meet).ToArray();
            TestContext.WriteLine(string.Join(" ", t.Select(x => x.ToString("F1"))));
            Assert.That(t.Average(), Is.EqualTo(before).Within(20).Percent);
        }

        /// <summary>多出來的地方要有東西可以利用，不是一片空地；兩邊對稱才公平。</summary>
        [Test]
        public void The_new_ground_has_cover_and_is_fair([Values("plain", "pass", "river")] string id)
        {
            Map map = Map.All[id];
            Grove[] far = map.Woods.Where(g => Math.Abs(g.X) > 130 || Math.Abs(g.Z) > 150).ToArray();
            Assert.That(far.Length, Is.GreaterThanOrEqualTo(4));
            foreach (Grove g in map.Woods)
            {
                Assert.That(map.Woods.Any(o => o.X == -g.X && o.Z == -g.Z && o.Rx == g.Rx && o.Rz == g.Rz), $"{g.X},{g.Z} 對面沒有一樣的");
                Assert.That(Math.Abs(g.X) + g.Rx < Map.FieldX && Math.Abs(g.Z) + g.Rz < Map.FieldZ, "樹林不能跨到界外");
            }
        }

        /// <summary>河變長，淺灘也要變多；到最外側的淺灘要走得過去。</summary>
        [Test]
        public void The_longer_river_has_more_fords()
        {
            Map map = Map.All["river"];
            Assert.That(map.Fords.Count(x => x < -130), Is.EqualTo(1));
            Assert.That(map.Fords.Count(x => x > 130), Is.EqualTo(1));
            foreach (double x in map.Fords)
            {
                Assert.That(map.Deep(x, map.River(x)), Is.EqualTo(0));
                Assert.That(map.Detour(x + 3, 40, x + 3, -40, out double vx, out _), Is.True);
                Assert.That(vx, Is.EqualTo(x));
            }
        }

        /// <summary>狹道兩側的遠處各有一個缺口，要繞遠路才過得去。</summary>
        [Test]
        public void The_mountain_has_a_gap_on_each_far_side()
        {
            Map map = Map.All["pass"];
            foreach (int s in new[] { -1, 1 })
            {
                double Top(double x) => Enumerable.Range(-60, 121).Max(z => map.Height(s * x, z));
                Assert.That(Top(190), Is.LessThan(3));
                Assert.That(Top(120), Is.GreaterThan(9));
                Assert.That(Top(240), Is.GreaterThan(9));
            }
        }

        /// <summary>地大了，東西不能跟著變四倍，不然載入慢、顯示卡也吃不消。</summary>
        [Test]
        public void Scenery_stays_affordable([Values("plain", "pass", "river")] string id)
        {
            var p = new FieldPack(Map.All[id], 4);
            Assert.That(p.Chunks.Sum(c => (long)c.Near.V.Length) + p.Land.Sum(b => (long)b.V.Length), Is.LessThan(7_500_000));
            Assert.That(p.Land.Count, Is.GreaterThan(8), "地面要分塊，鏡頭外的才不用畫");
            // 兩側和背後也要長東西
            foreach ((int x, int z) in new[] { (-3, 0), (2, 0), (0, -4), (0, 3) }) Assert.That(p.Chunks.Any(c => c.X == x && c.Z == z && c.Kind == 2), $"{x},{z} 光禿禿");
        }

        /// <summary>身體之間的空隙：步兵半公尺、騎兵一公尺、戰車兩公尺（身體大小是量模型來的）。</summary>
        [Test]
        public void Men_stand_close_together()
        {
            foreach (UnitType t in Units.Types.Values)
            {
                (double wide, double thick, double room) = t.Big ? (3.1, 4.2, 2.0) : t.Cav ? (.65, 2.2, 1.0) : (.6, .5, .5);
                Assert.That(t.Gap - wide, Is.EqualTo(room).Within(.01), t.Name);
                Assert.That(t.Deep - thick, Is.EqualTo(room).Within(.01), t.Name);
                Assert.That(t.Gap, Is.GreaterThan(t.Body * 2), t.Name + " 站好時不能一直互相推");
            }
            Battle w = Drill.Quiet();
            foreach (Unit u in w.Units)
            {
                Man a = u.Men[0], side = u.Men[1], behind = u.Men[u.Files];
                Assert.That(M.Hyp(a.X - side.X, a.Z - side.Z), Is.EqualTo(u.T.Gap).Within(1e-6));
                Assert.That(M.Hyp(a.X - behind.X, a.Z - behind.Z), Is.EqualTo(u.T.Deep).Within(1e-6));
            }
        }

        /// <summary>打起來也是密的：接戰中的步兵，離最近的同袍一公尺左右。</summary>
        [Test]
        public void Lines_stay_close_while_fighting()
        {
            var w = new Battle(Army.Field("wei", "qin", "plain"), new Random(3).NextDouble);
            w.Appoint(0, new Commander(w, 0, Skill.Hard));
            while (w.T < 75) { w.Step(); w.Events.Clear(); }
            var near = new List<double>();
            foreach (Unit u in w.Units.Where(u => u.Live && !u.T.Cav && u.Touch > 0))
                foreach (Man m in u.Men) near.Add(u.Men.Where(o => o != m).Min(o => M.Hyp(o.X - m.X, o.Z - m.Z)));
            Assert.That(near.Count, Is.GreaterThan(100));
            near.Sort();
            Assert.That(near[near.Count / 2], Is.InRange(.75, 1.1));
        }

        /// <summary>站得密，箭不該因此變得更準：命中率和放鬆站時（2 公尺一人）差不多。</summary>
        [TestCase("nu", "ji", 60, .612), TestCase("nu", "qi", 60, .474), TestCase("jinnu", "dao", 70, .665)]
        public void Arrows_hit_about_as_often_as_before(string bow, string foe, double far, double before)
        {
            int hits = 0, shots = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                Battle w = Drill.Quiet(seed, new Dictionary<string, int> { [bow] = 1, ["ji"] = 2 }, a: bow == "jinnu" ? "han" : "wei");
                Unit u = Drill.Of(w, bow), f = Drill.Of(w, foe, 1);
                Drill.Face(w, u, f, far);
                u.Fire = true;
                Drill.Run(w, 40, () => { foreach (Man m in f.Men) m.Hp = m.U.T.Hp * 100; });      // 對面不會死：死了人隊伍變稀，量到的就不是準頭，是箭有多痛
                hits += w.Hits; shots += w.Shots;
            }
            Assert.That(shots, Is.GreaterThan(300));
            Assert.That(hits / (double)shots, Is.EqualTo(before).Within(12).Percent);
        }

        /// <summary>站得密，一次衝鋒會撞倒一大片，但多半爬得起來：倒下的人很多，九秒內陣亡的不到一半，隊伍還在。</summary>
        [Test]
        public void A_charge_fells_many_but_most_get_up([Values("qi", "che")] string riders)
        {
            var seen = new HashSet<Man>();
            int all = 0, dead = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                Battle w = Drill.Quiet(seed);
                Unit horse = Drill.Of(w, riders), men = Drill.Of(w, "dao", 1);
                Drill.Face(w, horse, men, 50);
                w.OrderAttack(horse, men, true);
                List<Man> start = men.Men.ToList();
                Drill.Run(w, 9, () => { foreach (Man m in start) if (m.Down > 0) seen.Add(m); });
                all += start.Count; dead += start.Count(m => m.Hp <= 0);
            }
            TestContext.WriteLine($"{riders} 撞倒 {seen.Count / (double)all:P0} 陣亡 {dead / (double)all:P0}（{all / 6} 人）");
            Assert.That(seen.Count / (double)all, Is.InRange(.35, riders == "che" ? .95 : .85));
            Assert.That(dead / (double)all, Is.LessThan(.5));
        }
    }
}
