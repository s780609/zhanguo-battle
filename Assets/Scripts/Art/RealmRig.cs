using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>大地圖的鏡頭，單位是公里。拉遠時往下看，拉近時放平，看得到山的側面。</summary>
    public sealed class RealmRig
    {
        public const double Closest = 34, Farthest = 1500;

        public double X = 1000, Z = 700, D = 420, Yaw, Tilt;

        /// <summary>0 是近看，1 是看整張圖。</summary>
        public double Far => M.Smooth(260, 900, D);

        public double Pitch => M.Clamp(M.Mix(.5, .8, M.Smooth(40, 260, D)) + .32 * Far + Tilt, .3, 1.45);

        /// <summary>鏡頭位置和看的高度。</summary>
        public void Place(RealmLand land, out double px, out double py, out double pz, out double look)
        {
            X = M.Clamp(X, 40, land.Wide - 40); Z = M.Clamp(Z, 40, land.Deep - 40); D = M.Clamp(D, Closest, Farthest);
            double p = Pitch, k = Math.Cos(p) * D;
            look = land.Stand(X, Z) * .5;
            px = X + Math.Sin(Yaw) * k; pz = Z + Math.Cos(Yaw) * k;
            py = look + Math.Sin(p) * D;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) py = Math.Max(py, land.Stand(px + i * 3, pz + j * 3) + 3);      // 旁邊的山也要讓開
        }

        /// <summary>畫面上面兩個角看到的地面離鏡頭腳下多遠（公里）；看得到地平線就是無限遠。fov 是上下的角度，aspect 是寬比高。</summary>
        public double Sight(double fov, double aspect)
        {
            double t = Math.Tan(fov * Math.PI / 360), s = Math.Sin(Pitch), c = Math.Cos(Pitch), down = s - c * t;
            return down < .02 ? double.PositiveInfinity : D * s / down * M.Hyp(c + s * t, aspect * t);
        }

        /// <summary>從 o 沿 d 射出去，碰到地面或水面的地方。</summary>
        public static bool Ground(RealmLand land, double ox, double oy, double oz, double dx, double dy, double dz, out double x, out double z)
        {
            x = z = 0;
            if (dy > -.01) return false;
            double t = Math.Max(0, (46 - oy) / dy), last = t, end = -oy / dy, step = Math.Max(1, (end - t) / 3000);      // 最高的山不到 46
            while (t < end && oy + dy * t > land.Stand(ox + dx * t, oz + dz * t)) { last = t; t += step; }
            double hi = Math.Min(t, end), lo = last;
            for (int i = 0; i < 14; i++)
            {
                double m = (lo + hi) / 2;
                if (oy + dy * m <= land.Stand(ox + dx * m, oz + dz * m)) hi = m; else lo = m;
            }
            x = ox + dx * hi; z = oz + dz * hi;
            return true;
        }

        public void ZoomAt(double factor, double? x, double z)
        {
            double before = D;
            D = M.Clamp(D * factor, Closest, Farthest);
            if (x == null) return;
            double k = 1 - D / before;
            X += (x.Value - X) * k; Z += (z - Z) * k;
        }

        public void Turn(double dx, double dy) { Yaw -= dx * .006; Tilt = M.Clamp(Tilt + dy * .004, -.4, .5); }

        public void Walk(double mx, double mz, double speed)
        {
            double c = Math.Cos(Yaw), s = Math.Sin(Yaw), v = D * speed;
            X += (mx * c + mz * s) * v; Z += (-mx * s + mz * c) * v;
        }
    }
}
