using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    public class WorldTests
    {
        internal static World Open(string player = "qin") => World.Open(player, 7);
        internal static Town At(World w, string name) => w.Towns[Atlas.Of(name).Id];
        internal static Host First(World w, string realm) => w.Hosts.First(h => h.Realm == realm);
        internal static Realm Of(World w, string realm) => w.Realms.First(r => r.Id == realm);
        internal static void Peaceful(World w, int seasons) { for (int i = 0; i < seasons; i++) w.EndSeason(); }

        [Test]
        public void Seasons_are_dated_from_350_BC()
        {
            World w = Open();
            Assert.That(w.Date, Is.EqualTo("前 350 年 春"));
            w.Season = 4; Assert.That(w.Date, Is.EqualTo("前 349 年 春"));
            w.Season = 119; Assert.That(w.Date, Is.EqualTo("前 321 年 冬"));
        }

        [Test]
        public void Income_follows_the_towns_and_farms()
        {
            World w = Open();
            Assert.That(w.Income("qin"), Is.EqualTo(610));
            Assert.That(w.Income("yan"), Is.EqualTo(490));
            Assert.That(w.Income("song"), Is.EqualTo(60));
            At(w, "雍").Farm = 2;
            Assert.That(w.Income("qin"), Is.EqualTo(700));
        }

        [Test]
        public void Every_realm_opens_with_an_army_a_camp_and_a_garrison()
        {
            World w = Open();
            Assert.That(w.Realms.Count, Is.EqualTo(16));
            foreach (string id in States.Order)
            {
                Town capital = At(w, Atlas.Start350[id][0]);
                Assert.That(capital.Camp, Is.EqualTo(2), id);
                Assert.That(capital.Watch.Count, Is.EqualTo(4), id);
                Assert.That(Of(w, id).Gold, Is.EqualTo(1000), id);
                Assert.That(First(w, id).Troops.Sum(t => Army.CostOf(t.Type)), Is.InRange(850, 1000), id);
            }
            Assert.That(At(w, "雍").Watch.Count, Is.EqualTo(2));
            Assert.That(At(w, "睢陽").Watch.Count, Is.EqualTo(4), "小國都城也有四隊守軍");
            Assert.That(At(w, "南鄭").Watch.Count, Is.EqualTo(2));
            foreach (Realm r in w.Realms.Where(r => r.Minor)) Assert.That(First(w, r.Id).Troops.Sum(t => Army.CostOf(t.Type)), Is.InRange(500, 700), r.Id);
            int[] ids = w.Hosts.SelectMany(h => h.Troops).Concat(w.Towns.SelectMany(t => t.Watch)).Select(t => t.Id).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length));
        }

        [Test]
        public void Unpaid_troops_desert_and_gold_never_goes_below_zero()
        {
            World w = Open();
            Realm qin = Of(w, "qin"); Host h = First(w, "qin");
            foreach (string n in Atlas.Start350["qin"]) At(w, n).Taken = 0;
            while (w.Upkeep("qin") <= w.Income("qin")) h.Troops.Add(new Troop { Id = 9000 + h.Troops.Count, Type = "ji", N = 80 });
            h.Cell = Terrain.Shared.At(300, 200);      // 離開自己的地方，不會補員
            qin.Gold = 0;
            w.EndSeason();
            Assert.That(qin.Gold, Is.Zero);
            Assert.That(h.Troops.Where(t => t.Id >= 9000).Select(t => t.N), Is.All.EqualTo(72));
            Assert.That(qin.Broke);
            Assert.That(w.Hire(At(w, "咸陽").Place, "ji"), Is.Not.Null);
            Assert.That(w.Build(At(w, "咸陽").Place, World.Farm), Is.Not.Null);
        }

        [Test]
        public void Troops_refill_by_a_fifth_at_home_and_pay_for_it()
        {
            World w = Open();
            Host h = First(w, "qin");
            h.Troops = new List<Troop> { new Troop { Id = 9000, Type = "ji", N = 40 } };
            int before = Of(w, "qin").Gold;
            int net = w.Income("qin") - w.Upkeep("qin");
            w.EndSeason();
            Assert.That(h.Troops[0].N, Is.EqualTo(56));
            Assert.That(Of(w, "qin").Gold, Is.EqualTo(before + net - 20));
        }

        [Test]
        public void Troops_refill_by_a_tenth_on_own_land_and_not_at_all_abroad()
        {
            World w = Open();
            Terrain t = Terrain.Shared;
            Host h = First(w, "qin");
            h.Troops = new List<Troop> { new Troop { Id = 9000, Type = "ji", N = 40 } };
            Place home = Atlas.Of("咸陽");
            h.Cell = t.At(home.X - 40, home.Z);
            w.EndSeason();
            Assert.That(h.Troops[0].N, Is.EqualTo(48));
            h.Cell = System.Array.IndexOf(t.Region, -1);
            w.EndSeason();
            Assert.That(h.Troops[0].N, Is.EqualTo(48));
        }

        [Test]
        public void A_taken_town_pays_half_for_four_seasons()
        {
            World w = Open();
            At(w, "雍").Taken = w.Season;
            var paid = new List<int>();
            for (int i = 0; i < 5; i++) { paid.Add(w.Income("qin")); w.EndSeason(); }
            Assert.That(paid, Is.EqualTo(new[] { 550, 550, 550, 550, 610 }));
        }

        [Test]
        public void Dice_repeat_from_a_saved_state()
        {
            var d = new Core.Campaign.Dice(5);
            for (int i = 0; i < 10; i++) d.Next();
            ulong state = d.State;
            double[] a = Enumerable.Range(0, 5).Select(_ => d.Next()).ToArray();
            var e = new Core.Campaign.Dice(0) { State = state };
            Assert.That(Enumerable.Range(0, 5).Select(_ => e.Next()), Is.EqualTo(a));
            var many = Enumerable.Range(0, 4000).Select(_ => d.Next()).ToArray();
            Assert.That(many.Min(), Is.GreaterThanOrEqualTo(0)); Assert.That(many.Max(), Is.LessThan(1)); Assert.That(many.Average(), Is.EqualTo(.5).Within(.03));
        }
    }
}
