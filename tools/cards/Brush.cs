using System;
using System.Collections.Generic;
using Zhanguo.Art;

/// <summary>寫在竹簡上的墨字。只算濃淡（透明度），顏色由遊戲染，指到的時候才能變成朱紅。</summary>
internal static class Brush
{
    private static double N(double x, double y, int s) => Relief.Noise(x, y, s);

    /// <summary>離筆畫邊緣 d 像素（裡面是正的）的地方有多濃：邊緣順著竹纖維暈開一點，筆畫裡有幾絲沒吃到墨。</summary>
    public static double Wet(double d, double u, double v, int seed)
    {
        double edge = d + 1.1 * (N(u * .8, v * .09, seed) - .5) + .7 * (N(u * .35, v * .35, seed + 1) - .5);
        double full = Relief.Smooth(-.7, .8, edge), bleed = .16 * Relief.Smooth(-3.2, -.2, edge);      // 墨滲到筆畫外面一點點
        double thin = Relief.Smooth(.7, .93, N(u * .7 + 31, v * .013, seed + 2)), pool = Relief.Smooth(.35, .75, N(u * .05, v * .05, seed + 3));
        return Math.Max(full * (.86 + .14 * pool) * (1 - .34 * thin), bleed);
    }

    /// <summary>木頭的裂紋：幾條長短不一、歪歪扭扭的直線，加上細細的木紋。靠近邊緣淡掉，貼在樹幹上才看不出一塊。</summary>
    public static double Cracks(double x, double y, int w, int h, int seed)
    {
        double most = 0;
        for (int i = 0; i < 11; i++)
        {
            double at = (i + .5 + .7 * (N(i * 7.3, 1, seed) - .5)) * w / 11, from = N(i * 3.1, 5, seed + 1) * 1.3 - .3, long_ = .16 + .5 * N(i * 5.7, 9, seed + 2), v = (y / h - from) / long_;
            if (v < 0 || v > 1) continue;
            double line = at + 16 * (N(y * .006, i * 11, seed + 3) - .5) + 4 * (N(y * .04, i * 17, seed + 4) - .5), thick = (.7 + 2.2 * N(y * .02, i * 23, seed + 5)) * Math.Sin(v * Math.PI);
            most = Math.Max(most, .5 * Relief.Smooth(-.8, .8, thick - Math.Abs(x - line)));
        }
        double grain = .17 * Relief.Smooth(.56, .9, N(x * .32, y * .007, seed + 6)) + .1 * Relief.Smooth(.5, .9, N(x * .05, y * .003, seed + 7));
        return Math.Max(most, grain) * Relief.Smooth(0, w * .16, Math.Min(x, w - x)) * Relief.Smooth(0, h * .06, Math.Min(y, h - y));
    }

    /// <summary>幾行字寫進 rgba 圖的 cell 那一格：全白，只有透明度。under 是字底下本來就有的紋路。</summary>
    public static void Write(byte[] rgba, int wide, ScrollSheet.Cell cell, IEnumerable<ScrollSheet.Column> columns, Glyph font, int seed, Func<double, double, double> under = null)
    {
        const int fine = 3;
        const double s = ScrollSheet.Scale;
        var a = new double[cell.W * cell.H];
        if (under != null) for (int i = 0; i < a.Length; i++) a[i] = under(i % cell.W + .5, i / cell.W + .5);
        foreach (ScrollSheet.Column c in columns)
        {
            double bold = c.Size < 25 ? .7 : 0;      // 小字的筆畫細，寫重一點才看得清楚
            int n = (int)(c.Size * s * 1.25), left = (int)(cell.W / 2.0 + c.X * s - n / 2.0);
            for (int k = 0; k < c.Text.Length; k++)
            {
                float[] g = font.Set(c.Text[k], n * fine, c.Size * s * fine);
                int top = (int)((c.Top + c.Pitch * (k + .5)) * s - n / 2.0);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int px = left + x, py = top + y;
                        if (px < 0 || py < 0 || px >= cell.W || py >= cell.H) continue;
                        double sum = 0;
                        for (int f = 0; f < fine * fine; f++) sum += Wet(g[(y * fine + f / fine) * n * fine + x * fine + f % fine] / fine + bold, px + f % fine / (double)fine, py + f / fine / (double)fine, seed * 13 + 100);
                        int i = py * cell.W + px;
                        a[i] = Math.Max(a[i], sum / (fine * fine));
                    }
            }
        }
        for (int y = -4; y < cell.H + 4; y++)
            for (int x = -4; x < cell.W + 4; x++)
            {
                int i = ((cell.Y + y) * wide + cell.X + x) * 4;
                rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
                rgba[i + 3] = x < 0 || y < 0 || x >= cell.W || y >= cell.H ? (byte)0 : (byte)(255 * a[y * cell.W + x]);
            }
    }
}
