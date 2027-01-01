using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>待命的士兵：每個人姿勢不同、動作錯開，有人垂劍、有人收劍；一有狀況全部回到備戰。</summary>
    public class IdleTests
    {
        private static readonly string[] Foot = { "dao", "dun", "xijia", "jiji", "ruishi", "ji", "nu", "jinnu", "wuzu" };

        private static Unit Of(string type, out Battle w)
        {
            string home = type == "xijia" ? "chu" : type == "jiji" ? "qi" : type == "ruishi" ? "qin" : type == "jinnu" ? "han" : "wei";
            w = Drill.Quiet(mine: new Dictionary<string, int> { [type] = 2 }, a: home, b: "zhao");
            return Drill.Of(w, type);
        }

        private static Idle At(Man m, bool still = true)
        {
            var d = new Idle(m);
            d.Follow(.03, true, still, false);
            return d;
        }

        private static List<Man> Rank(Unit u) => u.Men.Where(m => !m.Lead).Take(60).ToList();

        [Test]
        public void Swordsmen_do_not_all_hold_their_swords_the_same_way([Values("dao", "dun", "xijia", "jiji", "ruishi")] string type)
        {
            Unit u = Of(type, out _);
            for (double now = 0; now < 90; now += 30)
            {
                var n = Rank(u).GroupBy(m => At(m).Now(now)).ToDictionary(g => g.Key, g => g.Count());
                Assert.That(n.Count, Is.GreaterThanOrEqualTo(4), "舉著、垂下、扛肩、入鞘都有人做");
                Assert.That(n.Values.Max(), Is.LessThan(36), "沒有哪一種超過六成");
                Assert.That(n.TryGetValue(Idle.Hold.Low, out int low) && low > 1 && n.TryGetValue(Idle.Hold.Sheathed, out int away) && away > 1, "有人垂劍、有人收劍");
            }
        }

        /// <summary>同一時間沒有兩個人一模一樣，隔幾秒每個人也都動過。</summary>
        [Test]
        public void No_two_neighbours_look_the_same_and_everyone_moves([ValueSource(nameof(Foot))] string type)
        {
            Unit u = Of(type, out _);
            string Shape(Idle d) => $"{d.Look:0.00} {d.Nod:0.00} {d.Weight:0.0} {d.FootL:0.00} {d.FootR:0.00} {d.LeftHand.Y:0.0} {d.RightHand.Y:0.0} {d.Raise:0.0}";
            var men = Rank(u).Select(m => At(m)).ToList();
            foreach (Idle d in men) d.Pose(40);
            List<string> then = men.Select(Shape).ToList();
            Assert.That(then.Distinct().Count(), Is.GreaterThan(men.Count * .95));
            foreach (Idle d in men) d.Pose(52);
            Assert.That(men.Select(Shape).Where((q, i) => q != then[i]).Count(), Is.GreaterThan(men.Count * .95));
        }

        [Test]
        public void Changes_are_smooth([ValueSource(nameof(Foot))] string type)
        {
            const double dt = 1 / 60.0;
            foreach (Man m in Rank(Of(type, out _)).Take(12))
            {
                Idle d = At(m);
                V3 left = default, right = default;
                double look = 0, step = 0;
                for (double t = 0; t < 60; t += dt)
                {
                    d.Pose(t);
                    V3 l = d.LeftHand.X == 0 ? Idle.Left.G : d.LeftHand, r = d.RightHand.X == 0 ? Idle.Of(Idle.Of(m.U)).G : d.RightHand;
                    if (t > 0)
                    {
                        Assert.That((l - left).Length / dt, Is.LessThan(3.2), $"左手一秒最多動三公尺，{t:0.00} 秒");
                        Assert.That((r - right).Length / dt, Is.LessThan(3.2), $"右手，{t:0.00} 秒");
                        Assert.That(Math.Abs(d.Look - look) / dt, Is.LessThan(6));
                        Assert.That(Math.Abs(d.FootL - step) / dt, Is.LessThan(1));
                    }
                    (left, right, look, step) = (l, r, d.Look, d.FootL);
                }
            }
        }

        /// <summary>手搆得到：肩膀到手腕不超過手臂的長度（收劍時肩膀往前送，可以多六公分），也不會縮在肩膀裡。劍尖不插進土裡。</summary>
        [Test]
        public void Hands_stay_within_reach_and_blades_out_of_the_ground([Values("dao", "dun", "ruishi", "ji", "wuzu")] string type)
        {
            foreach (Man m in Rank(Of(type, out _)).Take(25))
            {
                Idle d = At(m);
                Idle.Limb limb = Idle.Of(Idle.Of(m.U));
                for (double t = 0; t < 60; t += .1)
                {
                    d.Pose(t);
                    if (d.LeftHand.X != 0) Reach(d.Wrist(true) - Idle.Left.S, t);
                    if (d.RightHand.X == 0) continue;
                    Reach(d.Wrist(false) - limb.S, t);
                    if (!d.Seated && d.Clip > 1 && limb.Tip < 1.5) Assert.That((d.RightHand + d.Weapon.Of(limb.A) * limb.Tip).Y, Is.GreaterThan(-.02), $"劍尖，{t:0.0} 秒");
                }
            }
            void Reach(V3 v, double t) => Assert.That(v.Length, Is.InRange(.12, .56 + Idle.Shrug), $"{t:0.0} 秒，{v.X:0.00} {v.Y:0.00} {v.Z:0.00}");
        }

        /// <summary>抹臉的時候手肘垂在胸前，扶冑的時候差不多和肩膀一樣高；叉腰才往外撐。中間不能一下子甩過去。</summary>
        [Test]
        public void Elbows_hang_down_when_a_hand_goes_to_the_face([Values("dao", "ji", "ruishi")] string type)
        {
            const double dt = 1 / 30.0;
            int face = 0, brim = 0, hip = 0;
            foreach (Man m in Rank(Of(type, out _)))
            {
                Idle d = At(m);
                V3 was = default;
                for (double t = 0; t < 60; t += dt)
                {
                    d.Pose(t);
                    if (d.LeftHand.X == 0) { was = default; continue; }
                    V3 e = d.Elbow();
                    double over = e.Y - Idle.Left.S.Y;
                    if (d.LeftTurn > 3.2) { brim++; Assert.That(over, Is.LessThan(.07), $"扶冑，{t:0.0} 秒"); }
                    else if (d.LeftTurn > 2.85 && d.LeftTurn < 2.95) { face++; Assert.That(over, Is.LessThan(-.05), $"抹臉，{t:0.0} 秒"); Assert.That(e.X, Is.GreaterThan(.15), "在身體前面"); }
                    else if ((d.LeftHand - new V3(d.LeftHand.X, 1, -.235)).Length < .005) { hip++; Assert.That(e.Z, Is.LessThan(-.33), $"叉腰，{t:0.0} 秒"); }
                    if (was.X != 0 || was.Y != 0) Assert.That((e - was).Length / dt, Is.LessThan(3.2), $"手肘一秒最多動三公尺，{t:0.00} 秒");
                    was = e;
                }
            }
            Assert.That(new[] { face, brim, hip }.Min(), Is.GreaterThan(30), "三種都要看得到");
        }

        /// <summary>收好的劍，劍身順著鞘、護手在鞘口。</summary>
        [Test]
        public void A_sheathed_sword_sits_in_its_scabbard([Values("dao", "ruishi")] string type)
        {
            Idle.Limb l = Idle.Of(Idle.Of(Of(type, out _)));
            Turn q = Idle.SeatTurn(l);
            Assert.That((q.Of(l.A) - Idle.Down).Length, Is.LessThan(1e-3));
            V3 guard = Idle.Seat + Idle.Down * Idle.Guard;
            Assert.That((guard - Idle.Mouth).Length, Is.LessThan(.05));
            V3 wide = q.Of((new V3(0, 0, 1) - l.A * l.A.Z).Normalized);
            Assert.That(Math.Abs(V3.Dot(wide, Idle.Wide.Normalized)), Is.GreaterThan(.99), "劍身的寬邊和鞘一樣朝上下");
        }

        [Test]
        public void An_alarm_brings_every_weapon_up_at_once([ValueSource(nameof(Foot))] string type)
        {
            foreach (Man m in Rank(Of(type, out _)))
            {
                Idle d = At(m);
                for (double t = 0; t < 1.05; t += .03) d.Follow(.03, false, true, false);
                d.Pose(40);
                Assert.That((d.Slack, d.Still, d.RightHand.X, d.LeftHand.X, d.FootL, d.Look), Is.EqualTo((0.0, 0.0, 0.0, 0.0, 0.0, 0.0)));
                d = At(m);
                for (double t = 0; t < .4; t += .03) d.Follow(.03, true, true, true);
                Assert.That(d.Slack, Is.Zero, "正在挨打的人更快");
            }
        }

        [Test]
        public void Units_relax_only_when_no_enemy_is_near()
        {
            Unit u = Of("dao", out Battle w), foe = w.Units.First(v => v.Side != u.Side && v.General == null);
            Assert.That(Idle.Calm(w, u), "開戰前雙方離得遠");
            void Put(double away) { double dx = u.Cx + away - foe.Cx, dz = u.Cz - foe.Cz; foreach (Man m in foe.Men) { m.X += dx; m.Z += dz; } foe.Cx += dx; foe.Cz += dz; }
            Put(40);
            Assert.That(Idle.Calm(w, u), Is.False, "敵隊就在四十公尺外");
            Put(90);
            Assert.That(Idle.Calm(w, u));
            u.Men[3].Flinch = 1;
            Assert.That(Idle.Calm(w, u), Is.False, "有人中箭");
            u.Men[3].Flinch = 0;
            u.Rout = true;
            Assert.That(Idle.Calm(w, u), Is.False);
        }

        [Test]
        public void Walking_troops_may_carry_low_but_keep_their_feet_and_free_hands_alone()
        {
            foreach (Man m in Rank(Of("dao", out _)))
            {
                Idle d = At(m, false);
                d.Pose(40);
                Assert.That((d.FootL, d.FootR, d.Lift, d.Weight, d.LeftHand.X), Is.EqualTo((0.0, 0.0, 0.0, 0.0, 0.0)));
            }
        }

        [Test]
        public void A_flag_bearer_only_moves_his_head()
        {
            Idle d = At(Of("ji", out _).Men[5]);
            d.Bearer = true;
            foreach (double t in new[] { 10.0, 25, 47 })
            {
                d.Pose(t);
                Assert.That((d.RightHand.X, d.LeftHand.X, d.FootL, d.FootR, d.Weight), Is.EqualTo((0.0, 0.0, 0.0, 0.0, 0.0)));
            }
        }

        /// <summary>著色器裡寫死的手臂位置要和 Idle 一樣。</summary>
        [Test]
        public void The_shader_uses_the_same_arm_positions()
        {
            string s = File.ReadAllText(Path.Combine(Drill.Repo(), "Assets/Shaders/Zhanguo.cginc")).Replace(" ", "");
            string N(double v) => v.ToString("0.###").Replace("0.", ".").TrimStart('+');
            string F(V3 v) => $"float3({N(v.X)},{N(v.Y)},{N(v.Z)})";
            foreach (Idle.Limb l in new[] { Idle.Blade, Idle.Great, Idle.Pole, Idle.Ge, Idle.Left })
                foreach (V3 p in new[] { l.S, l.E, l.W, l.G })
                    Assert.That(s, Does.Contain(F(p)));
            Assert.That(s, Does.Contain($"ZG_GUARD{N(Idle.Guard)}"));
            Assert.That(s, Does.Contain($"ZG_OUT{F(Idle.Out)}"));
            Assert.That(s, Does.Contain($"ZG_UNDER{F(Idle.Under)}"));
            Assert.That(s, Does.Contain($"lerp(ZG_OUT,ZG_UNDER,max(r.form.y,smoothstep({N(Idle.Low)},{N(Idle.High)},r.left.y)))"));
        }
    }
}
