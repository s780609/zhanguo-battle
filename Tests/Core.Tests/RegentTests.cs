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
