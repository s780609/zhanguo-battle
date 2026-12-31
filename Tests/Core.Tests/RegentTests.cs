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
            Assert.That(First(b, "wei").Hold, Is.EqualTo(b.Season + 4));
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
