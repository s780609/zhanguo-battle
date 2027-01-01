using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>建設：花費、格子、排隊、取消、拆除，和資源地的位置。</summary>
    public class WorksTests
    {
        private static World Open(string player = "qin") => Bare(player);
        private static World Rich(out Town city, out Realm qin, string name = "雍")
        {
            World w = Open();
            qin = Of(w, "qin"); qin.Gold = 50000;
            city = At(w, name);
            return w;
        }

        [Test]
        public void Every_work_has_a_name_a_sign_and_the_agreed_price()
        {
            var want = new Dictionary<int, (string, bool, (int, int)[])>
            {
                [World.Farm] = ("農田", true, new[] { (200, 1), (400, 2), (700, 3) }), [World.Camp] = ("兵營", true, new[] { (200, 1), (400, 2), (700, 3) }), [World.Office] = ("官署", true, new[] { (200, 1), (400, 2), (700, 3) }),
                [World.Smith] = ("冶鐵坊", true, new[] { (250, 1), (500, 2), (800, 3) }), [World.Market] = ("市", true, new[] { (250, 1), (500, 2), (800, 3) }), [World.Stable] = ("馬廄", true, new[] { (300, 2), (600, 3) }),
                [World.Wall] = ("城牆", false, new[] { (150, 1), (350, 2), (600, 3) }), [World.Granary] = ("糧倉", false, new[] { (150, 1), (350, 2) }), [World.Site] = ("資源地", false, new[] { (150, 1), (300, 2) }),
            };
            Assert.That(Works.All.Select(k => k.Kind), Is.EqualTo(want.Keys.OrderBy(k => k)));
            foreach (Work k in Works.All)
            {
                (string name, bool slot, (int, int)[] steps) = want[k.Kind];
                Assert.That((k.Name, k.Slot), Is.EqualTo((name, slot)));
                Assert.That(k.Steps, Is.EqualTo(steps), name);
                Assert.That(k.Sign.Length, Is.EqualTo(1), name); Assert.That(k.Gives, Is.Not.Empty, name);
                Assert.That(World.CostOf(k.Kind, 0), Is.EqualTo(steps[0]));
            }
            Assert.That(Works.All.Select(k => k.Sign).Distinct().Count(), Is.EqualTo(Works.All.Length));
        }

        [Test]
        public void A_city_has_three_slots_and_a_capital_five()
        {
            World w = Rich(out Town yong, out Realm _);
            Assert.That(World.Slots(yong), Is.EqualTo(3)); Assert.That(World.Slots(At(w, "咸陽")), Is.EqualTo(5));
            foreach (int k in new[] { World.Farm, World.Market, World.Office }) Assert.That(w.Build(yong.Place, k), Is.Null);
            Assert.That(w.Filled(yong), Is.EqualTo(3), "正在蓋和排隊的也算");
            Assert.That(w.Build(yong.Place, World.Camp), Does.Contain("格子"));
            Assert.That(w.Build(yong.Place, World.Wall), Is.Null, "城牆不佔格");
            Assert.That(w.Bars(yong, World.Farm), Is.Null, "已經有的可以再往上蓋");

            World v = Rich(out Town capital, out Realm _, "咸陽");
            At(v, "狄道").Level[World.Site] = 1;      // 有馬場，六種都蓋得了
            Assert.That(v.Filled(capital), Is.EqualTo(1), "都城開局就有兵營");
            foreach (int k in new[] { World.Farm, World.Market, World.Office, World.Smith }) capital.Level[k] = 1;
            Assert.That(v.Bars(capital, World.Stable), Does.Contain("格子"));
        }

        [Test]
        public void Stables_need_a_pasture_and_a_third_smithy_needs_iron()
        {
            World w = Rich(out Town yong, out Realm _);
            Assert.That(w.Bars(yong, World.Stable), Is.Not.Null);
            At(w, "狄道").Level[World.Site] = 1;
            Assert.That(w.Bars(yong, World.Stable), Is.Null, "國內哪裡有馬場都可以");
            yong.Level[World.Smith] = 2;
            Assert.That(Atlas.Sites[yong.Place].Kind, Is.EqualTo(Yield.Iron));
            Assert.That(w.Bars(yong, World.Smith), Is.Not.Null, "鐵山還沒開");
            yong.Level[World.Site] = 1;
            Assert.That(w.Bars(yong, World.Smith), Is.Null);
            At(w, "咸陽").Level[World.Smith] = 2;
            Assert.That(w.Bars(At(w, "咸陽"), World.Smith), Is.Not.Null, "鐵要在同一座城");
            Assert.That(Atlas.Sites.ContainsKey(At(w, "新鄭").Place), Is.False);
            Of(w, "han").Gold = 5000;
            Assert.That(w.Build(At(w, "新鄭").Place, World.Site), Is.Not.Null, "沒有資源地");
        }

        [Test]
        public void Orders_queue_up_and_are_paid_when_work_starts()
        {
            World w = Rich(out Town yong, out Realm qin);
            Assert.That(w.Build(yong.Place, World.Farm), Is.Null);
            Assert.That(qin.Gold, Is.EqualTo(50000 - 200));
            Assert.That(w.Build(yong.Place, World.Farm), Is.Null, "可以連排兩級");
            Assert.That(w.PriceOf(yong, World.Farm), Is.EqualTo((700, 3)), "再下一級");
            Assert.That(w.Build(yong.Place, World.Wall), Is.Null);
            Assert.That(yong.Queue, Is.EqualTo(new[] { World.Farm, World.Wall }));
            Assert.That(qin.Gold, Is.EqualTo(50000 - 200), "排隊不扣錢");
            int before = qin.Gold + w.Income("qin") - w.Upkeep("qin");
            w.EndSeason();
            Assert.That(yong.Farm, Is.EqualTo(1)); Assert.That(yong.Building, Is.EqualTo(World.Farm)); Assert.That(yong.Due, Is.EqualTo(w.Season + 2));
            Assert.That(qin.Gold, Is.EqualTo(before - 400));
            Peaceful(w, 2);
            Assert.That(yong.Farm, Is.EqualTo(2)); Assert.That(yong.Building, Is.EqualTo(World.Wall)); Assert.That(yong.Queue, Is.Empty);
            Peaceful(w, 1);
            Assert.That(yong.Wall, Is.EqualTo(1)); Assert.That(yong.Building, Is.Zero);
        }

        [Test]
        public void Four_orders_wait_at_most()
        {
            World w = Rich(out Town yong, out Realm _);
            foreach (int k in new[] { World.Farm, World.Farm, World.Farm, World.Wall, World.Wall }) Assert.That(w.Build(yong.Place, k), Is.Null);
            Assert.That(w.Build(yong.Place, World.Wall), Is.Not.Null);
            Assert.That(yong.Queue.Count, Is.EqualTo(4));
        }

        [Test]
        public void The_queue_waits_for_money_and_never_overdraws()
        {
            World w = Rich(out Town yong, out Realm qin);
            w.Build(yong.Place, World.Farm); w.Build(yong.Place, World.Farm);
            qin.Gold = 399 - w.Income("qin") + w.Upkeep("qin");
            w.EndSeason();
            Assert.That(qin.Gold, Is.EqualTo(399));
            Assert.That(yong.Building, Is.Zero); Assert.That(yong.Queue, Is.EqualTo(new[] { World.Farm }));
            Assert.That(w.Build(yong.Place, World.Wall), Is.Null, "前面還有在等錢的，就排在後面");
            Assert.That(yong.Queue, Is.EqualTo(new[] { World.Farm, World.Wall }));
            qin.Gold = 5000;
            w.EndSeason();
            Assert.That(yong.Building, Is.EqualTo(World.Farm));
        }

        [Test]
        public void What_can_no_longer_be_built_leaves_the_queue_unpaid()
        {
            World w = Rich(out Town yong, out Realm qin);
            At(w, "狄道").Level[World.Site] = 1;
            foreach (int k in new[] { World.Farm, World.Stable, World.Wall }) Assert.That(w.Build(yong.Place, k), Is.Null);
            At(w, "狄道").Level[World.Site] = 0;      // 馬場沒了
            int before = qin.Gold + w.Income("qin") - w.Upkeep("qin");
            w.EndSeason();
            Assert.That(yong.Building, Is.EqualTo(World.Wall), "跳過馬廄，不要卡住後面的");
            Assert.That(yong.Queue, Is.Empty);
            Assert.That(qin.Gold, Is.EqualTo(before - 150));
            Assert.That(w.News.Any(n => n.Text.Contains("雍的馬廄")), "排好的東西不蓋了，要說一聲");
        }

        [Test]
        public void Cancelling_refunds_all_this_season_and_half_later()
        {
            World w = Rich(out Town yong, out Realm qin);
            w.Build(yong.Place, World.Farm); w.Build(yong.Place, World.Farm); w.Build(yong.Place, World.Wall);
            Assert.That(w.Cancel(yong.Place, World.Farm), Is.Null, "先取消最後排的那一級");
            Assert.That(yong.Queue, Is.EqualTo(new[] { World.Wall })); Assert.That(yong.Building, Is.EqualTo(World.Farm));
            Assert.That(w.Cancel(yong.Place, World.Farm), Is.Null);
            Assert.That(qin.Gold, Is.EqualTo(50000 - 150), "全退，接著蓋排在後面的城牆");
            Assert.That(yong.Building, Is.EqualTo(World.Wall));
            Assert.That(w.Cancel(yong.Place, World.Farm), Is.Not.Null, "沒有在蓋");
            w.Cancel(yong.Place, World.Wall);
            yong.Level[World.Farm] = 1;
            w.Build(yong.Place, World.Farm);
            w.EndSeason();
            int before = qin.Gold;
            Assert.That(w.Cancel(yong.Place, World.Farm), Is.Null);
            Assert.That(qin.Gold, Is.EqualTo(before + 200), "開工過一季的退一半");
            Assert.That(yong.Farm, Is.EqualTo(1));
        }

        [Test]
        public void Razing_frees_the_slot_and_pays_nothing()
        {
            World w = Rich(out Town yong, out Realm qin);
            yong.Level[World.Farm] = 2; yong.Level[World.Market] = 1; yong.Level[World.Office] = 1;
            Assert.That(w.Bars(yong, World.Camp), Is.Not.Null);
            w.Build(yong.Place, World.Wall); w.Build(yong.Place, World.Farm);
            int gold = qin.Gold;
            Assert.That(w.Raze(yong.Place, World.Farm), Is.Null);
            Assert.That(yong.Farm, Is.Zero); Assert.That(yong.Queue, Is.Empty, "排著要往上蓋的也取消"); Assert.That(qin.Gold, Is.EqualTo(gold));
            Assert.That(w.Bars(yong, World.Camp), Is.Null);
            Assert.That(w.Raze(yong.Place, World.Farm), Is.Not.Null, "沒有了");
            Assert.That(w.Raze(yong.Place, World.Wall), Is.Not.Null, "城牆不能拆");
        }

        [Test]
        public void A_captured_town_loses_a_level_of_everything_and_its_plans()
        {
            World w = Rich(out Town yong, out Realm _);
            foreach (Work k in Works.All) yong.Level[k.Kind] = Math.Min(2, k.Most);
            yong.Level[World.Office] = 0;
            w.Build(yong.Place, World.Wall); w.Build(yong.Place, World.Farm);
            w.Capture(yong, "shu", null);
            Assert.That(yong.Queue, Is.Empty); Assert.That(yong.Building, Is.Zero);
            foreach (Work k in Works.All) Assert.That(yong.Level[k.Kind], Is.EqualTo(k.Kind == World.Office ? 0 : Math.Min(2, k.Most) - 1), k.Name);
        }

        [Test]
        public void Granaries_add_seasons_to_a_siege()
        {
            World w = Rich(out Town yong, out Realm _);
            Assert.That(w.MostStores(yong), Is.EqualTo(2));
            w.Build(yong.Place, World.Granary); w.EndSeason();
            Assert.That(yong.Stores, Is.EqualTo(3));
            yong.Level[World.Wall] = 3; yong.Level[World.Granary] = 2;
            Assert.That(w.MostStores(yong), Is.EqualTo(8));
        }

        [Test]
        public void Timber_makes_every_work_cheaper()
        {
            World w = Rich(out Town yong, out Realm qin);
            Assert.That(Atlas.Sites[At(w, "商").Place].Kind, Is.EqualTo(Yield.Wood));
            At(w, "商").Level[World.Site] = 2;
            Assert.That(w.PriceOf(yong, World.Farm), Is.EqualTo((180, 1)));
            w.Build(yong.Place, World.Farm);
            Assert.That(qin.Gold, Is.EqualTo(50000 - 180));
            foreach (string n in new[] { "上黨", "離石", "長沙" }) { At(w, n).Realm = "qin"; At(w, n).Level[World.Site] = 2; }
            Assert.That(w.PriceOf(yong, World.Wall).Gold, Is.EqualTo(120), "最多便宜兩成");
        }

        [Test]
        public void Enemies_standing_by_a_site_or_a_siege_stop_it()
        {
            World w = Open(); Terrain t = Terrain.Shared;
            Town y = At(w, "安邑"), d = At(w, "狄道"), g = At(w, "鄴");
            y.Level[World.Site] = 2; d.Level[World.Site] = 1; g.Level[World.Site] = 1; At(w, "雍").Level[World.Stable] = 1;
            int Salt() => w.Earn(y).Where(e => e.What == "鹽場").Sum(e => e.Gold);
            Host q = First(w, "qin"), z = First(w, "zhao");
            int at = t.At(Atlas.Sites[y.Place].X, Atlas.Sites[y.Place].Z);
            Assert.That(Salt(), Is.EqualTo(80)); Assert.That(w.Halted(y), Is.False);
            q.Cell = at;
            Assert.That(w.Halted(y), Is.False, "沒在打仗，路過不算");
            w.Declare("qin", "wei"); w.EndSeason();
            Assert.That(w.Halted(y)); Assert.That(Salt(), Is.Zero);
            q.Cell = World.ZoneOf(at).OrderByDescending(c => World.Apart(c, at)).First(); Assert.That(w.Halted(y), "旁邊 25 公里都算");
            q.Cell = World.CellOf(Atlas.Of("咸陽").Id); Assert.That(w.Halted(y), Is.False); Assert.That(Salt(), Is.EqualTo(80));
            q.Siege = y.Place; Assert.That(w.Halted(y), "城被圍"); q.Siege = -1;

            int crop = w.CropOf(g); q.Cell = t.At(Atlas.Sites[g.Place].X, Atlas.Sites[g.Place].Z);
            Assert.That(w.CropOf(g), Is.EqualTo(crop - 60));
            Assert.That(w.HireCost("qin", "qi"), Is.EqualTo(144));
            w.Declare("zhao", "qin"); w.EndSeason(); z.Cell = t.At(Atlas.Sites[d.Place].X, Atlas.Sites[d.Place].Z);
            Assert.That(w.HireCost("qin", "qi"), Is.EqualTo(160), "馬場停產，馬廄就沒有用");
            Assert.That(w.Bars(At(w, "商"), World.Stable), Is.Null, "只是一時停產，還是可以蓋");
        }

        [Test]
        public void Every_site_lies_in_its_towns_land_a_ride_away_from_the_walls()
        {
            Terrain t = Terrain.Shared;
            Assert.That(Atlas.Sites.Count, Is.EqualTo(33));
            foreach (KeyValuePair<int, (Yield Kind, double X, double Z)> s in Atlas.Sites)
            {
                Place p = Atlas.Places[s.Key];
                int c = t.At(s.Value.X, s.Value.Z), at = World.CellOf(p.Id);
                Assert.That(p.Town, p.Name); Assert.That(s.Value.Kind, Is.Not.EqualTo(Yield.None), p.Name);
                Assert.That(t.Region[c], Is.EqualTo(p.Id), p.Name + "的資源地在別人的地界");
                Assert.That(t.Cost(c), Is.LessThan(10), p.Name + "的資源地走不到");
                Assert.That(World.ZoneOf(at), Does.Not.Contain(c), p.Name + "的資源地離城太近，圍城和騷擾就分不開");
                Assert.That(World.Apart(c, at), Is.LessThanOrEqualTo(58), p.Name + "的資源地太遠，守不到");
                Assert.That(Marching.Reach(t, at, 400, _ => Entry.Free).ContainsKey(c), p.Name);
            }
            foreach (string id in States.Order) Assert.That(Atlas.Start350[id].Count(n => Atlas.Sites.ContainsKey(Atlas.Of(n).Id)), Is.InRange(3, 4), id);
        }
    }
}
