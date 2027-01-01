using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>結陣的姿勢：盾牆要像一堵牆和一片屋頂，架戟要像一排一排斜著的拒馬；手搆得到，放開就回到平常。</summary>
    public class StanceTests
    {
        private static Unit Of(string type, out Battle w, int n = 1)
        {
            w = Drill.Quiet(mine: new Dictionary<string, int> { [type] = n }, a: type == "xijia" ? "chu" : "wei", b: "zhao");
            return Drill.Of(w, type);
        }

        /// <summary>開起來站著不動 seconds 秒，回傳每個人和他的姿勢。</summary>
        private static List<(Man M, Figure F)> Form(Battle w, Unit u, double seconds)
        {
            w.Form(u, true);
            var all = u.Men.Where(m => !m.Lead).Select(m => (M: m, F: new Figure(m))).ToList();
            for (double t = 0; t < seconds; t += Pace.Dt) { w.Step(); foreach (var q in all) q.F.Update(1, Pace.Dt, w.T); }
            foreach (var q in all) q.F.Act(w.T);
            return all;
        }

        /// <summary>盾上一點現在在哪裡，up 是從握點沿著盾往上多少。</summary>
        private static V3 Shield(Idle d, double up) => d.LeftHand + Turn.About(new V3(0, 0, 1), d.LeftTurn).Of(new V3(0, up, 0));

        /// <summary>頭頂（不算羽毛）在蹲下、前傾之後的高度。</summary>
        private static double Crown(Stance s) => 1.76 + Stance.Moved(s.Bend).Y;

        [Test]
        public void The_front_rank_stands_behind_its_shields_and_the_rest_make_a_roof([Values("dun", "xijia")] string type)
        {
            Unit u = Of(type, out Battle w);
            var all = Form(w, u, 4);
            foreach ((Man m, Figure f) in all)
            {
                Idle d = f.Idle;
                Assert.That(f.Stance.Set, Is.EqualTo(1));
                if (m.Row == 0)
                {
                    Assert.That(Math.Abs(d.LeftTurn), Is.LessThan(.25), "盾立著");
                    Assert.That(Shield(d, Stance.Above).Y, Is.InRange(1.28, Crown(f.Stance) - .15), "擋到下巴，露出眼睛");
                    Assert.That(Shield(d, -Stance.Below).Y, Is.InRange(.1, .42), "下緣到小腿");
                    Assert.That(Math.Abs(d.LeftHand.Z), Is.LessThan(.1), "在身體正前方");
                    Assert.That(f.Stance.Bend, Is.GreaterThan(.25), "蹲在盾後");
                }
                else
                {
                    V3 a = Shield(d, Stance.Above), b = Shield(d, -Stance.Below);
                    Assert.That(Math.Min(a.X, b.X), Is.LessThan(-.1), "蓋過頭頂");
                    Assert.That(Math.Max(a.X, b.X), Is.GreaterThan(.6), "往前接到前一排");
                    double t = (.06 - b.X) / (a.X - b.X);
                    Assert.That((b + (a - b) * t).Y - .05, Is.GreaterThan(Crown(f.Stance)), "盾在頭上面");
                    V3 tip = d.RightHand + d.Weapon.Of(Idle.Blade.A) * Idle.Blade.Tip;
                    Assert.That(tip.Y, Is.InRange(0, 1), "劍垂在身側，不會戳到盾");
                }
            }
            Assert.That(all.Count(q => q.M.Row == 0), Is.GreaterThan(8));
        }

        [Test]
        public void Halberds_point_forward_and_each_rank_holds_them_higher([Values("ji", "wuzu")] string type)
        {
            Unit u = Of(type, out Battle w);
            var all = Form(w, u, 4);
            double Tip(Figure f)
            {
                if (type == "wuzu") { double a = -1.15 * f.Ready; V3 g = Idle.Ge.G - Idle.Ge.S + new V3(0, Idle.Ge.Tip, 0); return Idle.Ge.S.Y + g.X * Math.Sin(a) + g.Y * Math.Cos(a) + Stance.Moved(f.Stance.Bend).Y; }
                return (f.Idle.RightHand + f.Idle.Weapon.Of(Idle.Pole.A) * (Idle.Pole.Tip - f.Idle.Clip)).Y;
            }
            List<double> ranks = all.GroupBy(q => Math.Min(q.M.Row, 4)).OrderBy(g => g.Key).Select(g => g.Average(q => Tip(q.F))).ToList();
            Assert.That(ranks.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(ranks[0], Is.InRange(1.05, 1.6), "最前面對著馬的胸口");
            for (int i = 1; i < ranks.Count; i++) Assert.That(ranks[i], Is.GreaterThan(ranks[i - 1] + .12), $"第 {i + 1} 排");
            if (type == "ji") foreach ((Man m, Figure f) in all.Where(q => q.M.Row == 0)) Assert.That((f.Idle.RightHand + f.Idle.Weapon.Of(Idle.Pole.A) * (Idle.Pole.Tip - f.Idle.Clip)).X, Is.GreaterThan(2), "伸到身前兩公尺外");
        }

        /// <summary>左右手都握在戟桿上，手搆得到；盾也一樣。擺的過程也不能拉得太長、甩得太快。</summary>
        [Test]
        public void Hands_stay_on_the_weapon_and_within_reach([Values("dun", "xijia", "ji")] string type)
        {
            Unit u = Of(type, out Battle w);
            w.Form(u, true);
            var all = u.Men.Where(m => !m.Lead).Take(70).Select(m => (M: m, F: new Figure(m))).ToList();
            var was = new Dictionary<Man, (V3 L, V3 R)>();
            bool shield = type != "ji";
            for (int i = 0; i < 9 * 30; i++)
            {
                if (i == 150) w.Form(u, false);
                w.Step();
                foreach ((Man m, Figure f) in all)
                {
                    f.Update(1, Pace.Dt, w.T);
                    f.Act(w.T);
                    Idle d = f.Idle;
                    Idle.Limb left = shield ? Stance.Strap : Idle.Left, right = shield ? Idle.Blade : Idle.Pole;
                    V3 moved = Stance.Moved(f.Stance.Bend), l = d.LeftHand.X == 0 ? left.G : d.LeftHand, r = d.RightHand.X == 0 ? right.G : d.RightHand;
                    double Far(Idle.Limb b, V3 hand, Turn q) => (hand + q.Of(b.W - b.G) - b.S - moved).Length;
                    if (d.LeftHand.X != 0) Assert.That(Far(left, l, Turn.About(new V3(0, 0, 1), d.LeftTurn)), Is.InRange(.1, .56 + Idle.Shrug), $"左手，{i / 30.0:0.0} 秒，第 {m.Row} 排");
                    if (d.RightHand.X != 0) Assert.That(Far(right, r, d.Weapon), Is.InRange(.1, .56 + Idle.Shrug), $"右手，{i / 30.0:0.0} 秒，第 {m.Row} 排");
                    if (was.TryGetValue(m, out var p)) { Assert.That((l - p.L).Length * 30, Is.LessThan(4.5), $"左手一秒最多動四公尺半，{i / 30.0:0.0} 秒"); Assert.That((r - p.R).Length * 30, Is.LessThan(4.5)); }
                    was[m] = (l, r);
                    if (!shield && f.Stance.Set >= 1)
                    {
                        V3 axis = d.Weapon.Of(Idle.Pole.A), off = l - r;
                        Assert.That((off - axis * V3.Dot(off, axis)).Length, Is.LessThan(.01), "兩手都在戟桿上");
                    }
                }
            }
            foreach ((_, Figure f) in all) { Assert.That(f.Stance.Set, Is.Zero); Assert.That(f.Stance.Bend, Is.Zero); Assert.That(f.Idle.Clip, Is.GreaterThan(-.2)); }
        }

        /// <summary>從前排往後傳，規則說架好了的時候，看起來也要架好。</summary>
        [Test]
        public void The_order_passes_back_through_the_ranks_in_time([Values("ji", "dun")] string type)
        {
            Unit u = Of(type, out Battle w);
            w.Form(u, true);
            var all = u.Men.Where(m => !m.Lead).Select(m => (M: m, F: new Figure(m))).ToList();
            double ready = -1;
            for (int i = 0; i < 120 && ready < 0; i++)
            {
                w.Step();
                foreach (var q in all) q.F.Update(1, Pace.Dt, w.T);
                if (i == 20) Assert.That(all.Where(q => q.M.Row == 0).Average(q => q.F.Stance.Set), Is.GreaterThan(all.Where(q => q.M.Row >= 3).Average(q => q.F.Stance.Set) + .2), "前排先動");
                if (i == 12) Assert.That(all.Select(q => q.F.Stance.Set).Distinct().Count(), Is.GreaterThan(8), "每個人快慢不同");
                if (u.Poise >= 1) ready = w.T;
            }
            Assert.That(ready, Is.GreaterThan(0));
            Assert.That(all.Count(q => q.F.Stance.Set >= 1), Is.GreaterThanOrEqualTo(all.Count * .9));
        }

        /// <summary>有敵人到了跟前，後排也把盾放下來擋；潰逃、倒下就鬆手；扛旗的人照樣扛旗。</summary>
        [Test]
        public void Men_drop_the_pose_when_they_fight_flee_or_fall()
        {
            Unit u = Of("dun", out Battle w);
            var all = Form(w, u, 4);
            (Man m, Figure f) = all.First(q => q.M.Row == 2);
            m.Foe = w.Units.First(q => q.Side == 1).Men[0];
            for (int i = 0; i < 20; i++) f.Update(1, Pace.Dt, w.T);
            f.Act(w.T);
            Assert.That(f.Idle.LeftTurn, Is.LessThan(.3), "盾放到身前");
            (_, Figure g) = all.First(q => q.M.Row == 1);
            g.Idle.Bearer = true;
            g.Act(w.T);
            Assert.That(g.Idle.LeftHand.X, Is.Zero);
            Assert.That(g.Stance.Hold, Is.Zero);
            u.Rout = true;
            foreach (var q in all) for (int i = 0; i < 15; i++) q.F.Update(1, Pace.Dt, w.T);
            Assert.That(all.Max(q => q.F.Stance.Set), Is.Zero);
        }

        [Test]
        public void Frenzied_men_raise_their_swords_before_they_arrive()
        {
            Unit u = Of("dao", out Battle w);
            var all = Form(w, u, 1.5);
            Assert.That(all.Min(q => q.F.Ready), Is.GreaterThan(.9));
        }

        /// <summary>持盾的上臂在模型裡是身體的一部分，載入時認出來，結盾牆才能跟著舉起來。其他兵種沒有。</summary>
        [Test]
        public void The_shield_arms_sleeve_is_found_in_every_level_of_detail([Values("dun", "xijia", "dao", "jiji")] string type)
        {
            byte[] Read(string n) { string p = Path.Combine(Drill.Repo(), "Assets/Resources/Art", n + ".bytes"); return File.Exists(p) ? File.ReadAllBytes(p) : null; }
            foreach (List<MeshData> level in ModelFile.Load(type, type == "xijia" ? "chu" : "wei", false, Read))
                foreach (MeshData m in level)
                {
                    List<V3> arm = Enumerable.Range(0, m.P.Count).Where(i => m.Part[i] == Part.Sleeve).Select(i => m.P[i]).ToList();
                    if (type == "dao" || type == "jiji") { Assert.That(arm, Is.Empty); continue; }
                    Assert.That(arm.Count, Is.GreaterThan(60));
                    Assert.That(arm.Min(p => p.Y), Is.InRange(1.02, 1.14), "到手肘");
                    Assert.That(arm.Max(p => p.Y), Is.InRange(1.38, 1.5), "到肩膀");
                    Assert.That(arm.Max(p => p.Z), Is.LessThan(-.1), "只有左邊");
                }
        }

        [Test]
        public void The_shader_uses_the_same_numbers()
        {
            string s = File.ReadAllText(Path.Combine(Drill.Repo(), "Assets/Shaders/Zhanguo.cginc")).Replace(" ", "");
            string N(double v) => v.ToString("0.###").Replace("0.", ".");
            string F(V3 v) => $"float3({N(v.X)},{N(v.Y)},{N(v.Z)})";
            foreach (V3 p in new[] { Stance.Strap.S, Stance.Strap.E, Stance.Strap.W, Stance.Strap.G, Stance.Flare }) Assert.That(s, Does.Contain(F(p)));
            Assert.That(s, Does.Contain($"P=={Part.Sleeve}"));
        }
    }
}
