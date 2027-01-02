using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Art;
using static Shapes;

/// <summary>把建設的畫拼成一張圖，加上青銅邊框、毛筆寫的名字。排法在 WorkSheet。</summary>
internal static class Paintings
{
    private const int W = WorkSheet.SizeX, H = WorkSheet.SizeY;

    public static byte[] Sheet(string pictures, Glyph font)
    {
        var o = new byte[W * H * 4];
        // 四周多鋪 4 點，縮小、內插時才不會混到旁邊
        void Put(ScrollSheet.Cell c, Relief r, double light = 1)
        {
            byte[] one = r.Light(light).Rgba();
            for (int y = 0; y < r.H; y++) Array.Copy(one, y * r.W * 4, o, ((c.Y - 4 + y) * W + c.X - 4) * 4, r.W * 4);
        }
        var jobs = new List<Action>();
        foreach (string p in WorkSheet.Pictures)
            foreach (bool line in new[] { false, true })
            {
                ScrollSheet.Cell c = WorkSheet.At(p, line);
                string file = Path.Combine(pictures, p + (line ? "-line" : "") + ".png");
                jobs.Add(() =>
                {
                    byte[] px = Pic.Read(File.ReadAllBytes(file), out int w, out int h);
                    if (w != c.W || h != c.H) throw new InvalidDataException($"{file} 的大小不對");
                    for (int y = 0; y < h; y++) Array.Copy(px, y * w * 4, o, ((c.Y + y) * W + c.X) * 4, w * 4);
                });
            }
        foreach (bool lit in new[] { false, true })
            jobs.Add(() => { ScrollSheet.Cell c = WorkSheet.Edge(lit); var r = new Relief(c.W + 8, c.H + 8); Edge(r, lit); Put(c, r, lit ? 1.12 : 1); });
        foreach (string w in WorkSheet.Words) jobs.Add(() => Word(o, w, font));
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, j => j());
        return o;
    }

    public static byte[] Pack(byte[] sheet)
    {
        var raw = new byte[WorkSheet.Bytes];
        for (int l = 0, at = 0, w = W, h = H; l < WorkSheet.Levels; l++, w /= 2, h /= 2)
        {
            at += Dxt.Encode(sheet, w, h, raw, at);
            sheet = Dxt.Half(sheet, w, h);
        }
        return WorkSheet.Pack(raw);
    }

    /// <summary>一張圖卡的邊框：上面一扇窗露出畫，下面一塊黑漆名牌，中間一道竹節。</summary>
    private static void Edge(Relief r, bool lit)
    {
        const double f = WorkSheet.Frame, rim = WorkSheet.Rim;
        double Window(double x, double y) => Box(x, y, f / 2, rim + WorkSheet.High / 2.0, WorkSheet.Wide / 2.0 - 3, WorkSheet.High / 2.0 - 3, 3);
        double Name(double x, double y) => Box(x, y, f / 2, WorkSheet.PlateTop + WorkSheet.PlateHigh / 2.0, f / 2 - 15, WorkSheet.PlateHigh / 2.0, 6);
        r.Each((i, px, py) =>
        {
            double x = px - 4, y = py - 4, d = -Box(x, y, f / 2, f / 2, f / 2 - 1, f / 2 - 1, 11);
            double w = Window(x, y), n = Name(x, y);
            if (d <= 0 || w < -.5) return;
            double z = 6 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 5), 2)) - 3 * Relief.Smooth(3, -.5, w), gold = 0;
            z += 1.8 * Math.Exp(-Math.Pow((y - 212) / 2.6, 2));
            z -= 4 * Relief.Smooth(1.2, -2, n);
            gold = Math.Max(gold, Relief.Smooth(1.1, .5, Math.Abs(w - 4.4)));
            gold = Math.Max(gold, Relief.Smooth(1.1, .5, Math.Abs(n - 3.4)));
            if (lit) gold = Math.Max(gold, Relief.Smooth(-.5, .8, n) * .92);
            r.A[i] = (float)(Relief.Smooth(0, .9, d) * Relief.Smooth(-.5, .5, w));
            r.Z[i] = (float)z; r.Gold[i] = (float)gold; r.Paint[i] = (float)Relief.Smooth(-1, -2.2, n);
            r.Tint[i] = new Rgb(lit ? 0x5a1810 : 0x241410) * (.85 + .4 * Relief.Fbm(x * .03, y * .06, 71, 3)); r.Dirt[i] = lit ? .1f : .45f;
        });
    }

    /// <summary>一個名字橫著寫在格子中間。</summary>
    private static void Word(byte[] rgba, string text, Glyph font)
    {
        ScrollSheet.Cell c = WorkSheet.Word(text);
        const int fine = 3, n = 60;
        double size = 46, pitch = WorkSheet.Pitch(text);
        var a = new double[c.W * c.H];
        for (int k = 0; k < text.Length; k++)
        {
            float[] g = font.Set(text[k], n * fine, size * fine);
            int left = (int)Math.Round(c.W / 2.0 + (k - (text.Length - 1) / 2.0) * pitch - n / 2.0), top = (c.H - n) / 2;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int px = left + x, py = top + y;
                    if (px < 0 || py < 0 || px >= c.W || py >= c.H) continue;
                    double sum = 0;
                    for (int f = 0; f < fine * fine; f++) sum += Relief.Smooth(-.6, .8, g[(y * fine + f / fine) * n * fine + x * fine + f % fine] / fine + .35);
                    a[py * c.W + px] = Math.Max(a[py * c.W + px], sum / (fine * fine));
                }
        }
        for (int y = -4; y < c.H + 4; y++)
            for (int x = -4; x < c.W + 4; x++)
            {
                int i = ((c.Y + y) * W + c.X + x) * 4;
                rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
                rgba[i + 3] = x < 0 || y < 0 || x >= c.W || y >= c.H ? (byte)0 : (byte)(255 * a[y * c.W + x]);
            }
    }
}
