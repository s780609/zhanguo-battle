using System;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Art;
using static Shapes;

/// <summary>畫選單共用的漆板、漆鈕和竹片（TrimSheet）。拉長的那一段只隨垂直的方向變，才不會拉出怪紋。</summary>
internal static class Trim
{
    private static double N(double x, double y, int s) => Relief.Noise(x, y, s);
    private static double Ring(double d, double at, double half) => Relief.Smooth(half + .6, half - .4, Math.Abs(d - at));

    /// <summary>離右邊、下邊比較近就從那邊量，中間拉長的部分停在同一個值。</summary>
    private static double Fold(double x, int size, int keep) => Math.Min(Math.Min(x, size - x), keep);

    /// <summary>委角：四個角往內凹一小方。裡面是正的，越裡面越大。</summary>
    private static double Notched(double u, double v, double inset, double cut)
    {
        double a = u - inset, b = v - inset;
        return Math.Min(Math.Min(a, b), Math.Max(a, b) - cut);
    }

    public static byte[][] Draw() => TrimSheet.All.AsParallel().AsOrdered().Select(p => One(p).Rgba()).ToArray();

    private static Pic One(TrimSheet.Piece p)
    {
        var r = new Relief(p.W, p.H);
        int slip = Array.IndexOf(TrimSheet.Slips, p);
        if (slip >= 0) return Slip(r, p, slip);
        if (p == TrimSheet.Board) return Board(r, p);
        bool pane = p == TrimSheet.Pane, main = p == TrimSheet.Main, dye = p == TrimSheet.Dye;
        double cut = pane ? 9 : 11, high = pane ? 2.4 : 5;
        Rgb body = new Rgb(pane ? 0x1c100d : main ? 0xb52a16 : dye ? 0xd8d4cc : 0x33191a), worn = new Rgb(main ? 0x6b1408 : dye ? 0x8a8378 : 0x6b3a24);
        r.Each((i, x, y) =>
        {
            double u = Fold(x, p.W, p.Side), v = Fold(y, p.H, p.Cap), d = Notched(u, v, 2, cut) + .5 * (N(u * .14, v * .14, 71) - .5);
            if (d <= 0) return;
            double z = high * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / (high * 1.7)), 2));
            double at = pane ? 7 : 9, line = Ring(Notched(u, v, 2, cut), at, pane ? .8 : 1.2), down = Math.Min(y / p.H, 1);
            Rgb c = body * ((.9 + .2 * N(u * .05, v * .05, 72)) * (pane ? 1 : 1.16 - .3 * down));
            c = c.Lerp(worn, Relief.Smooth(3.2, .4, d - 2.4 * Math.Max(0, N(u * .2, v * .2, 73) - .45)) * .8);
            r.A[i] = (float)(Relief.Smooth(0, 1, d) * (pane ? .93 : 1)); r.Paint[i] = 1; r.Matte[i] = 1; r.Tint[i] = c;
            if (main || p == TrimSheet.Plain) { r.Gold[i] = (float)(line * (main ? 1 : .55)); z -= line * .5; }
            else if (pane) r.Tint[i] = c.Lerp(new Rgb(0x8f4027), line * .85);
            else if (dye) r.Tint[i] = c * (1 - .28 * line);
            r.Z[i] = (float)z;
        });
        return r.Light(main ? 1.1 : 1);
    }

    /// <summary>整頁的漆板：外面一道粗朱線、一道細的，四角各一組勾連的雲紋，邊上磨掉的地方露出朱漆。</summary>
    private static Pic Board(Relief r, TrimSheet.Piece p)
    {
        // 一個 S 形的渦，和題板上的一樣
        (double X, double Y)[] Curl(double cx, double cy, double q, bool flip, bool lie)
        {
            const int n = 60;
            var o = new (double X, double Y)[2 * n + 1];
            for (int k = 0; k <= n; k++)
            {
                double t = k / (double)n, a = t * 2.75 * Math.PI, w = q * (1 - .9 * Math.Pow(t, .92)), up = flip ? -1 : 1;
                (double X, double Y) A = (-q + Math.Cos(a) * w, up * Math.Sin(a) * w), B = (q - Math.Cos(a) * w, -up * Math.Sin(a) * w);
                o[n - k] = lie ? (cx + A.X, cy + A.Y) : (cx + A.Y, cy + A.X);
                o[n + k] = lie ? (cx + B.X, cy + B.Y) : (cx + B.Y, cy + B.X);
            }
            return o;
        }
        var lines = new[] { Curl(78, 50, 17, false, true), Curl(50, 92, 17, true, false), Curl(146, 50, 13, true, true) };
        r.Each((i, x, y) =>
        {
            double u = Fold(x, p.W, p.Side), v = Fold(y, p.H, p.Cap), flat = Notched(u, v, 2, 20), d = flat + 1.3 * (N(u * .05, v * .05, 74) - .5) + .6 * (N(u * .35, v * .35, 75) - .5);
            if (d <= 0) return;
            double edge = d - 7 * Math.Max(0, N(u * .03, v * .03, 76) - .5) - 4 * Math.Max(0, N(u * .18, v * .18, 77) - .45);
            Rgb c = new Rgb(0x1a0f0c).Lerp(new Rgb(0x2b1610), Relief.Smooth(90, 10, d) * (.6 + .5 * N(u * .025, v * .025, 78)));
            c = c.Lerp(new Rgb(0x7d2212), Relief.Smooth(1.6, 0, edge)).Lerp(new Rgb(0x7a5230), Relief.Smooth(-.8, -2, edge));
            double red = Math.Max(Ring(flat, 13, 1.7), Ring(flat, 20, .7)), gold = Ring(flat, 27, .8);
            foreach (var l in lines)
            {
                double q = Line(l, u, v, false, out double along);
                red = Math.Max(red, Relief.Smooth(.6, -.5, q - 1 - 2.1 * Math.Pow(Math.Sin(Math.PI * along), 1.6)));
            }
            red *= Relief.Smooth(.14, .3, N(u * .16, v * .16, 79));
            c = c.Lerp(new Rgb(0xa92d18) * (.85 + .3 * N(u * .12, v * .12, 80)), red * .92);
            r.A[i] = (float)(Relief.Smooth(0, 1, d) * .97); r.Paint[i] = 1; r.Matte[i] = 1; r.Tint[i] = c; r.Gold[i] = (float)(gold * .7);
            r.Z[i] = (float)(7 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 10), 2)));
        });
        return r.Light();
    }

    /// <summary>橫放的竹片：纖維順著長邊。兩頭照主選單的竹簡切，中間拉長。</summary>
    private static Pic Slip(Relief r, TrimSheet.Piece p, int k)
    {
        var tall = new Relief(Bamboo.Wide, p.Side + 24);
        Bamboo.Slip(tall, 0, 2, 41 + k * 3, false);
        r.Each((i, x, y) =>
        {
            double v = Fold(x, p.W, p.Side) * .98, u = y * Bamboo.Wide / p.H;
            int j = Math.Min(tall.Nh - 1, (int)(v * Relief.Fine)) * tall.Nw + Math.Min(tall.Nw - 1, (int)(u * Relief.Fine));
            r.A[i] = tall.A[j]; r.Z[i] = tall.Z[j]; r.Paint[i] = tall.Paint[j]; r.Matte[i] = 1; r.Tint[i] = tall.Tint[j];
        });
        return r.Light(1.12);
    }
}
