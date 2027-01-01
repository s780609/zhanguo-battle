using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    public class OrdersTests
    {
        private static readonly Terrain T = Terrain.Shared;
        private static int Cell(string name) { Place p = Atlas.Of(name); return T.At(p.X, p.Z); }

        /* ---- 招募 ---- */

        [Test]
        public void Camps_decide_what_can_be_hired_and_how_many()
        {
            World w = Open();
            int yong = At(w, "雍").Place, xian = At(w, "咸陽").Place;
            Of(w, "qin").Gold = 5000;
            Assert.That(w.Hire(yong, "qi"), Is.Not.Null, "沒有兵營不能招騎兵");
            Assert.That(w.Hire(yong, "ruishi"), Is.Not.Null);
            Assert.That(w.Hire(yong, "ji"), Is.Null);
            Assert.That(w.Hire(yong, "ji"), Is.Not.Null, "沒有兵營一季一隊");
            First(w, "qin").Troops.Clear();
            Assert.That(w.Hire(xian, "wuzu"), Is.Not.Null, "別國的特色兵");
            Assert.That(w.Hire(xian, "ruishi"), Is.Null);
            Assert.That(w.Hire(xian, "qi"), Is.Null);
            Assert.That(w.Hire(xian, "ji"), Is.Null);
            Assert.That(w.Hire(xian, "ji"), Is.Not.Null, "二級兵營一季三隊");
            At(w, "雍").Camp = 2; At(w, "雍").Taken = w.Season; At(w, "雍").Hired = 0;
            Assert.That(w.Hire(yong, "ruishi"), Is.Not.Null, "剛攻下的城不能招特色兵");
        }

        [Test]
        public void Recruits_arrive_next_season_and_join_the_army_in_town()
        {
            World w = Open();
            Host h = First(w, "qin"); h.Troops.Clear();
            w.Hire(At(w, "咸陽").Place, "ji"); w.Hire(At(w, "雍").Place, "dao");
            Assert.That(h.Troops, Is.Empty);
            w.EndSeason();
            Assert.That(h.Troops.Select(t => t.Type), Is.EqualTo(new[] { "ji" }));
            Assert.That(h.Troops[0].N, Is.EqualTo(80));
            Assert.That(At(w, "雍").Coming.Select(t => t.Type), Is.EqualTo(new[] { "dao" }), "沒有軍隊就留在城裡");
            Assert.That(w.Raise(At(w, "雍").Place), Is.Null);
            Host two = w.Hosts.Last();
            Assert.That(two.Troops.Select(t => t.Type), Is.EqualTo(new[] { "dao" }));
            Assert.That(At(w, "雍").Coming, Is.Empty);
        }

        [Test]
        public void Full_armies_empty_purses_and_too_many_armies_are_refused()
        {
            World w = Open();
            Host h = First(w, "qin");
            while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(new Troop { Id = 9000 + h.Troops.Count, Type = "ji", N = 80 });
            Assert.That(w.Hire(At(w, "咸陽").Place, "ji"), Is.Not.Null, "滿十隊");
            Of(w, "qin").Gold = 99;
            Assert.That(w.Hire(At(w, "雍").Place, "ji"), Is.Not.Null);
            Assert.That(w.NoHire(At(w, "雍"), "ji"), Is.EqualTo("金不夠"), "不用真的招，也問得到為什麼不行"); Assert.That(w.NoHire(At(w, "雍"), "qi"), Is.EqualTo("要先蓋兵營"));
            Assert.That(Of(w, "qin").Gold, Is.EqualTo(99));
            Assert.That(w.Raise(At(w, "雍").Place), Is.Null); Assert.That(w.Raise(At(w, "雍").Place), Is.Null);
            Assert.That(w.Raise(At(w, "雍").Place), Is.Not.Null, "四城只能有三支軍隊");
        }

        [Test]
        public void Troops_move_between_armies_in_the_same_place_and_can_be_dismissed()
        {
            World w = Open();
            Host a = First(w, "qin");
            w.Raise(At(w, "咸陽").Place); Host b = w.Hosts.Last();
            int id = a.Troops[0].Id;
            Assert.That(w.Shift(a.Id, b.Id, id), Is.Null);
            Assert.That(b.Troops.Single().Id, Is.EqualTo(id));
            Assert.That(w.Dismiss(b.Id, id), Is.Null);
            Assert.That(b.Troops, Is.Empty);
            Assert.That(w.Disband(a.Id), Is.Not.Null, "還有兵的不能撤");
            w.Raise(At(w, "咸陽").Place); Host empty = w.Hosts.Last();
            Assert.That(w.Disband(empty.Id), Is.Null);
            Assert.That(w.Find(empty.Id), Is.Null, "空的軍隊撤掉，名額還回來");
            b.Cell = Cell("雍");
            Assert.That(w.Shift(a.Id, b.Id, a.Troops[0].Id), Is.Not.Null);
        }

        /* ---- 建設 ---- */

        [Test]
        public void Farms_take_1_2_3_seasons_and_200_400_700_gold()
        {
            World w = Open();
            Town t = At(w, "雍"); Realm q = Of(w, "qin");
            foreach ((int cost, int seasons) in new[] { (200, 1), (400, 2), (700, 3) })
            {
                q.Gold = 5000;
                int level = t.Farm;
                Assert.That(w.Build(t.Place, World.Farm), Is.Null);
                Assert.That(q.Gold, Is.EqualTo(5000 - cost));
                Assert.That(w.Build(t.Place, World.Wall), Is.Null, "一次蓋一樣，這個排在後面"); Assert.That(q.Gold, Is.EqualTo(5000 - cost));
                w.Cancel(t.Place, World.Wall);
                Peaceful(w, seasons - 1); Assert.That(t.Farm, Is.EqualTo(level));
                w.EndSeason(); Assert.That(t.Farm, Is.EqualTo(level + 1));
            }
            Assert.That(w.Build(t.Place, World.Farm), Is.Not.Null, "最多三級");
            Assert.That(World.CostOf(World.Wall, 0), Is.EqualTo((150, 1))); Assert.That(World.CostOf(World.Wall, 2), Is.EqualTo((600, 3)));
        }

        /* ---- 宣戰與國界 ---- */

        [Test]
        public void War_opens_the_border_one_season_later()
        {
            World w = Open();
            Host h = First(w, "qin"); h.Cell = Cell("函谷");
            Assert.That(w.Rule(h, Cell("宜陽") - 3), Is.EqualTo(Entry.Shut));
            Assert.That(w.Declare("qin", "han"), Is.Null);
            Assert.That(w.Hostile("qin", "han"), Is.False);
            Assert.That(w.March(h.Id, Cell("宜陽") - 3), Is.Not.Null);
            w.EndSeason();
            Assert.That(w.Hostile("han", "qin"));
            Assert.That(w.Rule(h, Cell("宜陽") - 5), Is.Not.EqualTo(Entry.Shut));
            w.Peace("qin", "han");
            Assert.That(w.Hostile("qin", "han"), Is.False);
            Assert.That(w.Declare("qin", "han"), Is.Not.Null);
            w.Season += 8;
            Assert.That(w.Declare("qin", "han"), Is.Null);
        }

        [Test]
        public void An_army_stops_at_the_enemy_and_cannot_slip_past()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason();
            Host q = First(w, "qin"), v = First(w, "wei");
            v.Cell = Cell("函谷"); q.Cell = Cell("咸陽");
            Assert.That(w.March(q.Id, Cell("函谷") - 2), Is.Null);
            for (int i = 0; i < 6 && !World.Close(v.Cell, q.Cell); i++) { w.EndSeason(); w.Continue("qin"); }
            Assert.That(World.Close(v.Cell, q.Cell), "走到控制範圍");
            Assert.That(q.Points, Is.Zero);
            Assert.That(q.Route, Is.Empty);
            w.EndSeason();
            Assert.That(w.Reach(q.Id).Keys.Any(c => c % T.W > v.Cell % T.W), Is.False, "不能穿過去");
            Assert.That(w.Reach(q.Id).Keys.Any(c => c % T.W < q.Cell % T.W), "可以退");
            Assert.That(w.Attack(q.Id, v.Id), Is.Null);
            Assert.That(w.Pending.Single().Kind, Is.EqualTo(ClashKind.Field));
        }

        [Test]
        public void A_long_march_goes_on_every_season_until_it_arrives()
        {
            World w = Open(); Host h = First(w, "qin");
            int goal = Cell("狄道"), seasons = Marching.Seasons(T, h.Cell, Marching.Path(T, h.Cell, goal, _ => Entry.Free)), used = 1;
            Assert.That(w.March(h.Id, goal), Is.Null);
            while (h.Cell != goal && used < 40) { w.EndSeason(); w.Continue("qin"); used++; }
            Assert.That(used, Is.EqualTo(seasons).Within(1));
            Assert.That(h.Route, Is.Empty);
        }

        /// <summary>地圖上畫的路線寫著哪一季走到哪，實際走起來要一樣：冬天慢、有智的主將快、零頭留到下一季。</summary>
        [TestCase("咸陽", "狄道", 1, 30, Trait.None)] [TestCase("咸陽", "狄道", 2, 90, Trait.Swift)] [TestCase("雍", "商", 3, 60, Trait.None)]
        public void The_planned_pace_is_the_pace_it_walks(string from, string to, int season, int wit, Trait trait)
        {
            World w = WorldTests.Bare(); Host h = First(w, "qin"); w.Season = season; h.Cell = Cell(from);
            h.Hero = new Hero { Name = "甲", Home = "qin", Realm = "qin", Skill = new[] { 30, 30, wit, 30 }, Trait = trait }; w.Heroes.Add(h.Hero); h.Points = w.StepsOf(h, season);
            List<int> path = Marching.Path(T, h.Cell, Cell(to), w.RuleFor(h)), pace = w.Pace(h, path, w.RuleFor(h));
            Assert.That(pace.Count, Is.EqualTo(path.Count)); Assert.That(pace, Is.Ordered); Assert.That(pace.Last(), Is.GreaterThan(1)); Assert.That(path.Any(c => T.Region[c] < 0 || w.Lord(c) == "qin"));
            Assert.That(w.March(h.Id, Cell(to)), Is.Null);
            for (int i = 0; i <= pace.Last(); i++)
            {
                Assert.That(h.Cell, Is.EqualTo(path[pace.LastIndexOf(i)]), $"第 {i} 季");
                w.EndSeason(); w.Continue("qin");
            }
        }

        [Test]
        public void A_blocked_march_gives_up_its_route()
        {
            World w = Open(); Host h = First(w, "qin");
            w.Declare("qin", "wei"); w.EndSeason();
            w.March(h.Id, Cell("函谷") - 2);
            Assert.That(h.Route, Is.Not.Empty);
            First(w, "wei").Cell = h.Route[Math.Min(3, h.Route.Count - 1)];
            w.EndSeason(); w.Continue("qin");
            Assert.That(h.Route, Is.Empty);
        }

        /// <summary>洛陽四面是韓。停戰以後誰的地界都不能借道，就回不了家。</summary>
        [Test]
        public void An_army_hemmed_in_by_countries_at_peace_is_let_go_after_three_seasons()
        {
            World w = Bare(); Host q = First(w, "qin"); int luo = World.CellOf(At(w, "洛陽").Place), at = Terrain.Shared.Around(luo).First(c => w.Lord(c) == "zhou");
            void Put() { q.Cell = at; q.Leave = -1; q.Supply = 100; }
            Put(); for (int i = 0; i < 3; i++) { w.EndSeason(); Assert.That(q.Cell, Is.EqualTo(at), $"第 {i + 1} 季還在等"); }
            w.EndSeason(); Assert.That(w.TownAt(q)?.Realm, Is.EqualTo("qin")); Assert.That(w.News.Any(n => n.Text.Contains("借道") && n.Text.Contains("回國")));
            w.Declare("qin", "han"); w.EndSeason(); Put(); for (int i = 0; i < 6; i++) w.EndSeason();
            Assert.That(q.Cell, Is.EqualTo(at), "和韓開戰了，走得出去，要不要走由玩家決定");
        }

        [Test]
        public void After_a_truce_an_army_may_walk_home_and_is_sent_home_after_three_seasons()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason();
            Host h = First(w, "qin"); h.Cell = Cell("少梁") + T.W * 3;
            Assert.That(T.Region[h.Cell], Is.EqualTo(Atlas.Of("少梁").Id));
            w.Peace("qin", "wei");
            Assert.That(w.Reach(h.Id).Count, Is.GreaterThan(3), "可以走回家，不會卡住");
            Assert.That(Marching.Path(T, h.Cell, Cell("咸陽"), c => w.Rule(h, c)), Is.Not.Null);
            Peaceful(w, 5);
            Assert.That(w.TownAt(h), Is.Not.Null, "三季沒走就送回自己的城");
            Assert.That(w.News.Any(n => n.Text.Contains("商鞅") && n.Text.Contains("魏")), "軍隊自己換了地方，要說一聲");
            Assert.That(w.TownAt(h).Realm, Is.EqualTo("qin"));
        }

        [Test]
        public void A_town_lost_under_an_army_does_not_trap_it()
        {
            World w = Open(); Host h = First(w, "qin"); h.Cell = Cell("商");
            w.Capture(At(w, "商"), "chu", null);
            Assert.That(w.TownAt(h)?.Realm, Is.EqualTo("qin"), "城破時在城裡的軍隊退回己方的城");
        }

        [Test]
        public void Great_powers_may_cross_a_small_state_but_not_each_other()
        {
            World w = Open(); Host h = First(w, "han");
            h.Cell = Cell("新鄭");
            Assert.That(Marching.Path(T, h.Cell, Cell("宜陽"), w.RuleFor(h)), Is.Not.Null, "借道洛陽");
            Assert.That(w.March(h.Id, Cell("大梁")), Is.Not.Null);
            h.Cell = Cell("洛陽"); Peaceful(w, 6);
            Assert.That(h.Cell, Is.EqualTo(Cell("洛陽")), "借道不會被趕走");
        }
    }
}
