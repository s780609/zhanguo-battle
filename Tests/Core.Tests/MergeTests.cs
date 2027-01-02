using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>合軍：走過去會合、整支併入、整併殘隊、誰來帶，和電腦會不會收攏殘軍。</summary>
    public class MergeTests
    {
        private static readonly Terrain T = Terrain.Shared;
        private static int next;

        private static Troop Men(string type, int n) => new Troop { Id = 9000 + next++, Type = type, N = n };

        /// <summary>咸陽城裡兩支秦軍，各帶 mine、theirs 這些人（戟兵 80 人一隊）。</summary>
        private static (World W, Host A, Host B) Two(int[] mine, int[] theirs, string type = "ji")
        {
            next = 0;
            World w = Bare(); w.NextId = 20000;
            Host a = First(w, "qin");
            a.Cell = World.CellOf(At(w, "咸陽").Place);
            Assert.That(w.Raise(At(w, "咸陽").Place), Is.Null);
            Host b = w.Hosts.Last();
            a.Troops.Clear(); b.Troops.Clear();
            a.Troops.AddRange(mine.Select(n => Men(type, n))); b.Troops.AddRange(theirs.Select(n => Men(type, n)));
            a.Points = b.Points = 30;
            return (w, a, b);
        }

        private static int Men(params Host[] hosts) => hosts.Sum(h => h.Troops.Sum(t => t.N));

        /* ---- 併入 ---- */

        [Test]
        public void Absorbing_an_army_removes_it_and_loses_nobody()
        {
            (World w, Host a, Host b) = Two(new[] { 80, 40 }, new[] { 80, 80 });
            a.Points = 12; b.Points = 50; a.Supply = 40; b.Supply = 100; a.Guard = 10; b.Guard = 20;
            int men = Men(a, b), people = At(w, "咸陽").People;
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That(w.Find(a.Id), Is.Null, "併空的那支沒有了");
            Assert.That(b.Troops.Select(t => t.N), Is.EqualTo(new[] { 80, 80, 80, 40 }));
            Assert.That(Men(b), Is.EqualTo(men));
            Assert.That(b.Points, Is.EqualTo(12), "不能靠合軍多走一趟");
            Assert.That(b.Supply, Is.InRange(70, 80), "補給照人數平均");
            Assert.That(b.Guard, Is.EqualTo(30)); Assert.That(At(w, "咸陽").People, Is.EqualTo(people));
        }

        [Test]
        public void Guards_over_the_limit_go_home_to_farm()
        {
            (World w, Host a, Host b) = Two(new[] { 80 }, new[] { 80 });
            a.Guard = 20; b.Guard = 30;
            int people = At(w, "咸陽").People;
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That(b.Guard, Is.EqualTo(World.GuardMost(b)));
            Assert.That(At(w, "咸陽").People, Is.EqualTo(people + 50 - World.GuardMost(b)));
        }

        /// <summary>超過十隊的留在原隊，那支軍隊還在。</summary>
        [Test]
        public void What_does_not_fit_stays_behind()
        {
            (World w, Host a, Host b) = Two(Enumerable.Repeat(80, 6).ToArray(), Enumerable.Repeat(80, 7).ToArray());
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That((a.Troops.Count, b.Troops.Count), Is.EqualTo((3, Army.MaxUnits)));
            Assert.That(w.Find(a.Id), Is.SameAs(a));
            Assert.That(w.Absorb(a.Id, b.Id), Does.Contain("滿"), "已經滿了，說清楚為什麼不行");
        }

        /// <summary>裝不下的時候先把殘隊補滿，騰出來的位子給後面的。</summary>
        [Test]
        public void Remnants_are_filled_up_first_when_it_would_not_fit()
        {
            (World w, Host a, Host b) = Two(new[] { 40, 40, 40, 40, 40, 40 }, new[] { 80, 80, 80, 80, 80, 40, 40 });
            int men = Men(a, b);
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That(w.Find(a.Id), Is.Null); Assert.That(b.Troops.Count, Is.EqualTo(9)); Assert.That(Men(b), Is.EqualTo(men));
        }

        [Test]
        public void Only_armies_of_one_side_in_one_place_can_merge()
        {
            (World w, Host a, Host b) = Two(new[] { 80 }, new[] { 80 });
            Assert.That(w.Absorb(a.Id, a.Id), Is.Not.Null);
            Assert.That(w.Absorb(a.Id, First(w, "wei").Id), Is.Not.Null);
            b.Cell = World.CellOf(At(w, "雍").Place);
            Assert.That(w.Absorb(a.Id, b.Id), Is.Not.Null); Assert.That(w.Mend(a.Id, b.Id), Is.Not.Null); Assert.That(w.Trade(a.Id, b.Id), Is.Not.Null);
            Assert.That((a.Troops.Count, b.Troops.Count), Is.EqualTo((1, 1)));
        }

        /// <summary>圍城的那支併進旁邊沒在圍的，城還是圍著。</summary>
        [Test]
        public void The_siege_goes_on()
        {
            (World w, Host a, Host b) = Two(new[] { 80, 80 }, new[] { 80, 80 });
            Town yiyang = At(w, "宜陽"); int at = World.CellOf(yiyang.Place);
            w.Declare("qin", "han"); w.Season++;
            a.Cell = b.Cell = T.Around(at).First(c => World.Close(at, c)); a.Siege = yiyang.Place; yiyang.Stores = 1;
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That(b.Siege, Is.EqualTo(yiyang.Place)); Assert.That(w.Besieged(yiyang)); Assert.That(yiyang.Stores, Is.EqualTo(1), "不會因為合軍就補滿存糧");
        }

        /* ---- 誰來帶 ---- */

        [Test]
        public void The_general_takes_over_when_there_is_none_otherwise_goes_home()
        {
            World w = Open(); Host a = First(w, "qin"); Hero lead = a.Hero;
            Assert.That(lead, Is.Not.Null);
            a.Cell = World.CellOf(At(w, "咸陽").Place); w.Raise(At(w, "咸陽").Place); Host b = w.Hosts.Last();
            b.Troops.Add(Men("ji", 80)); a.Troops.RemoveRange(1, a.Troops.Count - 1);
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That(b.Hero, Is.SameAs(lead), "對面沒有主將，就由他帶"); Assert.That(w.HostOf(lead), Is.SameAs(b));
            w.Raise(At(w, "咸陽").Place); Host c = w.Hosts.Last(); c.Troops.Add(Men("ji", 80));
            Hero other = w.HeroesOf("qin").First(h => w.HostOf(h) == null && w.TownOf(h) == null); c.Hero = other;
            Assert.That(w.Absorb(c.Id, b.Id), Is.Null);
            Assert.That(b.Hero, Is.SameAs(lead)); Assert.That(w.HostOf(other), Is.Null, "兩邊都有主將，併過來的那位回去待命"); Assert.That(w.Who(other.Name), Is.SameAs(other));
        }

        [Test]
        public void Generals_can_change_places_on_the_spot()
        {
            World w = Open(); Host a = First(w, "qin"); Hero lead = a.Hero;
            a.Cell = World.CellOf(At(w, "咸陽").Place); w.Raise(At(w, "咸陽").Place); Host b = w.Hosts.Last();
            a.Guard = World.GuardMost(a);
            Assert.That(w.Trade(a.Id, b.Id), Is.Null);
            Assert.That((a.Hero, b.Hero), Is.EqualTo(((Hero)null, lead)));
            Assert.That(a.Guard, Is.LessThanOrEqualTo(World.GuardMost(a)));
        }

        /// <summary>城被圍著，主將出不去：兵併過去了，那支軍隊還留著。</summary>
        [Test]
        public void A_general_cannot_leave_a_besieged_town()
        {
            World w = Open(); Host a = First(w, "qin"); Town y = At(w, "雍");
            int at = World.CellOf(y.Place); a.Cell = at; w.Raise(y.Place); Host b = w.Hosts.Last(); b.Troops.Add(Men("ji", 80));
            b.Hero = w.HeroesOf("qin").First(h => w.HostOf(h) == null && w.TownOf(h) == null);
            a.Troops.RemoveRange(1, a.Troops.Count - 1);
            w.Declare("wei", "qin"); w.Season++;
            Host foe = First(w, "wei"); foe.Cell = T.Around(at).First(c => World.Close(at, c)); foe.Siege = y.Place;
            Assert.That(w.Absorb(a.Id, b.Id), Is.Null);
            Assert.That(a.Troops, Is.Empty); Assert.That(w.Find(a.Id), Is.SameAs(a)); Assert.That(a.Hero, Is.Not.Null); Assert.That(b.Troops.Count, Is.EqualTo(2));
        }

        /* ---- 整併殘隊 ---- */

        [Test]
        public void Mending_fills_the_fullest_troops_of_each_kind()
        {
            (World w, Host a, Host b) = Two(new[] { 20, 50 }, new[] { 70, 60 });
            a.Troops.Add(Men("nu", 30));
            int men = Men(a, b);
            Assert.That(w.Ragged(a, b));
            Assert.That(w.Mend(a.Id, b.Id), Is.Null);
            Assert.That(Men(a, b), Is.EqualTo(men));
            Assert.That(a.Troops.Concat(b.Troops).Where(t => t.Type == "ji").Select(t => t.N).OrderByDescending(n => n), Is.EqualTo(new[] { 80, 80, 40 }));
            Assert.That(a.Troops.Concat(b.Troops).Single(t => t.Type == "nu").N, Is.EqualTo(30), "別的兵種不動");
            Assert.That(!w.Ragged(a, b)); Assert.That(w.Mend(a.Id, b.Id), Is.Not.Null, "沒有可以併的了");
        }

        [Test]
        public void One_army_can_mend_itself()
        {
            (World w, Host a, _) = Two(new[] { 40, 80, 30, 50 }, new int[0]);
            Assert.That(w.Mend(a.Id), Is.Null);
            Assert.That(a.Troops.Select(t => t.N).OrderByDescending(n => n), Is.EqualTo(new[] { 80, 80, 40 }));
        }

        [Test]
        public void One_troop_can_be_poured_into_another()
        {
            (World w, Host a, Host b) = Two(new[] { 30, 60 }, new[] { 70 });
            a.Troops.Add(Men("nu", 30));
            Assert.That(w.Pour(a.Id, a.Troops[2].Id, b.Id, b.Troops[0].Id), Is.Not.Null, "兵種不同");
            Assert.That(w.Pour(a.Id, a.Troops[0].Id, b.Id, b.Troops[0].Id), Is.Null);
            Assert.That((a.Troops[0].N, b.Troops[0].N), Is.EqualTo((20, 80)));
            Assert.That(w.Pour(a.Id, a.Troops[0].Id, b.Id, b.Troops[0].Id), Is.Not.Null, "滿了");
            Assert.That(w.Pour(a.Id, a.Troops[0].Id, a.Id, a.Troops[1].Id), Is.Null);
            Assert.That(a.Troops.Select(t => (t.Type, t.N)), Is.EqualTo(new[] { ("ji", 80), ("nu", 30) }), "倒光的那隊沒有了");
        }

        /* ---- 走過去會合 ---- */

        [Test]
        public void An_army_walks_to_its_friend_and_remembers_why()
        {
            (World w, Host a, Host b) = Two(new[] { 80, 80 }, new[] { 80 });
            a.Cell = World.CellOf(At(w, "雍").Place); a.Points = Marching.Season;
            Assert.That(w.Meet(a.Id, a.Id), Is.Not.Null); Assert.That(w.Meet(a.Id, First(w, "wei").Id), Is.Not.Null);
            Assert.That(w.Meet(a.Id, b.Id), Is.Null);
            for (int i = 0; i < 6 && a.Cell != b.Cell; i++) { Assert.That(a.Meet, Is.EqualTo(b.Id)); w = SaveFile.Read(SaveFile.Write(w), out _); a = w.Find(a.Id); b = w.Find(b.Id); a.Points = Marching.Season; w.Continue("qin"); }
            Assert.That(a.Cell, Is.EqualTo(b.Cell));
            Assert.That(w.Met("qin"), Is.EqualTo((a, b)));
            Assert.That(w.Met("qin"), Is.Null, "只說一次");
        }

        /// <summary>要會合的那支先走了，就追過去；下了別的命令就不追了。</summary>
        [Test]
        public void It_follows_a_friend_that_moves_on()
        {
            (World w, Host a, Host b) = Two(new[] { 80 }, new[] { 80 });
            a.Cell = World.CellOf(At(w, "雍").Place); a.Points = 1;
            Assert.That(w.Meet(a.Id, b.Id), Is.Null);
            int there = World.ZoneOf(b.Cell).First(c => c != b.Cell && !double.IsInfinity(T.Cost(c))); b.Cell = there;
            for (int i = 0; i < 6 && a.Cell != b.Cell; i++) { a.Points = Marching.Season; w.Continue("qin"); }
            Assert.That(a.Cell, Is.EqualTo(there));
            a.Cell = World.CellOf(At(w, "雍").Place); a.Points = 1; w.Meet(a.Id, b.Id); w.March(a.Id, World.CellOf(At(w, "咸陽").Place));
            Assert.That(a.Meet, Is.EqualTo(-1));
            w.Meet(a.Id, b.Id); w.Hosts.Remove(b); w.Continue("qin"); Assert.That(a.Meet, Is.EqualTo(-1), "那支軍隊沒有了");
        }

        /* ---- 電腦 ---- */

        /// <summary>兩支打殘的軍隊退到同一座城，電腦會把它們合成一支。</summary>
        [Test]
        public void The_computer_gathers_its_remnants()
        {
            (World w, Host a, Host b) = Two(new[] { 30, 30, 20 }, new[] { 40, 40 });
            w.Player = "wei"; Of(w, "qin").Gold = 0;
            int men = Men(a, b);
            w.Turn = w.Realms.FindIndex(r => r.Id == "qin") + 1; w.Stage = 1;
            for (int i = 0; i < 20 && w.Turn == w.Realms.FindIndex(r => r.Id == "qin") + 1; i++) Regent.Step(w);
            Host left = w.HostsOf("qin").Single(h => h.Id == a.Id || h.Id == b.Id);
            Assert.That(Men(left), Is.EqualTo(men)); Assert.That(left.Troops.Count, Is.EqualTo(2));
        }

        /// <summary>完整的軍隊不會合成一團，少一支軍隊就少守一座城。</summary>
        [Test]
        public void The_computer_keeps_healthy_armies_apart()
        {
            (World w, Host a, Host b) = Two(Enumerable.Repeat(80, 5).ToArray(), Enumerable.Repeat(80, 5).ToArray());
            w.Player = "wei"; w.Turn = w.Realms.FindIndex(r => r.Id == "qin") + 1; w.Stage = 1;
            for (int i = 0; i < 20 && w.Turn == w.Realms.FindIndex(r => r.Id == "qin") + 1; i++) Regent.Step(w);
            Assert.That(w.Find(a.Id), Is.Not.Null); Assert.That(w.Find(b.Id), Is.Not.Null);
        }
    }
}
