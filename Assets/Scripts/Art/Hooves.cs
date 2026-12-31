using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 馬的步伐：走步四拍、小跑對角兩拍、奔跑先後腿再前腿，依速度漸變。先決定蹄子在哪裡（著地時釘在地上不動），
    /// 再反算大腿和小腿的角度，前膝往前彎、後腿飛節往後彎。著色器 ZgHorse 是同一套算式，兩邊要一起改；每步多長見 Pace.Stance。
    /// </summary>
    public static class Hooves
    {
        /// <summary>模型裡腿根的高度，和腿根到膝（飛節）的長度。</summary>
        public const double HipY = .84, ForeArm = .41, HindArm = .34;
        private const double ForeToe = .07, HindToe = -.04;      // 站著時蹄子在腿根前面多遠
        private const double Slide = .3;      // 肩胛和骨盆跟著腿前後帶多少

        public struct Leg
        {
            public bool Down;
            /// <summary>腿根、膝、蹄底，x 從站著時的腿根算起。</summary>
            public V3 Hip, Knee, Hoof;
            /// <summary>上下兩段轉多少（從站姿算起，正的往前），和伸直了還差多少。</summary>
            public double Upper, Lower, Gap;
        }

        /// <summary>這個關節是前腿還是後腿。戰車的馬在車前面，x 都大於 1.2。</summary>
        public static bool IsFore(double x) => x > (x > 1.2 ? 2.2 : 0);

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static double Frac(double t) => t - Math.Floor(t);
        private static double On(double mv) => Math.Min(1, mv / .06);

        /// <summary>這隻腳比左後腳晚幾分之幾步落地。</summary>
        private static double Late(bool fore, bool left, double trot, double run) =>
            fore ? left ? Lerp(Lerp(.25, .5, trot), .36, run) : Lerp(Lerp(.75, 1, trot), .5, run) : left ? 0 : Lerp(.5, .12, run);

        /// <summary>身體起伏：小跑一步兩次，奔跑一步一次，騰空時最高。</summary>
        public static double Bob(double ph, double mv)
        {
            (double trot, double run) = Pace.Blend(mv);
            double t = ph / (Math.PI * 2);
            double two = Lerp(.01, .028, trot) * Math.Cos(Math.PI * 4 * (t - .46)), one = .06 * Math.Cos(Math.PI * 2 * (t - .87));
            return (Lerp(two, one, run) - Lerp(Lerp(.02, .03, trot), .025, run)) * On(mv);
        }

        /// <summary>奔跑時前後起伏，正的是前身抬起。</summary>
        public static double Pitch(double ph, double mv) => .115 * Pace.Blend(mv).Run * Math.Cos(ph - Math.PI * 2 * .1);

        public static Leg Step(bool fore, bool left, double ph, double mv)
        {
            (double trot, double run) = Pace.Blend(mv);
            (double duty, double half) = Pace.Stance(mv);
            double on = On(mv), u = Frac(ph / (Math.PI * 2) - Late(fore, left, trot, run)), x, y = 0;
            if (u < duty) x = half * (1 - 2 * u / duty);
            else
            {
                double s = (u - duty) / (1 - duty), q = fore ? s * (1.35 - .35 * s) : s * (.35 + .65 * s);      // 前蹄一離地就收，後蹄先往後伸展才收
                double keep = (fore ? .6 : .85) * 2 * (1 - duty) / duty;      // 離地時還帶著往後的速度，落地前先往回收：後腳才會往後蹬直，前腳才會往前伸
                x = half * ((s * s * (6 - 4 * s) - 1) - keep * s * (1 - s) * (1 - 2 * s));
                y = Lerp(Lerp(.11, .17, trot) * (fore ? 1 : .6), fore ? .42 : .26, run) * Math.Sin(Math.PI * q);
            }
            x *= on; y *= on;
            double at = fore ? .47 : -.57, w = fore ? ForeArm : HindArm, toe = fore ? ForeToe : HindToe, side = fore ? 1 : -1, a = Pitch(ph, mv);
            double low = HipY - w, l2 = Math.Sqrt(low * low + toe * toe);
            double hx = Slide * x + (Math.Cos(a) - 1) * at - Math.Sin(a) * (HipY - 1.1), hy = 1.1 + Math.Sin(a) * at + Math.Cos(a) * (HipY - 1.1) + Bob(ph, mv);
            double dx = x - hx, dy = hy - y, d = Math.Max(.3, Math.Sqrt(dx * dx + dy * dy)), r = Math.Min(d, (w + l2) * .999);
            double upper = Math.Atan2(dx, dy) + side * Math.Acos((w * w + r * r - l2 * l2) / (2 * w * r));
            double kx = hx + Math.Sin(upper) * w, ky = hy - Math.Cos(upper) * w;
            double lower = Math.Atan2(x - kx, ky - y) - Math.Atan2(toe, low);
            var leg = new Leg { Down = u < duty, Hip = new V3(hx, hy, 0), Knee = new V3(kx, ky, 0), Hoof = new V3(x, y, 0), Upper = upper * on, Lower = lower * on, Gap = (d - r) * on };
            return leg;
        }
    }
}
