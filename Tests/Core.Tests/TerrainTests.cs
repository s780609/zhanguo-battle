using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    public class TerrainTests
    {
        private static readonly Terrain T = Terrain.Shared;
        private static int Cell(string name) { Place p = Atlas.Of(name); return T.At(p.X, p.Z); }

        [Test]
        public void Every_town_has_exactly_one_owner_at_the_start()
        {
            Assert.That(Atlas.Places.Count(p => p.Town), Is.EqualTo(40));
            Assert.That(Atlas.Places.Count(p => !p.Town), Is.EqualTo(9));
            string[] held = Atlas.Start350.Values.SelectMany(v => v).ToArray();
            Assert.That(held, Is.EquivalentTo(Atlas.Places.Where(p => p.Town).Select(p => p.Name)));
            foreach (string id in Core.States.Order) Assert.That(Atlas.Of(Atlas.Start350[id][0]).Kind, Is.EqualTo(PlaceKind.Capital), id);
        }

        [Test]
        public void Every_place_can_be_reached_from_Xianyang()
        {
            Dictionary<int, double> all = Marching.Reach(T, Cell("咸陽"), 1e9, _ => Entry.Free);
            foreach (Place p in Atlas.Places) Assert.That(all.ContainsKey(T.At(p.X, p.Z)), p.Name);
        }

        [Test]
        public void Peaks_rivers_and_sea_cannot_be_walked()
        {
            foreach (Land l in new[] { Land.Peak, Land.River, Land.Sea })
            {
                int c = Array.IndexOf(T.Lands, l);
                Assert.That(c, Is.GreaterThanOrEqualTo(0), l.ToString());
                Assert.That(double.IsInfinity(T.Cost(c)), l.ToString());
            }
        }

        /// <summary>關口要真的擋得住：堵住以後不能從旁邊溜過去，要繞很遠。</summary>
        [TestCase("函谷", "咸陽", "宜陽", 1.5)]
        [TestCase("井陘", "晉陽", "靈壽", 1.5)]
        [TestCase("石牛道", "南鄭", "成都", 1.5)]
        [TestCase("武關", "商", "宛", 1.3)]
        public void Holding_a_pass_forces_a_long_way_round(string pass, string from, string to, double least)
        {
            Place p = Atlas.Of(pass);
            Entry Held(int c) { (double x, double z) = T.Center(c); return Core.M.Hyp(x - p.X, z - p.Z) <= Marching.Zone ? Entry.Shut : Entry.Free; }
            double open = Marching.Reach(T, Cell(from), 1e9, _ => Entry.Free)[Cell(to)];
            double held = Marching.Reach(T, Cell(from), 1e9, Held).TryGetValue(Cell(to), out double d) ? d : double.PositiveInfinity;
            Assert.That(held / open, Is.GreaterThan(least));
        }

        [Test]
        public void Each_town_rules_the_ground_it_stands_on()
        {
            foreach (Place p in Atlas.Places.Where(p => p.Town)) Assert.That(T.Region[T.At(p.X, p.Z)], Is.EqualTo(p.Id), p.Name);
        }

        /// <summary>樹林比同樣的空地難走，但走得過去；路從林裡穿過時不受影響。</summary>
        [Test]
        public void Woods_slow_a_march_but_do_not_stop_it()
        {
            double Cost(Land l, bool wood) => T.Cost(Enumerable.Range(0, T.Lands.Length).First(c => T.Lands[c] == l && T.Wood[c] == wood));
            Assert.That(Cost(Land.Plain, true), Is.EqualTo(2).Within(1e-9));
            Assert.That(Cost(Land.Hill, true), Is.EqualTo(1 / .3).Within(1e-9));
            Assert.That(Cost(Land.Plain, false), Is.EqualTo(1 / .7).Within(1e-9));
            Assert.That(Cost(Land.Road, true), Is.EqualTo(1));
        }

        [Test]
        public void Woods_cover_a_fair_part_of_the_land_and_never_the_water_or_the_towns()
        {
            int[] land = Enumerable.Range(0, T.Lands.Length).Where(c => T.Lands[c] != Land.Sea && T.Lands[c] != Land.River).ToArray();
            Assert.That(land.Count(c => T.Wood[c]) / (double)land.Length, Is.InRange(.12, .35));
            Assert.That(Enumerable.Range(0, T.Lands.Length).All(c => !T.Wood[c] || T.Lands[c] != Land.Sea && T.Lands[c] != Land.River));
            foreach (Place p in Atlas.Places) Assert.That(T.Wood[T.At(p.X, p.Z)], Is.False, p.Name);
        }
    }
}
