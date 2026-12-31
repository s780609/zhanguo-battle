using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Zhanguo.Art;

/// <summary>畫主選單的竹簡圖：把每一塊畫好，拼成 ScrollSheet 那一張。</summary>
internal static class Scrolls
{
    private const int W = ScrollSheet.SizeX, H = ScrollSheet.SizeY;
    /// <summary>竹簡畫得比較亮：遊戲裡平常染暗一點，指到的那支才亮得起來。</summary>
    private const double Bright = 1.15;

    public static byte[] Sheet(Glyph font)
    {
        var o = new byte[W * H * 4];
        // 每一塊四周多畫 4 點，縮小、內插時才不會混到旁邊
        void Put(ScrollSheet.Cell c, Relief r, double light = 1)
        {
            byte[] one = r.Light(light).Rgba();
            for (int y = 0; y < r.H; y++) Array.Copy(one, y * r.W * 4, o, ((c.Y - 4 + y) * W + c.X - 4) * 4, r.W * 4);
        }
        Relief New(ScrollSheet.Cell c) => new Relief(c.W + 8, c.H + 8);
        var jobs = new List<Action>();
        for (int i = 0; i < ScrollSheet.Fronts; i++) { int k = i; jobs.Add(() => { ScrollSheet.Cell c = ScrollSheet.Front(k); Relief r = New(c); Bamboo.Slip(r, 4, 4, k + 1, false); Put(c, r, Bright); }); }
        for (int i = 0; i < ScrollSheet.Backs; i++) { int k = i; jobs.Add(() => { ScrollSheet.Cell c = ScrollSheet.Back(k); Relief r = New(c); Bamboo.Slip(r, 4, 4, k + 21, true); Put(c, r, Bright); }); }
        for (int i = 0; i < ScrollSheet.Strips.Length; i++) { int k = i; jobs.Add(() => Brush.Write(o, W, ScrollSheet.Ink(ScrollSheet.Strips[k].Id), ScrollSheet.Columns(ScrollSheet.Strips[k]), font, k)); }
        jobs.Add(() => { ScrollSheet.Cell c = ScrollSheet.Tree; Brush.Write(o, W, c, new[] { ScrollSheet.Epitaph }, font, 71, (x, y) => Brush.Cracks(x, y, c.W, c.H, 72)); });
        jobs.Add(() => { Relief r = New(ScrollSheet.Board); Board.Put(r, 4, 4, font); Tiger.Put(r, 57, 1292, 1.0, 8, true); Put(ScrollSheet.Board, r); });
        for (int i = 0; i < 4; i++) { int k = i; jobs.Add(() => { bool on = k % 2 > 0; ScrollSheet.Cell c = ScrollSheet.Tag(k / 2, on); Relief r = New(c); Bamboo.Tag(r, 4, 76, font, (k / 2 == 0 ? "音效" : "音樂") + (on ? "開" : "關"), on); Bamboo.String(r, 70, 4, 112); Put(c, r); }); }
        jobs.Add(() =>
        {
            ScrollSheet.Cell c = ScrollSheet.Cord;
            var r = new Relief(c.W + 24, c.H + 8);      // 左右多畫 12 點
            Bamboo.Cord(r, 12, 30);
            byte[] one = r.Light().Rgba();
            for (int y = 0; y < r.H; y++) Array.Copy(one, y * r.W * 4, o, ((c.Y - 4 + y) * W + c.X - 12) * 4, r.W * 4);
        });
        jobs.Add(() =>
        {
            byte[] one = Board.Stamp(font, '令');
            ScrollSheet.Cell c = ScrollSheet.Seal;
            for (int y = -4; y < c.H + 4; y++)
                for (int x = -4; x < c.W + 4; x++)
                {
                    int i = ((c.Y + y) * W + c.X + x) * 4, j = (Math.Max(0, Math.Min(c.H - 1, y)) * c.W + Math.Max(0, Math.Min(c.W - 1, x))) * 4;
                    bool off = x < 0 || y < 0 || x >= c.W || y >= c.H;
                    for (int k = 0; k < 4; k++) o[i + k] = k == 3 && off ? (byte)0 : one[j + k];
                }
        });
        jobs.Add(() =>      // 影子：四邊是高斯的漸層。白的，要什麼顏色由遊戲染
        {
            ScrollSheet.Cell c = ScrollSheet.Shade;
            double Side(double t) => Math.Min(1, Math.Max(0, .5 + .5 * Erf((t - ScrollSheet.Soft / 2.0) / (ScrollSheet.Soft / 4.2))));
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    int i = ((c.Y + y) * W + c.X + x) * 4;
                    o[i] = o[i + 1] = o[i + 2] = 255;
                    o[i + 3] = (byte)(255 * Side(Math.Min(x, c.W - 1 - x)) * Side(Math.Min(y, c.H - 1 - y)));
                }
        });
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, j => j());
        return o;
    }

    private static double Erf(double x)
    {
        double t = 1 / (1 + .3275911 * Math.Abs(x)), y = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - .284496736) * t + .254829592) * t * Math.Exp(-x * x);
        return x < 0 ? -y : y;
    }

    public static byte[] Pack(byte[] sheet)
    {
        var raw = new byte[ScrollSheet.Bytes];
        for (int l = 0, at = 0, w = W, h = H; l < ScrollSheet.Levels; l++, w /= 2, h /= 2)
        {
            at += Dxt.Encode(sheet, w, h, raw, at);
            sheet = Dxt.Half(sheet, w, h);
        }
        return ScrollSheet.Pack(raw);
    }
}
