using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>大地圖上看得到的治理：資源地、城外的屋舍、四季。</summary>
    public class RealmArtTests
    {
        private static RealmLand L => RealmLandTests.L;

        [Test]
        public void Every_resource_lies_on_dry_even_ground()
        {
            Assert.Multiple(() =>
            {
                foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites)
                {
                    double[] around = (from r in new[] { 0, 1.5, RealmProps.SiteWide } from k in Enumerable.Range(0, 12) select L.Height(s.Value.X + r * Math.Cos(k * Math.PI / 6), s.Value.Z + r * Math.Sin(k * Math.PI / 6))).ToArray();
                    string name = Atlas.Places[s.Key].Name + "的" + Works.Sites[s.Value.Kind].Name;
                    Assert.That(around.Min(), Is.GreaterThan(.2), name + "泡在水裡");
                    Assert.That(around.Max() - around.Min(), Is.LessThan(2.5), name + "在陡坡上");
                }
            });
        }

        [Test]
        public void No_tree_grows_through_a_resource_or_a_house()
        {
            Assert.Multiple(() =>
            {
                void Clear(double x, double z, double r, string name)
                {
                    int n = L.Trees(x - r, z - r, r * 2, .62).Count(t => Math.Max(Math.Abs(t.X - x), Math.Abs(t.Z - z)) < r);
                    Assert.That(n, Is.EqualTo(0), name);
                }
                foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites) Clear(s.Value.X, s.Value.Z, RealmProps.SiteWide, Atlas.Places[s.Key].Name + "的資源地");
                foreach (Place p in Atlas.Places.Where(p => p.Town)) Clear(p.X, p.Z, RealmProps.TownWide(p.Kind == PlaceKind.Capital), p.Name);
            });
        }

        [Test]
        public void Town_size_follows_its_people()
        {
            World w = World.Open("", 5);
            Assert.That(w.Towns.Select(RealmProps.SizeOf), Is.All.EqualTo(1), "開局城門外都有街");
            Town city = w.Towns.First(t => !World.Capital(t)), seat = w.Towns.First(World.Capital);
            city.People = 1799; seat.People = 3749;
            Assert.That((RealmProps.SizeOf(city), RealmProps.SizeOf(seat)), Is.EqualTo((0, 0)), "人少了");
            city.People = 2400; seat.People = 5000;
            Assert.That((RealmProps.SizeOf(city), RealmProps.SizeOf(seat)), Is.EqualTo((1, 1)));
            city.People = 2401; seat.People = 5001;
            Assert.That((RealmProps.SizeOf(city), RealmProps.SizeOf(seat)), Is.EqualTo((2, 2)), "有農田才住得了這麼多");
        }

        [Test]
        public void The_year_turns_slowly_and_always_adds_up_to_one()
        {
            var y = new RealmYear();
            y.Set(World.Autumn);
            Assert.That(y.Share, Is.EqualTo(new double[] { 0, 0, 1, 0 }));
            double before = 1;
            for (int i = 0; i < 40; i++)      // 四秒
            {
                y.Turn(3, .1);
                Assert.That(y.Share.Sum(), Is.EqualTo(1).Within(1e-9));
                Assert.That(before - y.Share[2], Is.InRange(-1e-9, .1), "一下子變太多");
                before = y.Share[2];
            }
            Assert.That(y.Share, Is.EqualTo(new double[] { 0, 0, 0, 1 }));
            // 還沒變完又換季，也要平順
            y.Turn(0, .3); y.Turn(1, .3);
            Assert.That(y.Share.Sum(), Is.EqualTo(1).Within(1e-9)); Assert.That(y.Share.Min(), Is.GreaterThanOrEqualTo(0));
        }
    }
}
