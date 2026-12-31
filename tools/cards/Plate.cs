using System;
using Zhanguo.Art;
using static Shapes;

/// <summary>牌身：一片青銅節，右邊有合符的齒，中間凹下去填國色的漆，底下一塊刻數字的地方。</summary>
internal static class Plate
{
    public const double L = 11, R = 181, T = 90, B = 282;

    /// <summary>竹節的樣子：中間兩道節，節的地方往外鼓一點。</summary>
    public static double Shape(double x, double y)
    {
        double node = 3.2 * Math.Exp(-Math.Pow((y - 235) / 5, 2)) + 3.2 * Math.Exp(-Math.Pow((y - 97) / 5, 2)) - 1.6;
        double d = Box(x, y, (L + R) / 2, (T + B) / 2, (R - L) / 2 + node, (B - T) / 2, 12);
        foreach (double t in new[] { 137.0, 166, 195 }) d = Math.Max(d, -Box(x, y, R + 1, t, 5.5, 5.5, 1));      // 合符的齒
        return d;
    }

    public static double Field(double x, double y) => Box(x, y, 95, 166, 74, 60, 5);
    public static double Count(double x, double y) => Box(x, y, 96, 258, 68, 15.5, 6);

    /// <summary>漆先填白的，深淺在 Tint 裡，之後 Relief.Copy 再換成國色。</summary>
    public static void Put(Relief r)
    {
        r.Each((i, x, y) =>
        {
            double d = -Shape(x, y);
            if (d <= 0) return;
            double z = 7 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 5), 2)), gold = 0, paint = 0;
            double f = -Field(x, y), c = -Count(x, y);
            z += 2.2 * Math.Exp(-Math.Pow((y - 235) / 3.2, 2)) + 2.2 * Math.Exp(-Math.Pow((y - 97) / 3.2, 2));      // 竹節
            z -= 3.5 * Math.Pow(Math.Abs(x - 96) / 86, 2.4);      // 竹片是彎的，兩側低
            // 凹下去的地方：邊緣是斜的
            double sink = Relief.Smooth(-1.5, 2.5, f), low = Relief.Smooth(-1.2, 2, c);
            z -= 6 * sink + 4.5 * low;
            // 圍著凹槽一圈錯金線，外緣一條細的
            gold = Math.Max(gold, Relief.Smooth(1, .4, Math.Abs(f + 3.6)));
            gold = Math.Max(gold, Relief.Smooth(1, .4, Math.Abs(c + 3.2)) * (y > 232 ? 1 : 0));
            paint = Relief.Smooth(1.5, 2.6, f);
            r.A[i] = Math.Max(r.A[i], (float)Relief.Smooth(0, .8, d));
            r.Z[i] = (float)z; r.Gold[i] = (float)gold; r.Paint[i] = (float)paint;
            double glow = 1.25 - .75 * Math.Min(1, Hyp((x - 104) / 78, (y - 150) / 74));      // 中間亮、四周暗
            r.Tint[i] = new Rgb(1, 1, 1) * (glow * (.94 + .12 * Relief.Fbm(x * .09, y * .09, 40, 3))); r.Dirt[i] = .45f;
        });
    }

    /// <summary>選項的小圓牌：一圈銅邊，中間凹下去上漆。lit 是開著的：邊鎏金、漆是朱紅的。</summary>
    public static void Coin(Relief r, bool lit)
    {
        double c = r.W / 2.0, big = c - 1.5;
        Rgb lacquer = new Rgb(lit ? 0xb32a14 : 0x33211b);
        r.Each((i, x, y) =>
        {
            double q = Hyp(x - c, y - c), d = big - q, f = big * .78 - q;
            if (d <= 0) return;
            r.A[i] = (float)Relief.Smooth(0, .9, d);
            r.Z[i] = (float)(6 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 6), 2)) - 4.5 * Relief.Smooth(-1.5, 2, f));
            r.Gold[i] = (float)(lit ? Relief.Smooth(.6, -.4, f) : Relief.Smooth(1.2, .5, Math.Abs(f + 4.2)));
            r.Paint[i] = (float)Relief.Smooth(.8, 2, f);
            r.Tint[i] = lacquer * (1.2 - .5 * Math.Min(1, q / big)); r.Dirt[i] = .35f;
        });
    }
}
