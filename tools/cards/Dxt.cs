using System;

/// <summary>
/// DXT5：每 4 × 4 點 16 個位元組，顯示卡直接吃，遊戲裡不必再解圖、壓圖，換國家時才不會頓。
/// 照 Unity 的規矩從最底下一列排起。
/// </summary>
internal static class Dxt
{
    /// <summary>rgba 由上到下、每點四個位元組；寫進 o 的 at 開始的地方，回傳寫了多少。</summary>
    public static int Encode(byte[] rgba, int w, int h, byte[] o, int at)
    {
        System.Threading.Tasks.Parallel.For(0, h / 4, by =>
        {
            var p = new double[16, 4];
            for (int bx = 0; bx < w / 4; bx++)
            {
                for (int i = 0; i < 16; i++)
                {
                    int s = ((h - 1 - by * 4 - i / 4) * w + bx * 4 + i % 4) * 4;
                    for (int c = 0; c < 4; c++) p[i, c] = rgba[s + c];
                }
                Block(p, o, at + (by * (w / 4) + bx) * 16);
            }
        });
        return w * h;
    }

    private static void Block(double[,] p, byte[] o, int at)
    {
        // 透明度：兩端加中間六階
        double hi = 0, lo = 255;
        for (int i = 0; i < 16; i++) { hi = Math.Max(hi, p[i, 3]); lo = Math.Min(lo, p[i, 3]); }
        o[at] = (byte)hi; o[at + 1] = (byte)lo;
        ulong bits = 0;
        if (hi > lo)
            for (int i = 0; i < 16; i++)
            {
                int t = (int)Math.Round((hi - p[i, 3]) / (hi - lo) * 7);
                bits |= (ulong)(t == 0 ? 0 : t == 7 ? 1 : t + 1) << 3 * i;
            }
        for (int i = 0; i < 6; i++) o[at + 2 + i] = (byte)(bits >> 8 * i);
        if (hi == 0) return;      // 整塊透明，顏色不用管

        // 顏色：沿著變化最大的方向取兩端，再用最小平方修一次
        var mean = new double[3]; double all = 0;
        var k = new double[16];
        for (int i = 0; i < 16; i++) { k[i] = p[i, 3] + 4; all += k[i]; for (int c = 0; c < 3; c++) mean[c] += p[i, c] * k[i]; }
        for (int c = 0; c < 3; c++) mean[c] /= all;
        var cov = new double[3, 3];
        for (int i = 0; i < 16; i++) for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) cov[a, b] += (p[i, a] - mean[a]) * (p[i, b] - mean[b]) * k[i];
        double[] v = { .5, .7, .4 };
        for (int n = 0; n < 8; n++)
        {
            var u = new double[3]; double len = 0;
            for (int a = 0; a < 3; a++) { for (int b = 0; b < 3; b++) u[a] += cov[a, b] * v[b]; len += u[a] * u[a]; }
            if (len < 1e-6) break;
            len = Math.Sqrt(len);
            for (int a = 0; a < 3; a++) v[a] = u[a] / len;
        }
        double low = 1e9, high = -1e9;
        for (int i = 0; i < 16; i++) { double t = 0; for (int c = 0; c < 3; c++) t += (p[i, c] - mean[c]) * v[c]; low = Math.Min(low, t); high = Math.Max(high, t); }
        double inset = (high - low) / 16;
        var e0 = new double[3]; var e1 = new double[3];
        for (int c = 0; c < 3; c++) { e0[c] = mean[c] + v[c] * (high - inset); e1[c] = mean[c] + v[c] * (low + inset); }
        (int A, int B, uint Pick, double Bad) best = Fit(p, k, e0, e1);
        // 已知每點選哪一階，反過來解兩端
        double aa = 0, ab = 0, bb = 0; var ax = new double[3]; var bx = new double[3];
        for (int i = 0; i < 16; i++)
        {
            double t = (best.Pick >> 2 * i & 3) switch { 0 => 1, 1 => 0, 2 => 2 / 3.0, _ => 1 / 3.0 }, q = 1 - t;
            aa += t * t * k[i]; ab += t * q * k[i]; bb += q * q * k[i];
            for (int c = 0; c < 3; c++) { ax[c] += t * p[i, c] * k[i]; bx[c] += q * p[i, c] * k[i]; }
        }
        double det = aa * bb - ab * ab;
        if (det > 1e-6)
        {
            for (int c = 0; c < 3; c++) { e0[c] = (ax[c] * bb - bx[c] * ab) / det; e1[c] = (bx[c] * aa - ax[c] * ab) / det; }
            var again = Fit(p, k, e0, e1);
            if (again.Bad < best.Bad) best = again;
        }
        o[at + 8] = (byte)best.A; o[at + 9] = (byte)(best.A >> 8); o[at + 10] = (byte)best.B; o[at + 11] = (byte)(best.B >> 8);
        for (int i = 0; i < 4; i++) o[at + 12 + i] = (byte)(best.Pick >> 8 * i);
    }

    private static int Pack(double[] c) { int F(double x, int top) => Math.Max(0, Math.Min(top, (int)Math.Round(x * top / 255))); return F(c[0], 31) << 11 | F(c[1], 63) << 5 | F(c[2], 31); }

    private static (int A, int B, uint Pick, double Bad) Fit(double[,] p, double[] k, double[] e0, double[] e1)
    {
        int a = Pack(e0), b = Pack(e1);
        if (a < b) (a, b) = (b, a);
        var s = new double[4, 3];
        void Open(int v, int at) { int r = v >> 11, g = v >> 5 & 63, l = v & 31; s[at, 0] = r << 3 | r >> 2; s[at, 1] = g << 2 | g >> 4; s[at, 2] = l << 3 | l >> 2; }
        Open(a, 0); Open(b, 1);
        for (int c = 0; c < 3; c++) { s[2, c] = (2 * s[0, c] + s[1, c]) / 3; s[3, c] = (s[0, c] + 2 * s[1, c]) / 3; }
        uint pick = 0; double bad = 0;
        for (int i = 0; i < 16; i++)
        {
            int at = 0; double least = 1e18;
            for (int j = 0; j < 4; j++)
            {
                double r = p[i, 0] - s[j, 0], g = p[i, 1] - s[j, 1], l = p[i, 2] - s[j, 2], d = r * r * .9 + g * g * 1.4 + l * l * .7;
                if (d < least) { least = d; at = j; }
            }
            pick |= (uint)at << 2 * i; bad += least * k[i];
        }
        return (a, b, pick, bad);
    }

    /// <summary>縮成一半：照透明度加權，邊緣才不會混進黑色。</summary>
    public static byte[] Half(byte[] v, int w, int h)
    {
        var o = new byte[w / 2 * (h / 2) * 4];
        for (int y = 0; y < h / 2; y++)
            for (int x = 0; x < w / 2; x++)
            {
                double r = 0, g = 0, b = 0, a = 0, n = 0;
                for (int j = 0; j < 4; j++)
                {
                    int i = ((y * 2 + j / 2) * w + x * 2 + j % 2) * 4;
                    double k = v[i + 3] + .01;
                    r += v[i] * k; g += v[i + 1] * k; b += v[i + 2] * k; a += v[i + 3]; n += k;
                }
                int q = (y * (w / 2) + x) * 4;
                o[q] = (byte)(r / n + .5); o[q + 1] = (byte)(g / n + .5); o[q + 2] = (byte)(b / n + .5); o[q + 3] = (byte)(a / 4 + .5);
            }
        return o;
    }
}
