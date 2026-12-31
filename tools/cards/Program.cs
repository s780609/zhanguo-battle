using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Art;
using Zhanguo.Core;

/// <summary>
/// 用遊戲裡的士兵模型算出部隊卡的肖像，畫上漆器風格的框和絹底，拼成一張圖 Assets/Resources/Art/cards.bytes（內容是 PNG）。
/// 換了士兵模型就重跑一次：dotnet run -c Release --project tools/cards
/// </summary>
internal static class Cards
{
    private const int W = CardSheet.Wide, H = CardSheet.High, Fine = 3;      // 每個像素取 3 × 3 點，邊才平滑

    private struct Shot { public V3 At; public double Tall, Yaw, Pitch; }

    /// <summary>鏡頭：看哪一點、畫面高幾公尺、從右前方幾度看。步兵取半身，車騎取全身的前半。</summary>
    private static Shot Aim(string type)
    {
        UnitType t = Units.Types[type];
        if (t.Big) return new Shot { At = new V3(.6, 1.35, 0), Tall = 4.6, Yaw = .62, Pitch = .16 };
        if (t.Cav) return new Shot { At = new V3(.42, 1.78, 0), Tall = 2.15, Yaw = .62, Pitch = .06 };
        return new Shot { At = new V3(.02, 1.36, 0), Tall = 1.28, Yaw = .5, Pitch = .05 };
    }

    private static Pic Portrait(string type, string state, bool lead, Func<string, byte[]> read)
    {
        MeshData m = ModelFile.Load(type, state, lead, read)[0][0];
        Shot s = Aim(type);
        int w = W * Fine, h = H * Fine;
        // x 向前、z 向右手邊。鏡頭在右前方，朝人看
        var to = new V3(Math.Cos(s.Pitch) * Math.Cos(s.Yaw), Math.Sin(s.Pitch), Math.Cos(s.Pitch) * Math.Sin(s.Yaw));
        V3 right = V3.Cross(new V3(0, 1, 0), to).Normalized, up = V3.Cross(to, right);
        double k = h / s.Tall, far = s.Tall * 3.2;
        var depth = new double[w * h];
        var color = new Rgb[w * h];
        var solid = new bool[w * h];
        Array.Fill(depth, double.NegativeInfinity);
        (double X, double Y, double D) Flat(V3 p)
        {
            V3 q = p - s.At;
            double d = V3.Dot(q, to), near = far / (far - d);      // 一點點透視
            return (w / 2.0 + V3.Dot(q, right) * k * near, h * .5 - V3.Dot(q, up) * k * near, d);
        }
        V3 sun = (to * .7 + up * .75 - right * .75).Normalized, rim = (up * .35 + right * .95 - to * .35).Normalized;
        for (int i = 0; i + 2 < m.P.Count; i += 3)
        {
            var a = Flat(m.P[i]); var b = Flat(m.P[i + 1]); var c = Flat(m.P[i + 2]);
            double area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(area) < 1e-9) continue;
            int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(w - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)) + 1);
            int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(h - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) + 1);
            V3 n = m.N[i].Normalized;
            if (V3.Dot(n, to) < -.02) continue;
            double light = .5 + .16 * V3.Dot(n, up) + .78 * Math.Max(0, V3.Dot(n, sun)), edge = Math.Pow(Math.Max(0, V3.Dot(n, rim)), 2) * .4;
            Rgb own = m.C[i], lit = new Rgb(own.R * (light * 1.04 + edge) + edge * .06, own.G * light + own.G * edge * .9 + edge * .05, own.B * (light * .95 + edge * .8) + edge * .03);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double px = x + .5, py = y + .5, u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area, v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area, q = 1 - u - v;
                    if (u < 0 || v < 0 || q < 0) continue;
                    double d = a.D * u + b.D * v + c.D * q;
                    int at = y * w + x;
                    if (d <= depth[at]) continue;
                    depth[at] = d; color[at] = lit; solid[at] = true;
                }
        }
        // 隙縫、腋下這些被擋住的地方壓暗：和附近比起來越深越暗
        var shade = new double[w * h];
        int reach = Fine * 4;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int at = y * w + x, hits = 0, all = 0;
                if (!solid[at]) continue;
                for (int j = 0; j < 12; j++)
                {
                    double t = j * Math.PI / 6, r = reach * (.4 + j % 3 * .5);
                    int xx = x + (int)(Math.Cos(t) * r), yy = y + (int)(Math.Sin(t) * r);
                    all++;
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                    double over = depth[yy * w + xx] - depth[at];
                    if (over > s.Tall * .012 && over < s.Tall * .3) hits++;
                }
                shade[at] = 1 - .55 * hits / all;
            }
        var pic = new Pic(W, H);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double r = 0, g = 0, b = 0, n = 0;
                for (int j = 0; j < Fine * Fine; j++)
                {
                    int at = (y * Fine + j / Fine) * w + x * Fine + j % Fine;
                    if (!solid[at]) continue;
                    r += Math.Min(1, color[at].R * shade[at]); g += Math.Min(1, color[at].G * shade[at]); b += Math.Min(1, color[at].B * shade[at]); n++;
                }
                if (n > 0) pic.Set(x, y, new Rgb(r / n, g / n, b / n), n / (Fine * Fine));
            }
        return pic;
    }

    private static void Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : ".", art = Path.Combine(root, "Assets/Resources/Art");
        byte[] Read(string name) { string p = Path.Combine(art, name + ".bytes"); return File.Exists(p) ? File.ReadAllBytes(p) : null; }
        var sheet = new Pic(CardSheet.Size, CardSheet.Size);
        var jobs = new List<Action>();
        foreach (string state in States.Order)
            foreach (string type in Army.Roster(state).Append(CardSheet.General))
            {
                string s = state, t = type;
                jobs.Add(() => sheet.Paste(Portrait(t == CardSheet.General ? "qi" : t, s, t == CardSheet.General, Read), CardSheet.Portrait(s, t)));
            }
        jobs.Add(() => sheet.Paste(Lacquer.Silk(W, H), CardSheet.Silk));
        jobs.Add(() => sheet.Paste(Lacquer.Frame(W, H, false), CardSheet.Frame));
        jobs.Add(() => sheet.Paste(Lacquer.Frame(W, H, true), CardSheet.Chosen));
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 3 }, j => j());
        File.WriteAllBytes(Path.Combine(art, "cards.bytes"), sheet.Png(("models", CardSheet.Stamp(Read))));
        Console.WriteLine($"{jobs.Count} 張，{new FileInfo(Path.Combine(art, "cards.bytes")).Length / 1024} KB");
    }
}
