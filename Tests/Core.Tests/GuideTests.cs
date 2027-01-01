using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>新手引導：十步，做到就往下，做過的自動跳過，不會卡住也不會倒退。</summary>
    public class GuideTests
    {
        private const int Roam = 0, Capital = 1, Build = 2, Hire = 3, Pick = 4, March = 5, Heroes = 6, Courts = 7, Season = 8, Win = 9, Steps = 10;

        /// <summary>照引導說的做一次。看武將、看外交要打開再關掉。</summary>
        private static void Do(World w, Guide g, Eyes e)
        {
            string me = w.Player;
            switch (g.At)
            {
                case Roam: e.Roamed += 400; break;
                case Capital: e.Town = w.Seat(me).Place; e.Host = -1; break;
                case Build: { Town t = w.TownsOf(me).First(x => Works.All.Any(k => w.Bars(x, k.Kind) == null)); Assert.That(w.Build(t.Place, Works.All.First(k => w.Bars(t, k.Kind) == null).Kind), Is.Null); break; }
                case Hire: { Town t = w.TownsOf(me).First(x => w.NoHire(x, "ji") == null); Assert.That(w.Hire(t.Place, "ji"), Is.Null); break; }
                case Pick: e.Town = -1; e.Host = First(w, me).Id; break;
                case March: Walk(w, First(w, me)); break;
                case Heroes: Assert.That(g.Look(new Eyes { Sheet = Guide.HeroSheet }), Is.False, "還開著，讓他看完"); break;
                case Courts: Assert.That(g.Look(new Eyes { Sheet = Guide.CourtSheet }), Is.False, "還開著，讓他看完"); break;
                case Season: w.EndSeason(); break;
                case Win: g.Skip(); break;
            }
        }

        private static void Walk(World w, Host h)
        {
            int at = h.Cell; int to = w.Reach(h.Id).Keys.First(c => c != at && w.RuleFor(h)(c) == Entry.Free);
            Assert.That(w.March(h.Id, to), Is.Null); Assert.That(h.Cell, Is.Not.EqualTo(at));
        }

        [Test]
        public void Doing_what_it_says_gets_any_realm_through_all_ten([Values("qin", "chu", "qi", "yan", "zhao", "wei", "han")] string me)
        {
            World w = Open(me); var g = new Guide(w); var e = new Eyes(); var titles = new HashSet<string>();
            for (int i = 0; i < Steps; i++)
            {
                Assert.That(g.At, Is.EqualTo(i)); Assert.That(titles.Add(g.Now.Title)); Assert.That(g.Now.Title.Length, Is.InRange(3, 9)); Assert.That(g.Now.Text.Length, Is.InRange(25, 110), g.Now.Text);
                Assert.That(g.Look(e), Is.False, $"第 {i + 1} 步還沒做，不能自己跳過"); Assert.That(g.At, Is.EqualTo(i));
                Do(w, g, e);
                if (i < Win) { Assert.That(g.Look(e), Is.True, $"第 {i + 1} 步做了"); Assert.That(g.At, Is.EqualTo(i + 1)); }
            }
            Assert.That(g.Now, Is.Null); Assert.That(g.Look(e), Is.False, "教完了");
        }

        [Test]
        public void It_names_your_own_capital()
        {
            World w = Open("qi"); Assert.That(new Guide(w, Capital).Now.Text, Does.Contain("臨淄")); Assert.That(new Guide(Open("yan"), Capital).Now.Text, Does.Contain("薊"));
        }

        [Test]
        public void What_was_already_done_is_passed_over()
        {
            World w = Open("qin"); var g = new Guide(w); var e = new Eyes { Roamed = 500, Town = w.Seat("qin").Place };
            Assert.That(w.Build(e.Town, World.Farm), Is.Null); Assert.That(w.Hire(e.Town, "ji"), Is.Null);
            Assert.That(g.Look(e), Is.True); Assert.That(g.At, Is.EqualTo(Pick), "前四步都做過了");
            Walk(w, First(w, "qin")); Assert.That(g.Look(e), Is.True); Assert.That(g.At, Is.EqualTo(Heroes), "走過了，當然也選過了");
        }

        [Test]
        public void A_sheet_looked_at_early_counts_and_so_does_a_season_that_passed()
        {
            World w = Open("wei"); var g = new Guide(w, Pick);
            g.Look(new Eyes { Sheet = Guide.HeroSheet }); g.Look(new Eyes { Sheet = Guide.CourtSheet }); w.EndSeason();
            Walk(w, First(w, "wei")); Assert.That(g.Look(new Eyes()), Is.True); Assert.That(g.At, Is.EqualTo(Win), "武將和外交都看過，也過了一季");
        }

        [Test]
        public void Without_an_army_the_two_army_steps_are_passed_over()
        {
            World w = Open("han"); foreach (Host h in w.HostsOf("han").ToArray()) w.Hosts.Remove(h);
            var g = new Guide(w, Pick); Assert.That(g.Look(new Eyes()), Is.True); Assert.That(g.At, Is.EqualTo(Heroes));
            World lost = Open("han"); var half = new Guide(lost, March); foreach (Host h in lost.HostsOf("han").ToArray()) lost.Hosts.Remove(h);
            Assert.That(half.Look(new Eyes { Host = 1 }), Is.True, "教到一半，軍隊被打掉"); Assert.That(half.At, Is.EqualTo(Heroes));
        }

        [Test]
        public void An_army_that_cannot_move_does_not_hold_it_up()
        {
            World w = Open("han"); foreach (Host h in w.HostsOf("han")) h.Points = 0;
            var g = new Guide(w, March); Assert.That(g.Look(new Eyes()), Is.True, "這一季都不能再動了"); Assert.That(g.At, Is.EqualTo(Heroes));
            World shut = Open("han"); foreach (Town t in shut.TownsOf("han")) shut.Declare("wei", "han"); shut.Season = 2;
            Host mine = First(shut, "han"), foe = First(shut, "wei"); foreach (Host h in shut.HostsOf("han").Where(h => h != mine).ToArray()) shut.Hosts.Remove(h);
            foe.Siege = shut.TownAt(mine).Place; g = new Guide(shut, March); Assert.That(shut.Besieged(shut.TownAt(mine))); Assert.That(g.Look(new Eyes()), Is.True, "被圍在城裡，出不去");
        }

        [Test]
        public void With_no_money_it_does_not_ask_to_build_or_hire()
        {
            World w = Open("zhao"); Of(w, "zhao").Gold = 0;
            var g = new Guide(w, Build); Assert.That(g.Look(new Eyes()), Is.True); Assert.That(g.At, Is.EqualTo(Pick));
        }

        [Test]
        public void Doing_something_else_never_goes_back()
        {
            World w = Open("chu"); var g = new Guide(w); var e = new Eyes(); int was = 0;
            for (int i = 0; i < Steps; i++) { Do(w, g, e); e.Town = e.Host = -1; g.Look(e); Assert.That(g.At, Is.GreaterThanOrEqualTo(was)); was = g.At; if (g.At == Capital || g.At == Pick) { Do(w, g, e); g.Look(e); } if (g.Now == null) break; }
            g = new Guide(w, Courts); foreach (Town t in w.TownsOf("chu").ToArray()) { t.Queue.Clear(); t.Building = 0; }
            Assert.That(g.Look(new Eyes()), Is.False); Assert.That(g.At, Is.EqualTo(Courts));
        }

        [Test]
        public void Every_step_can_be_skipped_and_the_end_is_the_end()
        {
            World w = Open("yan"); var g = new Guide(w);
            for (int i = 0; i < Steps; i++) { Assert.That(g.At, Is.EqualTo(i)); g.Skip(); }
            Assert.That(g.Now, Is.Null); g.Skip(); Assert.That(g.Now, Is.Null); Assert.That(g.At, Is.EqualTo(Steps)); Assert.That(g.Look(new Eyes { Roamed = 9999 }), Is.False);
            Assert.That(new Guide(w, 99).Now, Is.Null, "記錄壞掉也不會出錯"); Assert.That(new Guide(w, -5).At, Is.EqualTo(0));
        }

        [Test]
        public void It_can_be_picked_up_in_another_game_halfway()
        {
            for (int at = 0; at < Steps; at++)
            {
                World w = Open("qi"); Peaceful(w, 30); var g = new Guide(w, at); var e = new Eyes();
                for (int i = 0; i < 12 && g.Now != null; i++) { g.Look(e); if (g.Now != null) Do(w, g, e); }
                Assert.That(g.Now, Is.Null, $"從第 {at + 1} 步接著教，走得完");
            }
        }

        [Test]
        public void A_realm_that_lost_everything_does_not_break_it()
        {
            World w = Open("han"); foreach (Town t in w.TownsOf("han").ToArray()) w.Capture(t, "wei", null);
            for (int at = 0; at <= Steps; at++) { var g = new Guide(w, at); g.Look(new Eyes()); Assert.That(g.Now == null || g.Now.Text.Length > 0); }
        }

        [Test]
        public void Looking_changes_nothing()
        {
            World w = Open("qin"); string was = SaveFile.Write(w); var g = new Guide(w);
            for (int i = 0; i < Steps; i++) { g.Look(new Eyes()); g.Skip(); }
            Assert.That(SaveFile.Write(w), Is.EqualTo(was));
        }
    }
}
