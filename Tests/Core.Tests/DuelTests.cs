using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>近戰的動作：看得出蓄力和打出去，手搆得到，兵器不穿過自己。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class DuelTests
    {
        private static readonly string[] Kinds = { "dao", "ji", "dun", "wuzu" };

        /// <summary>照著出手的節拍走三下，每 1/60 秒看一次。t 是離那一下多少秒。</summary>
        private static IEnumerable<(Figure F, double T)> Blows(Man m, Man foe, int blows = 3)
        {
            var f = new Figure(m);
            m.Foe = foe; m.Cd = 1; m.Swing = 0; m.V = 0;
            for (int i = 0; i < 30; i++) f.Update(1, 1 / 60.0, 0);
            double t = -1;
            for (int n = 0; n < blows;)
            {
                f.Update(1, 1 / 60.0, 0);
                f.Act(0);
                yield return (f, t);
                t += 1 / 60.0;
                m.Cd -= 1 / 60.0; m.Swing = Math.Max(0, m.Swing - 1 / 20.0);
                if (m.Cd <= 0) { m.Cd = 2.3; m.Swing = 1; t = 0; n++; }
                else if (t > 1.2) t = -m.Cd;
            }
        }

        private static (Man M, Man Foe)[] Pairs(string type)
        {
            Battle w = Quiet(3, new Dictionary<string, int> { [type] = 1 });
            return Of(w, type).Men.Where(m => !m.Lead).Take(12).Select(m => (m, w.Units.First(u => u.Side == 1).Men[0])).ToArray();
        }

        private static Idle.Limb Right(string type) => type == "ji" ? Idle.Pole : type == "wuzu" ? Idle.Ge : Idle.Blade;
        private static V3 Tip(Figure f, Idle.Limb l, double along) => Duel.Turned(f.Idle.RightHand + f.Idle.Weapon.Of(l.A) * (along - (f.Idle.Clip < Idle.Whole ? f.Idle.Clip : 0)), f.Duel.Twist);

        [Test]
        public void The_arm_reaches_and_nothing_jumps([ValueSource(nameof(Kinds))] string type)
        {
            Idle.Limb r = Right(type);
            double arm = (r.E - r.S).Length + (r.W - r.E).Length;
            foreach ((Man m, Man foe) in Pairs(type))
            {
                V3? was = null;
                foreach ((Figure f, double t) in Blows(m, foe))
                {
                    V3 hand = f.Idle.RightHand, wrist = hand + f.Idle.Weapon.Of(r.W - r.G) - Stance.Moved(f.Stance.Bend);
                    Assert.That((wrist - r.S).Length, Is.LessThan(arm + Idle.Shrug + .05), $"{t:F2} 秒手伸太長");
                    Assert.That(wrist.X > .05 || Math.Abs(wrist.Z) > .17 || wrist.Y > 1.55, $"{t:F2} 秒手在身體裡 {wrist.X:F2} {wrist.Y:F2} {wrist.Z:F2}");
                    if (was is V3 o) Assert.That((hand - o).Length, Is.LessThan(t >= 0 && t < .14 ? .26 : .07), $"{t:F2} 秒跳了一下");
                    was = hand;
                }
            }
        }

        /// <summary>打到底的時候，劍尖、戟頭要在前面夠遠的地方；蓄力時要先收回來。</summary>
        [Test]
        public void A_blow_goes_from_back_to_front([ValueSource(nameof(Kinds))] string type)
        {
            Idle.Limb l = Right(type);
            foreach ((Man m, Man foe) in Pairs(type))
            {
                double up = 9, hit = -9;
                foreach ((Figure f, double t) in Blows(m, foe, 1).Concat(Blows(m, foe, 2)))
                {
                    if (t > -.05 && t < 0) up = Duel.Turned(f.Idle.RightHand, f.Duel.Twist).X;
                    if (t >= .05 && t < .16) hit = Math.Max(hit, Tip(f, l, l.Tip).X);
                    if (t > .1 && t < .13) Assert.That(Duel.Turned(f.Idle.RightHand, f.Duel.Twist).X - up, Is.GreaterThan(.1), "手要往前送");
                }
                Assert.That(hit, Is.GreaterThan(type == "ji" ? 1.9 : type == "wuzu" ? .95 : .9));
            }
        }

        /// <summary>劍身、桿子不穿過自己的頭和軀幹。</summary>
        [Test]
        public void The_weapon_does_not_cut_its_owner([ValueSource(nameof(Kinds))] string type)
        {
            Idle.Limb l = Right(type);
            int bad = 0, all = 0;
            foreach ((Man m, Man foe) in Pairs(type))
                foreach ((Figure f, double t) in Blows(m, foe))
                    for (double k = .15; k < l.Tip; k += .1)
                    {
                        V3 p = f.Idle.RightHand + f.Idle.Weapon.Of(l.A) * k - Stance.Moved(f.Stance.Bend);
                        all++;
                        if (p.Y > .95 && p.Y < 1.72 && p.X > -.1 && p.X < .09 && Math.Abs(p.Z) < (p.Y > 1.47 ? .09 : .15)) bad++;
                    }
            Assert.That(bad / (double)all, Is.LessThan(.004));
        }

        [Test]
        public void Men_do_not_all_strike_alike()
        {
            for (int n = 0; n < 20; n++)
            {
                Assert.That(Enumerable.Range(0, 40).Select(i => Duel.Choose(i, n, 4)).Distinct().Count(), Is.EqualTo(4));
                for (int i = 0; i < 40; i++) Assert.That(Duel.Choose(i, n, 4), Is.InRange(0, 3));
            }
            int same = Enumerable.Range(0, 40).Sum(i => Enumerable.Range(1, 30).Count(n => Duel.Choose(i, n, 4) == Duel.Choose(i, n - 1, 4)));
            Assert.That(same, Is.LessThan(40 * 30 * .15), "很少連著兩下一樣");
        }

        /// <summary>沒在打的人不受影響；騎兵照原來的。</summary>
        [Test]
        public void Only_men_in_a_fight_move_like_this()
        {
            Battle w = Quiet(3, new Dictionary<string, int> { ["dao"] = 1, ["qi"] = 1 });
            foreach (Man m in w.Men.Where(m => m.U.Side == 0))
            {
                var f = new Figure(m, w.Map);
                f.Update(1, .03, 0); f.Act(0);
                Assert.That(f.Duel.On, Is.Zero);
                if (!m.U.T.Cav) continue;
                m.Foe = w.Units.First(u => u.Side == 1).Men[0];
                for (int i = 0; i < 40; i++) f.Update(1, .03, 0);
                f.Act(0);
                Assert.That(f.Duel.On, Is.Zero);
            }
        }

        /// <summary>上坡往前傾，下坡往後坐；馬整個跟著坡面。</summary>
        [Test]
        public void Bodies_follow_the_slope()
        {
            Battle w = Quiet(3, new Dictionary<string, int> { ["dao"] = 1, ["qi"] = 1 });
            (double X, double Z) at = (from i in Enumerable.Range(-100, 201) from j in Enumerable.Range(-100, 201) select (X: i * 2.0, Z: j * 2.0)).OrderByDescending(p => Grade(w.Map, p.X, p.Z, 0)).First();
            Assert.That(Grade(w.Map, at.X, at.Z, 0), Is.GreaterThan(.15));
            double Lean(Man m, double face)
            {
                m.X = m.Px = at.X; m.Z = m.Pz = at.Z; m.H = m.Ph = w.Map.Height(at.X, at.Z); m.A = face; m.V = 2;
                var f = new Figure(m, w.Map);
                for (int i = 0; i < 60; i++) f.Update(1, .03, 0);
                return f.Xy;      // 正的是往後仰
            }
            Man foot = Of(w, "dao").Men[3], horse = Of(w, "qi").Men[3];
            Assert.That(Lean(foot, 0), Is.LessThan(-.05)); Assert.That(Lean(foot, Math.PI), Is.GreaterThan(.05));
            Assert.That(Lean(horse, 0), Is.GreaterThan(.12)); Assert.That(Lean(horse, Math.PI), Is.LessThan(-.12));
        }

        private static double Grade(Map m, double x, double z, double a) => (m.Height(x + Math.Cos(a) * .9, z + Math.Sin(a) * .9) - m.Height(x - Math.Cos(a) * .9, z - Math.Sin(a) * .9)) / 1.8;

        /// <summary>轉腰的算式兩邊要一樣。</summary>
        [Test]
        public void The_shader_turns_the_waist_the_same_way()
        {
            string s = File.ReadAllText(Path.Combine(Repo(), "Assets/Shaders/Zhanguo.cginc"));
            Assert.That(s, Does.Contain("return ZgYaw(p, float2(0, 0), a * "));
            Assert.That(s, Does.Contain("return float3(k * p.x + s * p.z + c.x, p.y, -s * p.x + k * p.z + c.y);"));
            V3 v = Duel.Turned(new V3(1, 0, 0), .5);
            Assert.That(v.Z, Is.EqualTo(-Math.Sin(.5)).Within(1e-9));
        }
    }
}
