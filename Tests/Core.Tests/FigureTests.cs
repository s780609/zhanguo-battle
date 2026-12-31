using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    [TestFixture]
    public class FigureTests
    {
        private static Vtx[] Pine => Packing.Still(Scenery.Pine(0));

        /// <summary>Unity 是左手座標、順時針為正面：(b-a)×(c-a) 要和法線同向，不然整個模型會變透明。</summary>
        [Test]
        public void Triangles_face_outward_after_the_flip()
        {
            foreach (Vtx[] v in new[] { Pine, Planted() }.Concat(Units.Types.Keys.Where(t => t != "wuzu").Select(t => Packing.Moving(Soldiers.Build(t, "qin", false)).Select(q => q.V).ToArray())))
                for (int i = 0; i < v.Length; i += 3)
                {
                    double ax = v[i + 1].X - v[i].X, ay = v[i + 1].Y - v[i].Y, az = v[i + 1].Z - v[i].Z, bx = v[i + 2].X - v[i].X, by = v[i + 2].Y - v[i].Y, bz = v[i + 2].Z - v[i].Z;
                    double x = ay * bz - az * by, y = az * bx - ax * bz, z = ax * by - ay * bx, l = Math.Sqrt(x * x + y * y + z * z);
                    if (l < 1e-6) continue;
                    Assert.That((x * v[i].Nx + y * v[i].Ny + z * v[i].Nz) / l, Is.GreaterThan(.2), $"第 {i / 3} 個三角形");
                }
        }

        private static Vtx[] Planted()
        {
            var to = new Vtx[Scenery.Pine(0).P.Count];
            Packing.Plant(to, 0, Scenery.Pine(0), new Spot { X = 10, Y = 2, Z = 30, Turn = 1, Size = 2, Tall = 3, Tint = new Rgb(1, 1, 1) });
            return to;
        }

        [Test]
        public void Planting_moves_scales_and_mirrors_north()
        {
            Vtx[] v = Planted(), was = Pine;
            Assert.That(v.Average(q => q.X), Is.EqualTo(10).Within(1.5));
            Assert.That(v.Average(q => q.Z), Is.EqualTo(-30).Within(1.5));
            Assert.That(v.Max(q => q.Y), Is.EqualTo(2 + 3 * was.Max(q => q.Y)).Within(.01));
        }

        private static Battle Field() => new Battle(Army.Field("wei", "qin", "plain", 1500, null), new Dice(7).Next);

        /// <summary>矩陣要把模型的正前方（+x）轉到這個人面對的方向，三軸互相垂直、等長。</summary>
        [Test]
        public void A_man_faces_where_he_is_heading()
        {
            foreach (Man m in Field().Men.Where((_, i) => i % 40 == 0))
            {
                var f = new Figure(m);
                f.Update(1, .03, 0);
                double k = 1.12 * (m.Lead ? 1.12 : 1);
                Assert.That(f.Xx, Is.EqualTo(Math.Cos(m.A) * k).Within(1e-4));
                Assert.That(f.Xz, Is.EqualTo(-Math.Sin(m.A) * k).Within(1e-4));      // 向前是 (cos a, sin a)，Unity 的 z 相反
                Assert.That(f.Xx * f.Zx + f.Xz * f.Zz, Is.EqualTo(0).Within(1e-4));
                Assert.That(f.Yy, Is.EqualTo(k).Within(1e-4));
                Assert.That((f.Px, f.Py, f.Pz), Is.EqualTo(((float)m.X, (float)m.H, (float)-m.Z)));
            }
        }

        [Test]
        public void The_fallen_lie_down_once_and_stay()
        {
            Man m = Field().Men[0];
            var f = new Figure(m);
            m.Dead = 1;
            for (int i = 0; i < 40; i++) f.Update(1, .03, i * .03);
            Assert.That(f.Settled);
            Assert.That(Math.Abs(f.Yy), Is.LessThan(.12), "已經放平");
            Assert.That(f.Hidden, Is.False, "屍體留在場上");
        }

        /// <summary>_Anim 的移動量：走路小、跑步大，著色器靠它分出兩種步伐。倒退時腳步相位倒著走。</summary>
        [Test]
        public void Walking_and_running_look_different()
        {
            foreach (string type in new[] { "ji", "che" })
            {
                Man m = Field().Men.First(q => q.U.Type == type);
                float Move(double speed) { var f = new Figure(m); m.V = speed; f.Update(1, .03, 0); return Math.Abs(f.Move); }
                bool cav = m.U.T.Cav;
                Assert.That(Move(0), Is.Zero);
                Assert.That(Move(cav ? 2.7 : 1.7), Is.InRange(.3, .6));
                Assert.That(Move(cav ? 6.6 : 3.1), Is.InRange(.85, 1.1));
            }
        }

        /// <summary>腳踩在地上往後掃的速度要跟得上身體，慢步、快步都一樣，不然看起來像在滑。腿長約 .8 公尺，擺幅見 ZgAnimate。</summary>
        [Test]
        public void Feet_keep_up_with_the_ground([Values(.3, .7, 1.2, 1.75)] double speed)
        {
            Man m = Field().Men.First(q => q.U.Type == "ji");
            double sweep = .8 * .75 * Pace.Gait(speed, m.U.T.Speed) * Pace.Beat(speed, m.U.T) * speed;
            Assert.That(sweep / speed, Is.InRange(.8, 1.25));
        }

        /// <summary>橫著踏步時，腿要往橫的方向擺。</summary>
        [Test]
        public void Side_steps_swing_the_legs_sideways()
        {
            Man m = Field().Men.First(q => q.U.Type == "ji");
            var f = new Figure(m);
            m.A = 0; m.V = 1; m.Way = Math.PI / 2;
            for (int i = 0; i < 30; i++) f.Update(1, .03, 0);
            Assert.That(f.Way, Is.EqualTo(Math.PI / 2).Within(.05));
        }

        [Test]
        public void Close_ups_use_the_finest_model()
        {
            Assert.That(new[] { 8.0, 30, 100 }.Select(k => Figure.Detail(k, true)), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(new[] { 8.0, 30, 100 }.Select(k => Figure.Detail(k, false)), Is.EqualTo(new[] { 1, 2, 2 }));
        }
    }
}
