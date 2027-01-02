using System;
using System.Threading.Tasks;
using Zhanguo.Art;

/// <summary>
/// 青銅浮雕：每個取樣點有高度、有沒有東西、錯金多少、漆多少，算出法線、縫隙的陰影，打光成青銅。
/// 座標用成品的像素（y 向下），實際取樣密 Fine 倍。
/// </summary>
internal sealed class Relief
{
    public const int Fine = 3;
    public readonly int W, H, Nw, Nh;
    /// <summary>高度（成品像素）、覆蓋、錯金、漆、髒（0 光亮，1 滿是鏽）。</summary>
    public readonly float[] Z, A, Gold, Paint, Dirt;
    public readonly Rgb[] Tint;
    /// <summary>剛崩開的斷面，還沒生鏽。</summary>
    public readonly float[] Raw;
    /// <summary>不是金屬也不是漆：竹、木、繩。1 的地方沒有敲打的凹凸，只有很淡的反光。</summary>
    public readonly float[] Matte;

    public Relief(int w, int h)
    {
        W = w; H = h; Nw = w * Fine; Nh = h * Fine;
        int n = Nw * Nh;
        Z = new float[n]; A = new float[n]; Gold = new float[n]; Paint = new float[n]; Dirt = new float[n]; Tint = new Rgb[n]; Raw = new float[n]; Matte = new float[n];
    }

    public Relief Copy()
    {
        var r = new Relief(W, H);
        foreach (var (from, to) in new[] { (Z, r.Z), (A, r.A), (Gold, r.Gold), (Paint, r.Paint), (Dirt, r.Dirt), (Raw, r.Raw), (Matte, r.Matte) }) Array.Copy(from, to, from.Length);
        Array.Copy(Tint, r.Tint, Tint.Length);
        return r;
    }

    /// <summary>對每個取樣點做一次，給的是成品座標。</summary>
    public void Each(Action<int, double, double> f)
    {
        Parallel.For(0, Nh, new ParallelOptions { MaxDegreeOfParallelism = Threads }, y => { for (int x = 0; x < Nw; x++) f(y * Nw + x, (x + .5) / Fine, (y + .5) / Fine); });
    }

    public static int Threads = 1;

