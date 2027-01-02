using System;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>兩軍會師：附近的自己人和盟友趕來參戰。</summary>
    public class AidTests
    {
        private static readonly int Plain = Terrain.Shared.At(1000, 800);
        private static int Off(int cell, int east, int south) => cell + east + south * Terrain.Shared.W;

        private static Host Raise(World w, string realm, int cell, int troops = 5, string type = "ji")
        {
            var h = new Host { Id = w.NextId++, Realm = realm, Cell = cell, Guard = 32, Supply = 100, Points = 100 };
            for (int i = 0; i < troops; i++) h.Troops.Add(new Troop { Id = w.NextId++, Type = type, N = 80 });
            w.Hosts.Add(h); return h;
        }

        /// <summary>楚軍在北，秦軍在南，秦軍動手。其他軍隊都先拿掉。</summary>
        private static (World W, Host Q, Host C) Meet(string player = "qin")
        {
            World w = Open(player); w.Hosts.Clear(); w.Declare("qin", "chu"); w.EndSeason(); w.Hosts.Clear();
            return (w, Raise(w, "qin", Off(Plain, 0, 1)), Raise(w, "chu", Plain));
        }
        private static Clash Go(World w, Host a, Host b) { w.Pending.Clear(); w.Pending.Add(new Clash { Kind = ClashKind.Field, Host = a.Id, Foe = b.Id, Cell = b.Cell }); return w.Next(); }

        [Test]
        public void A_friend_nearby_comes_to_help()
        {
            (World w, Host q, Host c) = Meet(); Assert.That(Go(w, q, c).Sides.Select(s => s.Aid), Is.All.Null);
            Host two = Raise(w, "qin", Off(Plain, 2, 1)), foe = Raise(w, "chu", Off(Plain, 0, -2)); Clash k = Go(w, q, c);
            Assert.That((k.Sides[0].Aid.Host, k.Sides[1].Aid.Host), Is.EqualTo((two.Id, foe.Id))); Assert.That(k.Sides[0].Aid.Aid, Is.Null);
            Assert.That(k.Sides[0].Aid.Late, Is.InRange(90, 180));
        }

        [Test]
        public void Nobody_comes_from_a_besieged_town_from_too_far_or_starving()
        {
            (World w, Host q, Host c) = Meet(); Host two = Raise(w, "qin", Off(Plain, 4, 0)); Assert.That(Go(w, q, c).Sides[0].Aid, Is.Null, "40 公里太遠");
            two.Cell = Off(Plain, 3, 0); Assert.That(Go(w, q, c).Sides[0].Aid, Is.Not.Null); two.Supply = 0; Assert.That(Go(w, q, c).Sides[0].Aid, Is.Null);
            Town y = At(w, "宜陽"); int at = World.CellOf(y.Place); y.Realm = "qin"; two.Supply = 100; two.Cell = at; q.Cell = World.ZoneOf(at).First(x => x != at); c.Cell = World.ZoneOf(q.Cell).First(x => x != at && x != q.Cell && World.ZoneOf(at).Contains(x));
            Assert.That(Go(w, q, c).Sides[0].Aid, Is.Not.Null, "城沒被圍，出得來"); c.Siege = y.Place; Assert.That(Go(w, q, c).Sides[0].Aid, Is.Null, "被圍在城裡");
        }

        [Test]
        public void Allies_come_only_when_they_are_at_war_too()
        {
            (World w, Host q, Host c) = Meet(); Host ally = Raise(w, "wei", Off(Plain, 2, 0)); Assert.That(Go(w, q, c).Sides[0].Aid, Is.Null);
            w.Sign("qin", "wei", Treaty.Ally); Assert.That(Go(w, q, c).Sides[0].Aid, Is.Null, "魏還沒和楚開戰");
            w.Declare("wei", "chu"); w.EndSeason(); q.Cell = Off(Plain, 0, 1); c.Cell = Plain; ally.Cell = Off(Plain, 2, 0); foreach (Host h in new[] { q, c, ally }) h.Supply = 100;
            w.Hosts.RemoveAll(h => h != q && h != c && h != ally); Assert.That(Go(w, q, c).Sides[0].Aid?.Host, Is.EqualTo(ally.Id));
        }

        [Test]
        public void Two_helpers_who_are_friends_do_not_fight_each_other()
        {
            (World w, Host q, Host c) = Meet(); w.Sign("qin", "wei", Treaty.Ally); w.Sign("chu", "qi", Treaty.Ally); w.Sign("wei", "qi", Treaty.Ally); w.Declare("wei", "chu"); w.Declare("qi", "qin"); w.EndSeason(); w.Hosts.Clear();
            q = Raise(w, "qin", Off(Plain, 0, 1)); c = Raise(w, "chu", Plain); Host wei = Raise(w, "wei", Off(Plain, 2, 0)); Raise(w, "qi", Off(Plain, -2, 0)); Assume.That(w.Hostile("wei", "chu") && w.Hostile("qi", "qin") && !w.Hostile("wei", "qi"));
            Clash k = Go(w, q, c); Assert.That((k.Sides[0].Aid?.Host, k.Sides[1].Aid), Is.EqualTo(((int?)wei.Id, (Side)null)));
        }

        [Test]
        public void A_friend_shut_up_in_an_allied_town_cannot_come_out()
        {
            (World w, Host q, Host c) = Meet("wei"); Town y = At(w, "宜陽"); int at = World.CellOf(y.Place); w.Sign("qin", "han", Treaty.Ally); w.Declare("han", "chu"); w.EndSeason(); w.Hosts.Clear();
            q = Raise(w, "qin", at); int near = World.ZoneOf(at).First(x => x != at); c = Raise(w, "chu", near); Host k = Raise(w, "han", World.ZoneOf(near).First(x => x != at && x != near)); Assert.That((y.Realm, Go(w, k, c).Sides[0].Aid?.Host), Is.EqualTo(("han", (int?)q.Id)));
            c.Siege = y.Place; Assert.That(Go(w, k, c).Sides[0].Aid, Is.Null);
        }

        [Test]
        public void A_starving_town_does_not_give_up_while_help_is_near([Values] bool help)
        {
            (World w, Host q, Host c) = Meet("wei"); Town y = At(w, "宛"); int at = World.CellOf(y.Place); w.Hosts.Clear(); q = Raise(w, "qin", World.ZoneOf(at).First(x => x != at), 8); q.Siege = y.Place; y.Stores = 1; y.Watch.RemoveRange(1, y.Watch.Count - 1);
            if (help) Raise(w, "chu", Off(q.Cell, 2, 0), 8); while (w.Season % 4 == 3) w.Season++; w.Pending.Clear();
            w.Sieges(); Assert.That((y.Realm, w.Pending.Count), Is.EqualTo(help ? ("chu", 1) : ("qin", 0)));
        }

        [Test]
        public void The_players_army_does_not_fight_other_peoples_battles()
        {
            (World w, Host q, Host c) = Meet("wei"); w.Sign("qin", "wei", Treaty.Ally); w.Declare("wei", "chu"); w.EndSeason(); w.Hosts.Clear();
            q = Raise(w, "qin", Off(Plain, 0, 1)); c = Raise(w, "chu", Plain); Raise(w, "wei", Off(Plain, 2, 0)); Assert.That(Go(w, q, c).Sides[0].Aid, Is.Null);
        }

        [Test]
        public void Only_the_strongest_one_comes()
        {
            (World w, Host q, Host c) = Meet(); Raise(w, "qin", Off(Plain, 1, 1), 2); Host big = Raise(w, "qin", Off(Plain, 2, 1), 6); Raise(w, "qin", Off(Plain, 1, 2), 6);
            Assert.That(Go(w, q, c).Sides[0].Aid.Host, Is.EqualTo(big.Id), "一樣大挑編號小的");
        }

        [TestCase(0, 2, Approach.Same)] [TestCase(-2, 0, Approach.Left)] [TestCase(2, 0, Approach.Right)] [TestCase(0, -2, Approach.Behind)]
        public void They_come_from_where_they_stand(int east, int south, Approach from)
        {
            (World w, Host q, Host c) = Meet(); Raise(w, "qin", Off(Plain, east, south)); Assert.That(Go(w, q, c).Sides[0].Aid.From, Is.EqualTo(from), "秦軍在南，面向北");
            (w, q, c) = Meet(); Raise(w, "chu", Off(Plain, 0, 1 + south) + east); Approach back = from == Approach.Same ? Approach.Behind : from == Approach.Behind ? Approach.Same : from == Approach.Left ? Approach.Right : Approach.Left;
            Assert.That(Go(w, q, c).Sides[1].Aid.From, Is.EqualTo(back), "楚軍面向南，左右相反");
        }

        [Test]
        public void The_nearer_the_sooner()
        {
            (World w, Host q, Host c) = Meet(); Host two = Raise(w, "qin", Off(Plain, 1, 0)); double near = Go(w, q, c).Sides[0].Aid.Late; two.Cell = Off(Plain, 3, 0); Assert.That(Go(w, q, c).Sides[0].Aid.Late, Is.GreaterThan(near));
        }

        [Test]
        public void The_friend_arrives_on_the_field([Values("qin", "chu")] string player)
        {
            (World w, Host q, Host c) = Meet(player); Host two = Raise(w, "qin", Off(Plain, -2, 0), 3); Clash k = Go(w, q, c); Scenario s = k.Open(player, Skill.Normal);
            var b = new Battle(s, new Random(3).NextDouble); int side = player == "qin" ? 0 : 1;
            Assert.That(b.Coming.Select(r => (r.Side, r.At, r.From, r.Units.Count)), Is.EqualTo(new[] { (side, k.Sides[0].Aid.Late, Approach.Left, 4) }));
            Assert.That(b.Coming[0].Units.Where(u => u.General == null).Select(u => u.Id), Is.EquivalentTo(two.Troops.Select(t => t.Id)));
        }

        private static Outcome Fight(Clash k, string player, int seed = 3)
        {
            var b = new Battle(k.Open(player, Skill.Normal), new Random(seed).NextDouble); for (int s = 0; s < 2; s++) b.Appoint(s, b.General(s, Skill.Normal));
            while (b.Won == null) { b.Step(); b.Events.Clear(); }
            return k.Read(b, player);
        }

        [Test]
        public void Everyone_takes_their_losses_home([Values("qin", "chu")] string player)
        {
            (World w, Host q, Host c) = Meet(player); q.Troops.RemoveRange(3, 2); Host two = Raise(w, "qin", Off(Plain, -2, 0), 4); Clash k = Go(w, q, c); Outcome o = Fight(k, player);
            Assert.That(o.Left[0].Length, Is.EqualTo(3)); Assert.That(o.Left[2].Length, Is.EqualTo(4)); Assert.That(o.Left[3], Is.Null); Assert.That(o.Left[1].Sum(), Is.LessThan(400)); Assert.That(o.Left[2].Sum(), Is.LessThan(320), "援軍也打了");
            w.Settle(k, o); Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, why);
            if (o.Won) Assert.That(w.Find(two.Id).Troops.Sum(t => t.N), Is.InRange(o.Left[2].Sum(), 320)); 
        }

        private static Outcome Lose(Clash k, bool fled = false) => new Outcome { Won = false, Fled = fled, Left = Enumerable.Range(0, 4).Select(i => k.Army(i)?.Troops.Select(t => t.N / 2).ToArray()).ToArray(), Guard = new[] { 16, 16, 16, 16 } };

        [Test]
        public void When_they_lose_both_go_home()
        {
            (World w, Host q, Host c) = Meet(); Host two = Raise(w, "qin", Off(Plain, -2, 0)); Clash k = Go(w, q, c); w.Settle(k, Lose(k));
            foreach (Host h in new[] { q, two }) { Assert.That(w.TownAt(h)?.Realm, Is.EqualTo("qin")); Assert.That(h.Troops.Sum(t => t.N), Is.EqualTo(220)); }
            (w, q, c) = Meet(); two = Raise(w, "qin", Off(Plain, -2, 0)); int was = two.Cell; k = Go(w, q, c); w.Settle(k, Lose(k, true));
            Assert.That((two.Cell != was, w.TownAt(two), two.Troops.Sum(t => t.N)), Is.EqualTo((true, (Town)null, 200)), "收兵只退半季的路");
        }

        [Test]
        public void A_friend_with_no_way_home_stays_instead_of_vanishing([Values] bool fled)
        {
            (World w, Host q, Host c) = Meet(); Host two = Raise(w, "qin", Off(Plain, -2, 0)), ring = Raise(w, "chu", Off(Plain, 0, -9)); foreach (Town t in w.Towns.Where(t => t.Realm == "qin").ToArray()) if (t.Name != "咸陽") t.Realm = "wei"; ring.Siege = At(w, "咸陽").Place;
            int was = two.Cell; Clash k = Go(w, q, c); w.Settle(k, Lose(k, fled)); Assert.That(w.Find(q.Id), Is.Null, "主力被打散，又沒有退路"); Assert.That((w.Find(two.Id)?.Cell, two.Troops.Sum(t => t.N)), Is.EqualTo(((int?)was, fled ? 200 : 220)));
        }

        [Test]
        public void A_dead_friend_is_buried_and_a_living_one_earns_half()
        {
            (World w, Host q, Host c) = Meet(); Host two = Raise(w, "qin", Off(Plain, -2, 0)); Hero[] men = w.HeroesOf("qin").Where(h => w.TownOf(h) == null).Take(2).ToArray(); q.Hero = men[0]; two.Hero = men[1]; int[] had = men.Select(h => h.Merit).ToArray();
            Clash k = Go(w, q, c); Outcome o = Lose(k); o.Won = true; w.Settle(k, o); Assert.That(men[1].Merit - had[1], Is.EqualTo((men[0].Merit - had[0]) / 2).And.GreaterThan(0));
            q.Cell = Off(Plain, 0, 1); two.Cell = Off(Plain, -2, 0); c = w.Find(c.Id) ?? Raise(w, "chu", Plain); c.Cell = Plain; k = Go(w, q, c); o = Lose(k); o.Won = true; o.LeadAlive[2] = false; w.Settle(k, o);
            Assert.That((w.Who(men[1].Name), two.Hero), Is.EqualTo(((Hero)null, (Hero)null))); Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, why);
        }

        [Test]
        public void The_same_army_can_help_twice()
        {
            (World w, Host q, Host c) = Meet(); Host two = Raise(w, "qin", Off(Plain, -2, 0)); two.Cell = Off(Plain, -1, 0);
            Clash k = Go(w, q, c); Outcome o = Lose(k); o.Won = true; w.Settle(k, o); int left = two.Troops.Sum(t => t.N);
            Assert.That(left, Is.LessThan(400)); k = Go(w, q, Raise(w, "chu", Off(Plain, 1, 1), 3)); Assert.That(k.Sides[0].Aid.Troops.Sum(t => t.N), Is.EqualTo(left), "用當時剩下的兵");
        }

        [Test]
        public void The_town_still_falls_when_help_outside_is_beaten()
        {
            (World w, Host q, Host c) = Meet(); Town y = At(w, "宛"); int at = World.CellOf(y.Place); Assert.That(y.Realm, Is.EqualTo("chu")); q.Cell = World.ZoneOf(at).First(x => x != at); q.Siege = y.Place; c.Cell = Off(q.Cell, 2, 0);
            w.Pending.Clear(); w.Pending.Add(new Clash { Kind = ClashKind.Storm, Host = q.Id, Town = y.Place, Cell = at }); Clash k = w.Next(); Assert.That(k.Sides[1].Aid?.Host, Is.EqualTo(c.Id));
            Outcome o = Lose(k); o.Won = true; w.Settle(k, o); Assert.That((y.Realm, w.TownAt(c)?.Realm), Is.EqualTo(("qin", "chu")));
        }

        [Test]
        public void Help_makes_winning_likelier_and_everyone_bleeds()
        {
            (World w, Host q, Host c) = Meet(); double alone = Odds.Chance(Go(w, q, c)); Host two = Raise(w, "qin", Off(Plain, -2, 0), 3); Clash k = Go(w, q, c); double both = Odds.Chance(k); Raise(w, "chu", Off(Plain, 2, 0), 3); double even = Odds.Chance(Go(w, q, c));
            Assert.That(both, Is.GreaterThan(alone + .2)); Assert.That(even, Is.EqualTo(alone).Within(.01));
            for (int i = 0; i < 200; i++) { Outcome o = Odds.Roll(k, w.Luck); Assert.That(o.Left[2].Length, Is.EqualTo(3)); Assert.That(o.Left[3], Is.Null); for (int j = 0; j < 3; j++) Assert.That(o.Left[2][j], Is.InRange(0, 80)); }
        }
    }
}
