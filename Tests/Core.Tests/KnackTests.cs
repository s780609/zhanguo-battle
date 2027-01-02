using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>特色選項：盾兵結盾牆、戟兵架戟、車騎輪衝、輕步兵奮擊。每一種都有代價，不是開著就好。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class KnackTests
    {
        private const double North = -Math.PI / 2;
        private static readonly int[] Seeds = { 3, 11, 29 };

        private static void On(Unit u, bool on = true, Battle w = null) => Abilities.Press(w, new List<Unit> { u }, Abilities.Of(new List<Unit> { u }).Last());

        /// <summary>這個兵種是哪一國的；大家都有的就當魏國。</summary>
        private static string Home(string type) => States.All.FirstOrDefault(s => s.Value.Elite == type).Key ?? "wei";

        private static double Strength(Unit u) => u.Men.Sum(m => m.Hp) / (u.N0 * u.T.Hp);

        /// <summary>兩隊面對面，第一隊開或不開特色，打完 seconds 秒各剩幾成力氣（生命加起來）。跑三組亂數取平均。</summary>
        private static (double Mine, double Theirs) Fight(string me, string foe, bool on, double gap, double seconds, Action<Battle, Unit, Unit> start, int[] seeds = null)
        {
            double a = 0, b = 0;
            seeds = seeds ?? Seeds;
            foreach (int seed in seeds)
            {
                Battle w = Quiet(seed, new Dictionary<string, int> { [me] = 1 }, new Dictionary<string, int> { [foe] = 1 }, Home(me), Home(foe), land: Open);
                Unit u = Of(w, me), v = Of(w, foe, 1);
                Face(w, u, v, gap);
                if (on) On(u, true, w);
                Run(w, 3);
                start(w, u, v);
                Run(w, seconds);
                a += Strength(u); b += Strength(v);
            }
            TestContext.WriteLine($"{me} 對 {foe}，{(on ? "開" : "沒開")}：剩 {a / seeds.Length:P1}，對方剩 {b / seeds.Length:P1}");
            return (a / seeds.Length, b / seeds.Length);
        }

        [Test]
        public void Every_unit_has_exactly_one_of_its_own()
        {
            foreach (string t in Units.Types.Keys)
            {
                List<Ability> own = Abilities.Of(new List<Unit> { new Unit { Type = t, T = Units.Types[t] } });
                own.Remove(Abilities.Rush); own.Remove(Abilities.Stand);
                Assert.That(own, Has.Count.EqualTo(1), t);
            }
            Ability Own(string t) => Abilities.Of(new List<Unit> { new Unit { Type = t, T = Units.Types[t] } }).Last();
            Assert.That(new[] { "dun", "xijia" }.Select(Own), Is.All.SameAs(Abilities.Wall));
            Assert.That(new[] { "ji", "wuzu" }.Select(Own), Is.All.SameAs(Abilities.Brace));
            Assert.That(new[] { "qi", "beidi", "che" }.Select(Own), Is.All.SameAs(Abilities.Wheel));
            Assert.That(new[] { "dao", "ruishi", "jiji" }.Select(Own), Is.All.SameAs(Abilities.Fury));
            Assert.That(new[] { "nu", "jinnu", "qishe" }.Select(Own), Is.All.SameAs(Abilities.Evade));
        }

        /// <summary>武卒「冠冑帶劍」：近了身換劍打，不像戟兵那樣被短兵剋死。</summary>
        [Test]
        public void Wei_infantry_carry_a_sword_and_do_not_fear_blades()
        {
            UnitType ji = Units.Types["ji"], dao = Units.Types["dao"], wuzu = Units.Types["wuzu"];
            Assert.That(Counter.Edge(wuzu, dao), Is.EqualTo(1), "短兵近身，武卒照樣使得上力");
            Assert.That(Counter.Edge(ji, dao), Is.LessThan(1), "戟兵就施展不開");
            Assert.That(Counter.Edge(dao, wuzu), Is.InRange(1.01, Counter.Edge(dao, ji) - .3), "短兵對武卒還是佔一點便宜");
            Assert.That(Counter.Edge(wuzu, Units.Types["qi"]), Is.EqualTo(Counter.Edge(ji, Units.Types["qi"])), "對騎兵和戟兵一樣");
        }

        /// <summary>相剋要打得出來：同價的短兵和戟兵單挑，短兵要贏；架得住騎兵的還是戟兵。</summary>
        [Test]
        public void Swords_beat_halberds_at_the_same_price()
        {
            Assert.That(Units.Cost["dao"].Hire, Is.EqualTo(Units.Cost["ji"].Hire));
            (double mine, double theirs) = Fight("dao", "ji", false, 60, 130, (w, u, v) => { w.OrderAttack(u, v); w.OrderAttack(v, u); }, Many.Take(8).ToArray());
            Assert.That(mine, Is.GreaterThan(theirs + .1));
        }

        /* ---- 盾牆 ---- */

        [Test]
        public void A_shield_wall_stops_most_of_the_bolts()
        {
            void Shoot(Battle w, Unit u, Unit v) { v.Fire = true; w.OrderAttack(v, u); }
            double open = 1 - Fight("dun", "nu", false, 60, 45, Shoot).Mine, wall = 1 - Fight("dun", "nu", true, 60, 45, Shoot).Mine;
            Assert.That(open, Is.GreaterThan(.08), "沒結盾牆的要真的有傷亡，不然比不出來");
            Assert.That(wall, Is.LessThan(open * .55));
        }

        [Test]
        public void A_shield_wall_lasts_longer_but_kills_less()
        {
            void Hit(Battle w, Unit u, Unit v) => w.OrderAttack(v, u);
            (double mine, double theirs) = Fight("dun", "ruishi", false, 30, 60, Hit);
            (double held, double spared) = Fight("dun", "ruishi", true, 30, 60, Hit);
            Assert.That(held, Is.GreaterThan(mine + .05), "撐得久");
            Assert.That(spared, Is.GreaterThan(theirs), "打不死人");
        }

        [Test]
        public void A_shield_wall_closes_up_and_only_walks()
        {
            Battle w = Quiet(5);
            Unit u = Of(w, "dun");
            Clear(w, u);
            Put(u, 0, 90, North);
            u.Haste = true;
            double Wide() => u.Men.Max(m => m.X) - u.Men.Min(m => m.X);
            double Apart() => u.Men.Average(m => u.Men.Where(o => o != m).Min(o => M.Hyp(o.X - m.X, o.Z - m.Z)));
            double wide = Wide(), loose = Apart();
            On(u, true, w);
            Run(w, 8);
            Assert.That(Apart(), Is.LessThan(loose * .88), "肩並肩");
            Assert.That(Wide(), Is.EqualTo(wide).Within(1.5), "正面還是一樣寬，旁邊不會露出空隙");
            Orders.Move(w, new List<Unit> { u }, 0, 20, false);
            bool ran = false;
            double z = u.Cz;
            Run(w, 20, () => ran |= u.Running);
            Assert.That(ran, Is.False, "結著盾牆跑不起來");
            Assert.That(Abilities.Wall.On(u), "走路不會散掉");
            Assert.That(z - u.Cz, Is.InRange(12, 30), "走得比平常慢，可是會走");
        }

        [Test]
        public void Letting_go_gives_back_exactly_what_they_were()
        {
            foreach (string t in new[] { "dun", "xijia", "ji", "wuzu", "dao", "ruishi", "jiji", "qi", "che" })
            {
                Battle w = Quiet(5, new Dictionary<string, int> { [t] = 1 }, a: Home(t), land: Open);
                Unit u = Of(w, t);
                Clear(w, u);
                Put(u, 0, 90, North);
                int files = u.Files;
                On(u, true, w);
                Run(w, 4);
                On(u, false, w);
                Run(w, .1);
                Assert.That((u.T, u.Files), Is.EqualTo((Units.Types[t], files)), t);
                Assert.That(Abilities.Of(new List<Unit> { u }).Last().On(u), Is.False, t);
            }
        }

        /* ---- 架戟 ---- */

        /// <summary>撞上去那一下的差別一兩成，亂數多跑幾組才比得準。</summary>
        private static readonly int[] Many = Enumerable.Range(1, 16).ToArray();

        private static void Charge(Battle w, Unit u, Unit v) => w.OrderAttack(v, u, true);

        [Test]
        public void Cavalry_that_rides_onto_set_halberds_is_broken()
        {
            (double mine, double theirs) = Fight("ji", "qi", false, 90, 22, Charge, Many);
            (double set, double broken) = Fight("ji", "qi", true, 90, 22, Charge, Many);
            Assert.That(broken, Is.LessThan(theirs - .09), "騎兵自己撞上戟尖");
            Assert.That(set, Is.GreaterThanOrEqualTo(mine - .01), "戟兵不會更慘");
        }

        [Test]
        public void Chariots_do_not_roll_over_them_either()
        {
            (double mine, double theirs) = Fight("ji", "che", false, 100, 26, Charge, Many);
            (double set, double broken) = Fight("ji", "che", true, 100, 26, Charge, Many);
            Assert.That(broken, Is.LessThan(theirs - .1));
            Assert.That(set, Is.GreaterThan(mine - .03));
        }

        [Test]
        public void It_takes_a_moment_to_set_and_does_nothing_from_behind()
        {
            void Behind(Battle w, Unit u, Unit v) { Put(v, 0, u.Cz + 90, North); w.OrderAttack(v, u, true); }
            (double mine, double theirs) = Fight("ji", "qi", false, 90, 22, Behind);
            (double set, double rode) = Fight("ji", "qi", true, 90, 22, Behind);
            Assert.That(rode, Is.GreaterThan(theirs - .06), "背後沒有戟尖");
            Assert.That(set, Is.LessThan(mine + .03), "架著轉不了身，背後只會更慘");
            Battle b = Quiet(5);
            Unit k = Of(b, "ji");
            Clear(b, k);
            Put(k, 0, 60, North);
            On(k, true, b);
            Run(b, 1);
            Assert.That(k.Poise, Is.LessThan(1), "一秒還架不好");
            Run(b, 2.5);
            Assert.That(k.Poise, Is.EqualTo(1));
        }

        [Test]
        public void Set_halberds_stay_put_until_told_to_go()
        {
            Battle w = Quiet(5);
            Unit u = Of(w, "ji"), v = Of(w, "dao", 1);
            Clear(w, u, v);
            Put(u, 0, 60, North); Put(v, 0, 22, -North);
            w.Appoint(0, new Officers(w, 0));
            var us = new List<Unit> { u };
            Orders.Move(w, us, 0, 90, false);
            Abilities.Press(w, us, Abilities.Brace);
            Assert.That((u.Goal, Abilities.Brace.On(u)), Is.EqualTo(((Goal?)null, true)), "停下來架好");
            double x = u.Cx, z = u.Cz;
            Run(w, 15);
            Assert.That(M.Hyp(u.Cx - x, u.Cz - z), Is.LessThan(2), "部隊長不會把他們帶走");
            Orders.Move(w, us, 0, 95, false);
            Assert.That(Abilities.Brace.On(u), Is.False, "一走就收起來");
            Assert.That(u.T, Is.SameAs(Units.Types["ji"]));
        }

        /// <summary>沒有人下命令時，部隊長看到騎兵衝過來會自己架戟；騎兵走了就收起來。</summary>
        [Test]
        public void An_idle_officer_sets_them_when_horses_come()
        {
            Battle w = Quiet(5, land: Open);
            Unit u = Of(w, "ji"), v = Of(w, "qi", 1);
            Clear(w, u, v);
            Put(u, 0, 60, North); Put(v, 0, -60, -North);
            w.Appoint(0, new Officers(w, 0));
            Run(w, 2);
            Assert.That(Abilities.Brace.On(u), Is.False, "還遠");
            w.OrderAttack(v, u, true);
            bool set = false;
            for (int i = 0; i < 30 * 12 && u.Touch == 0; i++) { w.Step(); set |= u.Poise >= 1; }
            Assert.That(set, "撞上來之前就架好了");
            Put(v, 0, -200, -North); v.Foe = null;
            Run(w, 14);
            Assert.That(Abilities.Brace.On(u), Is.False, "騎兵走了");
        }

        /* ---- 輪衝 ---- */

        /// <summary>一場裡撞上去幾次，和兩次之間離得最遠多少。</summary>
        private static (int Hits, double Far, Battle W) Wheels(string type, bool on, double seconds, int seed = 5)
        {
            Battle w = Quiet(seed, new Dictionary<string, int> { [type] = 1 }, new Dictionary<string, int> { ["dun"] = 1 }, Home(type), land: Open);
            Unit u = Of(w, type), v = Of(w, "dun", 1);
            Face(w, u, v, 100);
            if (on) On(u, true, w);
            Orders.Attack(w, new List<Unit> { u }, v);
            int hits = 0;
            double far = 0;
            bool was = false;
            Run(w, seconds, () =>
            {
                if (u.Burst && !was) hits++;
                was = u.Burst;
                if (hits > 0) far = Math.Max(far, u.Dist(v));
            });
            return (hits, far, w);
        }

        [Test]
        public void Horsemen_pull_out_and_charge_again_by_themselves([Values("qi", "beidi", "che")] string type)
        {
            (int once, double near, _) = Wheels(type, false, 70);
            (int again, double far, Battle w) = Wheels(type, true, 70);
            Assert.That(once, Is.EqualTo(1), "沒開的只衝一次，之後留在裡面砍");
            Assert.That(again, Is.GreaterThanOrEqualTo(2), "開了會再衝");
            Assert.That(far, Is.GreaterThan(38).And.GreaterThan(near), "先拉開，才有衝勁");
            Assert.That(far, Is.LessThan(90), "也不要跑到天邊");
            Assert.That(Abilities.Wheel.On(Of(w, type)));
        }

        [Test]
        public void A_new_order_is_obeyed_at_once_and_the_switch_stays_on()
        {
            Battle w = Quiet(5, land: Open);
            Unit u = Of(w, "qi"), v = Of(w, "dun", 1);
            Face(w, u, v, 100);
            On(u, true, w);
            var us = new List<Unit> { u };
            Orders.Attack(w, us, v);
            for (int i = 0; i < 30 * 40 && !(u.Goal != null && u.Foe == null); i++) w.Step();
            Assert.That(u.Goal, Is.Not.Null, "正在拉開");
            Orders.Move(w, us, 60, 20, false, true);
            Run(w, 30);
            Assert.That(M.Hyp(u.Cx - 60, u.Cz - 20), Is.LessThan(4), "去玩家點的地方，不會又跑回去衝");
            Assert.That(Abilities.Wheel.On(u));
        }

        [Test]
        public void When_the_prey_runs_they_stop_wheeling()
        {
            (_, _, Battle w) = Wheels("qi", true, 30);
            Unit u = Of(w, "qi"), v = Of(w, "dun", 1);
            v.Rout = true;
            Run(w, 20);
            Assert.That((u.Foe, u.Goal), Is.EqualTo(((Unit)null, (Goal?)null)), "對手潰逃了就停下來等命令");
        }

        /* ---- 奮擊 ---- */

        [Test]
        public void Fury_kills_faster_and_costs_more([Values("dao", "ruishi", "jiji")] string type)
        {
            void Hit(Battle w, Unit u, Unit v) => w.OrderAttack(u, v);
            (double mine, double theirs) = Fight(type, "ji", false, 30, 40, Hit);
            (double paid, double cut) = Fight(type, "ji", true, 30, 40, Hit);
            Assert.That(cut, Is.LessThan(theirs - .03), "殺得快");
            Assert.That(paid, Is.LessThan(mine + .02), "自己也沒比較安全");
        }

        [Test]
        public void Fury_burns_out()
        {
            Battle w = Quiet(5, new Dictionary<string, int> { ["ruishi"] = 1 }, new Dictionary<string, int> { ["xijia"] = 2 }, a: "qin", b: "chu", land: Open);
            Unit u = Of(w, "ruishi"), v = Of(w, "xijia", 1);
            Face(w, u, v, 30);
            On(u, true, w);
            w.OrderAttack(u, v);
            double off = -1;
            Run(w, 120, () => { if (off < 0 && !Abilities.Fury.On(u)) off = w.T; });
            Assert.That(off, Is.InRange(20, 90), "力氣用完就停");
            Assert.That(u.T, Is.SameAs(Units.Types["ruishi"]));
        }

        /* ---- 敵將 ---- */

        /// <summary>兩軍打一場，記下敵將那邊用過哪些特色。四種都看到了就不用再打。</summary>
        private static void Use(Skill skill, int seed, double seconds, HashSet<Knack> used)
        {
            // 兩種對手輪著來：槍矛多的逼他結盾牆、架戟；有短兵的，敵騎才有步兵可以反覆衝
            var mine = Array.IndexOf(Seeds, seed) % 2 == 0 ? new Dictionary<string, int> { ["qi"] = 3, ["ji"] = 2, ["nu"] = 3 } : new Dictionary<string, int> { ["qi"] = 3, ["ji"] = 1, ["dao"] = 2, ["nu"] = 2 };
            var theirs = new Dictionary<string, int> { ["ji"] = 3, ["ruishi"] = 2, ["dun"] = 2, ["qi"] = 2, ["nu"] = 1 };
            Scenario sc = Army.Field("zhao", "qin", "plain:5", 1800, mine, theirs);
            sc.Skill = skill;
            sc.Map = Flat;
            var w = new Battle(sc, new Dice(seed).Next);
            foreach (Unit u in w.Units) if (u.Side == 0 && u.General == null) Orders.Attack(w, new List<Unit> { u }, w.NearestFoe(u), u.T.Cav);
            while (w.T < seconds && used.Count < 4)
            {
                w.Step(); w.Events.Clear();
                foreach (Unit u in w.Units) if (u.Side == 1 && u.Form) used.Add(u.T.Knack);
            }
        }

        [Test]
        public void A_good_general_uses_them_all()
        {
            var used = new HashSet<Knack>();
            foreach (int seed in Seeds) if (used.Count < 4) Use(Skill.Hard, seed, 120, used);
            Assert.That(used, Is.SupersetOf(new[] { Knack.Wall, Knack.Brace, Knack.Wheel, Knack.Fury }));
        }

        [Test]
        public void A_poor_one_does_not_know_how()
        {
            var used = new HashSet<Knack>();
            Use(Skill.Easy, 3, 75, used);
            Assert.That(used, Is.Empty);
        }

        [Test]
        public void Running_away_ends_whatever_they_were_doing()
        {
            foreach (string t in new[] { "dun", "ji", "dao", "qi" })
            {
                Battle w = Quiet(5, new Dictionary<string, int> { [t] = 1 }, land: Open);
                Unit u = Of(w, t);
                Clear(w, u);
                Put(u, 0, 60, North);
                On(u, true, w);
                Run(w, 4);
                u.Pinch = 90;
                u.Stress = 900;
                Run(w, 7, () => u.Stress = 900);
                Assert.That(u.Rout, t);
                Assert.That((u.T, Abilities.Of(new List<Unit> { u }).Last().On(u)), Is.EqualTo((Units.Types[t], false)), t);
            }
        }

        /// <summary>牌上最多兩顆小印，特色優先；架戟本來就是守著，不用再寫一個守。</summary>
        [Test]
        public void The_card_shows_at_most_two_seals_and_the_trait_comes_first()
        {
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { ["ji"] = 1, ["dun"] = 1 });
            Unit ji = Drill.Of(w, "ji"), dun = Drill.Of(w, "dun");
            Assert.That(Abilities.Seals(ji), Is.Empty);
            Abilities.Press(w, new List<Unit> { ji, dun }, Abilities.Rush);
            Assert.That(Abilities.Seals(ji), Is.EqualTo("跑"));
            Abilities.Press(w, new List<Unit> { ji }, Abilities.Brace);
            Assert.That(Abilities.Seals(ji), Is.EqualTo("架跑"));
            Abilities.Press(w, new List<Unit> { dun }, Abilities.Wall);
            Abilities.Press(w, new List<Unit> { dun }, Abilities.Stand);
            Assert.That(Abilities.Seals(dun), Is.EqualTo("牆守"));
        }

        /// <summary>累到開不了奮擊的時候，按鈕的說明要講原因。</summary>
        [Test]
        public void The_tip_says_why_fury_will_not_start()
        {
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { ["dao"] = 1 });
            Unit u = Drill.Of(w, "dao");
            Assert.That(Abilities.Fury.Tip(u), Does.Not.Contain("太累"));
            u.Tired = Pace.Spent + .05;
            Abilities.Press(w, new List<Unit> { u }, Abilities.Fury);
            Assert.That(u.Form, Is.False);
            Assert.That(Abilities.Fury.Tip(u), Does.StartWith("現在太累了"));
        }
    }
}
