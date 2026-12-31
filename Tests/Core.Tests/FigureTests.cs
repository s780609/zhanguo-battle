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
                double k = f.Yy;      // 每個人高矮差一點
                Assert.That(k / (m.Lead ? 1.12 * 1.12 : 1.12), Is.InRange(.969, 1.031));
                Assert.That(f.Xx, Is.EqualTo(Math.Cos(m.A) * k).Within(1e-4));
                Assert.That(f.Xz, Is.EqualTo(-Math.Sin(m.A) * k).Within(1e-4));      // 向前是 (cos a, sin a)，Unity 的 z 相反
                Assert.That(f.Xx * f.Zx + f.Xz * f.Zz, Is.EqualTo(0).Within(1e-4));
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

        /// <summary>同一隊被同一個方向打倒的人。</summary>
        private static List<Figure> Slain(string type, Map map = null, Action<Man> place = null)
        {
            var all = new List<Figure>();
            foreach (Man m in Field().Men.Where(q => q.U.Type == type && !q.Lead).Take(60))
            {
                place?.Invoke(m);
                m.PushX = -Math.Cos(m.A); m.PushZ = -Math.Sin(m.A);
                m.Dead = 1;
                var f = new Figure(m, map);
                for (int i = 0; i < 60; i++) f.Update(1, .03, i * .03);
                all.Add(f);
            }
            return all;
        }

        /// <summary>全隊倒成同一個方向、同一個姿勢，看起來像一排被推倒的人偶。</summary>
        [Test]
        public void Comrades_fall_every_which_way()
        {
            List<Figure> all = Slain("ji");
            double x = all.Average(f => f.Yx / Math.Sqrt(f.Yx * f.Yx + f.Yz * f.Yz)), z = all.Average(f => f.Yz / Math.Sqrt(f.Yx * f.Yx + f.Yz * f.Yz));
            Assert.That(Math.Sqrt(x * x + z * z), Is.LessThan(.75), "頭都朝同一邊");
            Assert.That(all.Count(f => f.Xy > .5), Is.GreaterThan(all.Count / 6), "仰著的");
            Assert.That(all.Count(f => f.Xy < -.5), Is.GreaterThan(all.Count / 6), "趴著的");
            Assert.That(all.Count(f => Math.Abs(f.Zy) > .6), Is.GreaterThan(all.Count / 6), "側著的");
            Assert.That(all.Select(f => f.Limp), Is.All.EqualTo(1), "手腳都鬆開了");
        }

        [Test]
        public void Dead_horses_lie_on_their_side()
        {
            foreach (Figure f in Slain("qi"))
            {
                Assert.That(Math.Abs(f.Zy), Is.GreaterThan(1), "側躺");
                Assert.That(Math.Abs(f.Xy), Is.LessThan(.2), "馬頭沒有朝天或朝地");
                Assert.That(Math.Abs(f.Yy), Is.LessThan(.2));
            }
        }

        /// <summary>戰車翻倒是著色器分開算車和每一匹馬，整體不轉。</summary>
        [Test]
        public void A_wrecked_chariot_is_left_to_the_shader()
        {
            foreach (Figure f in Slain("che"))
            {
                Assert.That(f.Yy, Is.GreaterThan(1.1));
                Assert.That(f.Limp, Is.EqualTo(-1));
            }
        }

        [Test]
        public void The_fallen_lie_along_the_slope()
        {
            Map map = Map.All["plain"];
            (double X, double Z) steep = (0, 0);
            double most = 0;
            for (double x = -90; x <= 90; x += 3) for (double z = -90; z <= 90; z += 3)
            {
                double k = Math.Abs(map.Height(x + 1, z) - map.Height(x - 1, z)) + Math.Abs(map.Height(x, z + 1) - map.Height(x, z - 1));
                if (k > most) { most = k; steep = (x, z); }
            }
            Assert.That(most, Is.GreaterThan(.3), "找得到斜坡");
            foreach (Figure f in Slain("ji", map, m => { m.X = m.Px = steep.X; m.Z = m.Pz = steep.Z; m.H = m.Ph = map.Height(steep.X, steep.Z); }))
                foreach (double y in new[] { .1, .9, 1.6 })
                {
                    double x = f.Px + f.Yx * y, z = -(f.Pz + f.Yz * y), h = f.Py + f.Yy * y;
                    Assert.That(h - map.Height(x, z), Is.InRange(.02, .55), $"身長 {y} 的地方離地");
                }
        }

        /// <summary>被撞倒的人會爬起來，站好以後和沒倒過一樣。</summary>
        [Test]
        public void The_knocked_down_get_up_again()
        {
            Man m = Field().Men.First(q => q.U.Type == "ji");
            var f = new Figure(m);
            m.PushX = 1; m.Down = 1.5;
            for (int i = 0; i < 30; i++) f.Update(1, .03, 0);
            Assert.That(f.Limp, Is.GreaterThan(.9));
            Assert.That(f.Yy, Is.LessThan(.3));
            m.Down = 0;
            for (int i = 0; i < 40; i++) f.Update(1, .03, 0);
            var fresh = new Figure(m);
            fresh.Update(1, .03, 0);
            Assert.That(f.Limp, Is.Zero);
            Assert.That((f.Xx, f.Xy, f.Xz, f.Yx, f.Yy, f.Yz, f.Zx, f.Zy, f.Zz, f.Py), Is.EqualTo((fresh.Xx, fresh.Xy, fresh.Xz, fresh.Yx, fresh.Yy, fresh.Yz, fresh.Zx, fresh.Zy, fresh.Zz, fresh.Py)));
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
