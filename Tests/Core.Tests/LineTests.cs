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
                Battle.SlotPos(i, u.Men.Count, u.X, u.Z, u.A, u.Files, u.T.Gap, out double x, out double z);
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

        /// <summary>騎兵衝鋒：正面撞槍矛很慘，撞刀兵才划算。</summary>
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
    }
}
