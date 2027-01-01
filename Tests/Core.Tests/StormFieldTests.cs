using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>從大地圖親自攻城、守城。</summary>
    public class StormFieldTests
    {
        /// <summary>秦軍圍住韓的宜陽，正要強攻。</summary>
        private static (World W, Clash C, Host Q, Town Y) Ring(int wall, string player = "qin", Action<World, Host, Town> set = null)
        {
            World w = Open(player); w.Declare("qin", "han"); w.EndSeason();
            Host q = First(w, "qin"); Town y = At(w, "宜陽");
            foreach (Host h in w.HostsOf("han").ToArray()) w.Hosts.Remove(h);
            y.Wall = wall; y.Stores = w.MostStores(y);
            int at = World.CellOf(y.Place);
            q.Cell = Terrain.Shared.Around(at).First(c => World.Close(at, c));
            if (q.Siege < 0) Assert.That(w.Besiege(q.Id, y.Place), Is.Null);
            set?.Invoke(w, q, y);
            Assert.That(w.Storm(q.Id), Is.Null);
            return (w, w.Next(), q, y);
        }

        private static Battle Fight(Clash c, string player, int seed = 3)
        {
            var b = new Battle(c.Open(player, Skill.Normal), new Random(seed).NextDouble);
            for (int s = 0; s < 2; s++) b.Appoint(s, b.General(s, Skill.Normal));
            return b;
        }

        private static Battle End(Battle b) { while (b.Won == null) { b.Step(); b.Events.Clear(); } return b; }

        [Test]
        public void A_storm_is_fought_on_the_walls_of_that_town([Values(1, 2, 3)] int wall, [Values("qin", "han")] string player)
        {
            (World w, Clash c, _, Town y) = Ring(wall, player);
            Scenario s = c.Open(player, Skill.Normal);
            Assert.That((s.Map.Fort.Level, s.Map.Fort.Holder), Is.EqualTo((wall, player == "qin" ? 1 : 0)), "守方是另一邊");
            Assert.That((s.Rams, s.Ladders, s.Limit), Is.EqualTo((1, 4, Storm.Limit)));
            Assert.That(c.Open(player, Skill.Normal).Map.Id, Is.EqualTo(s.Map.Id));
            Assert.That(s.Map.Fort.Gate * s.Map.Fort.Out, Is.EqualTo(Map.Of(c.FieldFor("qin")).Fort.Gate), "從哪一邊看都是同一座城");
            var b = new Battle(s, new Random(3).NextDouble); Assert.That(b.Units.Where(u => u.Up).Select(u => u.Side).Distinct(), Is.EqualTo(new[] { s.Map.Fort.Holder }));
        }

        [Test]
        public void Different_towns_have_different_walls()
        {
            (World w, Clash c, _, Town y) = Ring(2); string here = c.FieldFor("qin"); c.Town = At(w, "新鄭").Place; Assert.That(c.FieldFor("qin"), Is.Not.EqualTo(here));
        }

        [Test]
        public void A_master_of_sieges_brings_more_engines()
        {
            (_, Clash c, _, _) = Ring(2, "qin", (w, q, y) => q.Hero.Trait = Trait.Breach); Scenario s = c.Open("qin", Skill.Normal);
            Assert.That((s.Rams, s.Ladders), Is.EqualTo((2, 6)));
        }

        [Test]
        public void A_town_without_walls_is_defended_by_its_people([Values("qin", "han")] string player)
        {
            (World w, Clash c, _, Town y) = Ring(0, player); Scenario s = c.Open(player, Skill.Normal);
            Assert.That(s.Map.Fort, Is.Null); int def = player == "han" ? 0 : 1;
            List<Squad> people = s.Armies[def].Units.Where(u => u.Id < 0).ToList(); Assert.That(people, Is.Not.Empty); Assert.That(s.Armies[1 - def].Units.Where(u => u.Id < 0), Is.Empty);
            var with = new Side { Guard = c.Sides[1].Guard, Troops = c.Sides[1].Troops.Concat(people.Select(u => new Troop { Id = u.Id, Type = u.Type, N = u.N })).ToList() };
            Assert.That(Odds.Might(with) / Odds.Might(c.Sides[1]), Is.EqualTo(World.Rampart[0]).Within(.03));
            var b = new Battle(s, new Random(3).NextDouble) { Won = player == "qin" ? false : true }; Outcome o = c.Read(b, player);
            Assert.That(o.Left[1], Is.EqualTo(c.Sides[1].Troops.Select(t => t.N)), "百姓打完就回家，不算守軍");
        }

        [Test]
        public void A_town_full_of_the_same_troops_can_still_be_fought_over([Values("ji", "nu")] string type, [Values(8, 9, 10)] int n, [Values("qin", "han")] string player)
        {
            (World w, Clash c, _, Town y) = Ring(0, player); Host h = new Host { Id = w.NextId++, Realm = "han", Cell = World.CellOf(y.Place), Guard = 32 };
            for (int i = 0; i < n; i++) h.Troops.Add(new Troop { Id = w.NextId++, Type = type, N = 80 });
            w.Hosts.Add(h); c = w.Next(); Scenario s = c.Open(player, Skill.Normal);
            Assert.That(s.Armies[player == "han" ? 0 : 1].Units.Where(u => u.Id < 0).Select(u => u.Name), Is.Not.Empty.And.All.EqualTo("百姓"));
        }

        [Test]
        public void Giving_up_the_town_gets_only_half_of_them_out([Values(0, 2)] int wall)
        {
            (World w, Clash c, _, Town y) = Ring(wall, "han"); Host h = new Host { Id = w.NextId++, Realm = "han", Cell = World.CellOf(y.Place), Guard = 32 };
            for (int i = 0; i < 4; i++) h.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 });
            w.Hosts.Add(h); c = w.Next(); var b = new Battle(c.Open("han", Skill.Normal), new Random(3).NextDouble); b.Retreat(0);
            w.Settle(c, c.Read(b, "han")); Assert.That((y.Realm, h.Troops.Sum(t => t.N), w.TownAt(h)?.Realm), Is.EqualTo(("qin", 160, "han"))); Assert.That(c.Stakes("han"), Is.True); Assert.That(c.Stakes("qin"), Is.False);
        }

        [Test]
        public void The_captain_brings_his_own_skills()
        {
            (_, Clash c, Host q, Town y) = Ring(2, "qin", (w, a, t) => { a.Hero.Skill[Hero.Lead] = 88; a.Hero.Skill[Hero.Valor] = 71; t.Keeper = null; });
            Scenario s = c.Open("qin", Skill.Normal); Squad mine = s.Armies[0].Units.Last(), theirs = s.Armies[1].Units.Last();
            Assert.That((mine.Command, mine.Valor, theirs.Command, theirs.Valor), Is.EqualTo((88, 71, Hero.Plain, Hero.Plain)));
            Assert.That(mine.N, Is.EqualTo(q.Guard + c.Extra(0))); Assert.That(c.Extra(1), Is.Zero);
        }

        [Test]
        public void Hungry_troops_start_low()
        {
            (_, Clash c, _, _) = Ring(2); Scenario s = c.Open("qin", Skill.Normal); double fed = Odds.Chance(c);
            Assert.That(s.Armies.SelectMany(a => a.Units).Select(u => u.Spirit), Is.All.Zero);
            (_, c, _, _) = Ring(2, "qin", (w, q, y) => q.Supply = 10); s = c.Open("qin", Skill.Normal);
            Assert.That(s.Armies[0].Units.Select(u => u.Spirit), Is.All.EqualTo(20)); Assert.That(s.Armies[1].Units.Select(u => u.Spirit), Is.All.Zero); Assert.That(Odds.Chance(c), Is.LessThan(fed));
            (_, c, _, _) = Ring(2, "qin", (w, q, y) => y.Stores = 1); s = c.Open("qin", Skill.Normal);
            Assert.That(s.Armies[1].Units.Select(u => u.Spirit), Is.All.EqualTo(20)); Assert.That(Odds.Chance(c), Is.GreaterThan(fed));
            (_, c, _, _) = Ring(3, "qin", (w, q, y) => y.Stores = 2); Assert.That(c.Sides[1].Low, Is.EqualTo(10), "六季的糧剩兩季");
        }

        [Test]
        public void Twenty_points_of_spirit_weigh_what_the_field_measured()
        {
            Side One(double low) => new Side { Guard = 32, Low = low, Troops = Enumerable.Range(1, 8).Select(i => new Troop { Id = i, Type = "ji", N = 80 }).ToList() };
            Assert.That(Odds.Chance(One(20), One(0)), Is.EqualTo(.33).Within(.02));
        }

        [Test]
        public void Taking_a_town_by_hand_takes_it_on_the_map()
        {
            (World w, Clash c, Host q, Town y) = Ring(1, "qin", (x, a, t) => t.Watch.RemoveRange(1, t.Watch.Count - 1));
            Battle b = End(Fight(c, "qin")); Assert.That(b.Won, Is.True);
            w.Settle(c, c.Read(b, "qin")); Assert.That((y.Realm, q.Siege, w.Next()), Is.EqualTo(("qin", -1, (Clash)null)));
        }

        [Test]
        public void Holding_the_walls_by_hand_sends_them_home()
        {
            (World w, Clash c, Host q, Town y) = Ring(3, "han", (x, a, t) => a.Troops.RemoveRange(2, a.Troops.Count - 2));
            Battle b = End(Fight(c, "han")); Assert.That(b.Won, Is.True);
            w.Settle(c, c.Read(b, "han")); Assert.That((y.Realm, w.Besieged(y)), Is.EqualTo(("han", false))); Assert.That(w.Find(q.Id)?.Siege ?? -1, Is.EqualTo(-1));
        }

        [Test]
        public void Running_out_of_time_or_calling_it_off_lifts_the_siege([Values] bool call)
        {
            (World w, Clash c, Host q, Town y) = Ring(3); Battle b = new Battle(c.Open("qin", Skill.Normal), new Random(3).NextDouble);
            if (call) b.Retreat(0); else { b.T = Storm.Limit; b.Step(); }
            Assert.That(b.Won, Is.False); Outcome o = c.Read(b, "qin"); Assert.That(o.Fled, Is.EqualTo(call)); int men = q.Troops.Sum(t => t.N);
            w.Settle(c, o); Assert.That((y.Realm, w.Besieged(y), q.Siege), Is.EqualTo(("han", false, -1))); Assert.That(q.Troops.Sum(t => t.N), Is.EqualTo(men));
        }

        [Test]
        public void A_waiting_storm_is_still_there_after_loading()
        {
            (World w, Clash c, _, _) = Ring(2); World back = SaveFile.Read(SaveFile.Write(w), out string why); Assert.That(why, Is.Null); Clash d = back.Next();
            Assert.That((d.Kind, d.Level, d.FieldFor("qin")), Is.EqualTo((ClashKind.Storm, 2, c.FieldFor("qin"))));
        }

        [Test]
        public void The_last_man_can_still_hold_a_wall()
        {
            (World w, Clash c, _, Town y) = Ring(1, "han", (x, a, t) => { t.Watch.RemoveRange(1, t.Watch.Count - 1); t.Watch[0].N = 1; });
            Battle b = End(Fight(c, "han")); w.Settle(c, c.Read(b, "han")); Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, why);
        }
    }
}
