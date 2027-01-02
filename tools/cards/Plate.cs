using System;
using Zhanguo.Art;
using static Shapes;

/// <summary>牌底下寫數字的槽，和牌上方選項的小圓牌。</summary>
internal static class Plate
{
    public static double Count(double x, double y) => Box(x, y, 96, 258, 68, 15.5, 6);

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
