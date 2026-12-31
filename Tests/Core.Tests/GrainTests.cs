using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>糧：一年收一次、軍隊每季吃；多的賣掉，缺的去買；國庫每一筆都對得起來。</summary>
    public class GrainTests
    {
        private static World Open(string player = "qin") => Bare(player);
        private const int Autumn = 2;
        private static World At(int season) { World w = Open(); w.Season = season; return w; }

        [Test]
        public void Soldiers_eat_by_the_head_and_small_states_feed_themselves()
        {
            World w = Open(); Host h = First(w, "qin");
            h.Troops = new List<Troop> { new Troop { Id = 1, Type = "ji", N = 80 }, new Troop { Id = 2, Type = "che", N = 12 }, new Troop { Id = 3, Type = "qi", N = 20 } }; h.Guard = 32;
            Assert.That(w.EatOf("qin"), Is.EqualTo(8 + 8 + 4 + 3), "每種兵滿編都是 8 糧，親衛 3 糧");
            w.Of("qin").Gold = 5000; w.Hire(WorldTests.At(w, "雍").Place, "ji");
            Assert.That(w.EatOf("qin"), Is.EqualTo(31), "新兵也要吃");
            Assert.That(w.EatOf("song"), Is.Zero);
        }

        [Test]
        public void The_harvest_follows_the_people_the_fields_and_the_peace()
        {
            World w = Open(); Town y = WorldTests.At(w, "雍"), x = WorldTests.At(w, "咸陽");
            Assert.That((w.CropOf(x), w.CropOf(y)), Is.EqualTo((160, 76)));
            y.Farm = 2; Assert.That(w.CropOf(y), Is.EqualTo((int)(1920 / 25.0 * 1.5)));
            x.Level[World.Site] = 1; Assert.That(w.CropOf(x), Is.EqualTo(220)); x.Level[World.Site] = 2; Assert.That(w.CropOf(x), Is.EqualTo(280));
            x.Mood = 20; Assert.That(w.CropOf(x), Is.EqualTo(168), "盜賊搶走四成"); x.Mood = 60;
            x.Taken = w.Season; Assert.That(w.CropOf(x), Is.EqualTo(140));
            First(w, "wei").Siege = x.Place; Assert.That(w.CropOf(x), Is.Zero);
            Assert.That(w.CropOf(WorldTests.At(w, "睢陽")), Is.Zero, "小國自己吃掉了");
        }

        [Test]
        public void Grain_comes_in_only_in_autumn()
        {
            World w = Open(); Realm q = Of(w, "qin");
            Assert.That(q.Grain, Is.EqualTo(300)); Assert.That(w.Barn("qin"), Is.EqualTo(200 + 4 * 50));
            First(w, "qin").Troops.Clear(); WorldTests.At(w, "雍").Level[World.Granary] = 2;      // 裝得下，不賣
            for (int season = 0; season < 4; season++)
            {
                q.Grain = 100; First(w, "qin").Guard = 0;
                int crop = Atlas.Start350["qin"].Sum(n => w.CropOf(WorldTests.At(w, n)));
                w.EndSeason();
                Assert.That(q.Grain, Is.EqualTo(season == Autumn ? 100 + crop : 100), $"第 {season} 季");
            }
        }

        [Test]
        public void What_does_not_fit_the_barns_is_sold_and_granaries_make_room()
        {
            World w = At(Autumn); Realm q = Of(w, "qin"); First(w, "qin").Troops.Clear(); First(w, "qin").Guard = 0;
            q.Grain = 390; int crop = Atlas.Start350["qin"].Sum(n => w.CropOf(WorldTests.At(w, n))), gold = q.Gold + w.Income("qin");
            w.EndSeason();
            Assert.That(q.Grain, Is.EqualTo(400)); Assert.That(q.Gold, Is.EqualTo(gold + (390 + crop - 400) / 2));
            WorldTests.At(w, "雍").Level[World.Granary] = 2; WorldTests.At(w, "商").Level[World.Granary] = 1;
            Assert.That(w.Barn("qin"), Is.EqualTo(400 + 450));
        }

        [Test]
        public void Missing_grain_is_bought_at_two_gold_each()
        {
            World w = Open(); Realm q = Of(w, "qin"); q.Grain = 10; q.Gold = 1000;
            int eat = w.EatOf("qin"), before = q.Gold + w.Income("qin") - w.Upkeep("qin");
            First(w, "qin").Cell = Array.IndexOf(Terrain.Shared.Region, -1);      // 不補員，帳才單純
            w.EndSeason();
            Assert.That(q.Grain, Is.Zero); Assert.That(q.Gold, Is.EqualTo(before - (eat - 10) * 2)); Assert.That(q.Hungry, Is.False);
            Assert.That(First(w, "qin").Troops.All(t => t.N == t.Full));
        }

        [Test]
        public void Hunger_and_missing_pay_together_cost_one_desertion()
        {
            foreach ((int gold, int grain, bool broke, bool hungry) in new[] { (0, 390, true, false), (0, 0, true, true), (30, 0, false, true) })
            {
                World w = Open(); Realm q = Of(w, "qin"); Host h = First(w, "qin");
                h.Cell = Array.IndexOf(Terrain.Shared.Region, -1);
                h.Troops = Enumerable.Range(0, 10).Select(i => new Troop { Id = 9000 + i, Type = "ji", N = 80 }).ToList();
                if (broke) foreach (string n in Atlas.Start350["qin"]) WorldTests.At(w, n).Taken = 0;
                if (broke) while (w.Upkeep("qin") <= w.Income("qin")) h.Troops.Add(new Troop { Id = 9100 + h.Troops.Count, Type = "dao", N = 80 });
                q.Gold = broke ? gold : gold - w.Income("qin") + w.Upkeep("qin"); q.Grain = grain;
                w.EndSeason();
                Assert.That((q.Broke, q.Hungry), Is.EqualTo((broke, hungry)));
                Assert.That(h.Troops.Select(t => t.N), Is.All.EqualTo(72), $"{gold} 金 {grain} 糧：逃一成，不能逃兩次");
                Assert.That(q.Gold, Is.InRange(0, 1)); Assert.That(q.Grain, Is.GreaterThanOrEqualTo(0));
            }
        }

        [Test]
        public void A_town_under_siege_in_autumn_eats_its_own_harvest_and_holds_a_season_longer()
        {
            foreach (int season in new[] { 1, Autumn })
            {
                World w = At(season); Town y = WorldTests.At(w, "宜陽");
                w.Pacts.Add(new Pact { A = "qin", B = "han", War = 0 }); First(w, "qin").Siege = y.Place;
                int had = y.Stores, grain = Of(w, "han").Grain;
                w.EndSeason();
                Assert.That(y.Stores, Is.EqualTo(season == Autumn ? had : had - 1));
            }
        }

        [Test]
        public void The_ledger_adds_up_to_what_really_happens()
        {
            var cases = new (string Name, int Season, Action<World, Realm> Set)[]
            {
                ("平常", 0, (w, r) => { }), ("秋收", Autumn, (w, r) => { }), ("賣糧", Autumn, (w, r) => r.Grain = 700), ("買糧", 1, (w, r) => r.Grain = 3), ("買不起糧", 1, (w, r) => { r.Grain = 0; r.Gold = 5 + w.Upkeep("wei") - w.Income("wei"); }),
                ("欠餉", 1, (w, r) => { r.Gold = 0; foreach (string n in Atlas.Start350["wei"]) WorldTests.At(w, n).Taken = 0; r.Tax = 0; }), ("欠餉又缺糧", 3, (w, r) => { r.Gold = 0; r.Grain = 0; foreach (string n in Atlas.Start350["wei"]) WorldTests.At(w, n).Taken = 1; r.Tax = 0; }),
                ("重稅、市、鹽", 0, (w, r) => { r.Tax = 2; Town a = WorldTests.At(w, "安邑"); a.Level[World.Market] = 2; a.Level[World.Site] = 2; }),
            };
            foreach ((string name, int season, Action<World, Realm> set) in cases)
            {
                World w = At(season); Realm r = Of(w, "wei");
                foreach (Host h in w.HostsOf("wei")) h.Cell = Array.IndexOf(Terrain.Shared.Region, -1);      // 補員另外算
                set(w, r);
                List<(string What, int Gold, int Grain)> book = w.Ledger("wei");
                int gold = r.Gold, grain = r.Grain;
                w.EndSeason();
                Assert.That(r.Gold - gold, Is.EqualTo(book.Sum(e => e.Gold)), name + "的金"); Assert.That(r.Grain - grain, Is.EqualTo(book.Sum(e => e.Grain)), name + "的糧");
                Assert.That(book.Select(e => e.What).Distinct().Count(), Is.EqualTo(book.Count), name);
                Assert.That(book.All(e => e.Gold != 0 || e.Grain != 0), name);
            }
        }

        [Test]
        public void The_treasury_page_can_ask_what_other_taxes_would_bring()
        {
            World w = Open();
            int now = w.Income("qin");
            int[] would = { w.IncomeAt("qin", 0), w.IncomeAt("qin", 1), w.IncomeAt("qin", 2) };
            Assert.That(would[1], Is.EqualTo(now)); Assert.That(would, Is.Ordered.Ascending); Assert.That(would, Is.Unique);
            Assert.That(Of(w, "qin").Tax, Is.EqualTo(1), "只是問問看");
            w.SetTax("qin", 2);
            Assert.That(w.Income("qin"), Is.EqualTo(would[2])); Assert.That(w.IncomeAt("qin", 1), Is.EqualTo(now));
        }

        [TestCase(0, 2)] [TestCase(1, 1)] [TestCase(2, 0)] [TestCase(3, 3)]
        public void Grain_has_to_last_until_the_next_harvest(int season, int meals)
        {
            World w = Open(); Realm q = Of(w, "qin");
            w.Season = season;
            int eat = w.EatOf("qin");
            q.Grain = eat * meals; Assert.That(w.Lacks("qin"), Is.Zero);
            q.Grain = 0; Assert.That(w.Lacks("qin"), Is.EqualTo(eat * meals));
            if (meals > 0) { q.Grain = eat * meals - 5; Assert.That(w.Lacks("qin"), Is.EqualTo(5)); }
        }

        [Test]
        public void The_player_is_told_what_the_harvest_brought()
        {
            World w = World.Open("qin", 5);
            int crop = w.TownsOf("qin").Sum(w.CropOf);
            for (int i = 0; i < 2; i++) w.EndSeason();
            Assert.That(w.News.Any(n => n.Text.Contains("秋收")), Is.False);
            crop = w.TownsOf("qin").Sum(w.CropOf);
            w.EndSeason();
            Assert.That(w.News.Where(n => n.Text.Contains("秋收")).Select(n => n.Text), Is.EqualTo(new[] { $"秋收入倉 {crop} 糧" }));
        }

        /// <summary>上方「金」「糧」旁邊寫的增減，要和真的結算一樣，買糧賣糧都算在內。</summary>
        [Test]
        public void The_change_shown_beside_the_treasury_is_what_the_season_does()
        {
            bool bought = false, sold = false, broke = false, starved = false;
            foreach (int gold in new[] { 0, 90, 700, 5000 })
                foreach (int grain in new[] { 0, 100, 5000 })
                    foreach (int season in new[] { 0, 2 })
                        foreach (int extra in new[] { 0, 20 })
                        {
                            World w = Open(); Realm r = Of(w, "wei"); w.Season = season; r.Gold = gold; r.Grain = grain;
                            foreach (Host h in w.HostsOf("wei")) foreach (Troop t in h.Troops) t.N = t.Full;      // 滿員就不用花錢補
                            for (int i = 0; i < extra; i++) First(w, "wei").Troops.Add(new Troop { Id = w.NextId++, Type = "che", N = 12 });
                            var book = w.Ledger("wei"); (int g, int f) = w.Change("wei");
                            bought |= book.Any(l => l.What == "買糧"); sold |= book.Any(l => l.What == "賣糧");
                            w.EndSeason();
                            if (r.Broke) { broke = true; Assert.That(gold + g, Is.Negative); Assert.That(r.Gold, Is.Zero); } else Assert.That(r.Gold, Is.EqualTo(gold + g), $"金 {gold} 糧 {grain} 季 {season} 多 {extra}");
                            if (r.Hungry) { starved = true; Assert.That(grain + f, Is.Negative); } else Assert.That(r.Grain, Is.EqualTo(grain + f));
                        }
            Assert.That((bought, sold, broke, starved), Is.EqualTo((true, true, true, true)), "四種情況都要試到");
        }
    }
}
