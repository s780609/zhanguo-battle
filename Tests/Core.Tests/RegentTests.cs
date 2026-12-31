using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    public class RegentTests
    {
        private static readonly Terrain T = Terrain.Shared;
        private static int Cell(string name) => World.CellOf(Atlas.Of(name).Id);

        /// <summary>讓電腦一直走，直到輪到玩家或有玩家的仗要打。</summary>
        internal static void Run(World w, int most = 5000) { for (int i = 0; i < most; i++) if (!Regent.Step(w)) return; Assert.Fail("電腦的回合停不下來"); }

        /// <summary>只讓一國走一回合。</summary>
        private static void Turn(World w, string realm)
        {
            w.Turn = w.Realms.FindIndex(r => r.Id == realm) + 1; w.Stage = 0;
            int turn = w.Turn;
            for (int i = 0; i < 200 && w.Turn == turn && Regent.Step(w); i++) { }
        }

        [Test]
        public void The_turn_comes_back_to_the_player_a_season_later()
        {
            World w = Open();
            Assert.That(w.PlayerTurn);
            Assert.That(Regent.Step(w), Is.False, "輪到玩家就停");
            Assert.That(w.EndTurn(), Is.Null);
            Assert.That(w.PlayerTurn, Is.False);
            Run(w);
            Assert.That(w.PlayerTurn); Assert.That(w.Season, Is.EqualTo(1));
        }

        [Test]
        public void An_army_comes_to_the_rescue_of_a_besieged_town()
        {
            World w = Open("yan"); w.Declare("wei", "han"); w.EndSeason();
            Host v = First(w, "wei"), h = First(w, "han");
            v.Troops = v.Troops.Take(2).ToList(); v.Cell = T.Around(Cell("新鄭")).First(c => T.Lands[c] == Land.Road);
            Assert.That(w.Besiege(v.Id, Atlas.Of("新鄭").Id), Is.Null);
            h.Cell = Cell("洛陽");
            double before = World.Apart(h.Cell, Cell("新鄭"));
            for (int i = 0; i < 4 && v.Siege >= 0; i++) { Turn(w, "han"); while (w.Next() != null) Regent.Step(w); foreach (Host x in w.Hosts) x.Points = 100; }
            Assert.That(v.Siege, Is.LessThan(0), "解圍了");
        }

        [Test]
        public void A_poor_chance_is_not_taken()
        {
            World w = Open("yan"); w.Declare("wei", "han"); w.EndSeason();
            Host v = First(w, "wei"), h = First(w, "han");
            v.Troops = v.Troops.Take(2).ToList();
            h.Cell = Cell("新鄭") + T.W * 6; v.Cell = h.Cell + 2;
            Assert.That(Odds.Chance(World.SideOf(v), World.SideOf(h), 1), Is.LessThan(.6));
            int news = w.News.Count(n => n.Text.StartsWith("魏"));
            Turn(w, "wei");
            Assert.That(w.News.Skip(news).Any(n => n.Text.Contains("打敗")), Is.False);
            Assert.That(World.Close(h.Cell, v.Cell), Is.False, "打不過就走開");
        }

        [Test]
        public void An_army_that_keeps_going_back_and_forth_gives_up_and_stays_home()
        {
            // 兩軍對峙時你出我回，會每季照樣重來
            World Ready(int sway)
            {
                World w = Open("yan"); w.Declare("wei", "han"); w.EndSeason();
                Host v = First(w, "wei"), h = First(w, "han");
                h.Troops = h.Troops.Take(1).ToList(); w.Towns[Atlas.Of("新鄭").Id].Watch.Clear();
                v.Was = Cell("平陽"); v.Before = v.Cell; v.Sway = sway;
                Turn(w, "wei");
                return w;
            }
            World a = Ready(0), b = Ready(3);
            Assert.That(First(a, "wei").Cell, Is.Not.EqualTo(Cell("大梁")), "平常會出兵");
            Assert.That(First(b, "wei").Cell, Is.EqualTo(Cell("大梁")));
            Assert.That(First(b, "wei").Hold, Is.GreaterThan(b.Season + 3));
        }

        [Test]
        public void After_giving_up_not_even_a_far_siege_lures_it_out_for_a_year()
        {
            // 在城裡時想去救遠處被圍的城，走到半路又回頭，會一直重來
            World w = Open("yan"); w.Declare("wei", "han"); w.EndSeason();
            Host v = First(w, "wei"), h = First(w, "han");
            v.Cell = Cell("鄴"); v.Was = Cell("邯鄲"); v.Before = v.Cell; v.Sway = 3;
            w.Hosts.RemoveAll(x => x.Realm == "wei" && x != v);
            h.Troops = h.Troops.Take(2).ToList(); h.Cell = T.Around(Cell("大梁")).First(c => T.Lands[c] == Land.Road);
            Assert.That(w.Besiege(h.Id, Atlas.Of("大梁").Id), Is.Null);
            var stay = new List<bool>();
            for (int i = 0; i < 5; i++) { Turn(w, "wei"); stay.Add(v.Cell == Cell("鄴")); w.Season++; v.Points = 100; }
            Assert.That(stay, Is.EqualTo(new[] { true, true, true, true, false }));
        }

        [Test]
        public void An_army_on_its_way_to_a_siege_is_not_turned_back_by_some_other_enemy()
        {
            World w = Open("yan"); w.Declare("wei", "han"); w.EndSeason();
            Host h = First(w, "han"), strong = First(w, "wei"), weak = w.HostsOf("wei").Skip(1).First();
            weak.Troops = weak.Troops.Take(1).ToList(); weak.Cell = T.Around(Cell("新鄭")).First(c => T.Lands[c] == Land.Road);
            Assert.That(w.Besiege(weak.Id, Atlas.Of("新鄭").Id), Is.Null);
            int[] road = Marching.Path(T, Cell("宜陽"), weak.Cell, _ => Entry.Free).ToArray();
            h.Cell = road[road.Length / 3];
            strong.Cell = T.Around(Cell("宜陽")).First(c => T.Lands[c] != Land.Peak && T.Lands[c] != Land.River);
            while (strong.Troops.Count < 10) strong.Troops.Add(new Troop { Id = w.NextId++, Type = "wuzu", N = 80 });
            double before = World.Apart(h.Cell, weak.Cell);
            Assert.That(World.Apart(strong.Cell, h.Cell), Is.LessThan(before)); Assert.That(World.Close(strong.Cell, h.Cell), Is.False);
            Assert.That(Odds.Chance(World.SideOf(h), World.SideOf(strong)), Is.LessThan(.4)); Assert.That(Odds.Chance(World.SideOf(h), World.SideOf(weak)), Is.GreaterThan(.7));
            Turn(w, "han");
            Assert.That(World.Apart(h.Cell, weak.Cell), Is.LessThan(before - 20), "去救新鄭，不是掉頭回家");
        }

        [Test]
        public void Nobody_sets_out_for_a_town_years_away()
        {
            // 楚離最近的秦城要走將近七季，以前會兩支軍一起去，家裡沒人守
            World w = Open("yan"); w.Declare("chu", "qin"); w.EndSeason();
            Turn(w, "chu");
            Assert.That(First(w, "chu").Cell, Is.EqualTo(Cell("郢")));
            At(w, "宛").Realm = "qin"; At(w, "宛").Watch.Clear();
            Turn(w, "chu");
            Assert.That(First(w, "chu").Cell, Is.Not.EqualTo(Cell("郢")), "三季遠的就會去");
        }

        [Test]
        public void Only_a_state_that_has_grown_too_big_is_marched_on_from_afar()
        {
            World w = Open("yan"); w.Declare("chu", "qin"); w.EndSeason();
            foreach (string n in new[] { "靈壽", "濮陽", "曲阜", "義渠" }) At(w, n).Realm = "qin";
            Turn(w, "chu");
            Assert.That(First(w, "chu").Cell, Is.Not.EqualTo(Cell("郢")), "秦有八城，全天下最強：楚遠道也要去打");
        }

        [Test]
        public void Full_armies_with_nothing_to_do_guard_the_border()
        {
            World w = Open("yan");
            foreach (Realm r in w.Realms) if (r.Id != "chu") w.Pacts.Add(new Pact { A = "chu", B = r.Id, TruceUntil = 99 });
            Host a = First(w, "chu"), b = new Host { Id = w.NextId++, Realm = "chu", Cell = a.Cell };
            w.Hosts.RemoveAll(h => h.Realm == "chu" && h != a); w.Hosts.Add(b);
            foreach (Host h in new[] { a, b }) while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = Army.UnitSize("ji") });
            for (int i = 0; i < 7; i++) { Turn(w, "chu"); w.EndSeason(); }
            Assert.That(new[] { w.TownAt(a)?.Name, w.TownAt(b)?.Name }, Is.EqualTo(new[] { "宛", "陳" }), "先去近的邊城，另一支去別座，不要都待在郢");
            World v = Open("yan");
            foreach (Realm r in v.Realms) if (r.Id != "wei") v.Pacts.Add(new Pact { A = "wei", B = r.Id, TruceUntil = 99 });
            foreach (Host h in v.HostsOf("wei")) while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(new Troop { Id = v.NextId++, Type = "ji", N = Army.UnitSize("ji") });
            for (int i = 0; i < 5; i++) { Turn(v, "wei"); v.EndSeason(); }
            Assert.That(v.HostsOf("wei").Take(2).Select(h => v.TownAt(h)?.Name), Is.EqualTo(new[] { "大梁", "安邑" }), "守河西的那支不會被調去東邊");
        }

        [Test]
        public void States_at_war_make_peace_when_a_third_one_has_grown_too_big()
        {
            World w = Open("yan"); w.Declare("qi", "zhao"); w.EndSeason();
            Assert.That(Regent.WantsPeace(w, "qi", "zhao") && Regent.WantsPeace(w, "zhao", "qi"), Is.False, "剛開打，勢均力敵");
            foreach (string n in new[] { "南鄭", "江州", "成都", "義渠" }.Where(n => Atlas.Places.Any(p => p.Name == n && p.Town))) At(w, n).Realm = "qin";
            foreach (Town t in w.Towns.Where(t => Lords.IsMinor(t.Realm)).Take(8 - w.TownsOf("qin").Count()).ToArray()) t.Realm = "qin";
            Assert.That(w.TownsOf("qin").Count(), Is.EqualTo(8));
            Assert.That(Regent.WantsPeace(w, "qi", "zhao") && Regent.WantsPeace(w, "zhao", "qi"), "秦有八城：先放下彼此的仗");
            w.Declare("qi", "qin"); w.EndSeason();
            Assert.That(Regent.WantsPeace(w, "qin", "qi"), Is.False, "坐大的那國自己不會因此求和");
            Turn(w, "qi");
            Assert.That(w.News.Select(n => n.Text), Does.Contain("齊和趙停戰，聯手對付秦"), "讓玩家看得懂為什麼");
        }

        [Test]
        public void An_army_on_the_border_fills_up_where_it_stands()
        {
            // 以前一沒滿編就掉頭回國都補兵，人一走城就丟了
            World w = Open("yan");
            foreach (Realm r in w.Realms) if (r.Id != "zhao") w.Pacts.Add(new Pact { A = "zhao", B = r.Id, TruceUntil = 99 });
            w.Hosts.RemoveAll(h => h.Realm == "zhao" && h.Cell != Cell("邯鄲"));
            var north = new Host { Id = w.NextId++, Realm = "zhao", Cell = Cell("代") };
            foreach (string type in new[] { "ji", "ji", "nu", "nu", "dun" }) north.Troops.Add(new Troop { Id = w.NextId++, Type = type, N = Army.UnitSize(type) });
            w.Hosts.Add(north); w.Of("zhao").Gold = 2000;
            for (int i = 0; i < 4; i++) { Turn(w, "zhao"); w.EndSeason(); }
            Assert.That(w.TownAt(north)?.Name, Is.EqualTo("代"));
            Assert.That(north.Troops.Count, Is.GreaterThan(5), "就地招兵");
        }

        [Test]
        public void A_state_that_cannot_pay_lets_its_weakest_men_go_before_the_whole_army_deserts()
        {
            World Poor(int gold)
            {
                World w = Open("yan");
                foreach (string n in new[] { "上庸", "宛", "陳", "下蔡", "長沙" }) At(w, n).Realm = "qin";
                Host h = First(w, "chu");
                while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(new Troop { Id = w.NextId++, Type = "dao", N = Army.UnitSize("dao") });
                w.Of("chu").Gold = gold;
                Assert.That(w.Upkeep("chu"), Is.GreaterThan(w.Income("chu")));
                Turn(w, "chu");
                return w;
            }
            World a = Poor(0), b = Poor(1400);
            Assert.That(a.Upkeep("chu"), Is.LessThanOrEqualTo(a.Income("chu")));
            Assert.That(First(a, "chu").Troops.Count, Is.InRange(7, 9), "只遣散到付得出來為止");
            Assert.That(First(b, "chu").Troops.Count, Is.EqualTo(Army.MaxUnits), "還有存款就不急");
        }

        [Test]
        public void Nobody_is_let_go_while_a_town_is_under_siege()
        {
            // 城被圍著，收入一時掉到付不出來；這時正要靠城外的軍隊去解圍
            World w = Open("yan"); w.Declare("qin", "chu"); w.EndSeason();
            foreach (string n in new[] { "上庸", "宛", "陳", "下蔡" }) At(w, n).Realm = "qin";
            Host q = First(w, "qin"), h = First(w, "chu");
            w.Hosts.RemoveAll(x => x.Realm == "chu" && x != h);
            q.Cell = T.Around(Cell("郢")).First(c => T.Lands[c] == Land.Road); q.Siege = Atlas.Of("郢").Id;
            h.Cell = Cell("長沙"); w.Of("chu").Gold = 0;
            Assert.That(w.Upkeep("chu"), Is.GreaterThan(w.Income("chu")));
            int had = h.Troops.Count;
            Turn(w, "chu");
            Assert.That(h.Troops.Count, Is.EqualTo(had));
        }

        [Test]
        public void At_most_two_great_states_gang_up_on_one_that_is_not_ahead()
        {
            int Joins(int towns)
            {
                int n = 0;
                for (int seed = 1; seed <= 12; seed++)
                {
                    World w = Open("yan"); w.Season = 4;
                    foreach (Town t in w.Towns.Where(t => Lords.IsMinor(t.Realm)).Take(towns)) t.Realm = "chu";
                    foreach (Realm r in w.Realms) if (r.Id != "wei" && r.Id != "chu") w.Pacts.Add(new Pact { A = "wei", B = r.Id, TruceUntil = 99 });      // 魏只剩楚可以打
                    w.Hosts.RemoveAll(h => h.Realm == "wei" && h.Cell == Cell("安邑"));      // 由大梁那支軍隊去打，西邊那支走不到楚國
                    w.Declare("qin", "chu"); w.Declare("han", "chu"); w.Luck = new Zhanguo.Core.Campaign.Dice((ulong)seed);
                    Turn(w, "wei");
                    if (w.AtWar("wei", "chu")) n++;
                }
                return n;
            }
            Assert.That(Joins(0), Is.EqualTo(0), "開局六城不算坐大");
            Assert.That(Joins(4), Is.GreaterThan(0), "坐大的那國，大家一起打");
        }

        [Test]
        public void The_last_army_does_not_march_off_while_the_enemy_is_at_the_gates()
        {
            World w = Open("yan"); w.Declare("wei", "han"); w.EndSeason();
            Host v = First(w, "wei"), h = First(w, "han");
            h.Troops = h.Troops.Take(2).ToList();
            v.Cell = Cell("新鄭") + T.W * 4;
            Turn(w, "han");
            Assert.That(w.TownAt(h)?.Name, Is.EqualTo("新鄭"));
        }

        [Test]
        public void Two_attacks_on_the_player_are_fought_one_after_the_other()
        {
            World w = Open("han"); w.Declare("wei", "han"); w.Declare("qin", "han"); w.EndSeason();
            Host p = First(w, "han"); p.Troops = p.Troops.Take(3).ToList(); p.Cell = Cell("新鄭") + T.W * 6;
            First(w, "wei").Cell = p.Cell + 2; First(w, "qin").Cell = p.Cell - 2;
            Assert.That(w.Attack(First(w, "wei").Id, p.Id), Is.Null); Assert.That(w.Attack(First(w, "qin").Id, p.Id), Is.Null);
            Assert.That(Regent.Step(w), Is.False, "等玩家打");
            Clash one = w.Next(); w.Settle(one, Odds.Roll(one, new Core.Campaign.Dice(1)));
            for (int i = 0; i < 3 && w.Next() is Clash two; i++) { Assert.That(two.Sides[0].Realm, Is.EqualTo("qin")); w.Settle(two, Odds.Roll(two, new Core.Campaign.Dice(2))); }
            Assert.That(w.Next(), Is.Null);
        }

        [Test]
        public void The_player_loses_when_the_last_town_falls()
        {
            World w = Open("han");
            foreach (string n in Atlas.Start350["han"]) w.Capture(At(w, n), "wei", null);
            Assert.That(w.End, Is.EqualTo(Ending.Fallen));
            Assert.That(Regent.Step(w), Is.False);
        }

        [Test]
        public void Hegemony_needs_16_towns_two_capitals_and_four_seasons()
        {
            World w = Open("qin");
            foreach (Town t in w.Towns.Where(t => t.Realm != "qin" && t.Name != "郢" && t.Name != "臨淄" && Atlas.Places[t.Place].Kind != PlaceKind.Capital).Take(12).ToArray()) t.Realm = "qin";
            for (int i = 0; i < 5; i++) w.EndSeason();
            Assert.That(w.End, Is.EqualTo(Ending.None), "沒有別國的都城");
            At(w, "郢").Realm = "qin"; At(w, "臨淄").Realm = "qin";
            for (int i = 0; i < 3; i++) w.EndSeason();
            Assert.That(w.End, Is.EqualTo(Ending.None));
            w.EndSeason();
            Assert.That(w.End, Is.EqualTo(Ending.Hegemon));
            w.Onward = true;
            Assert.That(w.End, Is.EqualTo(Ending.None));
            foreach (Realm r in w.Realms) if (!r.Minor && r.Id != "qin") foreach (Town t in w.TownsOf(r.Id).ToArray()) w.Capture(t, "qin", null);
            Assert.That(w.End, Is.EqualTo(Ending.Unified));
        }

        [Test]
        public void A_hopeless_enemy_takes_a_truce_and_a_winning_one_does_not()
        {
            World w = Open("qin"); w.Declare("qin", "han"); w.EndSeason();
            Assert.That(w.OfferTruce("qin", "han"), Is.Not.Null, "剛開打，勢均力敵");
            First(w, "han").Troops.Clear();
            Assert.That(w.OfferTruce("qin", "han"), Is.Null);
            Assert.That(w.Hostile("qin", "han"), Is.False);
        }

        /* ---- 用人 ---- */

        private static Hero Add(World w, string realm, string name, int lead = 30, int valor = 30, int wit = 30, int rule = 30, Trait trait = Trait.None)
        {
            var h = new Hero { Name = name, Home = realm, Realm = realm, Skill = new[] { lead, valor, wit, rule }, Trait = trait };
            w.Heroes.Add(h);
            return h;
        }
        /// <summary>沒有武將的開局，沒有國家在打仗，也不會有人宣戰。</summary>
        private static World Calm(string realm)
        {
            World w = Bare("yan");
            foreach (Realm r in w.Realms) if (r.Id != realm) w.Pacts.Add(new Pact { A = realm, B = r.Id, TruceUntil = 99 });
            return w;
        }

        [Test]
        public void The_best_general_gets_the_biggest_army_and_the_best_governor_the_capital()
        {
            World w = Calm("wei"); Host big = First(w, "wei"), small = w.HostsOf("wei").Skip(1).First(); big.Cell = small.Cell = Cell("大梁");
            small.Troops = small.Troops.Take(3).ToList(); Of(w, "wei").Gold = 0;
            Host third = new Host { Id = w.NextId++, Realm = "wei", Cell = big.Cell }; third.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 }); w.Hosts.Add(third);
            Hero a = Add(w, "wei", "甲", 85, 70), b = Add(w, "wei", "乙", 60, 60), c = Add(w, "wei", "丙", rule: 90, wit: 60), d = Add(w, "wei", "丁", rule: 60), e = Add(w, "wei", "戊", 20, 20, 20, 20);
            Turn(w, "wei");
            Assert.That((big.Hero?.Name, small.Hero?.Name, At(w, "大梁").Keeper?.Name), Is.EqualTo(("甲", "乙", "丙")));
            w.EndSeason(); Assert.That(w.TownOf(d), Is.Not.Null, "另一位去別的城"); Assert.That(w.HostOf(e), Is.Null, "比裨將還差的不讓他帶兵");
            foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), h.Name);
            var posts = w.Heroes.ToDictionary(h => h, h => (w.HostOf(h), w.TownOf(h)));
            for (int i = 0; i < 6; i++) { Turn(w, "wei"); w.EndSeason(); }
            foreach (Hero h in w.Heroes.Where(h => posts.ContainsKey(h) && h != e && h.Realm == "wei")) Assert.That((w.HostOf(h), w.TownOf(h)), Is.EqualTo(posts[h]), $"{h.Name}：沒有事就不要換來換去");
        }

        [Test]
        public void A_town_about_to_revolt_gets_a_governor_before_a_quiet_one()
        {
            World w = Calm("wei"); foreach (Host h in w.HostsOf("wei")) h.Cell = Cell("大梁");
            Town far = w.TownsOf("wei").Where(t => t.Name != "大梁").OrderBy(w.IncomeOf).First(); far.Mood = 20; far.Taken = w.Season; far.Realm = "wei";
            Add(w, "wei", "甲", rule: 85); Hero b = Add(w, "wei", "乙", rule: 60);
            Turn(w, "wei"); w.EndSeason();
            Assert.That(w.TownOf(b)?.Name, Is.EqualTo(w.TownsOf("wei").Where(t => t.Name != "大梁").OrderBy(t => t.Mood).First().Name));
        }

        [Test]
        public void A_dead_general_is_replaced_within_two_seasons()
        {
            World w = Open("yan"); Host v = First(w, "wei"); Hero dead = v.Hero;
            w.Heroes.Remove(dead); v.Hero = null;
            for (int i = 0; i < 2; i++) { Turn(w, "wei"); w.EndSeason(); }
            Assert.That(v.Hero, Is.Not.Null); Assert.That(v.Hero.Skill[Hero.Lead], Is.GreaterThan(Hero.Plain));
            foreach (Realm r in w.Realms.Where(r => !r.Minor && r.Id != "yan")) { Turn(w, r.Id); }
            w.EndSeason(); foreach (string s in States.Order.Where(s => s != "yan")) Assert.That(At(w, Atlas.Start350[s][0]).Keeper, Is.Not.Null, s + "的都城有郡守");
        }

        [Test]
        public void Rich_states_hire_the_people_who_come_and_poor_ones_do_not()
        {
            int Hired(int gold)
            {
                World w = Open("yan"); foreach (Realm r in w.Realms) if (r.Id != "chu") w.Pacts.Add(new Pact { A = "chu", B = r.Id, TruceUntil = 99 });
                foreach (Town t in w.TownsOf("chu")) if (t.Keeper != null) { w.Heroes.Remove(t.Keeper); t.Keeper = null; }
                foreach (Hero h in w.Heroes.Where(h => h.Realm == "chu" && w.HostOf(h) == null).ToArray()) w.Heroes.Remove(h);
                int had = w.HeroesOf("chu").Count(); Hero guest = Add(w, "", "甲", rule: 75); guest.Home = "chu"; guest.Visit = "chu";
                Of(w, "chu").Gold = gold; Turn(w, "chu");
                Assert.That(Of(w, "chu").Gold, Is.GreaterThanOrEqualTo(0));
                return w.HeroesOf("chu").Count() - had;
            }
            Assert.That(Hired(1500), Is.GreaterThan(0)); Assert.That(Hired(150), Is.Zero);
        }

        [Test]
        public void Promotions_are_spent_on_what_the_post_needs()
        {
            World w = Calm("wei"); Host v = First(w, "wei"); Hero a = Add(w, "wei", "甲", 70, 70, 30, 60), b = Add(w, "wei", "乙", 60, 30, 30, 70); v.Hero = a; At(w, "大梁").Keeper = b; a.Spare = 2; b.Spare = 1;
            Turn(w, "wei");
            Assert.That((a.Spare, b.Spare), Is.EqualTo((0, 0))); Assert.That(a.Skill[Hero.Lead] + a.Skill[Hero.Valor], Is.EqualTo(150)); Assert.That(b.Skill[Hero.Rule], Is.EqualTo(75));
        }

        [Test]
        public void Prisoners_are_talked_to_every_season_and_ransomed_by_their_own()
        {
            World w = Open("yan"); Hero v = Add(w, "wei", "甲", 80), mine = Add(w, "yan", "乙", 80); v.Holder = "qin"; mine.Holder = "qin"; v.Loyal = mine.Loyal = 100; Hero ours = Add(w, "wei", "丙", 80); ours.Holder = "yan"; ours.Loyal = 100;
            Of(w, "wei").Gold = 5000; Turn(w, "qin"); Assert.That((v.Asked, mine.Asked), Is.EqualTo((0, 0)));
            foreach (Hero h in new[] { v, mine, ours }) { h.Realm = h.Home; h.Holder = h == ours ? "yan" : "qin"; h.Since = 0; }
            Turn(w, "wei"); Assert.That(v.Holder, Is.EqualTo("qin"), "才剛關"); w.Season = 2; Turn(w, "wei");
            Assert.That((v.Holder, v.Realm), Is.EqualTo(((string)null, "wei"))); Assert.That(ours.Holder, Is.EqualTo("yan"), "玩家關著的人，要不要放由玩家決定");
        }

        [Test]
        public void Somebody_useful_who_wants_to_leave_is_given_a_present()
        {
            World w = Calm("wei"); Hero a = Add(w, "wei", "甲", 80, 80); First(w, "wei").Hero = a; a.Home = "qi"; a.Loyal = 22; w.Season = 2; Of(w, "wei").Gold = 600;
            Turn(w, "wei"); Assert.That(a.Gift, Is.EqualTo(w.Season)); Assert.That(a.Loyal, Is.EqualTo(32)); w.Season = 4; a.Loyal = 30; Turn(w, "wei"); Assert.That(a.Gift, Is.EqualTo(2), "到明年春天自己會回來，不用再花錢");
        }

        /* ---- 顧糧道 ---- */

        /// <summary>秦軍圍著少梁，糧道被一支魏軍切斷；魏國別的軍隊都不在。</summary>
        private static (World W, Host Q) Ring(int supply, int watch, int stores)
        {
            World w = Bare("yan"); w.Declare("qin", "wei"); w.EndSeason();
            foreach (Host e in w.HostsOf("wei").ToArray()) w.Hosts.Remove(e);
            foreach (Host e in w.HostsOf("qin").Skip(1).ToArray()) w.Hosts.Remove(e);
            Host q = First(w, "qin"); Town t = At(w, "少梁"); int at = World.CellOf(t.Place);
            q.Cell = T.Around(at).First(c => World.Close(at, c) && w.Lord(c) == "wei"); q.Supply = supply; q.Siege = t.Place; q.Aim = t.Place; t.Stores = stores; t.Level[World.Wall] = 3;
            t.Watch = Enumerable.Range(0, watch).Select(i => new Troop { Id = w.NextId++, Type = "ji", N = 80 }).ToList();
            return (w, q);
        }

        [Test]
        public void A_siege_that_cannot_be_fed_ends_before_the_men_starve()
        {
            (World w, Host q) = Ring(30, 4, 5); Side wall = w.SideOf(At(w, "少梁"));
            Assert.That(Odds.Chance(World.SideOf(q), wall, World.Rampart[3]), Is.LessThan(.5)); Assert.That(Odds.Chance(World.SideOf(q), wall), Is.GreaterThan(.6));
            Turn(w, "qin"); Assert.That((q.Siege, w.Next()), Is.EqualTo((-1, (Clash)null)), "打不下來就回去");
            for (int i = 0; i < 3; i++) { w.EndSeason(); Assert.That(q.Supply, Is.GreaterThan(0)); Turn(w, "qin"); }

            (w, q) = Ring(30, 3, 5); wall = w.SideOf(At(w, "少梁")); Assert.That(Odds.Chance(World.SideOf(q), wall, World.Rampart[3]), Is.InRange(.5, .84));
            w.Turn = w.Realms.FindIndex(r => r.Id == "qin") + 1; w.Stage = 0; for (int i = 0; i < 5 && w.Next() == null; i++) Regent.Step(w);
            Assert.That(w.Next()?.Kind, Is.EqualTo(ClashKind.Storm), "打得下就強攻");

            (w, q) = Ring(30, 4, 1); Turn(w, "qin"); Assert.That(q.Siege, Is.EqualTo(At(w, "少梁").Place), "城裡這一季就斷糧，再等一下");
            (w, q) = Ring(100, 4, 5); Turn(w, "qin"); Assert.That(q.Siege, Is.EqualTo(At(w, "少梁").Place), "還吃得飽");
        }

        /// <summary>魏的大軍圍著咸陽，秦只有一支打不過牠的軍隊在別的城裡。men：魏有幾隊兵。</summary>
        private static (World W, Host Ring, Host Weak) Outmatched(string where, int men = 10)
        {
            World w = Bare("yan"); w.Declare("wei", "qin"); w.EndSeason();
            foreach (Host x in w.Hosts.Where(x => x.Realm == "wei" || x.Realm == "qin").ToArray()) w.Hosts.Remove(x);
            int at = Cell("咸陽"), n = 9000;
            Host Of(string realm, int cell, int k) { var h = new Host { Id = w.NextId++, Realm = realm, Cell = cell, Points = 100, Guard = 32, Troops = Enumerable.Range(0, k).Select(_ => new Troop { Id = n++, Type = "ji", N = 80 }).ToList() }; w.Hosts.Add(h); return h; }
            Host ring = Of("wei", T.Around(at).First(c => World.Close(at, c) && T.Lands[c] == Land.Road), men), weak = Of("qin", Cell(where), 5);
            ring.Siege = Atlas.Of("咸陽").Id; ring.Aim = ring.Siege; Town t = w.Towns[ring.Siege]; t.Stores = 4; t.Level[World.Wall] = 3; t.Watch.AddRange(Enumerable.Range(0, 3).Select(_ => new Troop { Id = n++, Type = "ji", N = 80 }));
            Assert.That(Odds.Chance(World.SideOf(ring), w.SideOf(t), World.Rampart[3]), Is.LessThan(.85), "不能直接打下來");
            return (w, ring, weak);
        }

        [Test]
        public void An_army_too_weak_to_lift_a_siege_goes_behind_it_and_cuts_its_road()
        {
            (World w, Host ring, Host weak) = Outmatched("雍"); Assert.That(w.Line(ring).From, Is.Not.Null); Assert.That(w.Line(ring).Cut, Is.Null); Assert.That(Odds.Chance(World.SideOf(weak), World.SideOf(ring)), Is.LessThan(.5));
            for (int i = 0; i < 4; i++) { Turn(w, "qin"); weak.Points = 100; }
            Assert.That(w.Line(ring).Cut, Is.SameAs(weak), "繞到背後截斷牠的糧道"); Assert.That(World.Apart(weak.Cell, ring.Cell), Is.GreaterThan(60), "離大軍遠一點");
            int at = weak.Cell; Turn(w, "qin"); Assert.That((weak.Cell, w.Line(ring).Cut), Is.EqualTo((at, weak)), "截住了就守著不走");
            for (int i = 0; i < 4; i++) w.EndSeason(); Assert.That(ring.Supply, Is.LessThan(World.Thin), "沒糧了");
        }

        [Test]
        public void A_besieger_turns_round_to_drive_off_whoever_cut_its_road_but_only_when_it_has_to_and_can()
        {
            (World W, Host Ring, Host Weak) Ready(int stores, int raiders)
            {
                (World w, Host ring, Host weak) = Outmatched("雍"); w.Towns[ring.Siege].Stores = stores; ring.Supply = 60;
                while (weak.Troops.Count < raiders) weak.Troops.Add(new Troop { Id = 8000 + weak.Troops.Count, Type = "ji", N = 80 });
                weak.Cell = w.Line(ring).Path.First(c => World.Apart(c, ring.Cell) > 60); Assert.That(w.Line(ring).Cut, Is.SameAs(weak));
                return (w, ring, weak);
            }
            (World a, Host big, Host raid) = Ready(4, 5);
            Turn(a, "wei"); Assert.That(big.Siege, Is.LessThan(0), "等不到城裡斷糧，先不圍了");
            for (int i = 0; i < 4 && !World.Close(raid.Cell, big.Cell); i++) { big.Points = 100; Turn(a, "wei"); }
            Assert.That(World.Close(raid.Cell, big.Cell), "回頭去趕走截路的"); big.Points = 100; Turn(a, "wei"); Assert.That(a.Line(big).Cut, Is.Null, "打跑了，糧道又通了");
            (a, big, _) = Ready(1, 5); Turn(a, "wei"); Assert.That(big.Siege, Is.EqualTo(Atlas.Of("咸陽").Id), "下一季城就降了，不用回頭");
            (a, big, raid) = Ready(4, 10); big.Troops.RemoveRange(0, 3); for (int i = 0; i < 4; i++) { Turn(a, "wei"); big.Points = 100; Assert.That(World.Close(raid.Cell, big.Cell), Is.False, "打不過截路的，不去送死"); }
        }

        [Test]
        public void An_army_does_not_set_out_hungry_or_where_no_grain_can_follow()
        {
            World Ready(int supply)
            {
                World w = Bare("yan"); w.Declare("qin", "wei"); w.EndSeason(); foreach (Host e in w.HostsOf("wei").ToArray()) w.Hosts.Remove(e);
                foreach (Host x in w.HostsOf("qin")) x.Supply = supply; Turn(w, "qin"); return w;
            }
            Assert.That(First(Ready(100), "qin").Cell, Is.Not.EqualTo(Cell("咸陽"))); Assert.That(First(Ready(55), "qin").Cell, Is.EqualTo(Cell("咸陽")), "先補滿再走");
            World v = Bare("yan"); v.Declare("chu", "qin"); v.EndSeason(); Host h = First(v, "chu"); h.Cell = Cell("宛"); foreach (Host e in v.HostsOf("qin").ToArray()) v.Hosts.Remove(e);
            At(v, "商").Level[World.Wall] = 3; At(v, "商").Stores = 6; while (At(v, "商").Watch.Count < 4) At(v, "商").Watch.Add(new Troop { Id = v.NextId++, Type = "ji", N = 80 });
            List<int> path = null; foreach (int c in World.ZoneOf(Cell("商"))) { var p = Marching.Path(T, h.Cell, c, v.RuleFor(h)); if (p != null && (path == null || p.Count < path.Count)) path = p; }
            Assert.That(Regent.Lasts(v, h, path, 4), Is.LessThan(0), "過了武關，糧就跟不上了"); Assert.That(Regent.Lasts(v, h, path.Take(3).ToList(), 1), Is.GreaterThan(50));
            Turn(v, "chu"); Assert.That(h.Aim < 0 || v.Towns[h.Aim].Name != "商");
        }

        /// <summary>整局讓電腦自己玩。軍隊不能在兩個地方之間來回晃。</summary>
        [Test]
        public void Seven_realms_play_a_whole_game_by_themselves([Values(1, 2)] int seed)
        {
            World w = World.Open("", (ulong)seed);
            var trail = new Dictionary<int, List<int>>();
            int season = 0, worst = 0; var fought = new HashSet<string>();
            for (int i = 0; i < 200000 && w.End == Ending.None; i++)
            {
                Clash c = w.Next();
                if (c != null && w.Season < 20) foreach (Side s in c.Sides) if (!Lords.IsMinor(s.Realm)) fought.Add(s.Realm);
                Regent.Step(w);
                if (w.Season == season) continue;
                season = w.Season;
                Assert.That(w.Realms.All(r => r.Gold >= 0)); Assert.That(w.Hosts.All(h => h.Troops.Count <= 10 && !double.IsInfinity(T.Cost(h.Cell))));
                foreach (Host h in w.Hosts)
                {
                    if (!trail.TryGetValue(h.Id, out List<int> l)) trail[h.Id] = l = new List<int>();
                    l.Add(h.Cell);
                    int back = 0;
                    for (int k = l.Count - 1; k >= 2 && l[k] == l[k - 2] && l[k] != l[k - 1]; k--) back++;
                    worst = Math.Max(worst, back);
                }
            }
            Assert.That(w.End, Is.EqualTo(Ending.TimeUp).Or.EqualTo(Ending.Unified));
            Assert.That(worst, Is.LessThanOrEqualTo(6), "來回晃");
            Assert.That(fought.Count, Is.GreaterThanOrEqualTo(3), "前 20 季至少三國打過仗");
            Assert.That(w.Ranking().Count, Is.GreaterThan(0));
        }
    }
}
