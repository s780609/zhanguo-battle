using System;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    public class OddsTests
    {
        private static Side Of(string realm, int budget)
        {
            int n = 0;
            return new Side { Realm = realm, General = "將", Guard = 32, Troops = Army.AutoPicks(realm, budget).SelectMany(e => Enumerable.Repeat(e.Key, e.Value)).Select(t => new Troop { Id = ++n, Type = t, N = Army.UnitSize(t) }).ToList() };
        }

        private static Clash Field(Side a, Side b) => new Clash { Kind = ClashKind.Field, Sides = new[] { a, b }, Cell = 0 };
        private static string Text(Outcome o) => $"{o.Won} {string.Join(",", o.Left[0])} {string.Join(",", o.Left[1])} {o.Guard[0]} {o.Guard[1]} {o.LeadAlive[0]} {o.LeadAlive[1]}";

        [Test]
        public void The_same_dice_give_the_same_battle()
        {
            Clash c = Field(Of("qin", 1000), Of("wei", 1000));
            Assert.That(Text(Odds.Roll(c, new Core.Campaign.Dice(5))), Is.EqualTo(Text(Odds.Roll(c, new Core.Campaign.Dice(5)))));
            Assert.That(Enumerable.Range(0, 20).Select(i => Text(Odds.Roll(c, new Core.Campaign.Dice((ulong)i)))).Distinct().Count(), Is.GreaterThan(10));
        }

        [Test]
        public void One_more_squad_never_hurts([Values("qin", "chu", "qi", "yan", "zhao", "wei", "han")] string realm)
        {
            foreach (string type in Army.Roster(realm))
            {
                Side a = Of(realm, 800), b = Of("wei", 1000);
                double before = Odds.Chance(a, b);
                a.Troops.Add(new Troop { Id = 99, Type = type, N = 10 });
                Assert.That(Odds.Chance(a, b), Is.GreaterThan(before), type);
            }
        }

        /// <summary>tools/campaign storm 量到的：大局裡真的會發生的強攻，兩邊都由電腦帶兵，每點 60 場。</summary>
        [TestCase(0, 1, .02)] [TestCase(0, 1.3, .53)] [TestCase(1, 1.25, .05)] [TestCase(1, 1.5, .37)] [TestCase(1, 1.8, .65)] [TestCase(2, 1.4, .13)] [TestCase(2, 1.7, .3)] [TestCase(2, 2, .65)] [TestCase(3, 1.6, .2)] [TestCase(3, 1.9, .43)] [TestCase(3, 2.3, .9)]
        public void The_odds_of_a_storm_match_the_measured_battles(int wall, double times, double won)
        {
            Side One(double k) => new Side { Guard = (int)Math.Round(16 * k), Troops = Enumerable.Range(1, 4).Select(i => new Troop { Id = i, Type = i % 2 == 0 ? "ji" : "nu", N = (int)Math.Round(30 * k) }).ToList() };
            Assert.That(Odds.Chance(One(times), One(1), World.Rampart[wall]), Is.EqualTo(won).Within(.16));
        }

        [Test]
        public void Horses_do_not_climb_walls()
        {
            Side Mix(int foot, int horse) => new Side { Guard = 8, Troops = Enumerable.Range(1, foot).Select(i => new Troop { Id = i, Type = "ji", N = 80 }).Concat(Enumerable.Range(20, horse).Select(i => new Troop { Id = i, Type = "qi", N = 40 })).ToList() };
            Side town = Mix(2, 0); double wall = World.Rampart[1];
            Assert.That(Odds.Chance(Mix(0, 8), town, wall), Is.LessThan(.01), "沒有步兵，上不了牆"); Assert.That(Odds.Chance(Mix(0, 8), town, World.Rampart[0]), Is.GreaterThan(.9), "沒有牆就沒有這回事");
            Assert.That(Odds.Chance(Mix(2, 3), town, wall), Is.GreaterThan(Odds.Chance(Mix(2, 0), town, wall))); Assert.That(Odds.Chance(Mix(2, 7), town, wall), Is.EqualTo(Odds.Chance(Mix(2, 8), town, wall)).Within(1e-9), "步兵不夠，再多的騎兵也幫不上忙");
            Side bows = Mix(0, 0); bows.Troops = Mix(8, 0).Troops.Select(t => new Troop { Id = t.Id, Type = "nu", N = 80 }).ToList(); Assert.That(Odds.Chance(bows, town, wall), Is.GreaterThan(.9), "弩兵也爬得上去");
            Assert.That(Odds.Chance(Mix(2, 6), Mix(3, 0), wall), Is.LessThan(.12), "真打 24 場全輸");
        }

        [Test]
        public void Higher_walls_make_storming_harder()
        {
            Side a = Of("qin", 1500), b = Of("wei", 1000);
            double[] p = World.Rampart.Select(w => Odds.Chance(a, b, w)).ToArray();
            for (int i = 1; i < p.Length; i++) Assert.That(p[i], Is.LessThan(p[i - 1]));
        }

        [Test]
        public void A_thousand_gold_does_not_beat_fifteen_hundred()
        {
            foreach (string id in States.Order) Assert.That(Odds.Chance(Of(id, 1000), Of(id, 1500)), Is.LessThan(.05), id);
        }

        [Test]
        public void The_two_sides_add_up_and_nobody_comes_back_from_the_dead()
        {
            Side a = Of("qi", 900), b = Of("zhao", 1000);
            Assert.That(Odds.Chance(a, b) + Odds.Chance(b, a), Is.EqualTo(1).Within(1e-9));
            Clash c = Field(a, b);
            for (int i = 0; i < 200; i++)
            {
                Outcome o = Odds.Roll(c, new Core.Campaign.Dice((ulong)i));
                for (int s = 0; s < 2; s++)
                {
                    for (int k = 0; k < c.Sides[s].Troops.Count; k++) Assert.That(o.Left[s][k], Is.InRange(0, c.Sides[s].Troops[k].N));
                    Assert.That(o.Guard[s], Is.InRange(0, c.Sides[s].Guard));
                }
            }
        }

        [Test]
        public void An_empty_side_always_loses()
        {
            Assert.That(Odds.Chance(Of("qin", 300), new Side { Realm = "wei" }), Is.GreaterThan(.99));
            Assert.That(Odds.Chance(new Side { Realm = "wei" }, Of("qin", 300)), Is.LessThan(.01));
            Assert.That(Odds.Chance(new Side(), new Side()), Is.EqualTo(.5).Within(1e-9));
        }
    }
}
