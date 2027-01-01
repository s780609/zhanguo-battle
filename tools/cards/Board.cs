using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Art;
using static Shapes;

/// <summary>竹簡最右邊的題板：黑漆木板，朱漆畫的勾連雲紋，字用錯金。</summary>
internal static class Board
{
    public const int Wide = 312, High = 1624;

    private static double N(double x, double y, int s) => Relief.Noise(x, y, s);

    /// <summary>一個 S 形的渦：左右兩個圓渦在中間接成一筆。r 是一個渦的半徑，整個寬 4r；flip 是上下反過來。</summary>
    private static (double X, double Y)[] Scroll(double cx, double cy, double r, bool flip)
    {
        const int n = 60;
        var p = new (double X, double Y)[2 * n + 1];
        for (int k = 0; k <= n; k++)
        {
            double t = k / (double)n, a = t * 2.75 * Math.PI, q = r * (1 - .9 * Math.Pow(t, .92)), up = flip ? -1 : 1;
            p[n - k] = (cx - r + Math.Cos(a) * q, cy + up * Math.Sin(a) * q);
            p[n + k] = (cx + r - Math.Cos(a) * q, cy - up * Math.Sin(a) * q);
        }
        return p;
    }

    public static void Put(Relief r, double ox, double oy, Glyph font)
    {
        const double cx = Wide / 2.0, cy = High / 2.0;
        // 雲紋：上下各一塊，三排，每排兩個 S 形的渦
        var lines = new List<(double X, double Y)[]>();
        for (int k = 0; k < 6; k++) lines.Add(Scroll(cx + (k % 2 - .5) * 110, 72 + k / 2 * 54, 26.5, (k / 2 + k) % 2 == 1));
        int half = lines.Count;
        foreach (var l in lines.ToArray()) lines.Add(l.Select(p => (p.X, High - p.Y)).ToArray());
        // 字
        const int fine = Relief.Fine;
        int gw = 236 * fine, gh = 236 * fine;
        float[] zhan = font.Draw('戰', gw, gh, .96), guo = font.Draw('國', gw, gh, .9);
        int sw = 92 * fine;
        float[] hui = font.Draw('會', sw, sw, .96), zhan2 = font.Draw('戰', sw, sw, .96);
        double Ink(float[] g, int w, double x0, double y0, double x, double y)
        {
            int px = (int)((x - x0) * fine), py = (int)((y - y0) * fine);
            return px < 0 || py < 0 || px >= w || py >= g.Length / w ? -9 : g[py * w + px] / fine;
        }
        r.Each((i, x, y) =>
        {
            double u = x - ox, v = y - oy, d = -Box(u, v, cx, cy, cx - 2, cy - 2, 11) + 1.4 * (N(u * .05, v * .05, 51) - .5) + .6 * (N(u * .4, v * .4, 52) - .5);
            if (d <= 0) return;
            double z = 8 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 10), 2)), gold = 0;
            double old = Relief.Fbm(u * .02, v * .02, 53, 4), scratch = Relief.Smooth(.93, .985, N(u * .9 + v * .12, v * .012, 54)) * .5;
            Rgb c = new Rgb(0x1c100d).Lerp(new Rgb(0x34190f), Relief.Smooth(.35, .8, old)) * (.92 + .5 * Relief.Smooth(1500, 0, v + u * 1.4));
            c = c.Lerp(new Rgb(0x4a2c1c), scratch);
            // 磨掉的邊：先露出底下的朱漆，再露出木頭
            double worn = d - 13 * Math.Max(0, N(u * .022, v * .022, 55) - .52) - 5 * Math.Max(0, N(u * .16, v * .16, 56) - .45);
            c = c.Lerp(new Rgb(0x7d2212), Relief.Smooth(1.4, -.2, worn)).Lerp(new Rgb(0x7a5230), Relief.Smooth(-1, -2.4, worn));
            // 朱漆的線
            Rgb red = new Rgb(0xb8321a) * (.82 + .4 * N(u * .12, v * .12, 57));
            double frame = -Box(u, v, cx, cy, cx - 2, cy - 2, 11), line = Math.Max(Relief.Smooth(1.9, .9, Math.Abs(frame - 17)), Relief.Smooth(1.2, .4, Math.Abs(frame - 24)));
            double edge = Math.Min(Math.Abs(v - 224), Math.Abs(v - (High - 224)));
            if (frame > 24) line = Math.Max(line, Relief.Smooth(1.9, .9, edge));
            if (frame > 24) gold = Math.Max(gold, Relief.Smooth(1.6, .7, Math.Abs(edge - 7)));
            double cloud = 0;
            if (v < 224 || v > High - 224)
                for (int k = v < 224 ? 0 : half, e = v < 224 ? half : lines.Count; k < e; k++)
                {
                    double q = Line(lines[k], u, v, false, out double along);
                    cloud = Math.Max(cloud, Relief.Smooth(.6, -.5, q - 1.4 - 2.7 * Math.Pow(Math.Sin(Math.PI * along), 1.6)));
                }
            line = Math.Max(line, cloud) * Relief.Smooth(.16, .3, N(u * .16, v * .16, 58));      // 漆有一點剝落
            c = c.Lerp(red, line * .95);
            // 錯金的「戰國」，和朱印「會戰」
            double g = Math.Max(Ink(zhan, gw, cx - 118, 262, u, v), Ink(guo, gw, cx - 118, 522, u, v));
            double cover = Relief.Smooth(0, 1.1, g) * Relief.Smooth(.05, .17, N(u * .22, v * .22, 59));
            z += 2.4 * Relief.Smooth(0, 3, g);
            gold = Math.Max(gold, cover);
            double seal = -Box(u, v, cx, 938, 60, 112, 9) + 2.2 * (N(u * .13, v * .13, 60) - .5) + 1.4 * (N(u * .6, v * .6, 61) - .5);
            if (seal > 0)
            {
                double s = Math.Max(Ink(hui, sw, cx - 46, 938 - 100, u, v), Ink(zhan2, sw, cx - 46, 938 + 8, u, v)), thin = Relief.Smooth(.12, .3, N(u * .3, v * .3, 62));
                double rim = Relief.Smooth(1.8, .8, Math.Abs(seal - 7));
                c = c.Lerp(new Rgb(0xc7371d) * (.9 + .2 * N(u * .2, v * .2, 63)), Relief.Smooth(0, 1.2, seal) * thin);
                c = c.Lerp(new Rgb(0xf3d9a8), Math.Max(Relief.Smooth(-.2, .9, s), rim * .9) * thin);
            }
            r.A[i] = Math.Max(r.A[i], (float)Relief.Smooth(0, 1, d)); r.Z[i] = (float)z; r.Paint[i] = 1; r.Gold[i] = (float)gold; r.Tint[i] = c; r.Matte[i] = .12f;
        });
    }

    public const int StampSize = 108;

    /// <summary>朱印：按下選項時蓋在簡上。平的，只有顏色和透明度。</summary>
    public static byte[] Stamp(Glyph font, char ch)
    {
        const int n = StampSize, k = 4, big = n * k;
        float[] g = font.Draw(ch, big, big, .64);
        var o = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double a = 0;
                for (int s = 0; s < k * k; s++)
                {
                    double u = x + (s % k + .5) / k, v = y + (s / k + .5) / k;
                    double d = -Box(u, v, n / 2.0, n / 2.0, n / 2.0 - 5, n / 2.0 - 5, 9) + 3 * (N(u * .1, v * .1, 91) - .5) + 1.6 * (N(u * .5, v * .5, 92) - .5);
                    double cut = Math.Max(Relief.Smooth(0, 1.4, g[(int)(v * k) * big + (int)(u * k)] / k), Relief.Smooth(1.7, .8, Math.Abs(d - 8)));
                    a += Relief.Smooth(0, 1, d) * (1 - .94 * cut) * (.72 + .28 * Relief.Smooth(.2, .45, N(u * .3, v * .3, 93)));
                }
                int i = (y * n + x) * 4;
                double tone = .92 + .16 * N(x * .15, y * .15, 94);
                o[i] = (byte)(0xb8 * tone); o[i + 1] = (byte)(0x24 * tone); o[i + 2] = (byte)(0x12 * tone); o[i + 3] = (byte)(255 * a / (k * k));
            }
        return o;
    }
}
