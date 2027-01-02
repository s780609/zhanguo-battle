using System;

namespace Zhanguo.Core
{
    /// <summary>鏡頭：看著地面一點，隔一段距離，拉近時俯角放平到幾乎平視。</summary>
    public sealed class CameraRig
    {
        public const double Closest = 6;

        /// <summary>看的位置、距離、方位、俯角微調。</summary>
        public double X, Z, D = 100, Yaw, Tilt;
        /// <summary>鏡頭能走多遠、拉多高。</summary>
        public double ReachX = 80, ReachZ0 = -125, ReachZ1 = 105, ReachD = 190;

        /// <summary>0 是拉到最近，1 是距離 30 以上。</summary>
        public double Near => M.Smooth(Closest, 30, D);

        public double Pitch => M.Clamp(M.Mix(.21, .68 + M.Smooth(30, 170, D) * .34 + M.Smooth(350, 2400, D) * .3, Near) + Tilt, M.Mix(.12, .28, Near), 1.45);

        public void Clamp()
        {
            X = M.Clamp(X, -ReachX, ReachX); Z = M.Clamp(Z, ReachZ0, ReachZ1); D = M.Clamp(D, Closest, ReachD);
        }

        /// <summary>鏡頭位置和看的高度；不會鑽進地面。</summary>
        public void Place(Map map, out double px, out double py, out double pz, out double lookY)
        {
            Clamp();
            double p = Pitch, n = Near, ground = map.Height(X, Z), k = Math.Cos(p) * D;
            lookY = M.Mix(ground + 1.3, ground * .6 + 1, n);
            px = X + Math.Sin(Yaw) * k; pz = Z + Math.Cos(Yaw) * k;
            py = Math.Max(lookY + Math.Sin(p) * D, map.Surface(px, pz) + M.Mix(1.1, 4, n));
        }

        /// <summary>從 o 沿 d 射出去，碰到地面的地方。</summary>
        public static bool Ground(Map map, double ox, double oy, double oz, double dx, double dy, double dz, out double x, out double z)
        {
            // 一張天下可以拉到幾公里高，先跳到山頂的高度再一步一步找
            double a = oy > 400 && dy < 0 ? Math.Max(0, (oy - 140) / -dy) : 0, far = a + (a > 0 ? 1500 : 900);
            for (double t = a + 2; t < far; t += 2)
            {
                if (oy + dy * t < map.Surface(ox + dx * t, oz + dz * t))
                {
                    double lo = a, hi = t;
                    for (int i = 0; i < 8; i++)
                    {
                        double m = (lo + hi) / 2;
                        if (oy + dy * m < map.Surface(ox + dx * m, oz + dz * m)) hi = m; else lo = m;
                    }
                    x = ox + dx * hi; z = oz + dz * hi;
                    return true;
                }
                a = t;
            }
            x = z = 0;
            return false;
        }

        /// <summary>滾輪縮放：游標指著的地面留在原位。</summary>
        public void ZoomAt(double factor, double? x, double z)
        {
            double before = D;
            D = M.Clamp(D * factor, Closest, ReachD);
            if (x == null) return;
            double k = 1 - D / before;
            X += (x.Value - X) * k; Z += (z - Z) * k;
        }

        public void Turn(double dx, double dy)
        {
            Yaw -= dx * .006;
            Tilt = M.Clamp(Tilt + dy * .004, -.55, .6);
        }

        /// <summary>單指拖曳：地面跟著手指走。view 是螢幕上一個單位長對應的公尺數（距離 1 時）。</summary>
        public void Pan(double dx, double dy, double view)
        {
            double fx = dx * view * D, fz = dy * view * D / Math.Sin(Pitch), c = Math.Cos(Yaw), s = Math.Sin(Yaw);
            X -= fx * c + fz * s; Z -= -fx * s + fz * c;
        }

        /// <summary>鍵盤移動：mx 向右、mz 向後。</summary>
        public void Walk(double mx, double mz, double speed)
        {
            double c = Math.Cos(Yaw), s = Math.Sin(Yaw), v = D * speed;
            X += (mx * c + mz * s) * v; Z += (-mx * s + mz * c) * v;
        }
    }
}
