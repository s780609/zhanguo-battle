using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>從鏡頭的位置聽，各種連續聲音該多大聲，0 到 1。</summary>
    public struct Hearing
    {
        public double Melee, Voices, Hooves, March;

        /// <summary>x、z 是鏡頭看的地方，d 是鏡頭拉多遠。離得越近越大聲；拉遠時整個戰場都聽得到一點。</summary>
        public static double Near(double x, double z, double d, double sx, double sz)
        {
            double k = (M.Hyp(sx - x, sz - z) + d * .6) / 34;
            return 1 / (1 + k * k);
        }

        /// <summary>聽得到多少單獨一個人發出的聲音（弩弦、破空、上弦）：拉近看才有，拉遠很快就聽不見，混進整隊的聲音裡。</summary>
        public static double Close(double x, double z, double d, double sx, double sz)
        {
            double k = (M.Hyp(sx - x, sz - z) + d * .5) / 18;
            return 1 / (1 + k * k * k * k);
        }

        /// <summary>聲音隔著距離會變悶：near 是 Near 的結果，回傳留下多高的頻率（赫茲）。</summary>
        public static double Clear(double near) => 1100 + 19000 * Math.Pow(M.Clamp(near, 0, 1), 1.4);

        public static Hearing At(Battle w, double x, double z, double d)
        {
            double melee = 0, voices = 0, hooves = 0, march = 0;
            foreach (Unit u in w.Units)
            {
                if (u.Men.Count == 0 || u.Hidden) continue;
                double near = Near(x, z, d, u.Cx, u.Cz), v = 0;
                foreach (Man m in u.Men) v += m.V;
                v /= u.Men.Count;
                melee += near * u.Busy;
                voices += near * (u.Busy + (u.Rout ? u.Men.Count * .3 : u.Running && u.Foe != null ? u.Men.Count * .5 : 0));
                if (u.T.Cav) hooves += near * u.Men.Count * (u.T.Big ? 4 : 1) * M.Clamp((v - .8) / 5, 0, 1.2);
                else march += near * u.Men.Count * M.Clamp((v - .4) / 1.4, 0, 1.5);
            }
            double Soft(double k) => 1 - Math.Exp(-k);
            return new Hearing { Melee = Soft(melee / 28), Voices = Soft(voices / 60), Hooves = Soft(hooves / 26), March = Soft(march / 90) };
        }
    }
}
