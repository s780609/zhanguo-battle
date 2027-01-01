using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>說客用計：誰能去、要多少金、有幾成機會，成了失手了各會怎樣，電腦怎麼用。</summary>
    public class PlotTests
    {
        /// <summary>開局的秦國，公孫壯在咸陽閒著。把他的智改成 90，算起來是整數。</summary>
        private static World Ready(out Hero spy, string player = "qin") { World w = WorldTests.Open(player); spy = w.Who("公孫壯"); spy.Skill[Hero.Wit] = 90; spy.Trait = Trait.None; return w; }
        private static string Id(World w, string town) => At(w, town).Place.ToString();
        /// <summary>機會裡頭名字有 why 的那幾項，加起來幾點。</summary>
        private static int Part(World w, Hero h, string at, int plot, string aim, string why) => w.Chances(h, at, plot, aim).Where(c => c.Why.Contains(why)).Sum(c => c.Points);

        /* ---- 誰能去、對誰 ---- */

        [Test]
        public void An_idle_man_or_the_envoy_already_there_can_be_sent()
        {
            World w = Ready(out Hero spy);
            Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Is.Null);
            Assert.That(w.NoPlot(w.Who("商鞅"), "wei", Plots.Divide, "龐涓"), Does.Contain("差事"), "帶兵的走不開");
            Assert.That(w.NoPlot(w.Who("景監"), "wei", Plots.Divide, "龐涓"), Does.Contain("差事"), "守城的走不開");
            Hero other = w.Who("公子虔"); w.Appoint(other, -1, At(w, "雍").Place);
            Assert.That(w.NoPlot(other, "wei", Plots.Divide, "龐涓"), Does.Contain("差事"), "正要去上任");
            w.Appoint(other, -1, -1);
            Assert.That(w.Dispatch(spy, "wei"), Is.Null); Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Is.Null, "剛派出去的使者，順便交代他");
            w.EndSeason();
            Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Is.Null, "已經在那裡當使者");
            Assert.That(w.NoPlot(other, "wei", Plots.Divide, "龐涓"), Does.Contain("公孫壯"), "一國只有一個人在那裡，由他去辦");
            Assert.That(w.NoPlot(spy, "han", Plots.Divide, "孔夜"), Does.Contain("差事"), "在魏國的人不能到韓國用計");
            Assert.That(w.Scheme(spy, "wei", Plots.Divide, "龐涓"), Is.Null);
            Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龍賈"), Does.Contain("已經在用計"), "一次一件");
            Hero held = w.Who("公子卬"); w.Seize(held, "qin", 1); Assert.That(w.NoPlot(held, "han", Plots.Divide, "孔夜"), Does.Contain("不在"), "關著的人");
        }

        [Test]
        public void Friends_and_small_states_are_left_alone_and_every_refusal_says_why()
        {
            World w = Ready(out Hero spy);
            Assert.That(w.NoPlot(spy, "song", Plots.Rumor, Id(w, "睢陽")), Does.Contain("小國"));
            Assert.That(w.NoPlot(spy, "qin", Plots.Divide, "商鞅"), Is.Not.Null);
            Assert.That(w.NoPlot(spy, "wei", 0, "龐涓"), Is.Not.Null); Assert.That(w.NoPlot(spy, "wei", 5, "龐涓"), Is.Not.Null);
            Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "孔夜"), Does.Contain("沒有"), "韓國的人不在魏國");
            Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "沒這個人"), Is.Not.Null); Assert.That(w.NoPlot(spy, "wei", Plots.Divide, null), Is.Not.Null);
            Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, "龐涓"), Is.Not.Null, "流言要挑一座城"); Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, "999"), Is.Not.Null);
            Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, Id(w, "新鄭")), Is.Not.Null, "韓國的城");
            Assert.That(w.NoPlot(spy, "wei", Plots.Discord, "wei"), Is.Not.Null); Assert.That(w.NoPlot(spy, "wei", Plots.Discord, "qin"), Is.Not.Null); Assert.That(w.NoPlot(spy, "wei", Plots.Discord, "song"), Is.Not.Null);
            w.Declare("wei", "han"); Assert.That(w.NoPlot(spy, "wei", Plots.Discord, "han"), Does.Contain("已經在打"));
            Assert.That(w.NoPlot(spy, "wei", Plots.Court, "龐涓"), Does.Contain("50"), "忠心的人招攬不動");
            w.Who("龐涓").Loyal = 50; Assert.That(w.NoPlot(spy, "wei", Plots.Court, "龐涓"), Is.Null);
            w.Of("qin").Gold = 199; Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Is.EqualTo("金不夠")); w.Of("qin").Gold = 1000;
            w.Sign("qin", "wei", Treaty.Ally); Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Does.Contain("自己人"));
            w = Ready(out spy); w.Submit("wei", "qin"); Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Does.Contain("自己人"));
            w = Ready(out spy); w.Of("wei").Dead = true; Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "龐涓"), Is.Not.Null);
        }

        [Test]
        public void A_town_under_siege_lets_nobody_in_or_out()
        {
            World w = Ready(out Hero spy); w.Declare("wei", "qin"); w.Declare("han", "wei"); w.Season++;
            First(w, "han").Cell = World.ZoneOf(World.CellOf(At(w, "大梁").Place)).First(); First(w, "han").Siege = At(w, "大梁").Place;
            Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, Id(w, "大梁")), Does.Contain("圍"));
            Assert.That(w.NoPlot(spy, "wei", Plots.Divide, "白圭"), Does.Contain("圍"), "郡守在被圍的城裡"); Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, Id(w, "安邑")), Is.Null);
            w = Ready(out spy); w.Declare("wei", "qin"); w.Season++;
            First(w, "qin").Cell = World.CellOf(At(w, "雍").Place); First(w, "wei").Cell = World.ZoneOf(World.CellOf(At(w, "咸陽").Place)).First(); First(w, "wei").Siege = At(w, "咸陽").Place;
            Assert.That(w.NoPlot(spy, "han", Plots.Divide, "孔夜"), Does.Contain("出不來"));
        }

        [Test]
        public void Only_things_that_can_be_aimed_at_are_listed()
        {
            World w = Ready(out Hero _);
            Assert.That(w.Aims("qin", "wei", Plots.Divide), Is.EquivalentTo(new[] { "龐涓", "龍賈", "白圭", "公子卬" }));
            Assert.That(w.Aims("qin", "wei", Plots.Court), Is.Empty); w.Who("龍賈").Loyal = 50; w.Who("白圭").Loyal = 51;
            Assert.That(w.Aims("qin", "wei", Plots.Court), Is.EqualTo(new[] { "龍賈" }));
            Assert.That(w.Aims("qin", "wei", Plots.Rumor).Select(a => w.Towns[int.Parse(a)].Name), Is.EquivalentTo(Atlas.Start350["wei"]));
            Assert.That(w.Aims("qin", "wei", Plots.Discord), Is.EquivalentTo(States.Order.Where(s => s != "qin" && s != "wei")));
            w.Of("yan").Dead = true; Assert.That(w.Aims("qin", "wei", Plots.Discord), Does.Not.Contain("yan"));
            w.Seize(w.Who("公子卬"), "qin", 1); Assert.That(w.Aims("qin", "wei", Plots.Divide), Does.Not.Contain("公子卬"), "關在別國的找不到");
        }

        /* ---- 要多少金、幾成機會 ---- */

        [Test]
        public void Each_plot_has_its_price()
        {
            World w = Ready(out Hero _); At(w, "安邑").People = 4000;
            Assert.That(w.PriceOf("wei", Plots.Divide, "龐涓"), Is.EqualTo(200)); Assert.That(w.PriceOf("wei", Plots.Discord, "han"), Is.EqualTo(200));
            Assert.That(w.PriceOf("wei", Plots.Court, "龐涓"), Is.EqualTo(2 * World.Fee(w.Who("龐涓")))); Assert.That(w.PriceOf("wei", Plots.Rumor, Id(w, "安邑")), Is.EqualTo(200));
        }

        [Test]
        public void The_odds_are_a_sum_of_reasons()
        {
            World w = Ready(out Hero spy); Hero pang = w.Who("龐涓"); pang.Loyal = 70;
            Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "本來"), Is.EqualTo(50)); Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "公孫壯"), Is.EqualTo(20), "（90 − 50）÷ 2");
            Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "龐涓"), Is.EqualTo(-10), "他的忠誠"); Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "白圭"), Is.EqualTo(-10), "大梁最有智的人：（80 − 50）÷ 3");
            Assert.That(w.Likely(spy, "wei", Plots.Divide, "龐涓"), Is.EqualTo(50));
            foreach (int plot in new[] { Plots.Divide, Plots.Rumor, Plots.Discord })
                foreach (string aim in w.Aims("qin", "wei", plot)) Assert.That(w.Likely(spy, "wei", plot, aim), Is.EqualTo(Math.Clamp(w.Chances(spy, "wei", plot, aim).Sum(c => c.Points), 5, 90)), $"{plot} {aim}");
            pang.Loyal = 20; Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "龐涓"), Is.EqualTo(15), "本來就不滿的人好離間");
            spy.Trait = Trait.Ruse; Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "善謀"), Is.EqualTo(5)); spy.Trait = Trait.None;
            pang.Loyal = 40;
            Assert.That(Part(w, spy, "wei", Plots.Court, "龐涓", "本來"), Is.EqualTo(40)); Assert.That(Part(w, spy, "wei", Plots.Court, "龐涓", "忠誠"), Is.EqualTo(-10), "30 − 40");
            Assert.That(Part(w, spy, "wei", Plots.Court, "龐涓", "魏人"), Is.EqualTo(-15), "離不開本國"); pang.Home = "qin"; Assert.That(Part(w, spy, "wei", Plots.Court, "龐涓", "秦人"), Is.EqualTo(15), "叫他回家");
            pang.Home = "chu"; Assert.That(w.Chances(spy, "wei", Plots.Court, "龐涓").Count(c => c.Why.StartsWith("他是")), Is.Zero);
            Assert.That(Part(w, spy, "wei", Plots.Rumor, Id(w, "大梁"), "郡守"), Is.EqualTo(-15), "白圭有智"); Assert.That(Part(w, spy, "wei", Plots.Rumor, Id(w, "安邑"), "沒有郡守"), Is.EqualTo(10)); Assert.That(Part(w, spy, "wei", Plots.Rumor, Id(w, "安邑"), "白圭"), Is.Zero, "都城的人管不到安邑的街頭");
            Assert.That(Part(w, spy, "wei", Plots.Discord, "han", "交情"), Is.Zero); w.Nudge("wei", "han", 50); w.Nudge("han", "wei", 30); Assert.That(Part(w, spy, "wei", Plots.Discord, "han", "交情"), Is.EqualTo(-10), "越要好越難挑撥");
        }

        [Test]
        public void Strict_laws_a_sharp_eye_and_a_recent_arrest_make_it_harder()
        {
            World w = Ready(out Hero spy); int plain = w.Chances(spy, "wei", Plots.Divide, "龐涓").Sum(c => c.Points);
            w.Of("wei").Done |= 1 << Laws.Bail; Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "連坐"), Is.EqualTo(-15)); w.Of("wei").Done = 0;
            w.Of("wei").Wary = w.Season + 1; Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "抓過"), Is.EqualTo(-20)); w.Of("wei").Wary = w.Season; Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "抓過"), Is.Zero, "一年過了");
            w.Who("公子卬").Skill[Hero.Wit] = 98; Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "公子卬"), Is.EqualTo(-16), "換最有智的那個來看著"); Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "白圭"), Is.Zero);
            Assert.That(Part(w, spy, "wei", Plots.Divide, "公子卬", "公子卬"), Is.EqualTo(Part(w, spy, "wei", Plots.Divide, "公子卬", "忠誠")), "自己看不住自己");
            w.Who("公子卬").Skill[Hero.Wit] = w.Who("白圭").Skill[Hero.Wit] = 50; Assert.That(w.Chances(spy, "wei", Plots.Divide, "龐涓").Sum(c => c.Points), Is.EqualTo(plain + 10), "智不到 50 的不算");
            w.Dispatch(spy, "wei"); Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "熟"), Is.Zero, "還在路上"); w.EndSeason(); Assert.That(Part(w, spy, "wei", Plots.Divide, "龐涓", "熟"), Is.EqualTo(10));
            spy.Skill[Hero.Wit] = 1; w.Who("龐涓").Loyal = 100; w.Of("wei").Wary = w.Season + 1; Assert.That(w.Likely(spy, "wei", Plots.Divide, "龐涓"), Is.EqualTo(5), "再笨也有一點機會");
            spy.Skill[Hero.Wit] = 100; w.Of("wei").Wary = 0; Assert.That(w.Likely(spy, "wei", Plots.Rumor, Id(w, "安邑")), Is.EqualTo(90), "再聰明也可能失手");
        }

        /* ---- 下令、取消 ---- */

        [Test]
        public void An_order_takes_the_gold_and_the_man_sets_out()
        {
            World w = Ready(out Hero spy);
            Assert.That(w.Scheme(spy, "wei", Plots.Divide, "孔夜"), Is.Not.Null); Assert.That((w.Of("qin").Gold, spy.Plot, spy.Envoy), Is.EqualTo((1000, 0, (string)null)), "說不行就什麼都沒發生");
            Assert.That(w.Scheme(spy, "wei", Plots.Divide, "龐涓"), Is.Null);
            Assert.That((w.Of("qin").Gold, spy.Plot, spy.Aim, spy.Purse, spy.Envoy, spy.Due), Is.EqualTo((800, Plots.Divide, "龐涓", 200, "wei", w.Season + 1)));
            Assert.That(w.EnvoyOf("qin", "wei"), Is.Null); Assert.That(w.Fits(spy));
            w = Ready(out spy); w.Dispatch(spy, "wei"); w.EndSeason(); int gold = w.Of("qin").Gold;
            Assert.That(w.Scheme(spy, "wei", Plots.Discord, "han"), Is.Null); Assert.That((w.Of("qin").Gold, spy.Due, spy.Aim), Is.EqualTo((gold - 200, -1, "han"))); Assert.That(w.EnvoyOf("qin", "wei"), Is.SameAs(spy), "他還是使者"); Assert.That(w.Fits(spy));
        }

        [Test]
        public void In_wartime_he_slips_in_unseen()
        {
            World w = Ready(out Hero spy); w.Declare("qin", "wei");
            Assert.That(w.Dispatch(spy, "wei"), Is.Not.Null, "使者進不去"); Assert.That(w.Scheme(spy, "wei", Plots.Rumor, Id(w, "安邑")), Is.Null); Assert.That(w.Fits(spy));
            w = Ready(out spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); w.Declare("wei", "qin");
            Assert.That((spy.Envoy, spy.Plot, w.Of("qin").Gold), Is.EqualTo(("wei", Plots.Divide, 800)), "已經上路的照去"); Assert.That(w.Fits(spy));
            w = Ready(out spy); w.Dispatch(spy, "wei"); w.EndSeason(); int gold = w.Of("qin").Gold; w.Scheme(spy, "wei", Plots.Divide, "龐涓"); w.Declare("wei", "qin");
            Assert.That((spy.Envoy, spy.Plot, spy.Aim, spy.Purse, w.Of("qin").Gold), Is.EqualTo(((string)null, 0, (string)null, 0, gold)), "公開的使者被送出來，金帶回來"); Assert.That(w.Fits(spy));
        }

        [Test]
        public void Calling_it_off_brings_the_gold_back()
        {
            void Same(World w, Hero spy, int gold, string envoy) { Assert.That((spy.Plot, spy.Aim, spy.Purse, w.Of("qin").Gold, spy.Envoy), Is.EqualTo((0, (string)null, 0, gold, envoy))); Assert.That(w.Fits(spy)); }
            World w = Ready(out Hero spy); Assert.That(w.CallOff(spy), Is.Not.Null, "沒有在用計");
            w.Scheme(spy, "wei", Plots.Divide, "龐涓"); Assert.That(w.CallOff(spy), Is.Null); Same(w, spy, 1000, "wei"); Assert.That(spy.Due, Is.EqualTo(1), "計不做了，人照樣去當使者");
            w = Ready(out spy); w.Declare("qin", "wei"); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); Assert.That(w.CallOff(spy), Is.Null); Same(w, spy, 1000, null); Assert.That(spy.Due, Is.EqualTo(-1), "打仗時沒有使者，只好回來");
            w = Ready(out spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); Assert.That(w.Appoint(spy, -1, -1), Is.Null); Same(w, spy, 1000, null);
            w = Ready(out spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); Assert.That(w.Appoint(spy, -1, At(w, "雍").Place), Is.Null); Same(w, spy, 1000, null);
            w = Ready(out spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); Assert.That(w.Release(spy), Is.Null); Assert.That((spy.Plot, w.Of("qin").Gold), Is.EqualTo((0, 1000)));
            w = Ready(out spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); w.Bury(spy); Assert.That(w.Of("qin").Gold, Is.EqualTo(1000), "人死在半路，隨從把金帶回來");
            w = Ready(out spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); foreach (string n in Atlas.Start350["wei"]) w.Capture(At(w, n), "han", null);
            Assert.That(w.Of("wei").Dead); Same(w, spy, 1000, null);
        }

        [Test]
        public void What_a_man_carries_has_to_make_sense()
        {
            World w = Ready(out Hero spy); w.Scheme(spy, "wei", Plots.Divide, "龐涓"); Assert.That(w.Fits(spy));
            spy.Plot = 0; Assert.That(w.Fits(spy), Is.False, "沒有計卻帶著金"); spy.Purse = 0; Assert.That(w.Fits(spy), Is.False, "沒有計卻有對象"); spy.Aim = null; Assert.That(w.Fits(spy));
            spy.Plot = Plots.Divide; Assert.That(w.Fits(spy), Is.False, "有計卻沒有對象"); spy.Aim = "龐涓"; Assert.That(w.Fits(spy)); spy.Plot = 5; Assert.That(w.Fits(spy), Is.False); spy.Plot = Plots.Divide;
            spy.Envoy = null; spy.Due = -1; Assert.That(w.Fits(spy), Is.False, "不在別國卻有計");
            w = Ready(out spy); w.Dispatch(spy, "wei"); w.Declare("qin", "han"); spy.Envoy = "han"; Assert.That(w.Fits(spy), Is.False, "打仗時沒有使者"); spy.Plot = Plots.Discord; spy.Aim = "chu"; Assert.That(w.Fits(spy), "潛入的可以");
            spy.Due = -1; Assert.That(w.Fits(spy), Is.False, "敵國裡不會有公開的使者");
            spy.Due = w.Season + 1; spy.Plot = Plots.Rumor; spy.Aim = "999"; Assert.That(w.Fits(spy), Is.False); spy.Aim = "安邑"; Assert.That(w.Fits(spy), Is.False); spy.Plot = Plots.Discord; spy.Aim = "nowhere"; Assert.That(w.Fits(spy), Is.False);
            spy.Plot = Plots.Divide; spy.Aim = "已經死了的人"; Assert.That(w.Fits(spy), "上路以後他死了，是可能的");
        }
    }
}
