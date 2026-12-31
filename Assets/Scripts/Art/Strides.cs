using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 步兵的跑步。先決定腳踝在哪裡（踩地時釘在地上往後走，離地後小腿往後收、再抬膝往前跨），再反算大腿和小腿的角度。
    /// 著色器 ZgRun 是同一套算式，兩邊要一起改。走路還是著色器裡原來的擺腿，兩種依 Running 混合。
    /// </summary>
    public static class Strides
    {
        /// <summary>模型的關節：髖、踝多高，大腿、小腿多長，腳踝到前腳掌多遠。</summary>
        public const double HipY = .895, AnkleY = .09, Thigh = .417, Shin = .388, Ball = .13;
        /// <summary>一步裡一隻腳著地佔幾分之幾；落地時腳在髖前面多遠。</summary>
        public const double Duty = .3, Front = .2;
        /// <summary>跑步時上身前傾（弧度）。</summary>
        public const double Lean = .24;

        public struct Leg
        {
            public bool Down;
            /// <summary>x 從髖的正下方算起，y 從地面算起。</summary>
            public V3 Hip, Knee, Ankle;
            /// <summary>大腿、小腿從垂直往前轉多少；腳掌對地面的角度，負的是腳跟抬起。</summary>
            public double Upper, Lower, Foot;
            /// <summary>膝蓋彎多少；伸直了還差多少。</summary>
            public double Bend => Upper - Lower;
            public double Gap;
        }

        private static double Ease(double a, double b, double t) { t = Math.Max(0, Math.Min(1, (t - a) / (b - a))); return t * t * (3 - 2 * t); }
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>步伐裡跑步佔多少：走路 .5 是 0，潰逃的 .65 以上就是 1。</summary>
        public static double Running(double gait) => Ease(.53, .65, gait);

        /// <summary>髖比站著時高多少：踩地時壓低，騰空時最高。</summary>
        public static double Rise(double ph) => -.06 - .045 * Math.Cos(2 * ph - Math.PI * 4 * (.25 + Duty / 2));

        /// <summary>手臂往前擺多少，和同一邊的腿相反。</summary>
        public static double Arm(bool left, double ph) => (left ? 1 : -1) * .62 * Math.Cos(ph - Math.PI * 2 * .58) - .2;

        /// <summary>身體上的一點跑起來在哪裡：肩膀跟著手扭轉，上身前傾，整個人起伏。旗杆靠這個跟著旗手。</summary>
        public static V3 Body(V3 p, double ph)
        {
            double tw = -.16 * Math.Cos(ph - Math.PI * 2 * .58), c = Math.Cos(tw), s = Math.Sin(tw), x = c * p.X + s * p.Z, z = c * p.Z - s * p.X, y = p.Y - .9;
            c = Math.Cos(Lean); s = Math.Sin(Lean);
            return new V3(c * x + s * y, c * y - s * x + .9 + Rise(ph), z);
        }

        public static Leg Step(bool left, double ph)
        {
            const double back = Duty * Math.PI * 2 / Pace.RunBeat / 1.12 - Front;      // 踩地時往後掃的距離剛好等於身體前進的距離
            double t = ph / (Math.PI * 2) - (left ? .25 : .75), u = t - Math.Floor(t), x, y, foot = 0, turn = 0;
            bool down = u < Duty;
            if (down)
            {
                double w = u / Duty;
                x = Lerp(Front, -back, w);
                foot = .12 * (1 - Ease(0, .3, w)) - .87 * Ease(.5, 1, w);
                y = AnkleY + Ball * Math.Sin(.87 * Ease(.5, 1, w));
            }
            else
            {
                double s = (u - Duty) / (1 - Duty), keep = (Front + back) * (1 - Duty) / Duty;      // 剛離地時腳還帶著往後的速度，落地前已經在往回收
                x = Lerp(-back, Front, s * s * (3 - 2 * s)) - keep * (s < .5 ? 1 : .6) * s * (1 - s) * (1 - 2 * s);
                y = AnkleY + Ball * Math.Sin(.87) * (1 - s) * (1 - s) + .37 * Math.Sin(Math.PI * s * (1.45 - .45 * s));
                turn = Lerp(-.06, .04, s) - .45 * Math.Sin(Math.PI * s);
            }
            double hy = HipY + Rise(ph), dx = x, dy = hy - y, d = Math.Max(.1, Math.Sqrt(dx * dx + dy * dy)), r = Math.Min(d, (Thigh + Shin) * .9995);
            double upper = Math.Atan2(dx, dy) + Math.Acos(Math.Max(-1, Math.Min(1, (Thigh * Thigh + r * r - Shin * Shin) / (2 * Thigh * r))));
            double kx = Math.Sin(upper) * Thigh, ky = hy - Math.Cos(upper) * Thigh, lower = Math.Atan2(x - kx, ky - y);
            return new Leg { Down = down, Hip = new V3(0, hy, 0), Knee = new V3(kx, ky, 0), Ankle = new V3(x, y, 0), Upper = upper, Lower = lower, Foot = down ? foot : lower + turn, Gap = d - r };
        }
    }
}
