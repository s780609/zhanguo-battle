using System;
using Zhanguo.Art;

/// <summary>卡片的底和框：絹帛、黑紅漆、描金邊、四角雲雷紋。紋樣取自戰國漆器和青銅器。</summary>
internal static class Lacquer
{
    private static readonly Rgb Black = new Rgb(0x17100e), Red = new Rgb(0x8e1f16), Gold = new Rgb(0xd9ae5a), Pale = new Rgb(0xffe9b0);

    /// <summary>帶紋路的灰白絹布，遊戲裡再染成國家的顏色。經緯線加上淡淡的菱紋。</summary>
    public static Pic Silk(int w, int h)
    {
        var p = new Pic(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double weave = ((x & 1) == 0 ? .012 : -.012) + ((y & 1) == 0 ? .012 : -.012);
                // 菱紋：大菱套小菱，戰國絲綢上最常見
                double u = Math.Abs(M(x, 48) - 24) / 24.0, v = Math.Abs(M(y, 72) - 36) / 36.0, d = u + v, line = Math.Min(Math.Min(Math.Abs(d - 1), Math.Abs(d - .62)), Math.Abs(d - .3));
                double glow = 1 - Math.Pow(Hyp((x - w * .5) / (w * .72), (y - h * .4) / (h * .72)), 2) * .62;      // 中間亮、四周暗，人才跳得出來
                double k = (.86 + weave + (line < .035 ? .1 : 0)) * Math.Max(.2, glow);
                p.Set(x, y, new Rgb(k, k * .985, k * .95), 1);
            }
        return p;
    }

    private static double M(double a, double n) => a - Math.Floor(a / n) * n;
    private static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

    /// <summary>雲雷紋的一角：方形迴旋，一筆連到底。每格 1，寬 7 格。</summary>
    private static readonly string[] Thunder =
    {
        "#########",
        "#........",
        "#.#######",
        "#.#.....#",
        "#.#.###.#",
        "#.#.#...#",
        "#.#.#####",
        "#.#......",
        "#.#######",
    };

    /// <summary>框。chosen 是選取的：金邊加寬，外面透出光。</summary>
    public static Pic Frame(int w, int h, bool chosen)
    {
        var p = new Pic(w, h);
        const int lacquer = 11;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int e = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                double sheen = .5 + .5 * Math.Sin((x + y) * .035 + 1);      // 漆面和金線的反光
                Rgb gold = Gold.Lerp(Pale, sheen * (chosen ? 1 : .55));
                if (e < (chosen ? 4 : 2)) p.Set(x, y, gold, 1);
                else if (e < lacquer - 3) p.Set(x, y, (chosen ? Red.Lerp(new Rgb(0xc8371f), .6) : Black).Lerp(Pale, sheen * .06), 1);
                else if (e < lacquer - 1) p.Set(x, y, chosen ? gold : Red, 1);
                else if (e < lacquer) p.Set(x, y, gold * .8, 1);
                else p.Over(x, y, Black, Math.Max(0, .55 - (e - lacquer) * .06));      // 框內側的陰影
            }
        // 四角：漆黑底上描金的雲雷紋
        const int cell = 3;
        int size = Thunder.Length * cell + 8;
        foreach ((int sx, int sy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (x + y > size * 1.42) continue;      // 內側削掉一角，不壓到臉
                    int px = sx == 0 ? x : w - 1 - x, py = sy == 0 ? y : h - 1 - y, cx = (x - 5) / cell, cy = (y - 5) / cell;
                    if (x < 2 || y < 2) continue;
                    bool rim = x + y > size * 1.42 - 3 || x >= size - 2 || y >= size - 2;
                    bool on = x >= 5 && y >= 5 && cx < Thunder.Length && cy < Thunder.Length && Thunder[cy][cx] == '#';
                    double sheen = .5 + .5 * Math.Sin((px + py) * .07);
                    p.Set(px, py, rim || on ? Gold.Lerp(Pale, sheen * (chosen ? .9 : .4)) : chosen ? Red : Black, 1);
                }
        return p;
    }
}
