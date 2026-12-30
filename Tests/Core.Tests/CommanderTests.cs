using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>敵將：編制有變化、會挑打法、懂得相剋，而且不作弊。對舊 AI 的勝率用 tools/arena 量。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class CommanderTests
    {
        [Test]
        public void Enemy_armies_vary_but_stay_within_budget([ValueSource(typeof(States), nameof(States.Order))] string id)
        {
            foreach (int budget in Army.Budgets)
            {
                var seen = new HashSet<string>();
                for (int seed = 1; seed <= 40; seed++)
                {
                    Dictionary<string, int> p = Army.EnemyPicks(id, budget, new Dice(seed * 7919).Next);
                    Assert.That(p.Keys, Is.SubsetOf(Army.Roster(id)));
                    Assert.That(p.Values.Sum(), Is.InRange(5, Army.MaxUnits));
                    Assert.That(Army.CostOf(p), Is.InRange(budget * .82, budget));
                    Assert.That(p.Sum(e => Units.Types[e.Key].Cav || Units.Types[e.Key].Archer ? 0 : e.Value), Is.GreaterThanOrEqualTo(2), "要有步兵當骨幹");
                    seen.Add(string.Join(",", p.Where(e => e.Value > 0).OrderBy(e => e.Key).Select(e => e.Key + e.Value)));
                }
                // 最高一檔平均每隊要一百八十金才花得完，隊數又有上限，能變的本來就少
                Assert.That(seen.Count, Is.GreaterThanOrEqualTo(budget == 1800 ? 5 : 9));
            }
        }

        private static Battle Meet(string a, string b, string map, int seed, Skill skill, Dictionary<string, int> mine = null, Dictionary<string, int> theirs = null)
        {
            Scenario sc = Army.Field(a, b, map, 1500, mine, theirs);
            sc.Skill = skill;
            return new Battle(sc, new Dice(seed).Next);
        }

        private static Style Chosen(Battle w)
        {
            Drill.Run(w, 1.2);
            return ((Commander)w.Captains[1]).Style;
        }

        [Test]
        public void It_picks_a_plan_that_fits_the_armies_and_the_ground()
        {
            var bows = new Dictionary<string, int> { ["nu"] = 4, ["dun"] = 3, ["ji"] = 3 };
            var swords = new Dictionary<string, int> { ["dao"] = 7, ["dun"] = 3 };
            var horse = new Dictionary<string, int> { ["qi"] = 4, ["ji"] = 2, ["dao"] = 2, ["nu"] = 1 };
            List<Style> Many(Dictionary<string, int> mine, Dictionary<string, int> theirs, string map = "plain") =>
                Enumerable.Range(1, 12).Select(i => Chosen(Meet("wei", "qin", map, i * 977, Skill.Hard, mine, theirs))).ToList();
            Assert.That(Many(swords, bows).Count(s => s == Style.Shoot || s == Style.Hold), Is.GreaterThan(9), "弓弩多就讓對方走過來");
            Assert.That(Many(bows, swords), Has.None.EqualTo(Style.Shoot).And.None.EqualTo(Style.Hold), "對射吃虧就不能站著");
            Assert.That(Many(swords, horse).Distinct(), Has.Member(Style.Raid));
            Assert.That(Many(swords, horse, "pass"), Has.None.EqualTo(Style.Flank), "狹道繞不過去");
            Assert.That(States.Order.Select((id, i) => Chosen(Meet(id == "qin" ? "wei" : "qin", id, "plain", 31 + i * 17, Skill.Normal))).Distinct().Count(), Is.GreaterThan(1));
        }

        [Test]
        public void Its_horsemen_do_not_ride_onto_spears()
        {
            var spears = new Dictionary<string, int> { ["ji"] = 7, ["nu"] = 2 };
            var horse = new Dictionary<string, int> { ["qi"] = 4, ["dao"] = 3, ["nu"] = 2 };
            int hits = 0, frontal = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                Battle w = Meet("wei", "qin", "plain", seed * 131, Skill.Hard, spears, horse);
                w.Appoint(0, new OldCommander(w, 0));
                var busy = new HashSet<Unit>();
                Drill.Run(w, 75, () =>
                {
                    foreach (Unit u in w.Units)
                    {
                        if (u.Side == 0 || !u.T.Cav || u.General != null || !u.Live) continue;
                        if (u.Touch < 3) { if (u.Busy == 0) busy.Remove(u); continue; }
                        if (!busy.Add(u) || u.Front == null) continue;
                        hits++;
                        if (u.Front.T.Arm == Arm.Pole && !u.Front.Locked && Math.Abs(M.AngDiff(u.Front.A - u.A)) > 2.4) frontal++;
                    }
                });
            }
            TestContext.Out.WriteLine($"騎兵接戰 {hits} 次，正面撞槍矛 {frontal} 次");
            Assert.That(hits, Is.GreaterThan(3));
            Assert.That(frontal, Is.LessThan(hits * .35));
        }

        [Test]
        public void Difficulty_changes_only_how_it_commands()
        {
            Battle easy = Meet("wei", "qin", "plain", 5, Skill.Easy), hard = Meet("wei", "qin", "plain", 5, Skill.Hard);
            Assert.That(easy.Units.Select(u => (u.Type, u.N0, u.T, u.Ammo)), Is.EqualTo(hard.Units.Select(u => (u.Type, u.N0, u.T, u.Ammo))));
        }

        [Test]
        public void It_waits_with_its_bows_but_not_forever()
        {
            var bows = new Dictionary<string, int> { ["nu"] = 4, ["dun"] = 3, ["ji"] = 3 };
            Battle w = Meet("wei", "qin", "plain", 9, Skill.Hard, new Dictionary<string, int> { ["dao"] = 7 }, bows);
            foreach (Unit u in w.Units) if (u.Side == 0) u.Cmd = false;
            double start = w.Units.Where(u => u.Side == 1 && !u.T.Cav).Average(u => u.Cz);
            Drill.Run(w, 40);
            Assert.That(w.Units.Where(u => u.Side == 1 && !u.T.Cav).Average(u => u.Cz), Is.LessThan(start + 40));
            while (w.T < 260 && !w.Units.Any(u => u.Side == 0 && u.Busy > 5)) { w.Step(); w.Events.Clear(); }
            Assert.That(w.T, Is.LessThan(250), "玩家不動，它最後要自己過來");
        }
    }
}