    public static double Smooth(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
    public static double Mix(double a, double b, double t) => a + (b - a) * t;

    /* ---- 雜訊 ---- */

    private static double Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xffffff) / 16777215.0; } }

    public static double Noise(double x, double y, int s)
    {
        int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
        double u = x - i, v = y - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return Mix(Mix(Hash(i, j, s), Hash(i + 1, j, s), u), Mix(Hash(i, j + 1, s), Hash(i + 1, j + 1, s), u), v);
    }

    public static double Fbm(double x, double y, int s, int octaves = 4)
    {
        double sum = 0, k = .5, all = 0;
        for (int o = 0; o < octaves; o++) { sum += k * Noise(x, y, s + o * 17); all += k; k *= .5; (x, y) = (x * 1.6 - y * 1.2 + 3.1, x * 1.2 + y * 1.6 - 7.7); }
        return sum / all;
    }

    /* ---- 模糊 ---- */

    public static float[] Blur(float[] v, int w, int h, int r)
    {
        var a = (float[])v.Clone(); var b = new float[v.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = Threads }, y =>
            {
                double s = 0; int o = y * w;
                for (int x = -r; x <= r; x++) s += a[o + Math.Max(0, Math.Min(w - 1, x))];
                for (int x = 0; x < w; x++) { b[o + x] = (float)(s / (2 * r + 1)); s += a[o + Math.Min(w - 1, x + r + 1)] - a[o + Math.Max(0, x - r)]; }
            });
            Parallel.For(0, w, new ParallelOptions { MaxDegreeOfParallelism = Threads }, x =>
            {
                double s = 0;
                for (int y = -r; y <= r; y++) s += b[Math.Max(0, Math.Min(h - 1, y)) * w + x];
                for (int y = 0; y < h; y++) { a[y * w + x] = (float)(s / (2 * r + 1)); s += b[Math.Min(h - 1, y + r + 1) * w + x] - b[Math.Max(0, y - r) * w + x]; }
            });
        }
        return a;
    }

    /* ---- 打光 ---- */

    private static readonly V3 Key = new V3(-.5, .72, .62).Normalized, Side = new V3(.86, .18, .48).Normalized, Low = new V3(.1, -.75, .65).Normalized;

    /// <summary>周圍環境從 r 這個方向照過來多亮：左上一大片柔光、右邊一道窄光、下面一點暖的反光，其餘是暗的，金屬才有對比。</summary>
    private static double Around(V3 r, double rough)
    {
        double k = V3.Dot(r, Key), s = V3.Dot(r, Side), l = V3.Dot(r, Low), p = 1 / (rough * rough);
        return .1 + .22 * Smooth(-.5, 1, r.Y) + 1.25 * Math.Exp((k - 1) * p * .9) + .5 * Math.Exp((s - 1) * p * 1.6) + .16 * Math.Exp((l - 1) * p * .8);
    }

    /// <summary>算成一張圖。</summary>
    public Pic Light(double shine = 1, double wear = 1)
    {
        int w = Nw, h = Nh;
        float[] near = Blur(Z, w, h, Fine * 2), wide = Blur(Z, w, h, Fine * 6);
        var o = new Rgb[w * h];
        Rgb bronze = new Rgb(0x8d8150), dark = new Rgb(0x23251b), rust = new Rgb(0x57917a), rust2 = new Rgb(0x2c4a40), gold = new Rgb(0xffc84e), pale = new Rgb(0xffefbe), sheen = new Rgb(0xf3e6b0);
        Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = Threads }, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (A[i] <= 0) continue;
                int x0 = Math.Max(0, x - 1), x1 = Math.Min(w - 1, x + 1), y0 = Math.Max(0, y - 1), y1 = Math.Min(h - 1, y + 1);
                double gx = (Z[y * w + x1] - Z[y * w + x0]) * Fine / 2.0, gy = (Z[y1 * w + x] - Z[y0 * w + x]) * Fine / 2.0;
                double cx = (x + .5) / Fine, cy = (y + .5) / Fine;
                V3 n = new V3(-gx, gy, 1).Normalized;
                double pit = Fbm(cx * .55, cy * .55, 5, 3), cloud = Fbm(cx * .035, cy * .035, 9, 4);
                n = (n + new V3((Noise(cx * 1.1, cy * 1.1, 21) - .5) * .16, (Noise(cx * 1.1, cy * 1.1, 22) - .5) * .16, 0) * ((1 - Gold[i] * .7) * (1 - Matte[i]))).Normalized;
                V3 r = n * (2 * n.Z) - new V3(0, 0, 1);
                double cave = (Z[i] - near[i]) * .5 + (Z[i] - wide[i]) * .22;      // 比附近高是正的
                double shut = Math.Max(0, -cave), worn = Math.Max(0, cave);
                double open = 1 / (1 + shut * 1.1);
                // 影子：往光源方向走，前面有沒有更高的東西擋著
                double block = 0;
                for (int k = 1; k <= 9; k++)
                {
                    double t = k * 1.5;
                    int sx = (int)(x - .57 * t * Fine), sy = (int)(y - .82 * t * Fine);
                    if (sx < 0 || sy < 0) break;
                    block = Math.Max(block, Z[sy * w + sx] - Z[i] - t * .78);
                }
                double sun = 1 - .62 * Smooth(0, 2.2, block);
                double old = Math.Min(1, Math.Max(0, Dirt[i] * .55 + Smooth(.2, 2.2, shut) * .75 + (cloud - .52) * 1.5 + (pit - .5) * .5 - worn * .55 * wear));
                double env = Around(r, .52) * sun, envGold = Around(r, .4) * (.35 + .65 * sun);
                Rgb metal = dark.Lerp(bronze, Math.Min(1, env * .95)) * (.42 + env * .78);
                metal = metal.Lerp(sheen, Math.Min(.7, Math.Max(0, env - .95) * .8));
                double lit = .32 + .85 * Math.Max(0, V3.Dot(n, Key)) * sun;
                Rgb green = rust2.Lerp(rust, Smooth(.3, .8, pit)) * (lit * 1.15);
                Rgb c = metal.Lerp(green, old * .82) * open;
                if (Paint[i] > 0)
                {
                    double gloss = Math.Exp((V3.Dot(r, Key) - 1) * Mix(22, 7, Matte[i])) * Mix(.25, .09, Matte[i]) * sun;
                    double lk = lit * .95 * open; var lacquer = new Rgb(Tint[i].R * lk + gloss, Tint[i].G * lk + gloss * .9, Tint[i].B * lk + gloss * .75);
                    c = c.Lerp(lacquer, Paint[i]);
                }
                if (Gold[i] > 0)
                {
                    Rgb g = new Rgb(.3, .16, .03).Lerp(gold, Math.Min(1, .45 + envGold * .8)) * (.72 + envGold * .5);
                    g = g.Lerp(pale, Math.Min(.8, Math.Max(0, envGold - .8) * .9));
                    c = c.Lerp(g * (.55 + .45 * open), Gold[i]);
                }
                if (Raw[i] > 0)
                {
                    double grain = Noise(cx * 1.7, cy * 1.7, 61), e = lit * (.72 + .5 * grain) * open;
                    c = c.Lerp(new Rgb(.86 * e, .62 * e, .4 * e), Raw[i]);
                }
                o[i] = c * shine;
            }
        });
        return Shrink(o, Tone);
    }

    /// <summary>畫在木板上的圖：沒破的地方就是原來的畫（Tint），漆掉了露出底下的木頭，剛斷開的地方最淺。</summary>
    public Pic Wood(double shine = 1)
    {
        int w = Nw, h = Nh;
        float[] near = Blur(Z, w, h, Fine * 2);
        double flat = .32 + .85 * Key.Z;
        var o = new Rgb[w * h];
        Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = Threads }, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (A[i] <= 0) continue;
                // 牌外面沒有高度，邊上不能拿來算斜度，不然沒破的牌邊緣也會變色
                float Side(int k) => A[k] > 0 ? Z[k] : Z[i];
                double gx = (Side(y * w + Math.Min(w - 1, x + 1)) - Side(y * w + Math.Max(0, x - 1))) * Fine / 2.0, gy = (Side(Math.Min(h - 1, y + 1) * w + x) - Side(Math.Max(0, y - 1) * w + x)) * Fine / 2.0;
                double cx = (x + .5) / Fine, cy = (y + .5) / Fine, shut = Math.Max(0, near[i] - Z[i]) * .5, open = 1 / (1 + shut * 1.4);
                V3 n = new V3(-gx, gy, 1).Normalized;
                double lit = (.32 + .85 * Math.Max(0, V3.Dot(n, Key))) / flat;
                double grain = .6 * Noise(cx * .9, cy * .07, 61) + .4 * Noise(cx * 2.3, cy * .16, 62);      // 木紋是直的
                double dull = Math.Min(1, Dirt[i]), grey = .3 * Tint[i].R + .55 * Tint[i].G + .15 * Tint[i].B;
                Rgb paint = Tint[i].Lerp(new Rgb(grey, grey * .97, grey * .9), dull * .9) * ((1 - dull * .5) * Math.Min(1.25, lit) * open);
                Rgb old = new Rgb(.70, .50, .31) * ((.55 + .7 * grain) * lit * open), fresh = new Rgb(.87, .66, .42) * ((.62 + .6 * grain) * lit * open);
                o[i] = old.Lerp(paint, Paint[i]).Lerp(fresh, Raw[i]) * shine;
            }
        });
        return Shrink(o, v => v);
    }

    private Pic Shrink(Rgb[] o, Func<double, double> tone)
    {
        var pic = new Pic(W, H);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < Fine * Fine; j++)
                {
                    int i = (y * Fine + j / Fine) * Nw + x * Fine + j % Fine;
                    double k = A[i];
                    r += tone(o[i].R) * k; g += tone(o[i].G) * k; b += tone(o[i].B) * k; a += k;
                }
                if (a > 0) pic.Set(x, y, new Rgb(r / a, g / a, b / a), a / (Fine * Fine));
            }
        return pic;
    }

    private static double Tone(double v) => v <= .7 ? Math.Max(0, v) : .7 + .3 * (1 - Math.Exp(-(v - .7) / .3));
}
