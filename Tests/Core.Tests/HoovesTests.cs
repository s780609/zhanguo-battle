using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    public class HoovesTests
    {
        private static readonly (bool Fore, bool Left, string Name)[] Legs = { (false, true, "左後"), (true, true, "左前"), (false, false, "右後"), (true, false, "右前") };

        /// <summary>踩在地上的蹄子不能在地上滑，也不能陷進去或浮起來。</summary>
        [Test]
        public void Planted_hooves_stay_where_they_landed([Values(.8, 1.6, 2.6, 3.2, 4.5, 6.6, 7.9)] double speed)
        {
            UnitType t = Units.Types["qi"];
            double mv = Pace.HorseGait(speed), beat = Pace.Beat(speed, t), dt = .002;
            foreach (var leg in Legs)
            {
                int down = 0;
                for (double s = 0; s < 6; s += dt)
                {
                    Hooves.Leg a = Hooves.Step(leg.Fore, leg.Left, s * speed * beat, mv), b = Hooves.Step(leg.Fore, leg.Left, (s + dt) * speed * beat, mv);
                    if (!a.Down || !b.Down) continue;
                    down++;
                    Assert.That(Math.Abs((b.Hoof.X - a.Hoof.X) * 1.12 / dt + speed), Is.LessThan(speed * .06), $"{leg.Name} 滑了");
                    Assert.That(a.Hoof.Y, Is.EqualTo(0).Within(.004), leg.Name);
                }
                Assert.That(down, Is.GreaterThan(100), leg.Name);
            }
        }

        private static List<string> Order(double speed)
        {
            double mv = Pace.HorseGait(speed);
            var land = new List<(double At, string Name)>();
            foreach (var leg in Legs)
                for (int i = 0; i < 1000; i++)
                    if (!Hooves.Step(leg.Fore, leg.Left, (i - 1) / 1000.0 * Math.PI * 2, mv).Down && Hooves.Step(leg.Fore, leg.Left, i / 1000.0 * Math.PI * 2, mv).Down) land.Add((i / 1000.0, leg.Name));
            Assert.That(land.Count, Is.EqualTo(4), "一步每隻蹄子各落地一次");
            return land.OrderBy(q => q.At).Select(q => q.Name).ToList();
        }

        private static int Fewest(double speed, bool most)
        {
            double mv = Pace.HorseGait(speed);
            IEnumerable<int> n = Enumerable.Range(0, 1000).Select(i => Legs.Count(l => Hooves.Step(l.Fore, l.Left, i / 1000.0 * Math.PI * 2, mv).Down));
            return most ? n.Max() : n.Min();
        }

        [Test]
        public void Walk_trot_and_gallop_use_the_right_footfalls()
        {
            Assert.That(Order(1.4), Is.EqualTo(new[] { "左後", "左前", "右後", "右前" }), "走步四拍");
            Assert.That(Fewest(1.4, false), Is.GreaterThanOrEqualTo(2), "走步一直有兩隻以上著地");
            List<string> trot = Order(3.4);
            Assert.That(trot.Take(2), Is.EquivalentTo(new[] { "左後", "右前" }).Or.EquivalentTo(new[] { "右後", "左前" }), "小跑是對角一起落地");
            Assert.That(Fewest(3.4, false), Is.Zero, "小跑兩拍之間騰空");
            Assert.That(Order(7.6), Is.EqualTo(new[] { "左後", "右後", "左前", "右前" }), "奔跑先後腿、再前腿");
            Assert.That(Fewest(7.6, false), Is.Zero, "奔跑有一段四蹄離地");
        }

        /// <summary>前膝往前彎，後腿的飛節往後彎；腿不能被拉長。</summary>
        [Test]
        public void Knees_bend_forward_and_hocks_bend_back([Values(1.4, 3.2, 7.6)] double speed)
        {
            double mv = Pace.HorseGait(speed);
            foreach (var leg in Legs)
            {
                double bend = 0;
                for (int i = 0; i < 400; i++)
                {
                    Hooves.Leg l = Hooves.Step(leg.Fore, leg.Left, i / 400.0 * Math.PI * 2, mv);
                    double k = (l.Hoof.X - l.Hip.X) * (l.Knee.Y - l.Hip.Y) - (l.Hoof.Y - l.Hip.Y) * (l.Knee.X - l.Hip.X);      // 正的是膝在前
                    Assert.That(leg.Fore ? k : -k, Is.GreaterThan(-.012), $"{leg.Name} 彎反了");
                    bend = Math.Max(bend, Math.Abs(l.Upper - l.Lower));
                    Assert.That(l.Gap, Is.LessThan(.05), $"{leg.Name} 搆不到地");
                    Assert.That(Math.Abs(l.Upper), Is.LessThan(1.3), leg.Name);
                }
                Assert.That(bend, Is.InRange(speed > 5 ? 1 : .5, 2.2), $"{leg.Name} 抬腿時要彎");
            }
        }

        /// <summary>照真馬奔跑的影片：前腳離地後整個折到胸口下，後腳往後蹬到幾乎拉直，身體前後搖。</summary>
        [Test]
        public void A_gallop_folds_the_forelegs_and_stretches_the_hind_legs()
        {
            double mv = Pace.HorseGait(8.5);
            List<Hooves.Leg> All(bool fore) => Enumerable.Range(0, 500).Select(i => Hooves.Step(fore, true, i / 500.0 * Math.PI * 2, mv)).ToList();
            List<Hooves.Leg> f = All(true), h = All(false);
            Hooves.Leg fold = f.OrderByDescending(l => l.Hoof.Y).First();
            Assert.That(fold.Hoof.Y, Is.GreaterThan(.36), "前蹄收得高");
            Assert.That(f.Max(l => l.Knee.X - l.Hoof.X), Is.GreaterThan(.24), "小腿往後折");
            Assert.That(f.Max(l => l.Hoof.X), Is.GreaterThan(.44), "落地前往前伸");
            Hooves.Leg back = h.OrderBy(l => l.Hoof.X).First();
            Assert.That(back.Hoof.X, Is.LessThan(-.48), "後腳往後蹬");
            Assert.That(Math.Abs(back.Upper - back.Lower), Is.LessThan(.75), "蹬出去時接近伸直");
            Assert.That(h.Max(l => l.Hoof.Y), Is.InRange(.18, .34));
            double[] tip = Enumerable.Range(0, 100).Select(i => Hooves.Pitch(i / 100.0 * Math.PI * 2, mv)).ToArray();
            Assert.That(tip.Max() - tip.Min(), Is.InRange(.19, .28), "身體前後搖十幾度");
        }

        /// <summary>蹄子離地、落地時速度接得上，不會突然抽一下。</summary>
        [Test]
        public void Hooves_leave_and_land_without_a_jerk([Values(1.4, 3.2, 8.5)] double speed)
        {
            double mv = Pace.HorseGait(speed), top = Pace.Stance(mv).Half * 2 / Pace.Stance(mv).Duty;      // 著地時的速度
            foreach (var leg in Legs)
            {
                double X(int i) => Hooves.Step(leg.Fore, leg.Left, i / 1000.0 * Math.PI * 2, mv).Hoof.X;
                for (int i = 0; i < 1000; i++) Assert.That(Math.Abs(X(i + 2) - 2 * X(i + 1) + X(i)) * 1000, Is.LessThan(top * .75), $"{leg.Name} 在 {i} 抽了一下");
            }
        }

        [Test]
        public void A_standing_horse_keeps_its_modelled_pose()
        {
            foreach (var leg in Legs)
            {
                Hooves.Leg l = Hooves.Step(leg.Fore, leg.Left, 1.7, 0);
                Assert.That(new[] { l.Upper, l.Lower, l.Gap, l.Hip.Y - Hooves.HipY }, Is.All.EqualTo(0).Within(1e-9));
            }
            Assert.That(Hooves.Bob(1, 0) + Hooves.Pitch(1, 0), Is.Zero);
        }

        /// <summary>輪子滾的角度照走過的路算，和馬的步伐無關。</summary>
        [Test]
        public void Chariot_wheels_roll_with_the_ground()
        {
            Man m = new Battle(Army.Field("wei", "qin", "plain", 1500, null), new Dice(7).Next).Men.First(q => q.U.Type == "che");
            var f = new Figure(m);
            m.A = 0; m.V = 5;
            f.Update(1, .03, 0);
            double w0 = f.Way;
            m.X += 1.5; m.Px = m.X;
            f.Update(1, .03, 0);
            Assert.That(f.Way - w0, Is.EqualTo(1.5 / (.685 * 1.12)).Within(.02));
        }

        /// <summary>模型的腿關節要在程式假設的位置，換模型時才會發現。</summary>
        [Test]
        public void Leg_joints_are_where_the_maths_expects([Values("qi", "beidi", "che")] string type)
        {
            string art = null;
            for (string d = TestContext.CurrentContext.TestDirectory; d != null && art == null; d = Path.GetDirectoryName(d)) if (Directory.Exists(Path.Combine(d, "Assets/Resources/Art"))) art = Path.Combine(d, "Assets/Resources/Art");
            var g = ModelFile.Load(type, "qin", false, n => File.Exists(Path.Combine(art, n + ".bytes")) ? File.ReadAllBytes(Path.Combine(art, n + ".bytes")) : null)[0][0];
            int seen = 0;
            for (int i = 0; i < g.P.Count; i++)
            {
                int p = (int)g.Part[i];
                if (p != 4 && p != 5 && p != 15 && p != 16) continue;
                seen++;
                (V3 j, double k) = (g.Joint[i].Item1, g.Joint[i].Item2);
                bool fore = Hooves.IsFore(j.X);
                Assert.That(j.Y, Is.EqualTo(Hooves.HipY).Within(.02));
                if (p > 5) Assert.That(k, Is.EqualTo(fore ? Hooves.ForeArm : Hooves.HindArm).Within(.02));
            }
            Assert.That(seen, Is.GreaterThan(500));
        }
    }
}
