using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.DealTests;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>一國獨大、合縱、連橫。</summary>
    public class LeagueTests
    {
        private static Troop Guards(World w) => new Troop { Id = w.NextId++, Type = "ruishi", N = Army.UnitSize("ruishi") };
        /// <summary>秦一國獨大：多五座城，三支滿編的大軍，養得起；別國的兵剩一半。</summary>
        internal static World Loom(string player = "")
        {
            World w = Open(player);
            foreach (string n in new[] { "宜陽", "平陽", "安邑", "少梁", "雕陰" }) At(w, n).Realm = "qin";
            foreach (Host h in w.Hosts) if (h.Realm != "qin") foreach (Troop t in h.Troops) t.N /= 2;
            for (int i = 0; i < 2; i++) w.Hosts.Add(new Host { Id = w.NextId++, Realm = "qin", Cell = World.CellOf(At(w, "咸陽").Place), Guard = World.GuardFull });
            foreach (Host h in w.HostsOf("qin")) while (h.Troops.Count < Army.MaxUnits) h.Troops.Add(Guards(w));
            w.Of("qin").Gold = 60000;
            w.Judge();
            return w;
        }
        /// <summary>大家都怕秦、願意合縱的局面。</summary>
        private static World Afraid(string player = "") { World w = Loom(player); foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -40); return w; }
        private static string Members(World w) => string.Join(" ", w.Union.Members.OrderBy(m => m));
        private static Term[] L(params Term[] t) => t;

        /* ---- 獨大 ---- */

        [Test]
        public void One_realm_looms_only_when_far_ahead_and_big()
        {
            World w = Open(); w.Judge(); Assert.That(w.Feared, Is.Null, "開局沒有誰獨大");
            w = Loom(); Assert.That((w.Feared, w.Lead().Who), Is.EqualTo(("qin", "qin"))); Assert.That(w.Lead().Times, Is.GreaterThan(1.4));
            Assert.That((w.Regard("wei", "qin"), w.Regard("qin", "wei"), w.Regard("wei", "han")), Is.EqualTo((-20, 0, 0)), "消息一出，大家對他馬上起戒心"); w.Judge(); Assert.That(w.Regard("wei", "qin"), Is.EqualTo(-20), "只有一次");
            Assert.That(w.News.Any(n => n.Text.Contains("秦") && n.Text.Contains("獨大"))); Assert.That(w.Motives("wei", "qin"), Does.Contain(("獨大", -40))); Assert.That(w.Motives("wei", "han").Any(m => m.Why == "獨大"), Is.False);
            // 1.2 倍以上都還算，掉下去才不算；再回到 1.3 倍也不會又算
            int steps = 0; void Cut() { Host h = w.HostsOf("qin").First(x => x.Troops.Count > 0); h.Troops.RemoveAt(h.Troops.Count - 1); }
            for (; w.Lead().Who == "qin" && w.Lead().Times >= 1.2; steps++) { w.Judge(); Assert.That(w.Feared, Is.EqualTo("qin"), $"{w.Lead().Times:F2} 倍"); Cut(); }
            Assert.That(steps, Is.GreaterThan(3)); w.Judge(); Assert.That(w.Feared, Is.Null);
            while (w.Lead().Times < 1.25) First(w, "qin").Troops.Add(Guards(w));
            Assert.That(w.Lead().Times, Is.LessThan(1.4)); w.Judge(); Assert.That(w.Feared, Is.Null);
            // 城不夠多，國力再強也不算
            w = Loom(); w.Feared = null; foreach (string n in new[] { "宜陽", "平陽", "安邑" }) At(w, n).Realm = "zhou"; Assert.That(w.Lead().Times, Is.GreaterThan(1.4)); w.Judge(); Assert.That(w.Feared, Is.Null);
        }

        /* ---- 合縱 ---- */

        [Test]
        public void A_league_needs_someone_to_fear_and_three_who_dare()
        {
            World w = Open(); foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -60);
            Assert.That(w.Rally("wei"), Does.Contain("獨大")); Assert.That(w.Union, Is.Null);
            w = Afraid(); Assert.That(w.Rally("qin"), Is.Not.Null, "合縱就是要對付他");
            foreach (string r in new[] { "han", "zhao", "qi", "yan" }) w.Nudge(r, "qin", 140);
            Assert.That(w.Eager("wei"), Is.EqualTo(new[] { "chu" })); Assert.That(w.Rally("wei"), Does.Contain("3 國").And.Contain("楚")); Assert.That(w.Union, Is.Null);
            w.Nudge("han", "qin", -140); Assert.That(w.Rally("wei"), Is.Null);
            Assert.That((w.Union.Target, Members(w), w.Union.Since), Is.EqualTo(("qin", "chu han wei", 0))); Assert.That(w.Rally("chu"), Does.Contain("已經"));
            Assert.That(w.News.Last().Text, Does.Contain("合縱").And.Contain("魏").And.Contain("韓").And.Contain("楚").And.Contain("秦"));
            // 只剩三個大國時，兩國就能合縱
            w = Afraid(); foreach (string r in new[] { "zhao", "qi", "yan", "chu" }) { foreach (Town t in w.TownsOf(r).ToArray()) t.Realm = "qin"; w.Hosts.RemoveAll(h => h.Realm == r); w.Of(r).Dead = true; }
            Assert.That(w.Rally("wei"), Is.Null); Assert.That(Members(w), Is.EqualTo("han wei"));
        }

        [Test]
        public void Members_at_war_with_the_giant_fight_harder()
        {
            World w = Afraid(); double Drill(string realm) => w.SideOf(First(w, realm)).Drill;
            Assert.That(w.Rally("wei"), Is.Null); Assert.That((Drill("wei"), Drill("qin")), Is.EqualTo((0.0, 0.0)), "還沒開戰"); w.Declare("wei", "qin");
            Assert.That(Drill("wei"), Is.EqualTo(World.Fury).Within(1e-9)); Assert.That(w.SideOf(At(w, "大梁")).Drill, Is.EqualTo(World.Fury).Within(1e-9), "守城也算"); Assert.That((Drill("han"), Drill("qin")), Is.EqualTo((0.0, 0.0)), "還沒跟進的、獨大的那國都沒有");
            w.Of("wei").Done |= 1 << Laws.Ranks; Assert.That(Drill("wei"), Is.EqualTo(World.Fury + .03).Within(1e-9)); w.Quit("wei"); Assert.That(Drill("wei"), Is.EqualTo(.03).Within(1e-9), "退出就沒有了");
        }

        [Test]
        public void Joining_stops_their_wars_and_opens_their_roads()
        {
            World w = Afraid("yan"); w.Declare("wei", "han"); w.Declare("chu", "wei"); w.Declare("zhao", "yan"); w.EndSeason(); w.Pending.Clear();
            foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -100);
            Assert.That(w.Rally("wei"), Is.Null); Assert.That(Members(w), Is.EqualTo("chu han qi wei zhao"), "玩家要自己答應，不會被拉進去");
            Assert.That((w.AtWar("wei", "han"), w.AtWar("wei", "chu"), w.AtWar("zhao", "yan")), Is.EqualTo((false, false, true)));
            Assert.That((w.Kin("wei", "zhao"), w.Passable("wei", "zhao"), w.Passable("wei", "yan"), w.Bound("wei", "zhao", Treaty.Ally)), Is.EqualTo((true, true, false, false)));
            Assert.That(w.Declare("wei", "zhao"), Does.Contain("合縱")); Assert.That(w.AtWar("wei", "zhao"), Is.False); Assert.That(w.Motives("wei", "zhao"), Does.Contain(("一起合縱", 20)));
            // 硬要打：信用掉 40，自己也不在合縱裡了
            int trust = w.Of("wei").Trust; Assert.That(w.Declare("wei", "zhao", true), Is.Null); Assert.That((w.Of("wei").Trust, w.InUnion("wei"), w.InUnion("zhao")), Is.EqualTo((trust - 40 - (w.Between("wei", "zhao").Signed.Any(x => x) ? 1 : 0), false, true)));
        }

        [Test]
        public void When_one_member_fights_the_giant_the_others_must_follow()
        {
            World w = Afraid("chu"); Assert.That(w.Rally("chu"), Is.Null); Assert.That(w.Calls, Is.Empty);
            w.Between("yan", "qin").TruceUntil = 5;
            w.Declare("qin", "wei");
            Assert.That(w.Calls.Select(c => (c.Who, c.Foe, c.For, c.Until)), Is.EquivalentTo(new[] { ("chu", "qin", "wei", 2), ("han", "qin", "wei", 2), ("zhao", "qin", "wei", 2), ("qi", "qin", "wei", 2) }), "燕和秦還在停戰，不用去");
            Assert.That(w.News.Any(n => n.Text.Contains("合縱") && n.Text.Contains("出兵")));
            int trust = w.Of("han").Trust; w.Declare("chu", "qin"); w.Declare("zhao", "qin"); w.EndSeason(); w.EndSeason(); w.Pending.Clear(); Assert.That((w.InUnion("han"), w.InUnion("chu")), Is.EqualTo((true, true)));
            w.EndSeason(); w.Pending.Clear();
            Assert.That((w.InUnion("chu"), w.InUnion("zhao"), w.InUnion("han"), w.InUnion("qi"), w.InUnion("yan")), Is.EqualTo((true, true, false, false, true)), "兩季還沒出兵的就不算同盟了");
            Assert.That(trust - w.Of("han").Trust, Is.InRange(13, 15)); Assert.That(w.News.Any(n => n.Text.Contains("韓") && n.Text.Contains("沒有出兵")));
            // 停戰期滿，燕也要去
            while (w.Season < 5) { w.EndSeason(); w.Pending.Clear(); }
            Assert.That(w.Calls.Select(c => (c.Who, c.Until)), Is.EqualTo(new[] { ("yan", 7) }));
        }

        [Test]
        public void Leaving_costs_trust_and_closes_the_door_for_eight_seasons()
        {
            World w = Afraid(); w.Rally("wei"); int trust = w.Of("han").Trust, mind = w.Regard("wei", "han");
            Assert.That(w.Quit("han"), Is.Null); Assert.That((w.InUnion("han"), w.Of("han").Trust, w.Regard("wei", "han")), Is.EqualTo((false, trust - 15, mind - 10))); Assert.That(w.Quit("han"), Is.Not.Null);
            Assert.That(w.NoEnlist("han", "wei"), Does.Contain("8 季")); Assert.That(w.Propose(World.Invite("wei", "han")), Is.Not.Null);
            w.Season += 8; Assert.That(w.NoEnlist("han", "wei"), Is.Null); Assert.That(w.Propose(World.Invite("wei", "han")), Is.Null); Assert.That(w.InUnion("han"));
            foreach (string r in w.Union.Members.Skip(1).ToArray()) w.Quit(r); Assert.That(w.Union, Is.Null, "只剩一國就散了");
        }

        [Test]
        public void The_league_ends_with_the_danger()
        {
            World w = Afraid(); w.Rally("wei"); string[] was = w.Union.Members.ToArray();
            foreach (Host h in w.HostsOf("qin")) h.Troops.Clear(); foreach (string n in new[] { "宜陽", "平陽", "安邑", "少梁", "雕陰" }) At(w, n).Realm = "wei";
            for (int i = 0; i < 3; i++) { w.EndSeason(); Assert.That((w.Feared == "qin", w.Union != null), Is.EqualTo((false, true)), $"第 {i + 1} 季"); }
            w.EndSeason(); Assert.That(w.Union, Is.Null, "四季不再獨大就散"); Assert.That(w.News.Any(n => n.Text.Contains("合縱") && n.Text.Contains("散")));
            foreach (string a in was) foreach (string b in was) if (a != b) Assert.That(w.Breaks(a, b), Does.Contain("4 季"), "散了以後四季內互不宣戰");
            // 對象亡了也散；成員亡了就少一國
            w = Afraid(); w.Rally("wei"); foreach (Town t in w.TownsOf("han").ToArray()) w.Capture(t, "qin", null); Assert.That((w.Of("han").Dead, w.InUnion("han"), w.Union != null), Is.EqualTo((true, false, true)));
            foreach (Town t in w.TownsOf("qin").ToArray()) w.Capture(t, "zhao", null); Assert.That((w.Of("qin").Dead, w.Union, w.Feared), Is.EqualTo((true, (League)null, (string)null)));
        }

        /* ---- 誰肯加入 ---- */

        [Test]
        public void Friends_of_the_giant_stay_out_unless_paid()
        {
            World w = Afraid(); Deal ask = World.Invite("wei", "han");
            Assert.That(Regent.Balance(w, ask, "han"), Is.GreaterThanOrEqualTo(0));
            w.Nudge("han", "qin", 80); int need = -Regent.Balance(w, ask, "han"); Assert.That(need, Is.InRange(50, 900));
            ask.Give.Add(T(Good.Gold, need - 1)); w.Rally("wei"); Assert.That(w.InUnion("han"), Is.False); Assert.That(w.Propose(ask), Is.Not.Null); ask.Give[0].N++; Assert.That(w.Propose(ask), Is.Null); Assert.That(w.InUnion("han"));
            w = Afraid(); w.Sign("han", "qin", Treaty.Ally); Assert.That(w.NoEnlist("han", "wei"), Does.Contain("解除")); w.Rally("wei"); Assert.That(w.InUnion("han"), Is.False);
            w = Afraid(); w.Submit("han", "qin"); Assert.That(w.NoEnlist("han", "wei"), Does.Contain("解除"));
        }

        [Test]
        public void The_player_is_asked_and_may_refuse_or_make_up_the_number()
        {
            World w = Afraid("chu"); foreach (string r in new[] { "zhao", "qi", "yan" }) w.Nudge(r, "qin", 140);
            Assert.That(w.Rally("wei"), Does.Contain("3 國"), "魏、韓兩國還不夠"); Deal ask = World.Invite("wei", "chu");
            Assert.That(w.Propose(ask), Is.Null); Assert.That((w.Asks.Count, w.Union), Is.EqualTo((1, (League)null))); Assert.That(w.Answer(ask, false), Is.Null); Assert.That(w.Union, Is.Null);
            w.Propose(ask); Assert.That(w.Answer(ask, true), Is.Null); Assert.That(Members(w), Is.EqualTo("chu han wei"), "加上玩家剛好三國");
            w = Afraid("chu"); w.Rally("wei"); Assert.That(w.InUnion("chu"), Is.False); w.Declare("wei", "chu"); ask = World.Invite("wei", "chu"); Assert.That(w.Bars(ask), Is.Null, "加入就停戰"); w.Propose(ask); w.Answer(ask, true); Assert.That((w.InUnion("chu"), w.AtWar("wei", "chu")), Is.EqualTo((true, false)));
        }

        [Test]
        public void Hating_the_giant_is_reason_enough_to_join_but_nobody_pays_to_get_in()
        {
            World w = Afraid(); w.Of("han").Gold = 5000; w.Nudge("han", "qin", -200); Deal ask = World.Invite("wei", "han");
            Assert.That(Regent.Balance(w, ask, "han"), Is.Zero); Assert.That(Regent.Square(w, ask).Take.Single().Kind, Is.EqualTo(Good.Join)); ask.Take.Add(T(Good.Gold, 50)); Assert.That(w.Propose(ask), Is.Not.Null, "他自己也想加入，但是不會倒貼錢");
        }

        [Test]
        public void An_alliance_agreed_together_with_joining_is_signed_even_in_the_middle_of_a_war()
        {
            World w = Afraid("chu"); w.Of("chu").Gold = 3000; w.Declare("chu", "wei"); w.EndSeason(); w.Pending.Clear();
            Deal d = Regent.Square(w, D("chu", "wei", L(T(Good.Ally)), null, L(T(Good.Join)))); Assert.That(d, Is.Not.Null); Assert.That(w.Propose(d), Is.Null);
            Assert.That((w.AtWar("chu", "wei"), w.Leagued("chu", "wei"), w.Between("chu", "wei").Signed[(int)Treaty.Ally]), Is.EqualTo((false, true, true)), "付了錢的同盟不能悄悄不見");
        }

        [Test]
        public void Both_sides_writing_down_the_same_league_do_not_join_it_twice()
        {
            // 一起發起，兩邊都寫「加入合縱」：同一國記兩次的合縱，存了檔就讀不回來
            World w = Afraid("chu"); Deal both = D("chu", "wei", null, L(T(Good.Join)), L(T(Good.Join))); Assert.That(w.Bars(both), Does.Contain("一邊")); Assert.That(w.Seal(both), Is.Not.Null); Assert.That(w.Union, Is.Null);
            Assert.That(w.Seal(D("chu", "wei", null, L(T(Good.Join)))), Is.Null); Assert.That(w.Union.Members, Is.Unique); Assert.That(SaveFile.Read(SaveFile.Write(w), out _), Is.Not.Null);
            // 剛要聯手，就不能同時約好去打別人；打獨大的那一國可以
            w = Afraid("chu"); Assert.That(w.Bars(D("chu", "wei", null, L(T(Good.Join), T(Good.War, 0, "zhao")))), Does.Contain("合縱")); Assert.That(w.Bars(D("chu", "wei", null, L(T(Good.Join), T(Good.War, 0, "qin")))), Is.Null);
        }

        [Test]
        public void An_offer_that_no_longer_makes_sense_is_dropped_when_the_season_turns()
        {
            World w = Afraid("chu"); Deal ask = World.Invite("wei", "chu"), trade = D("han", "chu", L(T(Good.Trade))); Assert.That(w.Propose(ask), Is.Null); Assert.That(w.Propose(trade), Is.Null); Assert.That(w.Asks.Count, Is.EqualTo(2));
            foreach (Host h in w.HostsOf("qin")) h.Troops.Clear(); w.EndSeason(); w.Pending.Clear();
            Assert.That(w.Feared, Is.Null); Assert.That(w.Asks, Is.EqualTo(new[] { trade }), "已經沒有誰獨大，也就不必合縱了；別的提議還在");
        }

        [Test]
        public void The_news_say_which_wars_a_league_puts_an_end_to()
        {
            World w = Afraid("yan"); w.Of("han").Away = 1; w.Declare("chu", "wei"); w.Declare("han", "wei"); w.EndSeason(); w.Pending.Clear(); foreach (string r in States.Order) if (r != "qin") w.Nudge(r, "qin", -100);
            w.Of("han").Away = 9; Assert.That(w.Rally("wei"), Is.Null); Assert.That(w.News.Last().Text, Does.Contain("合縱").And.Contain("彼此停戰")); Assert.That(w.AtWar("wei", "han"));
            w.Of("han").Away = 0; Assert.That(w.Seal(World.Invite("wei", "han")), Is.Null); Assert.That(w.News.Last().Text, Is.EqualTo("韓加入合縱，對付秦，和魏停戰"));
            w = Afraid("yan"); w.Rally("wei"); Assert.That(w.News.Last().Text, Does.Not.Contain("停戰"));
        }

        /* ---- 連橫 ---- */

        [Test]
        public void The_giant_can_buy_one_member_out()
        {
            World w = Afraid(); w.Rally("wei"); foreach (string m in w.Union.Members.ToArray()) w.Declare(m, "qin"); w.EndSeason(); w.Pending.Clear();
            Assert.That(Regent.WantsPeace(w, "han", "qin"), Is.False, "韓一國打不過，六國一起就打得過"); Assert.That(Regent.WantsPeace(w, "qin", "han"), Is.False);
            Assert.That(w.Bars(D("qin", "wei", L(T(Good.Truce)))), Does.Contain("合縱"), "和對象停戰就要退出");
            Assert.That(w.Bars(D("qin", "wei", null, null, L(T(Good.Quit)))), Does.Contain("停戰"));
            Deal d = D("qin", "wei", L(T(Good.Truce)), null, L(T(Good.Quit))); Assert.That(w.Bars(d), Is.Null); Assert.That(Regent.Weigh(w, d, "wei").Any(x => x.What == "退出合縱" && x.Points < -400));
            int need = -Regent.Balance(w, d, "wei"); Assert.That(need, Is.InRange(6400, 14000), "秦有六萬金，光這一點就多要六千"); d.Give.Add(T(Good.Gold, need - 1)); Assert.That(w.Propose(d), Is.Not.Null); d.Give[0].N = need; Assert.That(w.Propose(d), Is.Null);
            Assert.That((w.InUnion("wei"), w.InUnion("han"), w.AtWar("wei", "qin"), w.AtWar("han", "qin"), w.Breaks("qin", "wei")), Is.EqualTo((false, true, false, true, "停戰（還有 8 季）")));
            // 還沒開戰的，退出也一樣停戰八季
            w = Afraid(); w.Rally("wei"); d = D("qin", "zhao", null, L(T(Good.Gold, 100)), L(T(Good.Quit))); Assert.That(w.Seal(d), Is.Null); Assert.That((w.InUnion("zhao"), w.Breaks("zhao", "qin")), Is.EqualTo((false, "停戰（還有 8 季）")));
            Assert.That(w.Bars(D("wei", "chu", null, null, L(T(Good.Quit)))), Is.Not.Null, "只有對象能要他退出"); Assert.That(w.Bars(D("qin", "zhao", null, null, L(T(Good.Quit)))), Is.Not.Null, "已經不在合縱裡");
        }

        [Test]
        public void Money_flows_both_ways_for_joining_and_leaving()
        {
            World w = Afraid("chu"); w.Rally("wei");
            Deal join = World.Invite("wei", "chu"); Assert.That(Regent.Balance(w, join, "wei"), Is.GreaterThan(50), "多一國加入值錢");
            w.Seal(join); Deal quit = D("chu", "qin", null, L(T(Good.Quit))); int worth = Regent.Balance(w, quit, "qin"); Assert.That(worth, Is.InRange(200, 4000), "對象願意出錢");
            w.Of("qin").Gold = 9000; quit.Take.Add(T(Good.Gold, worth / 2)); Assert.That(w.Propose(quit), Is.Null); Assert.That(w.InUnion("chu"), Is.False);
        }

        /* ---- 稱霸 ---- */

        [Test]
        public void Capitals_of_vassals_count_toward_hegemony()
        {
            World w = Open("qin"); foreach (Town t in w.Towns.Where(t => t.Realm != "qin" && !World.Capital(t)).Take(13).ToArray()) t.Realm = "qin";
            Assert.That(w.TownsOf("qin").Count(), Is.GreaterThanOrEqualTo(16)); w.EndSeason(); Assert.That(w.Streak, Is.Zero);
            foreach (string r in new[] { "wei", "han" }) { w.Nudge(r, "qin", 0); Assert.That(w.Submit(r, "qin"), Is.Null); }
            w.EndSeason(); Assert.That(w.Streak, Is.EqualTo(1)); w.Unbind("qin", "han"); w.EndSeason(); Assert.That(w.Streak, Is.Zero);
        }
    }
}
