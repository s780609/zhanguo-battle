using System;

namespace Zhanguo.Art
{
    /// <summary>介面上破旗的形狀。戰場上真的旗面由著色器算（Flag.cginc 的 FgTorn），長得差不多。</summary>
    public static class Tatter
    {
        /// <summary>x 從旗杆往外、y 由下往上，都是 0 到 1。大於 0 還有布，小於 0 破了。kind 是第幾種破法。</summary>
        public static double Keep(double x, double y, int kind)
        {
            double s = kind * 17.3;
            double fly = 1 - (.04 + .42 * Noise(y * 5 + s, 1) + .1 * Noise(y * 22 + s, 9)) - x;
            double foot = y - (.24 * Noise(x * 5 + s, 3) + .08 * Noise(x * 20 + s, 5) - .04);
            double hole = .78 - Noise(x * 5 + s, y * 5 + 20) - .1 * Noise(x * 19 + s, y * 19);
            double whole = Math.Max(0, 1 - 2.2 * x) * Math.Max(0, 1.7 * y - .3);      // 靠旗杆的上半邊還完整
            return Math.Min(fly + whole * .2, Math.Min(foot, hole + whole));
        }

        private static double Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ h >> 13) * 1274126177;
            return ((h ^ h >> 16) & 0xffff) / 65535.0;
        }

        private static double Noise(double x, double y)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            double u = x - i, v = y - j;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            double a = Hash(i, j) + (Hash(i + 1, j) - Hash(i, j)) * u, b = Hash(i, j + 1) + (Hash(i + 1, j + 1) - Hash(i, j + 1)) * u;
            return a + (b - a) * v;
        }
    }
}
