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
        private static readonly Yield[] Kinds = { Yield.Grain, Yield.Iron, Yield.Salt, Yield.Horse, Yield.Wood };

        private static double Wide(MeshData m) => m.P.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z)));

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
        public void Resource_models_are_light_and_grow_with_the_level([ValueSource(nameof(Kinds))] Yield kind)
        {
            int had = 0;
            for (int level = 0; level <= 2; level++)
            {
                MeshData m = RealmProps.Site(kind, level, 1, 5);
                int faces = m.P.Count / 3;
                Assert.That(faces, Is.InRange(had + 1, 3000), $"{level} 級的面數");
                Assert.That(Wide(m), Is.LessThanOrEqualTo(RealmProps.SiteWide), $"{level} 級太大");
                Assert.That(m.P.Max(p => p.Y), Is.InRange(.05, 2.5), $"{level} 級的高度");
                Assert.That(m.P.Min(p => p.Y), Is.InRange(-1.5, 0), $"{level} 級的底");
                Assert.That(m.C.Count, Is.EqualTo(m.P.Count));
                had = faces;
            }
        }

        [Test]
        public void Fields_change_with_the_season_and_the_other_resources_do_not([ValueSource(nameof(Kinds))] Yield kind)
        {
            string Look(int season) => string.Join(" ", RealmProps.Site(kind, 2, season, 5).C.Select(c => $"{c.R:F3},{c.G:F3},{c.B:F3}"));
            Assert.That(Enumerable.Range(0, 4).Select(Look).Distinct().Count(), Is.EqualTo(kind == Yield.Grain ? 4 : 1));
        }

        /// <summary>模型的 +z 朝北，規則的 z 向南。地面高低不平時每一點跟著地面走，才不會一邊懸空、一邊埋進土裡。</summary>
        [Test]
        public void A_model_follows_the_ground_under_it()
        {
            foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites)
            {
                MeshData m = RealmProps.Site(s.Value.Kind, 2, 1, s.Key), on = RealmProps.Drape(m, L, s.Value.X, s.Value.Z);
                double foot = L.Stand(s.Value.X, s.Value.Z);
                Assert.That(on.P.Count, Is.EqualTo(m.P.Count));
                for (int i = 0; i < m.P.Count; i++)
                {
                    double above = foot + on.P[i].Y - L.Stand(s.Value.X + m.P[i].X, s.Value.Z - m.P[i].Z);
                    Assert.That(above, Is.EqualTo(m.P[i].Y).Within(1e-6), Atlas.Places[s.Key].Name);
                }
            }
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
        public void A_bigger_town_spills_over_its_walls([Values] bool capital)
        {
            int had = 0;
            for (int size = 0; size <= 2; size++)
            {
                MeshData m = RealmProps.Town(capital, 1, 3, size, (x, z) => true);
                Assert.That(m.P.Count, Is.GreaterThan(had), $"第 {size} 級");
                Assert.That(m.P.Count / 3, Is.LessThan(12000));
                Assert.That(Wide(m), Is.LessThanOrEqualTo(RealmProps.TownWide(capital)));
                had = m.P.Count;
            }
            Assert.That(RealmProps.Town(capital, 1, 3, 2, (x, z) => false).P.Count, Is.EqualTo(RealmProps.Town(capital, 1, 3, 0, (x, z) => true).P.Count), "城外不能蓋的地方就不蓋");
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
