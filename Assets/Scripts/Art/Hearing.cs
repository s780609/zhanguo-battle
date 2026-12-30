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
