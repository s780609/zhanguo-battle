using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Zhanguo.Core;

/// <summary>
/// 讓山自己長出來：地面一直往上抬，水往低處流、匯得越多切得越深，坡太陡就塌下來。
/// 抬得快的地方成了山脈，山脊、山谷、山腳的丘陵都是水切出來的，所以谷地一定連到河邊。
/// 算法是 FastScape（Braun 和 Willett，2013）：照高低排好，從下游往上游算一遍就好，時間可以一次跨很大步。
/// </summary>
internal sealed class Uplift
{
    public readonly int W, H;
    public readonly double Step;
    /// <summary>高度；匯到這一點的水有幾平方公里。</summary>
    public readonly float[] High, Flow;
    private readonly float[] rise, steep, soft, weak;
    private readonly bool[] still;
    private readonly int[] order, down;
    private readonly Random d = new Random(350);

    /// <summary>rise 是每單位時間抬多高，steep 是坡最陡到哪裡，soft 是泥土會滑動的程度，weak 是石頭多不耐切（1 是普通），still 是不動的地方（海、河、圖邊）。</summary>
    public Uplift(int w, int h, double step, float[] high, float[] rise, float[] steep, float[] soft, float[] weak, bool[] still)
    {
        W = w; H = h; Step = step; High = high; this.rise = rise; this.steep = steep; this.soft = soft; this.weak = weak; this.still = still;
        Flow = new float[w * h]; order = new int[w * h]; down = new int[w * h];
    }

    public void Age(int rounds, double dt)
    {
        for (int r = 0; r < rounds; r++)
        {
            Parallel.For(0, W * H, c => { if (!still[c]) High[c] += (float)(rise[c] * dt); });
            Drain();
            Cut(dt);
            Creep(dt);
        }
        Drain();
    }

    /// <summary>從海和河往上找：每一點都排在它的下游後面。窪地填平成小盆地，水才流得出去。</summary>
    private void Drain()
    {
        var next = new PriorityQueue<int, float>(W * H / 4);
        var seen = new bool[W * H];
        for (int c = 0; c < seen.Length; c++) if (still[c]) { seen[c] = true; next.Enqueue(c, High[c]); }
        int n = 0;
        while (next.TryDequeue(out int c, out _))
        {
            order[n++] = c;
            int x = c % W, z = c / W;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int a = x + i, b = z + j;
                    if (a < 0 || b < 0 || a >= W || b >= H) continue;
                    int o = b * W + a;
                    if (seen[o]) continue;
                    seen[o] = true;
                    if (High[o] < High[c] + 1e-3f) High[o] = High[c] + 1e-3f;
                    next.Enqueue(o, High[o]);
                }
        }
        // 往最陡的那一邊流；斜的方向加一點亂數，水路才不會都是八個方向的直線
        for (int k = 0; k < n; k++)
        {
            int c = order[k], x = c % W, z = c / W, to = c;
            double best = 0;
            if (!still[c])
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int a = x + i, b = z + j;
                        if (a < 0 || b < 0 || a >= W || b >= H) continue;
                        int o = b * W + a;
                        double s = High[c] - High[o];
                        if (i != 0 && j != 0) s /= 1.15 + .6 * d.NextDouble();
                        if (s > best) { best = s; to = o; }
                    }
            down[c] = to;
        }
        for (int c = 0; c < Flow.Length; c++) Flow[c] = (float)(Step * Step);
        for (int k = n - 1; k >= 0; k--) { int c = order[k]; if (down[c] != c) Flow[down[c]] += Flow[c]; }
    }

    /// <summary>下切：水越多切得越快；切完比下游高太多就塌到坐得住的坡。</summary>
    private void Cut(double dt)
    {
        foreach (int c in order)
        {
            int o = down[c];
            if (o == c) continue;
            double l = c % W != o % W && c / W != o / W ? Step * 1.4142 : Step, k = dt * weak[c] * Math.Sqrt(Flow[c]) / l;
            High[c] = (float)Math.Min((High[c] + k * High[o]) / (1 + k), High[o] + steep[c] * l);
        }
    }

    /// <summary>泥土慢慢往下滑，坡頂變圓。</summary>
    private void Creep(double dt)
    {
        int times = (int)Math.Ceiling(dt / (Step * Step) / .8) + 0;
        var old = new float[High.Length];
        for (int t = 0; t < Math.Max(1, times); t++)
        {
            Array.Copy(High, old, old.Length);
            double k = Math.Min(.2, dt / Math.Max(1, times) / (Step * Step) * .25);
            Parallel.For(1, H - 1, z =>
            {
                for (int x = 1; x < W - 1; x++)
                {
                    int c = z * W + x;
                    if (!still[c]) High[c] = (float)(old[c] + k * soft[c] * (old[c - 1] + old[c + 1] + old[c - W] + old[c + W] - 4 * old[c]));
                }
            });
        }
    }
}
