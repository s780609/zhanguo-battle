using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>各國之間：態度、信用、條約、稱臣，和毀約要付的代價。</summary>
    public class TreatyTests
    {
        private static World Open(string player = "qin") => Bare(player);
        private static int Why(World w, string a, string b, string why) => w.Motives(a, b).Where(m => m.Why == why).Sum(m => m.Points);
        private static int Line(World w, string realm, string what) => w.Ledger(realm).Where(l => l.What == what).Sum(l => l.Gold);
        private static int Cell(string town) => World.CellOf(Atlas.Of(town).Id);

        /* ---- 態度 ---- */

        [Test]
        public void Neighbours_start_out_wary_and_drift_a_little_each_season()
        {
            World w = Open();
            Assert.That((w.Regard("zhao", "wei"), w.Leaning("zhao", "wei"), w.Leaning("wei", "zhao")), Is.EqualTo((0, -10, -10)));
            Assert.That(w.Leaning("zhao", "chu"), Is.Zero, "沒有路相通的不算接壤");
            w.EndSeason(); Assert.That((w.Regard("zhao", "wei"), w.Regard("wei", "zhao"), w.Regard("zhao", "chu")), Is.EqualTo((-3, -3, 0)));
            Peaceful(w, 3); Assert.That(w.Regard("zhao", "wei"), Is.EqualTo(-10));
            w.Nudge("zhao", "chu", 500); Assert.That(w.Regard("zhao", "chu"), Is.EqualTo(100)); Assert.That(w.Regard("chu", "zhao"), Is.Zero, "兩邊各看各的");
            w.Nudge("zhao", "chu", -500); Assert.That(w.Regard("zhao", "chu"), Is.EqualTo(-100));
            w.EndSeason(); Assert.That(w.Regard("zhao", "chu"), Is.EqualTo(-97));
            Assert.That(w.Regard("zhao", "song"), Is.Zero, "小國不記恩怨"); Assert.That(w.Regard("zhao", "qin"), Is.EqualTo(w.Leaning("zhao", "qin")).And.LessThan(-10), "看不起秦");
        }

        [Test]
        public void Every_reason_for_a_grudge_or_a_friendship_is_spelled_out()
        {
            World w = Open();
            Assert.That(w.Motives("qin", "wei").Sum(m => m.Points), Is.EqualTo(w.Leaning("qin", "wei")));
            w.Sign("qin", "wei", Treaty.Trade); w.Sign("qin", "wei", Treaty.Pass);
            Assert.That((Why(w, "qin", "wei", "互市"), Why(w, "wei", "qin", "借道"), w.Leaning("qin", "wei")), Is.EqualTo((10, 5, 5)));
            w.Sign("qin", "wei", Treaty.Ally);
            Assert.That((Why(w, "qin", "wei", "同盟"), Why(w, "qin", "wei", "借道")), Is.EqualTo((25, 0)), "同盟本來就能借道，不重複算");
            At(w, "雍").Realm = "wei"; Assert.That(Why(w, "qin", "wei", "佔著我們的故土"), Is.EqualTo(-8));
            foreach (string n in new[] { "狄道", "商", "咸陽" }) At(w, n).Realm = "wei";
            Assert.That(Why(w, "qin", "wei", "佔著我們的故土"), Is.EqualTo(-32)); Assert.That(Why(w, "wei", "qin", "佔著我們的故土"), Is.Zero);
            w = Open();
            foreach (string n in Atlas.Start350["chu"]) At(w, n).Realm = "wei";
            Assert.That(Why(w, "chu", "wei", "佔著我們的故土"), Is.EqualTo(-40), "最多扣這麼多");
            w = Open();
            w.Declare("qin", "han"); Assert.That((Why(w, "qin", "han", "交戰"), Why(w, "han", "qin", "交戰")), Is.EqualTo((-40, -40)));
            w.Declare("zhao", "han"); Assert.That((Why(w, "qin", "zhao", "共同的敵人"), Why(w, "qin", "wei", "共同的敵人")), Is.EqualTo((15, 0)));
            w.Declare("qin", "song"); w.Declare("wei", "song"); Assert.That(Why(w, "qin", "wei", "共同的敵人"), Is.Zero, "一起打小國不算");
            w.Of("wei").Trust = 40; Assert.That((Why(w, "qin", "wei", "信用"), Why(w, "wei", "qin", "信用")), Is.EqualTo((-15, 0)));
            w.Of("wei").Trust = 100; Assert.That(Why(w, "qin", "wei", "信用"), Is.EqualTo(15));
        }

        [Test]
        public void The_lords_look_down_on_Qin_until_it_has_reformed()
        {
            World w = Open("yan");
            Assert.That((Why(w, "wei", "qin", "看不起秦"), Why(w, "qin", "wei", "看不起秦"), Why(w, "wei", "han", "看不起秦")), Is.EqualTo((-15, 0, 0)));
            for (int i = 1; i <= 4; i++) { Assert.That(w.Scorned("qin"), $"推行過 {i - 1} 條"); w.Of("qin").Done |= 1 << i; }
            Assert.That(w.Scorned("qin"), Is.False); Assert.That(Why(w, "wei", "qin", "看不起秦"), Is.Zero, "變法有成，諸侯來賀");
        }

        [Test]
        public void Wars_captures_and_truces_are_felt_at_once()
        {
            World w = Open();
            w.Declare("qin", "wei"); Assert.That((w.Regard("wei", "qin"), w.Regard("qin", "wei")), Is.EqualTo((-20, 0)));
            Host h = First(w, "qin"); h.Siege = At(w, "少梁").Place;
            w.Capture(At(w, "少梁"), "qin", h); Assert.That(w.Regard("wei", "qin"), Is.EqualTo(-30));
            w.Peace("qin", "wei"); Assert.That((w.Regard("wei", "qin"), w.Regard("qin", "wei")), Is.EqualTo((-20, 10)));
        }

        [Test]
        public void Trust_comes_back_one_point_every_two_seasons()
        {
            World w = Open();
            Assert.That(w.Realms.Select(r => r.Trust), Is.All.EqualTo(70));
            w.Of("qin").Trust = 30; w.Of("wei").Trust = 100;
            Peaceful(w, 6);
            Assert.That((w.Of("qin").Trust, w.Of("wei").Trust), Is.EqualTo((33, 100)));
        }

        /* ---- 條約 ---- */

        [Test]
        public void Trade_pays_both_sides_the_same()
        {
            World w = Open();
            Assert.That((w.TradeWorth("qin", "wei"), w.TradeWorth("wei", "qin"), w.TradeWorth("qin", "yan"), w.TradeOf("qin", "wei")), Is.EqualTo((30, 30, 0, 0)), "還沒簽就知道值多少");
            Assert.That(w.Sign("qin", "wei", Treaty.Trade), Is.Null);
            int each = Math.Min(w.Income("qin"), w.Income("wei")) / 20;
            Assert.That(each, Is.EqualTo(30));
            Assert.That((w.TradeOf("qin", "wei"), w.TradeOf("wei", "qin"), w.TradeOf("qin", "han")), Is.EqualTo((30, 30, 0)));
            Assert.That((Line(w, "qin", "互市"), Line(w, "wei", "互市"), Line(w, "han", "互市")), Is.EqualTo((30, 30, 0)));
            int before = w.Of("qin").Gold, change = w.Change("qin").Gold;
            w.EndSeason(); Assert.That(w.Of("qin").Gold, Is.EqualTo(before + change), "帳上寫多少就進多少");
            Assert.That(w.Declare("qin", "wei", true), Is.Null); Assert.That(w.TradeOf("qin", "wei"), Is.Zero, "一開戰就停了");
            w = Open(); w.Sign("qin", "wei", Treaty.Trade);
            foreach (string n in new[] { "少梁", "安邑" }) At(w, n).Realm = "han";
            Assert.That(w.Borders("qin", "wei"), Is.False); Assert.That(w.TradeOf("qin", "wei"), Is.Zero, "路不通了，約還在");
            Assert.That(w.Bound("qin", "wei", Treaty.Trade));
        }

        [Test]
        public void Some_treaties_cannot_be_signed()
        {
            World w = Open();
            Assert.That(w.Sign("qin", "zhao", Treaty.Trade), Does.Contain("接壤")); Assert.That(w.Sign("qin", "zhao", Treaty.Pass), Is.Null);
            Assert.That(w.Sign("qin", "qin", Treaty.Ally), Is.Not.Null); Assert.That(w.Sign("qin", "song", Treaty.Trade), Does.Contain("小國"));
            Assert.That(w.Sign("qin", "wei", Treaty.Ally), Is.Null); Assert.That(w.Sign("wei", "qin", Treaty.Ally), Is.Not.Null, "簽過了");
            w.Declare("qin", "han"); Assert.That(w.Sign("han", "qin", Treaty.Trade), Does.Contain("停戰"));
            w.Of("yan").Dead = true; Assert.That(w.Sign("qin", "yan", Treaty.Pass), Is.Not.Null);
        }

        [Test]
        public void A_right_of_way_opens_the_land_to_armies_and_to_their_supplies()
        {
            // 假道伐虢：秦去打韓國的宜陽，路和糧都要經過魏國的地界
            World w = Open(); Host h = First(w, "qin");
            Assert.That(w.March(h.Id, Cell("安邑")), Is.Not.Null); Assert.That(w.Passable("qin", "wei"), Is.False);
            w.Declare("qin", "han"); w.Season++;
            int by = Terrain.Shared.Around(Cell("宜陽")).First(c => w.Lord(c) == "han" && c != Cell("宜陽") && !World.Close(Cell("宜陽"), h.Cell));
            Assert.That(w.March(h.Id, by), Is.Not.Null, "魏國擋在中間");
            Assert.That(w.Sign("qin", "wei", Treaty.Pass), Is.Null);
            Assert.That((w.Passable("qin", "wei"), w.Passable("wei", "qin"), w.Passable("zhao", "wei")), Is.EqualTo((true, true, false)));
            Assert.That(w.March(h.Id, Cell("安邑")), Is.Null); Assert.That(w.March(h.Id, by), Is.Null);
            h.Route.Clear(); h.Cell = by;
            Assert.That((w.Line(h).From?.Name, w.Line(h).Path?.Any(c => w.Lord(c) == "wei")), Is.EqualTo(("咸陽", true)));
            w.Revoke("wei", "qin", Treaty.Pass);
            Assert.That(w.Line(h).From, Is.Null, "魏國一變卦，糧就過不來了");
        }

        [Test]
        public void When_a_right_of_way_ends_the_army_has_three_seasons_to_leave()
        {
            World w = Open(); Host h = First(w, "qin");
            w.Sign("qin", "wei", Treaty.Pass); h.Cell = Terrain.Shared.Around(Cell("安邑")).First(c => w.Lord(c) == "wei" && c != Cell("安邑")); int there = h.Cell;
            Peaceful(w, 5); Assert.That(h.Cell, Is.EqualTo(there), "有約就可以一直待著");
            Assert.That(w.Revoke("wei", "qin", Treaty.Pass), Is.Null); Assert.That(w.Revoke("wei", "qin", Treaty.Pass), Is.Not.Null, "已經沒有了");
            Peaceful(w, 3); Assert.That(h.Cell, Is.EqualTo(there));
            w.EndSeason(); Assert.That(w.TownAt(h), Is.Not.Null, "還不走就送回自己的城");
        }

        /* ---- 毀約 ---- */

        [Test]
        public void War_on_a_treaty_partner_needs_a_second_thought_and_costs_trust()
        {
            World w = Open();
            Assert.That(w.Breaks("qin", "wei"), Is.Null);
            w.Sign("qin", "wei", Treaty.Trade); w.Sign("qin", "wei", Treaty.Pass);
            Assert.That(w.Breaks("qin", "wei"), Is.EqualTo("互市、借道")); Assert.That(w.Stain("qin", "wei"), Is.EqualTo(20));
            Assert.That(w.Declare("qin", "wei"), Does.Contain("互市、借道")); Assert.That(w.AtWar("qin", "wei"), Is.False); Assert.That(w.Of("qin").Trust, Is.EqualTo(70));
            Assert.That(w.Declare("qin", "wei", true), Is.Null);
            Assert.That((w.AtWar("qin", "wei"), w.Of("qin").Trust, w.Of("wei").Trust, w.Regard("wei", "qin")), Is.EqualTo((true, 50, 70, -60)));
            w.Peace("qin", "wei"); Assert.That((w.Bound("qin", "wei", Treaty.Trade), w.Bound("qin", "wei", Treaty.Pass)), Is.EqualTo((false, false)), "停戰不會讓舊約回來");
            Assert.That(w.Breaks("wei", "qin"), Does.StartWith("停戰")); Assert.That(w.Declare("wei", "qin"), Is.Not.Null);
            Assert.That(w.Declare("wei", "qin", true), Is.Null); Assert.That(w.Of("wei").Trust, Is.EqualTo(45));
            w = Open(); w.Sign("qin", "wei", Treaty.Ally); w.Of("qin").Trust = 25;
            w.Declare("qin", "wei", true); Assert.That(w.Of("qin").Trust, Is.Zero, "最少是 0");
        }

        [Test]
        public void Ending_a_treaty_first_keeps_your_name_clean()
        {
            World w = Open();
            w.Sign("qin", "wei", Treaty.Ally); w.Sign("qin", "wei", Treaty.Trade);
            Assert.That(w.Revoke("qin", "wei", Treaty.Ally), Is.Null); Assert.That(w.Revoke("qin", "wei", Treaty.Trade), Is.Null);
            Assert.That((w.Of("qin").Trust, w.Regard("wei", "qin")), Is.EqualTo((70, -20)));
            Assert.That(w.Breaks("qin", "wei"), Does.StartWith("停戰"), "解除以後四季內不能開打");
            Peaceful(w, 4); Assert.That(w.Breaks("qin", "wei"), Is.Null); int trust = w.Of("qin").Trust;
            Assert.That(w.Declare("qin", "wei"), Is.Null); Assert.That(w.Of("qin").Trust, Is.EqualTo(trust));
        }

        /* ---- 稱臣 ---- */

        [Test]
        public void A_vassal_pays_and_is_left_alone()
        {
            World w = Open();
            Assert.That(w.Submit("wei", "qin"), Is.Null);
            int due = w.Income("wei") * 15 / 100;
            Assert.That((w.Tribute("wei"), w.Tribute("qin"), due), Is.EqualTo((109, 0, 109)));
            Assert.That((Line(w, "wei", "納貢"), Line(w, "qin", "貢金")), Is.EqualTo((-109, 109)));
            Assert.That((Why(w, "qin", "wei", "向我們稱臣"), Why(w, "wei", "qin", "向他們稱臣")), Is.EqualTo((10, -10)));
            Assert.That((w.Kin("qin", "wei"), w.Bound("wei", "qin", Treaty.Pass), w.LordOf("wei"), w.LordOf("qin")), Is.EqualTo((true, true, "qin", (string)null)));
            Assert.That(w.VassalsOf("qin"), Is.EqualTo(new[] { "wei" }));
            Assert.That(w.Submit("wei", "han"), Is.Not.Null, "已經有宗主了"); Assert.That(w.Submit("qin", "han"), Is.Not.Null, "底下有臣服的國家"); Assert.That(w.Submit("han", "wei"), Is.Not.Null, "自己也是別人的臣國"); Assert.That(w.Submit("song", "qin"), Is.Not.Null);
            Assert.That(w.Declare("qin", "wei"), Is.Not.Null);
            Assert.That(w.Declare("qin", "wei", true), Is.Null); Assert.That((w.Of("qin").Trust, w.LordOf("wei")), Is.EqualTo((30, (string)null)));
        }

        [Test]
        public void Leaving_a_lord_is_a_breach_but_letting_a_vassal_go_is_not()
        {
            World w = Open(); w.Submit("wei", "qin");
            Assert.That(w.Unbind("qin", "wei"), Is.Null); Assert.That((w.LordOf("wei"), w.Of("qin").Trust, w.Regard("wei", "qin"), w.Breaks("qin", "wei")), Is.EqualTo(((string)null, 70, 10, "停戰（還有 4 季）")));
            Assert.That(w.Unbind("qin", "wei"), Is.Not.Null);
            w.Submit("wei", "qin"); int was = w.Regard("qin", "wei");
            Assert.That(w.Unbind("wei", "qin"), Is.Null); Assert.That((w.LordOf("wei"), w.Of("wei").Trust, w.Regard("qin", "wei") - was), Is.EqualTo(((string)null, 30, -40)));
            Assert.That(w.Breaks("qin", "wei"), Is.Null, "宗主可以馬上討伐");
        }

        [Test]
        public void A_vassal_that_walks_out_cannot_hide_behind_the_old_truce()
        {
            // 打輸了稱臣換停戰，下一步就脫離
            World w = Open("han"); w.Declare("wei", "han"); w.EndSeason(); w.Pending.Clear(); w.Peace("wei", "han"); Assert.That(w.Submit("han", "wei"), Is.Null);
            Assert.That(w.Breaks("wei", "han"), Is.EqualTo("停戰（還有 8 季）、收他們為臣國"));
            Assert.That(w.Unbind("han", "wei"), Is.Null); Assert.That(w.Breaks("wei", "han"), Is.Null, "停戰也跟著沒了，宗主可以馬上討伐"); Assert.That(w.Of("han").Trust, Is.EqualTo(30));
        }

        [Test]
        public void Letting_a_vassal_go_is_no_way_out_of_helping_or_into_attacking()
        {
            World w = Open("yan"); w.Submit("wei", "qin"); w.Declare("han", "wei"); Assert.That(w.Calls.Count, Is.EqualTo(1)); int was = w.Regard("wei", "qin");
            Assert.That(w.Unbind("qin", "wei"), Is.Null);
            Assert.That((w.LordOf("wei"), w.Of("qin").Trust, w.Regard("wei", "qin") - was, w.Calls.Count), Is.EqualTo(((string)null, 50, -30, 0)), "人家正在挨打，這時放手就是見死不救");
            w = Open("yan"); w.Submit("wei", "qin"); w.Unbind("qin", "wei"); Assert.That((w.Of("qin").Trust, w.Breaks("qin", "wei")), Is.EqualTo((70, "停戰（還有 4 季）")), "放了手也不能馬上打");
        }

        [Test]
        public void Ending_a_treaty_with_the_enemy_does_not_get_anyone_out_of_the_call()
        {
            World Called() { World v = Open("yan"); v.Sign("qin", "wei", Treaty.Ally); v.Sign("qin", "han", Treaty.Trade); v.Declare("han", "wei"); Assert.That(v.Calls.Count, Is.EqualTo(1)); return v; }
            World w = Called(); Assert.That(w.Revoke("qin", "han", Treaty.Trade), Is.Null); Assert.That((w.Bound("qin", "han", Treaty.Trade), w.Breaks("qin", "han"), w.Calls.Count), Is.EqualTo((false, (string)null, 1)), "約解除了，還是要出兵，也還是可以馬上打");
            Peaceful(w, 3); Assert.That((w.Kin("qin", "wei"), w.Of("qin").Trust), Is.EqualTo((false, 51)), "不去就是見死不救");
            // 反過來，動手的那一國也不能靠解約把來幫忙的人擋在外面
            w = Called(); w.Revoke("han", "qin", Treaty.Trade); w.EndSeason(); w.Pending.Clear(); Assert.That(w.Calls.Count, Is.EqualTo(1)); Assert.That(w.Declare("qin", "han"), Is.Null); Assert.That(w.Of("qin").Trust, Is.EqualTo(70));
        }

        /* ---- 亡國與復國 ---- */

        [Test]
        public void A_fallen_realm_takes_its_treaties_with_it()
        {
            World w = Open(); w.Submit("han", "wei"); w.Sign("han", "zhao", Treaty.Pass); w.Sign("wei", "zhao", Treaty.Ally); w.Declare("han", "chu"); w.Of("han").Trust = 20; w.Nudge("qin", "han", 40);
            w.Declare("qin", "han"); w.EndSeason();
            foreach (string n in Atlas.Start350["han"]) w.Capture(At(w, n), "qin", null);
            Assert.That(w.Of("han").Dead);
            Assert.That((w.LordOf("han"), w.VassalsOf("wei").Count(), w.Of("han").Trust, w.AtWar("han", "chu"), w.Regard("qin", "han")), Is.EqualTo(((string)null, 0, 70, false, 0)));
            Assert.That(w.Bound("wei", "zhao", Treaty.Ally), "別人的約不受影響");
            w.EndSeason(); Assert.That(w.Regard("qin", "han"), Is.Zero, "亡了就不記了");
        }

        /* ---- 盟國的義務 ---- */

        private static World Allied()      // 秦魏同盟，韓打魏
        {
            World w = Open("yan"); w.Sign("qin", "wei", Treaty.Ally); w.Declare("han", "wei");
            return w;
        }

        [Test]
        public void An_ally_under_attack_calls_for_help()
        {
            World w = Allied();
            Call c = w.Calls.Single();
            Assert.That((c.Who, c.Foe, c.For, c.Until), Is.EqualTo(("qin", "han", "wei", 2)));
            Peaceful(w, 2); Assert.That(w.Calls, Is.Not.Empty, "還有時間");
            Assert.That(w.Declare("qin", "han"), Is.Null); Assert.That(w.Calls, Is.Empty);
            Peaceful(w, 4);
            Assert.That((w.Kin("qin", "wei"), w.Of("qin").Trust), Is.EqualTo((true, 73))); Assert.That(w.AtWar("qin", "han"));
        }

        [Test]
        public void Ignoring_the_call_ends_the_alliance_and_costs_trust()
        {
            World w = Allied();
            Peaceful(w, 3);
            Assert.That((w.Calls.Count, w.Kin("qin", "wei"), w.Of("qin").Trust), Is.EqualTo((0, false, 51)), "70 − 20，三季回 1 點");
            Assert.That(w.Regard("wei", "qin"), Is.LessThanOrEqualTo(-20)); Assert.That(w.News.Any(n => n.Text.Contains("沒有出兵")));
            w = Allied(); w.Revoke("qin", "wei", Treaty.Ally);
            Assert.That((w.Calls.Count, w.Of("qin").Trust), Is.EqualTo((0, 50)), "臨時解約躲不掉");
        }

        [Test]
        public void Nobody_is_called_against_a_friend_or_into_a_war_of_aggression()
        {
            World w = Open("yan"); w.Sign("qin", "wei", Treaty.Ally); w.Sign("qin", "han", Treaty.Ally); w.Declare("han", "wei");
            Assert.That(w.Calls, Is.Empty, "兩邊都是盟國");
            w = Open("yan"); w.Sign("qin", "wei", Treaty.Ally); w.Peace("qin", "han"); w.Declare("han", "wei");
            Assert.That(w.Calls, Is.Empty, "還在停戰");
            w = Open("yan"); w.Sign("qin", "wei", Treaty.Ally); w.Declare("wei", "han");
            Assert.That(w.Calls, Is.Empty, "自己先動手的，盟國不用幫");
            w = Allied(); w.Sign("han", "zhao", Treaty.Ally); w.Declare("qin", "han");
            Assert.That(w.Calls, Is.Empty, "應盟國之請開戰，不再牽連第三國");
            w = Allied(); w.Peace("han", "wei"); Assert.That(w.Calls, Is.Empty, "仗打完了就不用去了");
            w = Allied(); w.Sign("qin", "han", Treaty.Trade); Assert.That(w.Breaks("qin", "han"), Is.Null, "應盟國之請，和敵人的互市不算數");
            Assert.That(w.Declare("qin", "han"), Is.Null); Assert.That((w.Of("qin").Trust, w.Bound("qin", "han", Treaty.Trade)), Is.EqualTo((70, false)));
        }

        [Test]
        public void Who_will_come_to_help_is_known_before_the_first_blow()
        {
            // 宣戰以前說會來的，和宣戰以後真的被叫去的，一定一樣
            void Same(World w, string by, string on, string expect)
            {
                string[] said = w.Backers(on, by).OrderBy(r => r).ToArray();
                Assert.That(string.Join(" ", said), Is.EqualTo(expect));
                Assert.That(w.Declare(by, on, true), Is.Null);
                Assert.That(w.Calls.Where(c => c.Foe == by).Select(c => c.Who).OrderBy(r => r), Is.EqualTo(said));
            }
            World w = Open("yan"); w.Sign("wei", "han", Treaty.Ally); w.Submit("wei", "chu"); w.Sign("wei", "qi", Treaty.Trade);
            Same(w, "qin", "wei", "chu han");      // 盟國和宗主；只有互市的不用來
            w = Open("yan"); w.Sign("wei", "han", Treaty.Ally); w.Sign("wei", "zhao", Treaty.Ally); w.Sign("han", "qin", Treaty.Ally); w.Declare("zhao", "qin"); w.Peace("zhao", "qin");
            Same(w, "qin", "wei", "");      // 一個也是敵人的盟國，一個還在停戰
            World Banded() { World v = LeagueTests.Loom("yan"); foreach (string r in States.Order) if (r != "qin") v.Nudge(r, "qin", -60); Assert.That(v.Rally("wei"), Is.Null); return v; }
            w = Banded(); Same(w, "qin", "wei", string.Join(" ", w.Union.Members.Where(m => m != "wei").OrderBy(m => m)));      // 打一國，合縱的都來
            w = Banded(); Assert.That(w.Leagued("wei", "han") && w.Leagued("wei", "zhao")); w.Sign("han", "zhao", Treaty.Ally); Same(w, "wei", "han", "zhao");      // 先背叛合縱的，別人不必再顧情面
        }

        [Test]
        public void A_lord_must_protect_its_vassal_but_not_the_other_way_round()
        {
            World w = Open("yan"); w.Submit("wei", "qin"); w.Declare("han", "wei");
            Assert.That((w.Calls.Single().Who, w.Calls.Single().For), Is.EqualTo(("qin", "wei")));
            Peaceful(w, 3); Assert.That((w.LordOf("wei"), w.Of("qin").Trust), Is.EqualTo(((string)null, 51)));
            w = Open("yan"); w.Submit("wei", "qin"); w.Declare("chu", "qin"); Assert.That(w.Calls, Is.Empty);
        }

        /* ---- 使者 ---- */

        [Test]
        public void An_envoy_arrives_next_season_and_warms_the_court()
        {
            World w = WorldTests.Open(); Hero h = w.Who("公孫壯"); h.Skill[Hero.Wit] = 90;
            Assert.That(w.Dispatch(h, "song"), Is.Not.Null, "小國不用"); Assert.That(w.Dispatch(h, "qin"), Is.Not.Null);
            Assert.That(w.Dispatch(h, "han"), Is.Null); Assert.That(w.EnvoyOf("qin", "han"), Is.Null, "還在路上");
            Assert.That(w.HostOf(h), Is.Null); int merit = h.Merit;
            Assert.That(w.Dispatch(w.Who("公子虔"), "han"), Is.Not.Null, "已經有人去了");
            w.EndSeason(); Assert.That(w.EnvoyOf("qin", "han"), Is.SameAs(h)); Assert.That(Why(w, "han", "qin", "他們的使者"), Is.EqualTo(18)); Assert.That(Why(w, "qin", "han", "他們的使者"), Is.Zero);
            w.EndSeason(); Assert.That(h.Merit - merit, Is.EqualTo(5)); Assert.That(w.Bonds(h).Any(b => b.Why == "有差事"));
            Assert.That(w.Dispatch(h, "han"), Is.Not.Null, "他已經在那裡了");
            Assert.That(w.Appoint(h, -1, At(w, "雍").Place), Is.Null); Assert.That((h.Envoy, h.ToTown), Is.EqualTo(((string)null, At(w, "雍").Place)), "可以改派");
            w.EndSeason(); Assert.That(At(w, "雍").Keeper, Is.SameAs(h));
        }

        [Test]
        public void Envoys_come_home_when_war_breaks_out_or_the_court_falls()
        {
            World w = WorldTests.Open(); Hero h = w.Who("公孫壯"), back = w.Who("孫臏");
            w.Dispatch(h, "han"); w.Dispatch(back, "qin"); w.EndSeason();
            w.Declare("han", "qin"); Assert.That((h.Envoy, h.Holder, h.Realm), Is.EqualTo(((string)null, (string)null, "qin"))); Assert.That(back.Envoy, Is.EqualTo("qin"), "齊國的使者不相干");
            Assert.That(w.Dispatch(h, "han"), Is.Not.Null, "打仗的時候不能派");
            w.EndSeason();
            foreach (string n in Atlas.Start350["qin"]) w.Capture(At(w, n), "han", null);
            Assert.That((back.Envoy, back.Realm), Is.EqualTo(((string)null, "qi")));
        }

        /* ---- 質子 ---- */

        private static World Pledged(out Hero h) { World w = WorldTests.Open("yan"); h = w.Who("公孫壯"); Assert.That(w.Lodge(h, "han"), Is.Null); return w; }

        [Test]
        public void A_hostage_is_out_of_reach_and_comes_home_after_four_years()
        {
            World w = WorldTests.Open("yan"); Hero h = w.Who("公孫壯");
            Assert.That(w.Lodge(w.Who("商鞅"), "han"), Is.Not.Null, "正在帶兵的不行"); Assert.That(w.Lodge(h, "song"), Is.Not.Null); Assert.That(w.Lodge(h, "qin"), Is.Not.Null);
            int wage = w.Salary("qin");
            Assert.That(w.Lodge(h, "han"), Is.Null);
            Assert.That((h.Holder, h.Pledge, w.Salary("qin")), Is.EqualTo(("han", true, wage - World.Wage)));
            Assert.That((Why(w, "han", "qin", "他們的質子在我國"), Why(w, "qin", "han", "他們的質子在我國")), Is.EqualTo((10, 0)));
            foreach (string no in new[] { w.Persuade(h), w.Ransom(h), w.Execute(h), w.Appoint(h, -1, -1) }) Assert.That(no, Is.Not.Null);
            Assert.That(h.Realm, Is.EqualTo("qin"));
            foreach (Host x in w.Hosts) x.Troops.Clear();
            Peaceful(w, 15); Assert.That(h.Holder, Is.EqualTo("han"));
            w.EndSeason(); Assert.That((h.Holder, h.Pledge, h.Realm), Is.EqualTo(((string)null, false, "qin")));
        }

        [Test]
        public void A_broken_word_decides_what_becomes_of_the_hostage()
        {
            World w = Pledged(out Hero h);
            w.Declare("qin", "han"); Assert.That((h.Holder, h.Pledge), Is.EqualTo(("han", false)), "送人的先動手，他就成了俘虜");
            w.Season += 2; Assert.That(w.Persuade(h) == null || h.Holder == "han");
            w = Pledged(out h);
            w.Declare("han", "qin"); Assert.That((h.Holder, h.Pledge, h.Realm), Is.EqualTo(((string)null, false, "qin")), "收人的先動手，他就回國");
            w = Pledged(out h);
            foreach (string n in Atlas.Start350["han"]) w.Capture(At(w, n), "wei", null);
            Assert.That((h.Holder, h.Pledge, h.Realm), Is.EqualTo(((string)null, false, "qin")));
            w = Pledged(out h);
            foreach (string n in Atlas.Start350["qin"]) w.Capture(At(w, n), "wei", null);
            Assert.That((h.Holder, h.Pledge, h.Realm), Is.EqualTo(((string)null, false, "")), "故國亡了，他就自由了");
        }

        /* ---- 周天子 ---- */

        [Test]
        public void The_first_to_take_Luoyang_gains_the_tripods_and_the_anger_of_the_world()
        {
            World w = Open(); int gold = w.Of("qin").Gold; Town y = At(w, "洛陽"), home = At(w, "雍");
            Assert.That(w.Causes(home).Any(c => c.Why == "天子在手"), Is.False);
            w.Season = 10; w.Capture(y, "qin", null);
            Assert.That((w.Son, w.SonAt, w.Of("qin").Gold - gold), Is.EqualTo(("qin", 10, 600)));
            Assert.That((w.Regard("han", "qin"), w.Regard("yan", "qin"), w.Regard("yan", "han")), Is.EqualTo((-25, -25, 0)));
            Assert.That(Why(w, "yan", "qin", "天子之怒"), Is.EqualTo(-30)); w.Season = 14; Assert.That(Why(w, "yan", "qin", "天子之怒"), Is.EqualTo(-22)); w.Season = 25; Assert.That(Why(w, "yan", "qin", "天子之怒"), Is.Zero);
            Assert.That(w.Causes(home).Single(c => c.Why == "天子在手").Points, Is.EqualTo(5));
            gold = w.Of("wei").Gold; int was = w.Regard("yan", "wei"); w.Capture(y, "wei", null);
            Assert.That((w.Son, w.Of("wei").Gold - gold, w.Regard("yan", "wei") - was), Is.EqualTo(("qin", 0, 0)), "只有第一次算");
            Assert.That(w.Causes(home).Any(c => c.Why == "天子在手"), Is.False); Assert.That(w.Causes(At(w, "大梁")).Any(c => c.Why == "天子在手"));
        }
    }
}
