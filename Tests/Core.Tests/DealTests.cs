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
            w = Open(); w.Declare("qin", "wei"); No("打仗時要先停戰", D("qin", "wei", L(T(Good.Trade)))); No("打仗時要先停戰", D("qin", "wei", null, L(T(Good.Gold, 100))));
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
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason();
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
            w.Declare("qin", "han"); w.EndSeason(); foreach (Host h in w.HostsOf("han")) h.Troops.Clear();
            Assert.That(Side(w, kneel), Is.GreaterThan(0)); Assert.That(w.Propose(kneel), Is.Null); Assert.That((w.LordOf("han"), w.AtWar("qin", "han")), Is.EqualTo(("qin", false)));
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
