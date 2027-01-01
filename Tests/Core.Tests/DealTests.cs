using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>談判：一份提議合不合法、成交後發生什麼事、對方願不願意。</summary>
    public class DealTests
    {
        internal static Term T(Good kind, int n = 0, string who = null) => new Term { Kind = kind, N = n, Who = who };
        private static Term Of(World w, string town) => T(Good.Town, At(w, town).Place);
        internal static Deal D(string from, string to, Term[] both = null, Term[] give = null, Term[] take = null) =>
            new Deal { From = from, To = to, Both = (both ?? new Term[0]).ToList(), Give = (give ?? new Term[0]).ToList(), Take = (take ?? new Term[0]).ToList() };
        private static Term[] L(params Term[] t) => t;
        private static int Side(World w, Deal d) => Regent.Balance(w, d, d.To);

        /* ---- 合不合法 ---- */

        [Test]
        public void Every_impossible_term_has_a_reason()
        {
            World w = Open();
            void No(string why, Deal d) { string said = w.Bars(d); Assert.That(said, Is.Not.Null, why); Assert.That(w.Propose(d), Is.EqualTo(said), why); Assert.That(w.Seal(d), Is.EqualTo(said), why); }
            int gold = w.Of("qin").Gold;
            No("什麼都沒寫", D("qin", "wei")); No("和自己談", D("qin", "qin", L(T(Good.Trade)))); No("小國", D("qin", "song", L(T(Good.Trade)))); No("小國", D("qin", "song", null, L(T(Good.Gold, 50))));
            No("沒有這麼多金", D("qin", "wei", null, L(T(Good.Gold, gold + 1)))); No("負的", D("qin", "wei", null, L(T(Good.Gold, -5)))); No("對方沒有這麼多", D("qin", "wei", null, null, L(T(Good.Gold, 5000)))); No("沒有這麼多糧", D("qin", "wei", null, L(T(Good.Grain, 301))));
            No("給都城", D("qin", "wei", null, L(Of(w, "咸陽")))); No("不是自己的城", D("qin", "wei", null, L(Of(w, "安邑")))); No("不接壤的城", D("qin", "wei", null, L(Of(w, "狄道")))); No("同一座城給兩次", D("qin", "chu", null, L(Of(w, "商"), Of(w, "商"))));
            No("沒在打仗", D("qin", "wei", L(T(Good.Truce)))); No("不接壤不能互市", D("qin", "yan", L(T(Good.Trade)))); No("寫兩次", D("qin", "wei", L(T(Good.Trade), T(Good.Trade))));
            No("放錯欄", D("qin", "wei", L(T(Good.Gold, 5)))); No("放錯欄", D("qin", "wei", null, L(T(Good.Trade))));
            No("正在帶兵的人", D("qin", "wei", null, L(T(Good.Hostage, 0, "商鞅")))); No("別國的人", D("qin", "wei", null, L(T(Good.Hostage, 0, "田盼")))); No("沒有這個人", D("qin", "wei", null, L(T(Good.Hostage, 0, "誰"))));
            No("向對方宣戰", D("qin", "wei", null, L(T(Good.War, 0, "wei")))); No("小國不用幫忙打", D("qin", "wei", null, L(T(Good.War, 0, "song")))); No("沒有合縱", D("qin", "wei", null, null, L(T(Good.Quit))));
            w.Sign("qin", "chu", Treaty.Trade); No("和要打的國家有約", D("qin", "wei", null, L(T(Good.War, 0, "chu")))); No("已經有約", D("qin", "chu", L(T(Good.Trade))));
            No("稱臣就包含同盟了", D("qin", "wei", L(T(Good.Ally)), null, L(T(Good.Vassal)))); No("兩邊都稱臣", D("qin", "wei", null, L(T(Good.Vassal)), L(T(Good.Vassal))));
            First(w, "chu").Siege = At(w, "商").Place; No("被圍的城", D("qin", "chu", null, L(Of(w, "商")))); First(w, "chu").Siege = -1;
            foreach (string n in new[] { "雍", "狄道", "咸陽" }) At(w, n).Realm = "zhao"; No("最後一座城", D("qin", "chu", null, L(Of(w, "商"))));
            w = Open(); w.Declare("qin", "wei"); w.EndSeason(); No("打仗時要先停戰", D("qin", "wei", L(T(Good.Trade)))); No("打仗時要先停戰", D("qin", "wei", null, L(T(Good.Gold, 100))));
            Assert.That(w.Bars(D("qin", "wei", L(T(Good.Truce), T(Good.Trade)), L(T(Good.Gold, 100), T(Good.Hostage, 0, "公孫壯")))), Is.Null, "和停戰一起談就可以");
            w.Of("yan").Dead = true; No("亡了", D("qin", "yan", L(T(Good.Pass))));
        }

        /* ---- 成交 ---- */

        [Test]
        public void A_sealed_deal_does_everything_it_says()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason();
            int a = w.Of("qin").Gold, b = w.Of("wei").Gold, f = w.Of("qin").Grain, g = w.Of("wei").Grain;
            Assert.That(w.Seal(D("qin", "wei", L(T(Good.Trade), T(Good.Pass), T(Good.Truce)), L(T(Good.Gold, 120), T(Good.Hostage, 0, "公孫壯")), L(T(Good.Grain, 90), T(Good.War, 0, "han")))), Is.Null);
            Assert.That((w.Of("qin").Gold - a, w.Of("wei").Gold - b, w.Of("qin").Grain - f, w.Of("wei").Grain - g), Is.EqualTo((-120, 120, 90, -90)));
            Assert.That((w.AtWar("qin", "wei"), w.Bound("qin", "wei", Treaty.Trade), w.Bound("qin", "wei", Treaty.Pass), w.AtWar("wei", "han")), Is.EqualTo((false, true, true, true)));
            Assert.That((w.Who("公孫壯").Holder, w.Who("公孫壯").Pledge), Is.EqualTo(("wei", true)));
            w = Open(); Assert.That(w.Seal(D("wei", "qin", null, L(T(Good.Vassal)))), Is.Null); Assert.That(w.LordOf("wei"), Is.EqualTo("qin"));
            w = Open(); Assert.That(w.Seal(D("wei", "qin", null, null, L(T(Good.Vassal)))), Is.Null); Assert.That(w.LordOf("qin"), Is.EqualTo("wei"));
        }

        [Test]
        public void A_ceded_town_changes_hands_in_good_order()
        {
            World w = Open("wei"); Town t = At(w, "商"); Host h = First(w, "qin"); Hero k = w.Who("公子虔");
            t.Keeper = k; h.Cell = World.CellOf(t.Place); w.Build(t.Place, World.Farm); w.Build(t.Place, World.Wall); w.Hire(t.Place, "ji"); int people = t.People; t.Level[World.Market] = 2;
            Assert.That(w.Seal(D("qin", "chu", null, L(Of(w, "商")), L(T(Good.Gold, 300)))), Is.Null);
            Assert.That((t.Realm, t.Keeper, k.Realm, t.Building, t.Queue.Count, t.Coming.Count, t.Level[World.Market]), Is.EqualTo(("chu", (Hero)null, "qin", 0, 0, 0, 2)));
            Assert.That(t.People, Is.EqualTo(people + 80), "還沒入伍的新兵回家種田"); Assert.That(t.Watch.Sum(x => x.N), Is.GreaterThan(0));
            Assert.That(w.TownAt(h)?.Realm, Is.EqualTo("qin"), "駐軍退回自己的城"); Assert.That(w.AtWar("qin", "chu"), Is.False);
            Assert.That(w.News.Any(n => n.Text.Contains("割讓"))); Assert.That(w.HeroesOf("qin"), Does.Contain(k));
            int was = w.Regard("qin", "chu"); w.Seal(D("chu", "qin", null, L(Of(w, "商")))); Assert.That((t.Realm, w.Regard("qin", "chu") - was), Is.EqualTo(("qin", 25)), "歸還故土");
        }

        [Test]
        public void Gifts_warm_the_other_court_but_only_so_much_each_season()
        {
            World w = Open(); w.Of("qin").Gold = 5000;
            w.Seal(D("qin", "yan", null, L(T(Good.Gold, 100)))); Assert.That(w.Regard("yan", "qin"), Is.EqualTo(5));
            w.Seal(D("qin", "yan", null, L(T(Good.Gold, 1000)))); Assert.That(w.Regard("yan", "qin"), Is.EqualTo(15));
            w.Seal(D("qin", "yan", null, L(T(Good.Gold, 1000)))); Assert.That(w.Regard("yan", "qin"), Is.EqualTo(15), "一季最多這樣");
            World r = SaveFile.Read(SaveFile.Write(w), out _); r.Seal(D("qin", "yan", null, L(T(Good.Gold, 1000)))); Assert.That(r.Regard("yan", "qin"), Is.EqualTo(15), "存檔再讀也一樣");
            w.EndSeason(); int was = w.Regard("yan", "qin"); w.Seal(D("qin", "yan", null, L(T(Good.Gold, 200)))); Assert.That(w.Regard("yan", "qin") - was, Is.EqualTo(10));
            w = Open(); w.Seal(D("qin", "wei", L(T(Good.Trade)), L(T(Good.Gold, 200)))); Assert.That(w.Regard("wei", "qin"), Is.Zero, "換條約的錢不算送禮");
        }

        /* ---- 秤 ---- */

        [Test]
        public void The_loser_welcomes_a_truce_and_the_winner_wants_to_be_paid()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason(); Camp(w, First(w, "qin"), "安邑");
            foreach (Host h in w.HostsOf("wei")) h.Troops.Clear();
            Deal truce = D("qin", "wei", L(T(Good.Truce)));
            Assert.That(Regent.Balance(w, truce, "wei"), Is.GreaterThan(0)); Assert.That(Regent.Balance(w, truce, "qin"), Is.LessThan(0));
            Assert.That(Regent.Weigh(w, truce, "qin").Sum(x => x.Points), Is.EqualTo(Regent.Balance(w, truce, "qin")), "每一項加起來就是總分");
            // 打贏的一方是電腦：補到剛好就答應，少一金就不肯
            w = Open("han"); w.Declare("qin", "wei"); w.EndSeason(); w.Of("qin").Gold = 9000;
            foreach (Host h in w.HostsOf("qin")) h.Troops.RemoveRange(4, h.Troops.Count - 4);
            int need = -Side(w, D("qin", "wei", L(T(Good.Truce)))); Assert.That(need, Is.InRange(200, 8000));
            Assert.That(w.Propose(D("qin", "wei", L(T(Good.Truce)), L(T(Good.Gold, need - 1)))), Is.Not.Null); Assert.That(w.AtWar("qin", "wei"));
            Assert.That(w.Propose(D("qin", "wei", L(T(Good.Truce)), L(T(Good.Gold, need)))), Is.Null); Assert.That(w.AtWar("qin", "wei"), Is.False);
        }

        [Test]
        public void Friendship_opens_doors_but_never_pays_for_itself()
        {
            World w = Open();
            foreach (int mind in new[] { -100, -50, 0, 25, 50, 100 })
            {
                w.Between("wei", "qin")?.Mind.Initialize(); w.Nudge("wei", "qin", -200); w.Nudge("wei", "qin", 100 + mind); Assert.That(w.Regard("wei", "qin"), Is.EqualTo(mind));
                foreach (Good g in new[] { Good.Trade, Good.Pass, Good.Ally }) Assert.That(Side(w, D("qin", "wei", L(T(g)))), Is.LessThanOrEqualTo(0), $"{g} {mind}：不會倒貼錢");
                Assert.That(Side(w, D("qin", "wei", L(T(Good.Trade)))) == 0, Is.EqualTo(mind >= 25), "互市有點交情就談得成");
                Assert.That(Side(w, D("qin", "wei", L(T(Good.Ally)))) == 0, Is.EqualTo(mind >= 50), "同盟要交情好");
            }
        }

        [Test]
        public void Broken_promises_make_every_treaty_dearer_and_an_envoy_smooths_the_way()
        {
            World w = Open(); Deal pass = D("qin", "wei", L(T(Good.Pass)));
            int fair = Side(w, pass); w.Of("qin").Trust = 30;
            Assert.That(Side(w, pass), Is.EqualTo(fair - 240)); w.Of("qin").Trust = 90; Assert.That(Side(w, pass), Is.EqualTo(fair)); w.Of("qin").Trust = 30;
            Hero h = w.Who("公孫壯"); h.Skill[Hero.Wit] = 90; w.Dispatch(h, "wei"); w.EndSeason(); w.Of("qin").Trust = 30;
            w.Nudge("wei", "qin", -w.Regard("wei", "qin")); Assert.That(Side(w, pass), Is.EqualTo(fair - 240 + 180));
            w.Of("qin").Trust = 70; w.Nudge("wei", "qin", 100); Assert.That(Side(w, pass), Is.Zero, "不會變成倒貼");
            Assert.That(Side(w, D("qin", "wei", null, null, L(T(Good.Gold, 10)))), Is.EqualTo(-10), "空手要錢，使者也沒辦法");
        }

        [Test]
        public void Buying_a_town_and_selling_it_back_always_loses()
        {
            World w = Open(); w.Of("qin").Gold = w.Of("chu").Gold = 90000; Town t = At(w, "宛");
            int buy = -Side(w, D("qin", "chu", null, null, L(Of(w, "宛"))));
            Assert.That(buy, Is.GreaterThan(3000)); Assert.That(w.Propose(D("qin", "chu", null, L(T(Good.Gold, buy)), L(Of(w, "宛")))), Is.Null); Assert.That(t.Realm, Is.EqualTo("qin"));
            int sell = Side(w, D("qin", "chu", null, L(Of(w, "宛")))); Assert.That(sell, Is.InRange(1000, buy * .6));
        }

        [Test]
        public void The_answer_says_what_is_missing_and_whether_gold_can_make_up_for_it()
        {
            World w = Open(); w.Of("qin").Gold = 5000; w.Of("wei").Gold = 1000; string Say(Deal d) => Regent.Reply(w, d).Say; bool Can(Deal d) => Regent.Reply(w, d).Even != null;
            Deal trade = D("qin", "wei", L(T(Good.Trade))); int lack = -Side(w, trade); Assert.That(lack, Is.GreaterThan(0)); Assert.That((Regent.Reply(w, trade).Yes, Say(trade), Can(trade)), Is.EqualTo((false, $"還差 {lack:N0} 金", true)));
            trade.Give.Add(T(Good.Gold, lack)); Assert.That((Regent.Reply(w, trade).Yes, Say(trade), Can(trade)), Is.EqualTo((true, "剛好肯", false)), "已經剛好，不用補");
            trade.Give[0].N = lack + 60; Assert.That((Regent.Reply(w, trade).Yes, Say(trade), Can(trade)), Is.EqualTo((true, "願意，還多 60 金", true)));
            Assert.That(Say(D("qin", "wei", null, L(T(Good.Gold, 100)))), Is.EqualTo("他們會收下")); Assert.That(Say(D("qin", "wei", null, L(T(Good.Gold, 100), T(Good.Grain, 40)))), Is.EqualTo("他們會收下"));
            // 要的金太多，改少就好；什麼都沒給就要錢，改多少都沒用
            Deal town = D("qin", "chu", null, L(Of(w, "商")), L(T(Good.Gold, 990))); w.Of("chu").Gold = 1000; Assert.That((Say(town), Can(town)), Is.EqualTo(("他們拿不出這麼多金", true)));
            foreach (Term[] want in new[] { L(T(Good.Gold, 50)), L(T(Good.Gold, 990)), L(T(Good.Grain, 50)) }) Assert.That((Say(D("qin", "wei", null, null, want)), want[0].Kind), Is.EqualTo((want[0].Kind == Good.Gold ? "他們不會白給" : $"還差 {-Side(w, D("qin", "wei", null, null, want)):N0} 金", want[0].Kind)));
            // 貴到我們付不起，和怎麼樣都不肯，是兩回事
            w.Of("qin").Gold = 10; Assert.That((Say(D("qin", "wei", L(T(Good.Trade)))), Can(D("qin", "wei", L(T(Good.Trade))))), Is.EqualTo(("我們的金全拿出來也不夠", false)));
            w.Of("qin").Gold = 5000; w.Of("wei").Prey = "qin"; Assert.That((Say(D("qin", "wei", L(T(Good.Trade)))), Can(D("qin", "wei", L(T(Good.Trade))))), Is.EqualTo(("怎麼補都不會答應", false)));
            Assert.That(Say(D("qin", "wei")), Is.EqualTo("還沒有開條件")); Assert.That(Say(D("qin", "wei", L(T(Good.Truce)))), Is.EqualTo("沒有在打仗"));
        }

        [Test]
        public void The_exact_price_can_be_worked_out()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason(); w.Of("qin").Gold = 9000; w.Of("wei").Gold = 5000;
            int Gold(List<Term> l) => l.Where(t => t.Kind == Good.Gold).Sum(t => t.N);
            Deal Priced(Deal d)      // 剛好肯，再少 1 金就不肯
            {
                string was = string.Join(" ", d.Give.Concat(d.Take).Select(t => $"{t.Kind}{t.N}")); Deal x = Regent.Square(w, d);
                Assert.That(x, Is.Not.Null); Assert.That(w.Bars(x), Is.Null); Assert.That(Side(w, x), Is.GreaterThanOrEqualTo(0));
                Assert.That(string.Join(" ", d.Give.Concat(d.Take).Select(t => $"{t.Kind}{t.N}")), Is.EqualTo(was), "原來那一份不動");
                Assert.That(Gold(x.Give) == 0 || Gold(x.Take) == 0, "不會又給又要"); int net = Gold(x.Give) - Gold(x.Take) - 1;
                List<Term> Rest(List<Term> l) => l.Where(t => t.Kind != Good.Gold).ToList();
                var less = new Deal { From = d.From, To = d.To, Both = d.Both, Give = Rest(d.Give), Take = Rest(d.Take) }; if (net != 0) (net > 0 ? less.Give : less.Take).Add(T(Good.Gold, Math.Abs(net)));
                Assert.That(w.Bars(less) != null || Side(w, less) < 0, "再少就不肯"); return x;
            }
            Assert.That(Side(w, D("qin", "wei", L(T(Good.Truce)))), Is.LessThan(0));
            int price = Gold(Priced(D("qin", "wei", L(T(Good.Truce)))).Give); Assert.That(price, Is.GreaterThan(0), "不夠就補");
            Assert.That(Gold(Priced(D("qin", "wei", L(T(Good.Truce)), L(T(Good.Gold, price + 700)))).Give), Is.EqualTo(price), "給太多就少給");
            Assert.That(Gold(Priced(D("qin", "wei", L(T(Good.Truce)), L(T(Good.Grain, 100), T(Good.Gold, 5)))).Give), Is.LessThan(price), "糧也算錢");
            Assert.That(Gold(Priced(D("qin", "chu", null, L(Of(w, "商")))).Take), Is.GreaterThan(0), "賣城可以要錢");
            w.Of("chu").Gold = 60; Assert.That(Gold(Priced(D("qin", "chu", null, L(Of(w, "商")))).Take), Is.LessThanOrEqualTo(60), "對方拿不出來的不要");
            Assert.That(Regent.Square(w, D("qin", "chu", null, L(T(Good.Gold, 100)))), Is.Null, "送禮沒有價錢可以算"); Assert.That(Regent.Square(w, D("qin", "wei", L(T(Good.Trade)))), Is.Null, "不成立的");
            Assert.That(Regent.Square(w, D("qin", "yan", null, null, L(T(Good.War, 0, "wei")))), Is.Null, "怎麼給都不肯");
            w.Of("qin").Gold = price - 1; Assert.That(Regent.Square(w, D("qin", "wei", L(T(Good.Truce)))), Is.Null, "錢不夠");
        }

        [Test]
        public void One_hostage_at_a_time_is_enough()
        {
            // 不然閒人送一堆過去，一個抵 80 金
            World w = Open(); Hero[] two = w.HeroesOf("qin").Take(2).ToArray(); foreach (Hero h in two) w.Appoint(h, -1, -1); w.EndSeason(); w.EndSeason();
            Assert.That(two.Select(h => w.NoLodge(h, "wei")), Is.All.Null); Term Send(int i) => T(Good.Hostage, 0, two[i].Name);
            Assert.That(w.Bars(D("qin", "wei", null, L(Send(0), Send(1)))), Does.Contain("一個")); Assert.That(w.Seal(D("qin", "wei", null, L(Send(0)))), Is.Null);
            Assert.That(w.Bars(D("qin", "wei", null, L(Send(1)))), Does.Contain(two[0].Name)); Assert.That(w.Bars(D("qin", "han", null, L(Send(1)))), Is.Null, "送去別國可以");
        }

        [Test]
        public void Nobody_promises_what_they_do_not_have()
        {
            World w = Open(); w.Of("wei").Gold = 700;
            Assert.That(w.Upkeep("wei"), Is.GreaterThan(400));
            Deal d = D("qin", "wei", null, L(Of(w, "商"), T(Good.Grain, 300)), L(T(Good.Gold, 650)));      // 給得再多，他們也不能掏空國庫
            At(w, "咸陽").Realm = "qin"; d.Give.RemoveAt(0); d.Give.Add(T(Good.Hostage, 0, "公孫壯")); w.Of("qin").Grain = 90000; d.Give[0].N = 80000;
            Assert.That(w.Bars(d), Is.Null); Assert.That(Side(w, d), Is.LessThan(-10000)); Assert.That(w.Propose(d), Is.Not.Null);
            d.Take[0].N = 300; Assert.That(Side(w, d), Is.GreaterThan(0));
        }

        [Test]
        public void Joining_a_war_costs_more_against_the_strong_and_the_friendly()
        {
            World w = Open(); Deal help = D("qin", "wei", null, null, L(T(Good.War, 0, "han")));
            int plain = Side(w, help); Assert.That(plain, Is.LessThan(0));
            w.Nudge("wei", "han", 60); Assert.That(Side(w, help), Is.LessThan(plain)); w.Nudge("wei", "han", -140); Assert.That(Side(w, help), Is.GreaterThan(plain));
            foreach (Host h in w.HostsOf("han")) h.Troops.Clear(); Assert.That(Side(w, help), Is.GreaterThan(plain));
            Assert.That(Side(w, D("qin", "wei", null, null, L(T(Good.War, 0, "yan")))), Is.LessThan(-10000), "打不到的不會答應");
        }

        [Test]
        public void A_beaten_realm_would_rather_submit_than_die()
        {
            World w = Open("qin"); Deal kneel = D("qin", "han", L(T(Good.Truce)), null, L(T(Good.Vassal)));
            Assert.That(Regent.Balance(w, D("qin", "han", null, null, L(T(Good.Vassal))), "han"), Is.LessThan(-2000), "好好的不會稱臣");
            w.Declare("qin", "han"); w.EndSeason(); foreach (Host h in w.HostsOf("han")) h.Troops.Clear(); Assert.That(Side(w, kneel), Is.LessThan(-2000), "大軍還沒來，不必低頭");
            Camp(w, First(w, "qin"), "宜陽"); Assert.That(Side(w, kneel), Is.GreaterThan(0)); Assert.That(w.Propose(kneel), Is.Null); Assert.That((w.LordOf("han"), w.AtWar("qin", "han")), Is.EqualTo(("qin", false)));
        }

        /* ---- 鑽不了的空子 ---- */

        /// <summary>秦打魏，已經開打；魏的每支軍隊只剩這麼多隊。</summary>
        private static World Losing(int left)
        {
            World w = Open("qin"); w.Declare("qin", "wei"); w.EndSeason(); w.Pending.Clear();
            foreach (Host h in w.HostsOf("wei")) h.Troops.RemoveRange(left, h.Troops.Count - left);
            return w;
        }
        /// <summary>這支軍隊站到這座城的城外，還在它的地界裡。</summary>
        internal static void Camp(World w, Host h, string town) { int c = World.CellOf(At(w, town).Place); h.Cell = Terrain.Shared.Around(c).First(x => x != c && w.Lord(x) == At(w, town).Realm && !double.IsInfinity(Terrain.Shared.Cost(x))); }

        [Test]
        public void Bowing_buys_peace_and_nothing_else()
        {
            World w = Open(); foreach (Realm r in w.Realms) r.Gold = 9000;
            foreach (string r in States.Order) if (r != "qin")
            {
                Deal x = Regent.Square(w, D("qin", r, null, L(T(Good.Vassal))));
                Assert.That(x, Is.Not.Null, "白白稱臣，誰都肯收"); Assert.That(x.Take, Is.Empty, "不會為了它付錢"); Assert.That(Side(w, D("qin", r, null, L(T(Good.Vassal)), L(T(Good.Gold, 1)))), Is.LessThan(0));
            }
            // 打輸了，拿來抵停戰的價錢；抵完不找錢，也抵不了別的
            w = Losing(0); w.Of("qin").Gold = 9000; Deal truce = D("wei", "qin", L(T(Good.Truce))), kneel = D("wei", "qin", L(T(Good.Truce)), L(T(Good.Vassal)));
            int price = -Side(w, truce); Assert.That(price, Is.GreaterThan(200)); Assert.That(Side(w, kneel), Is.Zero, "剛好抵掉"); Assert.That(Regent.Square(w, kneel).Take, Is.Empty);
            // 沒有信用的人說要稱臣，沒人當真
            w.Of("wei").Trust = 0; Assert.That(Side(w, kneel), Is.EqualTo(-price), "停戰的價錢一點也抵不掉");
        }

        [Test]
        public void Peace_can_only_be_talked_once_the_war_has_begun()
        {
            World w = Open(); w.Declare("qin", "wei"); Deal truce = D("qin", "wei", L(T(Good.Truce)));
            Assert.That(w.Bars(truce), Does.Contain("開打")); Assert.That(w.Propose(truce), Is.Not.Null); Assert.That(w.OfferTruce("wei", "qin"), Is.Not.Null); Assert.That(w.AtWar("qin", "wei"));
            w.Declare("qin", "song"); Assert.That(w.OfferTruce("qin", "song"), Is.Not.Null, "小國也一樣");
            w.EndSeason(); Assert.That(w.Bars(truce), Is.Null); Assert.That(w.OfferTruce("qin", "song"), Is.Null);
        }

        [Test]
        public void Only_an_army_at_the_gates_is_worth_paying_off()
        {
            World w = Losing(0); Deal truce = D("qin", "wei", L(T(Good.Truce))); Host a = First(w, "qin");
            Assert.That(Regent.WantsPeace(w, "wei", "qin")); Assert.That(Side(w, truce), Is.Zero, "想停，但是人還沒打進來，一毛也不付"); Assert.That(w.Bars(truce), Is.Null);
            Camp(w, a, "安邑"); int all = Side(w, truce); Assert.That(all, Is.GreaterThan(1500), "兵臨城下");
            a.Troops.RemoveRange(1, a.Troops.Count - 1); Assert.That(Regent.WantsPeace(w, "wei", "qin"), Is.False, "只剩一隊兵，誰也不怕");
            w = Losing(0); a = First(w, "qin"); Host b = new Host { Id = w.NextId++, Realm = "qin", Cell = World.CellOf(At(w, "咸陽").Place), Guard = World.GuardFull }; b.Troops.AddRange(a.Troops.Skip(1)); a.Troops.RemoveRange(1, a.Troops.Count - 1); w.Hosts.Add(b);
            a.Guard = 4; Camp(w, a, "安邑"); Assert.That(Side(w, truce), Is.InRange(1, all * 2 / 3), "只來了一小支"); Camp(w, b, "少梁"); Assert.That(Side(w, truce), Is.GreaterThan(all * 3 / 4), "大軍都到了");
            // 還想打的那一方照樣要人家付錢
            Assert.That(Regent.Balance(w, truce, "qin"), Is.LessThan(0));
        }

        [Test]
        public void The_word_of_a_known_liar_buys_little()
        {
            World w = Losing(0); Camp(w, First(w, "qin"), "安邑"); w.Of("chu").Gold = 9000;
            int Peace() => Side(w, D("qin", "wei", L(T(Good.Truce)))); int Land() => Side(w, D("qin", "chu", null, L(Of(w, "商"))));
            int peace = Peace(), land = Land(); Assert.That(Math.Min(peace, land), Is.GreaterThan(500));
            w.Of("qin").Trust = 35; Assert.That((Peace(), Land()), Is.EqualTo((peace / 2, land / 2)).Within(1), "信用剩一半，值一半");
            w.Of("qin").Trust = 0; Assert.That((Peace(), Land()), Is.EqualTo((0, 0)), "說了也沒人信"); w.Of("qin").Trust = 100; Assert.That((Peace(), Land()), Is.EqualTo((peace, land)), "信用再好也不加價");
            Assert.That(Side(w, D("qin", "chu", null, L(T(Good.Gold, 100)))), Is.EqualTo(100), "當場付的金不必信");
        }

        [Test]
        public void Declaring_war_just_to_sell_the_peace_gets_nothing()
        {
            // 審查時真的做得到：第一季就用停戰換到宜陽，再宣一次又一座，還向每一國各收八百多金
            World w = World.Open("wei", 7); int gold = w.Of("wei").Gold;
            void Press()
            {
                foreach (string foe in States.Order.Where(r => r != "wei"))
                    for (int i = 0; i < 3; i++)
                    {
                        w.Declare("wei", foe, true);
                        foreach (Town t in w.TownsOf(foe).ToArray()) if (Regent.Square(w, D("wei", foe, L(T(Good.Truce)), null, L(T(Good.Town, t.Place)))) is Deal x) w.Propose(x);
                        if (Regent.Square(w, D("wei", foe, L(T(Good.Truce)))) is Deal y) w.Propose(y);
                    }
            }
            Press(); Assert.That((w.TownsOf("wei").Count(), w.Of("wei").Gold), Is.EqualTo((5, gold)), "還沒開打");
            w.EndSeason(); gold = w.Of("wei").Gold; Press(); Assert.That(w.TownsOf("wei").Count(), Is.EqualTo(5)); Assert.That(w.Of("wei").Gold, Is.LessThanOrEqualTo(gold), "開打了，但是一支軍隊也沒出去");
        }

        [Test]
        public void A_ceded_town_comes_with_eight_seasons_of_peace()
        {
            World w = Open(); Assert.That(w.Seal(D("qin", "chu", null, L(Of(w, "商")), L(T(Good.Gold, 300)))), Is.Null);
            foreach ((string a, string b) in new[] { ("qin", "chu"), ("chu", "qin") }) { Assert.That(w.Breaks(a, b), Is.EqualTo("停戰（還有 8 季）")); Assert.That((w.Declare(a, b), w.Stain(a, b)), Is.EqualTo(($"和{Lords.Name(b)}有約：停戰（還有 8 季）", 25)), "賣了馬上搶回來算毀約"); }
        }

        [Test]
        public void Everything_in_a_sealed_deal_comes_true()
        {
            // 隨便湊條件：只要說得通（Bars 是 null），成交後每一條都要真的發生
            var luck = new Random(5); int sealed_ = 0, joined = 0;
            for (int n = 0; n < 4000; n++)
            {
                World w = n % 4 == 0 ? LeagueTests.Loom("yan") : Open("yan"); foreach (Realm r in w.Realms) r.Gold = 3000;
                string[] pair = States.Order.Where(r => n % 4 != 0 || r != "qin" || luck.Next(3) == 0).OrderBy(_ => luck.Next()).Take(2).ToArray(); string a = pair[0], b = pair[1];
                if (luck.Next(2) == 0) { w.Declare(a, b); w.Season += 2; }
                Term Any(string by, string to) => luck.Next(9) switch
                {
                    0 => T(Good.Gold, luck.Next(1, 900)), 1 => T(Good.Grain, luck.Next(1, 300)), 2 => T(Good.Town, w.TownsOf(by).OrderBy(_ => luck.Next()).First().Place), 3 => T(Good.Vassal),
                    4 => T(Good.Hostage, 0, w.HeroesOf(by).OrderBy(_ => luck.Next()).First().Name), 5 => T(Good.War, 0, States.Order[luck.Next(7)]), 6 => T(Good.Join), 7 => T(Good.Join), _ => T(Good.Quit),
                };
                Deal d = D(a, b, new[] { Good.Truce, Good.Trade, Good.Pass, Good.Ally }.Where(_ => luck.Next(3) == 0).Select(k => T(k)).ToArray(), Enumerable.Range(0, luck.Next(3)).Select(_ => Any(a, b)).ToArray(), Enumerable.Range(0, luck.Next(3)).Select(_ => Any(b, a)).ToArray());
                if (w.Bars(d) != null) continue;
                sealed_++; if (d.Has(Good.Join)) joined++;
                string Say(Term t) => t.Kind + (t.N == 0 ? "" : " " + t.N) + t.Who; string what = $"{n}：{a}→{b} 約定 {string.Join("、", d.Both.Select(Say))}；給 {string.Join("、", d.Give.Select(Say))}；要 {string.Join("、", d.Take.Select(Say))}";
                Assert.That(w.Seal(d), Is.Null, what);
                foreach (Term t in d.Both) Assert.That(t.Kind == Good.Truce ? !w.AtWar(a, b) : w.Between(a, b).Signed[(int)World.TreatyOf(t.Kind)], $"{what}，{t.Kind}");
                foreach (string by in pair) foreach (Term t in d.Out(by))
                {
                    string to = d.Other(by);
                    Assert.That(t.Kind == Good.Town ? w.Towns[t.N].Realm == to : t.Kind == Good.Vassal ? w.LordOf(by) == to : t.Kind == Good.Hostage ? w.Who(t.Who).Holder == to && w.Who(t.Who).Pledge : t.Kind == Good.War ? w.AtWar(by, t.Who) : t.Kind == Good.Join ? w.InUnion(by) && w.InUnion(to) : t.Kind != Good.Quit || !w.InUnion(by), $"{what}，{t.Kind}");
                }
            }
            Assert.That(sealed_, Is.GreaterThan(300)); Assert.That(joined, Is.GreaterThan(20));
        }

        /* ---- 向玩家提的 ---- */

        [Test]
        public void Offers_to_the_player_wait_for_an_answer_and_may_no_longer_stand()
        {
            World w = Open("wei"); w.Declare("qin", "wei"); w.EndSeason();
            Deal d = D("qin", "wei", L(T(Good.Truce)), L(T(Good.Gold, 300)));
            Assert.That(w.Propose(d), Is.Null); Assert.That(w.Asks, Is.EqualTo(new[] { d })); Assert.That(w.AtWar("qin", "wei"));
            Assert.That(w.Propose(D("qin", "wei", L(T(Good.Truce)))), Is.Null); Assert.That(w.Asks.Count, Is.EqualTo(1), "同一國只留最後一件"); w.Propose(d);
            w.Of("qin").Gold = 100; Assert.That(w.Answer(d, true), Does.Contain("金")); Assert.That((w.Asks.Count, w.AtWar("qin", "wei"), w.Of("qin").Gold), Is.EqualTo((0, true, 100)));
            w.Of("qin").Gold = 1000; w.Propose(d); Assert.That(w.Answer(d, false), Is.Null); Assert.That((w.Asks.Count, w.AtWar("qin", "wei")), Is.EqualTo((0, true)));
            w.Propose(d); int gold = w.Of("wei").Gold; Assert.That(w.Answer(d, true), Is.Null); Assert.That((w.AtWar("qin", "wei"), w.Of("wei").Gold - gold), Is.EqualTo((false, 300)));
            w.Declare("qin", "wei", true); w.Propose(D("qin", "wei", L(T(Good.Truce)))); w.Turn = 0; Assert.That(w.EndTurn(), Is.Null); Assert.That(w.Asks, Is.Empty);
        }
    }
}
