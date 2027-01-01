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

        /* ---- 見分曉 ---- */

        /// <summary>
        /// 換種子，找一局計成了（done）或失手了的。first 是下令以前先改什麼；Twin 是同一個種子、同樣改過、但沒有人用計的世界，用來比差多少。
        /// </summary>
        private static (World W, Hero Spy, World Twin) Played(bool done, int plot, string aim, Action<World> first = null, string player = "qin", ulong from = 1)
        {
            for (ulong seed = from; seed < from + 300; seed++)
            {
                World Start() { World o = World.Open(player, seed); Hero h = o.Who("公孫壯"); h.Skill[Hero.Wit] = 90; h.Trait = Trait.None; first?.Invoke(o); return o; }
                World w = Start(), twin = Start(); Hero spy = w.Who("公孫壯");
                Assert.That(w.Scheme(spy, "wei", plot, plot == Plots.Rumor ? Id(w, aim) : aim), Is.Null);
                w.EndSeason(); twin.EndSeason();
                Assert.That((spy.Plot, spy.Aim, spy.Purse), Is.EqualTo((0, (string)null, 0)), "過了一季一定有結果"); Assert.That(w.Heroes.All(w.Fits));
                if (w.Of("wei").Wary == 0 == done) return (w, spy, twin);
            }
            throw new AssertionException("300 局都沒有這種結果");
        }
        private static bool Heard(World w, params string[] words) => w.News.Any(n => words.All(n.Text.Contains));

        [Test]
        public void A_success_does_just_what_it_says()
        {
            (World w, Hero spy, World twin) = Played(true, Plots.Divide, "龐涓");
            Assert.That(twin.Who("龐涓").Loyal - w.Who("龐涓").Loyal, Is.EqualTo(38).And.EqualTo(Plots.Bite(Plots.Divide, 90)), "20 ＋ 90 ÷ 5");
            Assert.That((w.EnvoyOf("qin", "wei"), spy.Due, twin.Of("qin").Gold - w.Of("qin").Gold, spy.Merit - twin.Who("公孫壯").Merit), Is.EqualTo((spy, -1, 200, 20)), "辦完留在那裡當使者，記一筆功勞");
            Assert.That((w.Of("qin").Trust, w.Regard("wei", "qin")), Is.EqualTo((twin.Of("qin").Trust, twin.Regard("wei", "qin"))), "沒有人知道");
            (w, _, twin) = Played(true, Plots.Rumor, "安邑"); Assert.That((At(twin, "安邑").Mood - At(w, "安邑").Mood, Plots.Bite(Plots.Rumor, 90), At(w, "安邑").Rumor), Is.EqualTo((19, 19, w.Season)), "12 ＋ 90 ÷ 12");
            (w, _, twin) = Played(true, Plots.Discord, "han"); Assert.That((twin.Regard("wei", "han") - w.Regard("wei", "han"), twin.Regard("han", "wei") - w.Regard("han", "wei")), Is.EqualTo((38, 38)));
            (w, _, _) = Played(true, Plots.Divide, "龐涓", o => o.Who("龐涓").Loyal = 5); Assert.That(w.Who("龐涓").Loyal, Is.Zero, "不會變成負的");
        }

        [Test]
        public void A_man_who_is_won_over_leaves_his_army_behind()
        {
            (World w, Hero spy, World twin) = Played(true, Plots.Court, "龐涓", o => o.Who("龐涓").Loyal = 40);
            Hero pang = w.Who("龐涓"); Host army = First(w, "wei");
            Assert.That((pang.Realm, pang.Loyal, pang.Due, w.HostOf(pang)), Is.EqualTo(("qin", 60, -1, (Host)null))); Assert.That((army.Hero, army.Realm, army.Troops.Count), Is.EqualTo(((Hero)null, "wei", First(twin, "wei").Troops.Count)));
            Assert.That(w.Homeward(pang), "人還在路上，下一季才到咸陽"); Assert.That(w.CellOf(pang), Is.EqualTo(army.Cell)); w.EndSeason(); Assert.That(w.Homeward(pang), Is.False);
            (w, _, twin) = Played(true, Plots.Court, "龐涓", o => o.Who("龐涓").Loyal = 40);
            Assert.That((twin.Regard("wei", "qin") - w.Regard("wei", "qin"), twin.Of("qin").Gold - w.Of("qin").Gold), Is.EqualTo((10, 2 * World.Fee(twin.Who("龐涓")))), "挖走人家的將軍，人家記得");
            (w, _, _) = Played(true, Plots.Court, "白圭", o => o.Who("白圭").Loyal = 40); Assert.That((w.Who("白圭").Realm, At(w, "大梁").Keeper, At(w, "大梁").Realm), Is.EqualTo(("qin", (Hero)null, "wei")));
            (w, _, _) = Played(true, Plots.Court, "龐涓", o => o.Who("龐涓").Loyal = 50); Assert.That(w.Who("龐涓").Realm, Is.EqualTo("qin"), "上路以後忠誠又漲過 50，只是比較難，不算白跑");
            Assert.That(w.Epic.Count(e => e.Text.Contains("龐涓") && e.Text.Contains("投奔")), Is.EqualTo(1), "名將換了國家，要記進大事年表");
        }

        [Test]
        public void A_failure_has_to_be_paid_for()
        {
            (World w, Hero spy, World twin) = Played(false, Plots.Divide, "龐涓");
            Assert.That((twin.Regard("wei", "qin") - w.Regard("wei", "qin"), twin.Of("qin").Trust - w.Of("qin").Trust, w.Of("wei").Wary - w.Season), Is.EqualTo((15, 5, 4)));
            Assert.That((w.Who("龐涓").Loyal, twin.Of("qin").Gold - w.Of("qin").Gold, w.EnvoyOf("qin", "wei")), Is.EqualTo((twin.Who("龐涓").Loyal, 200, (Hero)null)), "金拿不回來，人也留不下來");
            int held = 0, home = 0; ulong seed = 1;
            for (int i = 0; i < 40; i++, seed += 7)
            {
                (w, spy, _) = Played(false, Plots.Divide, "龐涓", null, "qin", seed);
                if (spy.Holder == "wei") held++; else { Assert.That((spy.Realm, spy.Holder, w.Homeward(spy)), Is.EqualTo(("qin", (string)null, true)), "被趕回來，還在路上"); home++; }
            }
            Assert.That(held, Is.InRange(10, 30), "一半一半"); Assert.That(home, Is.EqualTo(40 - held));
            Assert.That(w.Chances(w.Who("公子虔"), "wei", Plots.Divide, "龐涓").Any(c => c.Why.Contains("抓過") && c.Points == -20), "接下來一年查得緊"); Peaceful(w, 4); Assert.That(w.Chances(w.Who("公子虔"), "wei", Plots.Divide, "龐涓").Any(c => c.Why.Contains("抓過")), Is.False);
        }

        [Test]
        public void In_wartime_he_comes_home_when_it_is_done()
        {
            (World w, Hero spy, _) = Played(true, Plots.Divide, "龐涓", o => o.Declare("qin", "wei"));
            Assert.That((spy.Envoy, spy.Holder, w.Homeward(spy), w.EnvoyOf("qin", "wei")), Is.EqualTo(((string)null, (string)null, true, (Hero)null))); w.EndSeason(); Assert.That(w.Homeward(spy), Is.False);
        }

        [Test]
        public void If_there_is_nobody_left_to_work_on_he_brings_the_gold_back()
        {
            void Wasted(string what, int plot, string aim, Action<World> then, bool stays = true, Action<World> first = null)
            {
                World Start() { World o = Ready(out Hero _); first?.Invoke(o); return o; }
                World w = Start(), twin = Start(); Hero spy = w.Who("公孫壯"); Assert.That(w.Scheme(spy, "wei", plot, plot == Plots.Rumor ? Id(w, aim) : aim), Is.Null, what);
                then(w); then(twin); w.EndSeason(); twin.EndSeason();
                Assert.That((w.Of("qin").Gold, w.Of("wei").Wary, spy.Plot, w.EnvoyOf("qin", "wei") == spy, spy.Holder), Is.EqualTo((twin.Of("qin").Gold, 0, 0, stays, (string)null)), what); Assert.That(w.Fits(spy), what);
                Assert.That(Heard(w, "公孫壯", "白跑"), what);
            }
            Wasted("人死了", Plots.Divide, "龐涓", w => w.Bury(w.Who("龐涓")));
            Wasted("人走了", Plots.Court, "龐涓", w => w.Release(w.Who("龐涓")), true, w => w.Who("龐涓").Loyal = 30);
            Wasted("人被別國抓走", Plots.Divide, "龐涓", w => w.Seize(w.Who("龐涓"), "qi", 1));
            Wasted("城換了主人", Plots.Rumor, "安邑", w => w.Capture(At(w, "安邑"), "han", null));
            Wasted("兩國自己打起來了", Plots.Discord, "han", w => w.Declare("han", "wei"));
            Wasted("成了自己人", Plots.Divide, "龐涓", w => w.Sign("qin", "wei", Treaty.Ally));
            Wasted("打仗時人死了", Plots.Divide, "龐涓", w => w.Bury(w.Who("龐涓")), false, w => w.Declare("qin", "wei"));
        }

        [Test]
        public void The_one_who_is_hurt_hears_of_it_but_learns_who_did_it_only_when_it_fails()
        {
            (World w, _, _) = Played(true, Plots.Divide, "龐涓", null, "wei"); Assert.That(Heard(w, "龐涓", "忠誠", "38")); Assert.That(w.News.Any(n => n.Text.Contains("公孫壯") || n.Text.Contains("秦")), Is.False, "不知道是誰");
            (w, _, _) = Played(true, Plots.Rumor, "安邑", null, "wei"); Assert.That(Heard(w, "安邑", "流言", "19")); Assert.That(w.News.Any(n => n.Text.Contains("公孫壯")), Is.False);
            foreach (string me in new[] { "wei", "han" }) { (w, _, _) = Played(true, Plots.Discord, "han", null, me); Assert.That(Heard(w, "挑撥", "38"), me); Assert.That(w.News.Any(n => n.Text.Contains("公孫壯")), Is.False); }
            foreach (string me in new[] { "qin", "wei", "yan" }) { (w, _, _) = Played(false, Plots.Divide, "龐涓", null, me); Assert.That(Heard(w, "秦", "公孫壯", "離間", "龐涓", "識破"), me); }
            foreach (string me in new[] { "qin", "wei", "yan" }) { (w, _, _) = Played(true, Plots.Court, "龐涓", o => o.Who("龐涓").Loyal = 40, me); Assert.That(Heard(w, "龐涓", "秦"), me); }
            (w, _, _) = Played(true, Plots.Divide, "龐涓", null, "yan"); Assert.That(w.News.Any(n => n.Text.Contains("龐涓")), Is.False, "不關燕國的事，燕國不會知道");
            (w, _, _) = Played(true, Plots.Divide, "龐涓"); Assert.That(Heard(w, "公孫壯", "離間", "龐涓", "38"), "自己派的，知道成了");
        }

        [Test]
        public void A_town_listens_to_rumours_only_once_a_year()
        {
            (World w, Hero spy, _) = Played(true, Plots.Rumor, "安邑"); string town = Id(w, "安邑"); w.Of("qin").Gold = 5000;
            Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, town), Does.Contain("一年")); Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, Id(w, "鄴")), Is.Null);
            Peaceful(w, 3); Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, town), Is.Not.Null); Peaceful(w, 1); Assert.That(w.NoPlot(spy, "wei", Plots.Rumor, town), Is.Null);
        }

        [Test]
        public void Two_plots_can_cross_on_the_road()
        {
            int won = 0;
            for (ulong seed = 1; seed < 60; seed++)
            {
                World w = World.Open("qin", seed); Hero mine = w.Who("公孫壯"), his = w.Who("公子卬"); mine.Skill[Hero.Wit] = his.Skill[Hero.Wit] = 100; his.Loyal = 1; w.Who("商鞅").Loyal = 1; int gold = w.Of("wei").Gold;
                Assert.That(w.Scheme(mine, "wei", Plots.Court, "公子卬"), Is.Null); Assert.That(w.Scheme(his, "qin", Plots.Court, "商鞅"), Is.Null);
                int change = w.Change("wei").Gold; w.EndSeason(); Assert.That(w.Heroes.All(w.Fits), $"種子 {seed}");
                if (his.Realm != "qin") continue;
                won++; Assert.That((his.Plot, his.Envoy, w.Who("商鞅").Realm, w.Of("wei").Gold), Is.EqualTo((0, (string)null, "qin", gold + change)), "他自己先被說動了，帶著的金還給魏");
            }
            Assert.That(won, Is.GreaterThan(20));
        }

        [Test]
        public void The_same_seed_ends_the_same_way()
        {
            string Play(ulong seed) { World w = World.Open("qin", seed); w.Scheme(w.Who("公孫壯"), "wei", Plots.Divide, "龐涓"); w.EndSeason(); return SaveFile.Write(w); }
            for (ulong seed = 1; seed <= 5; seed++) Assert.That(Play(seed), Is.EqualTo(Play(seed)), "讀檔重來也是同樣的結果");
        }

        /* ---- 電腦怎麼用 ---- */

        /// <summary>秦和魏在打，秦的國庫有 gold 金，公孫壯在咸陽閒著。別國太平無事。</summary>
        private static World Scheming(out Hero spy, int gold = 3000) { World w = Ready(out spy, "yan"); w.Declare("qin", "wei"); w.Of("qin").Gold = gold; return w; }
        /// <summary>讓 realm 走一回合，看它派誰去用什麼計；沒有用計是 null。</summary>
        private static string Move(World w, string realm = "qin") { RegentTests.Turn(w, realm); Assert.That(w.Heroes.All(w.Fits)); return w.HeroesOf(realm).SingleOrDefault(h => h.Plot != 0) is Hero h ? w.Deed(h.Envoy, h.Plot, h.Aim) : null; }

        [Test]
        public void The_court_strikes_where_the_enemy_is_weak()
        {
            World w = Scheming(out Hero _); w.Who("龐涓").Loyal = 25; Assert.That(Move(w), Is.EqualTo("招攬魏的龐涓"), "敵國的大將不得志");
            w = Scheming(out _); w.Capture(At(w, "商"), "wei", null); At(w, "商").Mood = 26; Assert.That(Move(w), Is.EqualTo("在商傳流言"), "被佔走的故土快叛變了，再推一把");
            w = Scheming(out _); w.Who("龐涓").Loyal = 52; Assert.That(Move(w), Is.EqualTo("離間魏的龐涓"), "差一點就招攬得動");
        }

        [Test]
        public void The_court_leaves_friends_and_strangers_alone_and_never_spends_its_last_gold()
        {
            World w = Scheming(out Hero _, 99 + World.Fee(Ready(out Hero _).Who("龐涓")) * 2); w.Who("龐涓").Loyal = 25; Assert.That(Move(w), Is.Not.EqualTo("招攬魏的龐涓"), "手上要留 100 金");
            foreach (Action<World> tie in new Action<World>[] { o => o.Sign("qin", "wei", Treaty.Ally), o => o.Submit("wei", "qin"), o => { } })
            {
                w = Ready(out _, "yan"); tie(w); w.Of("qin").Gold = 3000; w.Who("龐涓").Loyal = 25; w.Nudge("qin", "wei", 0); w.Between("qin", "wei").TruceUntil = 99; Assert.That(Move(w), Is.Null, "自己人、或沒有過節的，不去招惹");
            }
            w = Ready(out _, "yan"); w.Of("qin").Gold = 3000; w.Who("龐涓").Loyal = 10; w.Nudge("qin", "wei", -60); w.Between("qin", "wei").TruceUntil = 99; Assert.That(Move(w), Is.EqualTo("招攬魏的龐涓"), "沒在打，但是積怨已深");
        }

        [Test]
        public void The_court_calls_a_governor_home_when_the_prize_is_worth_it()
        {
            World w = Scheming(out Hero spy); foreach (string n in new[] { "公子虔", "商鞅", "景監" }) w.Who(n).Skill[Hero.Wit] = 10;
            w.Appoint(spy, -1, At(w, "雍").Place); w.EndSeason(); w.Of("qin").Gold = 3000; Assert.That(w.TownOf(spy), Is.Not.Null); w.Who("龐涓").Loyal = 20;
            Assert.That(Move(w), Is.Null); Assert.That((w.TownOf(spy), w.Homeward(spy)), Is.EqualTo(((Town)null, true)), "先叫他回都城"); w.EndSeason(); w.Of("qin").Gold = 3000; w.Who("龐涓").Loyal = 20;
            Assert.That(Move(w), Is.EqualTo("招攬魏的龐涓")); Assert.That(spy.Plot, Is.Not.Zero, "最有智的那一個去");
            w = Scheming(out spy); w.Who("龐涓").Loyal = 20; foreach (Hero h in w.HeroesOf("qin").Where(h => h != w.Who("商鞅")).ToArray()) w.Seize(h, "chu", 1); Assert.That(Move(w), Is.Null, "只剩帶兵的，走不開"); Assert.That(w.HostOf(w.Who("商鞅")), Is.Not.Null);
        }

        [Test]
        public void The_court_knows_what_a_plot_is_worth()
        {
            World w = Scheming(out Hero spy); double Worth(int plot, string aim) => Regent.Spite(w, spy, "wei", plot, plot == Plots.Rumor ? Id(w, aim) : aim);
            w.Who("龐涓").Loyal = 52; w.Who("龍賈").Loyal = 52; w.Who("白圭").Loyal = 95;
            Assert.That(Worth(Plots.Divide, "龐涓"), Is.GreaterThan(Worth(Plots.Divide, "龍賈")), "越能幹的越值錢"); Assert.That(Worth(Plots.Divide, "龍賈"), Is.GreaterThan(Worth(Plots.Divide, "白圭")), "忠心的動搖不了");
            At(w, "安邑").Mood = At(w, "鄴").Mood = 60; double calm = Worth(Plots.Rumor, "安邑"); At(w, "安邑").Mood = 32; Assert.That(Worth(Plots.Rumor, "安邑"), Is.GreaterThan(calm * 1.5), "民心低的城更怕流言");
            double apart = Worth(Plots.Discord, "han"); w.Sign("wei", "han", Treaty.Ally); Assert.That(Worth(Plots.Discord, "han"), Is.GreaterThan(apart + 100), "拆散敵人的同盟");
            w.Sign("qin", "han", Treaty.Ally); Assert.That(Worth(Plots.Discord, "han"), Is.LessThanOrEqualTo(0), "自己的盟國不拿來挑撥");
        }

        [Test]
        public void Whole_games_with_plots_stay_sound()
        {
            int used = 0, caught = 0;
            Parallel(4, seed =>
            {
                World w = World.Open("", seed); w.Tried = (h, at, plot, done) => { System.Threading.Interlocked.Increment(ref used); if (done == false) System.Threading.Interlocked.Increment(ref caught); };
                while (w.Season < 60 && w.End == Ending.None)
                {
                    int season = w.Season; while (w.Season == season && w.End == Ending.None) Regent.Step(w);
                    foreach (Hero h in w.Heroes) Assert.That(w.Fits(h), $"種子 {seed} 第 {w.Season} 季 {h.Name}"); Assert.That(w.Realms.All(r => r.Gold >= 0));
                }
            });
            Assert.That(used, Is.GreaterThan(4 * 2), "四局各玩十五年"); Assert.That(caught, Is.InRange(1, used - 1), "有成有敗");
        }
        private static void Parallel(int n, Action<ulong> play) => System.Threading.Tasks.Parallel.For(1, n + 1, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 2 }, i => play((ulong)(i * 7919)));
    }
}
