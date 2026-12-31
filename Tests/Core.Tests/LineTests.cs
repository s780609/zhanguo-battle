using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>近戰的陣線：不混成一團、前排打後排補、弱的一方被推退、寬的一方包側面。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class LineTests
    {
        private static void Clash(Battle w, Unit u, Unit f) { w.OrderAttack(u, f); w.OrderAttack(f, u); }

        [TestCase("dao", "dao"), TestCase("ji", "dun"), TestCase("ji", "ji")]
        public void Two_units_fight_along_a_line(string a, string b)
        {
            Battle w = Quiet();
            Unit u = Of(w, a), f = Of(w, b, 1);
            Face(w, u, f, 30);
            Clash(w, u, f);
            Run(w, 14);
            Assert.That(u.Busy, Is.GreaterThan(5));
            double worst = 0;
            Run(w, 45, () => { if (w.Tick % 30 == 0 && u.Live && f.Live) worst = Math.Max(worst, Mixed(new[] { u, f }, w)); });
            Assert.That(worst, Is.LessThan(.06));
            Assert.That(w.Kills[0] + w.Kills[1], Is.GreaterThan(5), "要真的打起來");
        }

        /// <summary>整場會戰也不能混成一團。</summary>
        [Test]
        public void Whole_armies_keep_their_lines([Values(1, 2)] int seed, [Values("plain", "pass")] string map)
        {
            var w = new Battle(Army.Field("wei", "qin", map), new Dice(seed).Next);
            w.Appoint(0, new Commander(w, 0, Skill.Hard));
            double sum = 0;
            int n = 0;
            while (w.T < 200 && w.Won == null)
            {
                w.Step(); w.Events.Clear();
                List<Unit> foot = w.Tick % 60 == 0 ? w.Units.Where(u => u.Live && !u.T.Cav && u.Busy > 4).ToList() : null;
                if (foot == null || foot.Count == 0) continue;
                sum += Mixed(foot, w); n++;
            }
            TestContext.Out.WriteLine($"{map} {seed} 身後有敵人 {100 * sum / n:F1}%");
            Assert.That(sum / n, Is.LessThan(.06));
        }

        [Test]
        public void Nobody_walks_through_a_formed_unit()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji"), f = Of(w, "dao", 1);
            Face(w, u, f, 34);
            w.OrderHold(f);
            Orders.Move(w, new List<Unit> { u }, 0, -60, false);
            Run(w, 25);
            Assert.That(u.Men.Count(m => m.Z < f.Cz), Is.LessThan(4));
            Assert.That(u.Busy, Is.GreaterThan(4), "擋住了就要打");
        }

        [Test]
        public void Spears_reach_from_the_second_rank()
        {
            foreach ((string type, bool reach) in new[] { ("ji", true), ("dao", false) })
            {
                Battle w = Quiet();
                Unit u = Of(w, type), f = Of(w, "dun", 1);
                Face(w, u, f, 26);
                Clash(w, u, f);
                Run(w, 12);
                int second = 0, first = 0;
                Run(w, 12, () => { for (int i = 0; i < Math.Min(u.Files * 2, u.Men.Count); i++) if (u.Men[i].Swing > .98) { if (i < u.Files) first++; else second++; } });
                Assert.That(first, Is.GreaterThan(10));
                if (reach) Assert.That(second, Is.GreaterThan(first * .4)); else Assert.That(second, Is.LessThan(first * .25));
            }
        }

        [Test]
        public void The_rear_steps_up_when_the_front_falls()
        {
            Battle w = Quiet();
            Unit u = Of(w, "dao"), f = Of(w, "ji", 1);
            Face(w, u, f, 26);
            Clash(w, u, f);
            Run(w, 40);
            Assert.That(u.Men.Count, Is.LessThan(u.N0));
            double off = 0;
            for (int i = 0; i < u.Files; i++)
            {
                Battle.SlotPos(i, u.Men.Count, u.X, u.Z, u.A, u.Files, u.T, out double x, out double z);
                off += M.Hyp(u.Men[i].X - x, u.Men[i].Z - z) / u.Files;
            }
            Assert.That(off, Is.LessThan(1.6));
        }

        [Test]
        public void The_weaker_side_is_pushed_back()
        {
            var mine = new Dictionary<string, int> { ["wuzu"] = 1, ["dao"] = 1 };
            Battle w = Quiet(3, mine);
            Unit u = Of(w, "wuzu"), f = Of(w, "nu", 1);
            Face(w, u, f, 24);
            Clash(w, u, f);
            Run(w, 11);
            double z = f.Cz, line = u.Cz;
            Run(w, 14);
            Assert.That(f.Cz, Is.LessThan(z - 1.5), "被推退");
            Assert.That(u.Cz, Is.LessThan(line - 1), "跟著推進");

            Battle even = Quiet();
            Unit a = Of(even, "dun"), b = Of(even, "dun", 1);
            Face(even, a, b, 24);
            Clash(even, a, b);
            Run(even, 11);
            double mid = (a.Cz + b.Cz) / 2;
            Run(even, 14);
            Assert.That((a.Cz + b.Cz) / 2, Is.EqualTo(mid).Within(1.6), "勢均力敵就原地僵持");
        }

        [Test]
        public void A_wider_front_wraps_round_the_flank()
        {
            int Engaged(int files, out int behind)
            {
                Battle w = Quiet();
                Unit u = Of(w, "dao"), f = Of(w, "dun", 1);
                u.Files = files; f.Files = 8;
                Face(w, u, f, 26);
                Clash(w, u, f);
                Run(w, 20);
                behind = u.Men.Count(m => m.Foe != null && m.Z < f.Men.Max(o => o.Z) - 1);
                return u.Busy;
            }
            int narrow = Engaged(8, out _), wide = Engaged(20, out int flank);
            Assert.That(wide, Is.GreaterThan(narrow * 1.25));
            Assert.That(flank, Is.GreaterThan(1), "有人打到側面");
        }

        /// <summary>騎兵衝鋒：正面撞槍矛很慘，撞短兵才划算。</summary>
        [Test]
        public void A_charge_breaks_into_swords_but_not_into_spears()
        {
            double Shock(string type)
            {
                Battle w = Quiet();
                Unit u = Of(w, "qi"), f = Of(w, type, 1);
                Face(w, u, f, 70);
                w.OrderHold(f);
                w.OrderAttack(u, f, true);
                double hp = f.Men.Sum(m => m.Hp);
                while (u.Busy == 0 && w.T < 30) w.Step();
                Run(w, 3);
                return hp - f.Men.Sum(m => Math.Max(0, m.Hp));
            }
            double swords = Shock("dao"), spears = Shock("ji");
            Assert.That(swords, Is.GreaterThan(250));
            Assert.That(spears, Is.LessThan(swords * .45));
        }

        /// <summary>不管兵器多短，頂上了就要打得到：雙方都要有人出手。</summary>
        [Test]
        public void Any_two_kinds_that_meet_trade_blows([ValueSource(nameof(Melee))] string mine, [ValueSource(nameof(Melee))] string theirs)
        {
            string Home(string t) => States.Order.FirstOrDefault(id => States.All[id].Elite == t) ?? "wei";
            string a = Home(mine), b = Home(theirs);
            if (a == b) b = a == "qin" ? "wei" : "qin";
            if (!Army.Roster(b).Contains(theirs)) b = a;
            Battle w = Drill.Quiet(5, new Dictionary<string, int> { [mine] = 1, ["ji"] = 1 }, new Dictionary<string, int> { [theirs] = 1, ["ji"] = 1 }, a, b);
            Unit u = Drill.Of(w, mine), f = Drill.Of(w, theirs, 1);
            u.Ammo = f.Ammo = 0;      // 箭都射完了，只能肉搏
            Drill.Face(w, u, f, 30);
            w.OrderAttack(u, f);
            int[] blows = new int[2];
            Drill.Run(w, 30, () => { foreach (Man m in u.Men) if (m.Swing > .95) blows[0]++; foreach (Man m in f.Men) if (m.Swing > .95) blows[1]++; });
            // 戰車一隊只有十二輛，前排碰得到的更少
            Assert.That(blows[0], Is.GreaterThan(u.T.Big || f.T.Big ? 4 : 10), $"{u.Name}出手太少");
            Assert.That(blows[1], Is.GreaterThan(u.T.Big || f.T.Big ? 4 : 10), $"{f.Name}出手太少");
        }

        private static readonly string[] Melee = { "ji", "dao", "dun", "wuzu", "jiji", "ruishi", "xijia", "nu", "qi", "che" };

        /// <summary>前面在打的時候有敵人繞到背後，後排的人要轉身迎戰。</summary>
        [Test]
        public void Rear_ranks_turn_on_enemies_behind_them()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji"), f = Of(w, "ji", 1), g = Of(w, "dao", 1);
            foreach (Unit v in new[] { u, f, g }) foreach (Man m in v.Men) m.Hp = 1e9;
            Face(w, u, f, 26);
            Clash(w, u, f);
            Run(w, 12);
            double back = u.Men.Max(m => m.Z), deep = g.Men.Count / (double)g.Files * g.T.Deep;
            Drill.Put(g, u.Cx, back + 3.1 + deep / 2, -Math.PI / 2);
            w.OrderHold(g);
            Run(w, .5);
            List<Man> near = u.Men.Where(m => g.Men.Any(o => M.Hyp(o.X - m.X, o.Z - m.Z) < 3.6)).ToList();
            Assert.That(near.Count, Is.GreaterThan(2));
            Assert.That(near.Count(m => m.Foe != null && m.Foe.U == g), Is.GreaterThan(near.Count * .7));
        }

        /// <summary>
        /// 接戰中的步兵要站穩了打：多半時間腳不動，要動就好好踏步，不能一直慢慢漂。
        /// 單一場的比例隨戰局上下差到四個百分點以上，所以看六場的平均。
        /// </summary>
        [Test]
        public void Men_in_the_line_stand_firm_instead_of_drifting()
        {
            const int Games = 6;
            var still = new double[Games];
            var drift = new double[Games];
            System.Threading.Tasks.Parallel.For(0, Games, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            {
                // 編制寫死：短兵器多的隊伍踏步比較多，用預設編制的話一改價格數字就跟著變，看不出是不是動作變差
                var w = new Battle(Army.Field("wei", "qin", "plain", 1500, new Dictionary<string, int> { ["dun"] = 1, ["ji"] = 2, ["dao"] = 1, ["wuzu"] = 2, ["nu"] = 2, ["che"] = 1 },
                    new Dictionary<string, int> { ["dun"] = 1, ["ji"] = 1, ["dao"] = 2, ["ruishi"] = 3, ["nu"] = 2, ["che"] = 1 }), new Dice(i + 1).Next);
                Orders.AllOut(w);
                double all = 0, stand = 0, slow = 0;
                Drill.Run(w, 90, () =>
                {
                    foreach (Unit u in w.Units)
                    {
                        if (u.Rout || u.Touch == 0 || u.T.Cav || u.Goal != null || u.Break > 0) continue;
                        foreach (Man m in u.Men)
                        {
                            if (m.Down > 0) continue;
                            double speed = M.Hyp(m.X - m.Px, m.Z - m.Pz) / Pace.Dt;
                            all++;
                            if (speed < .1) stand++; else if (speed < 1) slow++;
                        }
                    }
                });
                still[i] = stand / all; drift[i] = slow / all;
            });
            TestContext.WriteLine($"站著 {still.Average():P1}，慢慢漂 {drift.Average():P1}（各場 {string.Join(" ", drift.Select(d => d.ToString("P0")))}）");
            Assert.That(still.Average(), Is.GreaterThan(.45), "站著的時間");
            Assert.That(drift.Average(), Is.LessThan(.25), "慢慢漂的時間");
        }

        /// <summary>兩匹馬交叉成十字時，身體最近的距離是零；要照中心的方向分開，不能卡在一起，也不能越推越進去。</summary>
        [Test]
        public void Crossed_horses_come_apart()
        {
            var worst = 9.0; var seen = "";
            for (int k = 0; k < 24; k++)
            {
                var w = new Battle(Army.Field("qin", "chu", "plain", 1800, new Dictionary<string, int> { ["qi"] = 2, ["dun"] = 2 }, null), new Random(1).NextDouble);
                Unit u = Of(w, "qi");
                Man a = u.Men[0], b = u.Men[u.Men.Count - 1];
                double way = k * Math.PI / 12, turn = Math.PI / 2 + (k % 3 - 1) * .5, x = a.X - 40, z = a.Z;      // 帶到沒有別人的地方
                a.X = x; a.Z = z; a.A = 0;
                b.X = x + .4 * Math.Cos(way); b.Z = z + .4 * Math.Sin(way); b.A = turn;
                a.Set = b.Set = false;
                w.Step();
                double dx = b.X - a.X, dz = b.Z - a.Z, on = dx * Math.Cos(way) + dz * Math.Sin(way);
                seen += $"{on:0.00} ";
                worst = Math.Min(worst, on);
            }
            TestContext.WriteLine(seen);
            Assert.That(worst, Is.GreaterThan(.55), "原本相距 .4，一步就要往外分開，不是換一邊卡住");
        }

        /// <summary>馬身長兩公尺多：打起來時馬不能疊在一起，也不能踩在自己的步兵身上。</summary>
        [Test]
        public void Horses_do_not_overlap_in_a_melee([Values(1, 2)] int seed)
        {
            // 馬當成長 2.4、寬 .65 的長方形，看點在不在裡面
            static bool Inside(Man m, double x, double z, double pad)
            {
                double c = Math.Cos(m.A), s = Math.Sin(m.A), dx = x - m.X, dz = z - m.Z;
                return Math.Abs(dx * c + dz * s) < 1.2 + pad && Math.Abs(-dx * s + dz * c) < .33 + pad;
            }
            int horses = 0, piled = 0, trodden = 0;
            var w = new Battle(Army.Field("qin", "chu", "plain", 1800, new Dictionary<string, int> { ["qi"] = 4, ["dun"] = 2, ["ji"] = 1 }, null), new Random(seed).NextDouble);
            w.Appoint(0, new Commander(w, 0, Skill.Hard));
            Drill.Run(w, 110, () =>
            {
                if (w.Tick % 45 != 0) return;
                foreach (Man m in w.Men)
                {
                    if (!m.U.T.Cav || m.U.T.Big || m.U.Rout || m.U.Busy <= 3) continue;
                    horses++;
                    List<Man> near = w.Men.Where(o => o != m && o.Down <= 0 && Math.Abs(o.X - m.X) < 3 && Math.Abs(o.Z - m.Z) < 3).ToList();
                    if (near.Any(o => o.U.T.Cav && !o.U.T.Big && new[] { -1, -.5, 0, .5, 1 }.Any(t => Inside(m, o.X + Math.Cos(o.A) * t, o.Z + Math.Sin(o.A) * t, .05)))) piled++;
                    if (near.Any(o => !o.U.T.Cav && o.U.Side == m.U.Side && Inside(m, o.X, o.Z, .12))) trodden++;
                }
            });
            TestContext.WriteLine($"接戰的馬 {horses}：疊在別的馬上 {piled / (double)horses:P1}，踩到自己人 {trodden / (double)horses:P1}");
            Assert.That(horses, Is.GreaterThan(800));
            Assert.That(piled / (double)horses, Is.LessThan(.08), "馬疊在一起");
            Assert.That(trodden / (double)horses, Is.LessThan(.03), "踩到自己的步兵");
        }
    }
}
