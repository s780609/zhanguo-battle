using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    public class MarchingTests
    {
        private static readonly Terrain T = Terrain.Shared;
        private static readonly Func<int, Entry> Open = _ => Entry.Free;
        private static int Cell(string name) { Place p = Atlas.Of(name); return T.At(p.X, p.Z); }

        [Test]
        public void Reach_stays_within_the_points_and_off_impassable_ground()
        {
            Dictionary<int, double> r = Marching.Reach(T, Cell("洛陽"), Marching.Season, Open);
            Assert.That(r.Count, Is.GreaterThan(40));
            Assert.That(r.Values.Max(), Is.LessThanOrEqualTo(Marching.Season));
            Assert.That(r.Keys.All(c => !double.IsInfinity(T.Cost(c))));
        }

        [Test]
        public void A_stop_cell_can_be_entered_but_not_crossed()
        {
            int from = Cell("大梁"), wall = T.At(Atlas.Of("大梁").X + 30, 0) % T.W;      // 大梁東邊三格的那一整行
            Entry Rule(int c) => c % T.W == wall ? Entry.Stop : Entry.Free;
            Dictionary<int, double> r = Marching.Reach(T, from, Marching.Season, Rule);
            Assert.That(r.Keys.Any(c => c % T.W == wall));
            Assert.That(r.Keys.All(c => c % T.W <= wall));
            Dictionary<int, double> shut = Marching.Reach(T, from, Marching.Season, c => c % T.W == wall ? Entry.Shut : Entry.Free);
            Assert.That(shut.Keys.All(c => c % T.W < wall));
        }

        [Test]
        public void A_path_costs_the_same_as_reach_says()
        {
            int a = Cell("邯鄲"), b = Cell("臨淄");
            double want = Marching.Reach(T, a, 1e9, Open)[b];
            List<int> path = Marching.Path(T, a, b, Open);
            Assert.That(path[path.Count - 1], Is.EqualTo(b));
            Assert.That(Marching.Advance(T, a, path, 1e9, Open, out double left), Is.EqualTo(path.Count));
            Assert.That(1e9 - left, Is.EqualTo(want).Within(1e-6));
        }

        [Test]
        public void An_army_stops_when_it_enters_a_stop_cell()
        {
            int a = Cell("大梁");
            List<int> path = Marching.Path(T, a, Cell("睢陽"), Open);
            int stop = path[2];
            Assert.That(Marching.Advance(T, a, path, 1e9, c => c == stop ? Entry.Stop : Entry.Free, out double left), Is.EqualTo(3));
            Assert.That(left, Is.EqualTo(0));
            Assert.That(Marching.Advance(T, a, path, 1e9, c => c == stop ? Entry.Shut : Entry.Free, out _), Is.EqualTo(2));
        }

        [Test]
        public void No_way_through_gives_null() => Assert.That(Marching.Path(T, Cell("大梁"), Cell("臨淄"), _ => Entry.Shut), Is.Null);

        [TestCase("新鄭", "大梁", 1, 1)]
        [TestCase("大梁", "邯鄲", 3, 5)]
        [TestCase("咸陽", "大梁", 6, 9)]
        [TestCase("雍", "成都", 9, 13)]
        public void Marches_take_the_planned_number_of_seasons(string a, string b, int least, int most) =>
            Assert.That(Marching.Seasons(T, Cell(a), Marching.Path(T, Cell(a), Cell(b), Open)), Is.InRange(least, most));

        [Test]
        public void Finding_the_longest_way_is_quick()
        {
            Marching.Path(T, Cell("成都"), Cell("孤竹"), Open);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) Marching.Path(T, Cell("成都"), Cell("孤竹"), Open);
            Assert.That(clock.Elapsed.TotalMilliseconds / 10, Is.LessThan(50));
        }
    }
}
