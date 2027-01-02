using System;
using Zhanguo.Art;

/// <summary>漆木牌：把畫好的牌讀進來，底下挖一道寫人數的槽，再交給 Ruin 裂開、缺角、折斷。</summary>
internal static class Tablet
{
    public static Relief Put(byte[] png)
    {
        byte[] px = Pic.Read(png, out int w, out int h);
        if (w != CardSheet.Wide || h != CardSheet.High) throw new InvalidOperationException($"牌要 {CardSheet.Wide} × {CardSheet.High}，這張是 {w} × {h}");
        Slot(px, w, h);
        var r = new Relief(w, h);
        // 每個成品像素裡的取樣點都同一個顏色，沒破的地方算出來就和原圖一模一樣
        r.Each((i, x, y) =>
        {
            int k = ((int)y * w + (int)x) * 4;
            r.A[i] = px[k + 3] / 255f;
            if (r.A[i] <= 0) return;
            r.Tint[i] = new Rgb(px[k] / 255.0, px[k + 1] / 255.0, px[k + 2] / 255.0);
            r.Z[i] = 7; r.Paint[i] = 1;
        });
        return r;
    }

    /// <summary>底下的槽：凹進去的黑漆，一圈金線。遊戲在上面畫人數和士氣。</summary>
    private static void Slot(byte[] px, int w, int h)
    {
        Rgb gold = new Rgb(0xd0a04c), black = new Rgb(0x150d0a);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double c = -Plate.Count(x + .5, y + .5);
                if (c < -6) continue;
                int k = (y * w + x) * 4;
                Rgb p = new Rgb(px[k] / 255.0, px[k + 1] / 255.0, px[k + 2] / 255.0);
                p = p * (1 - .6 * Relief.Smooth(-6, -2, c));      // 外面一圈影子，金線才浮得出來
                p = p.Lerp(gold * (1.12 - .004 * (y - 242) * 4), Relief.Smooth(-3.4, -2.6, c));
                p = p.Lerp(black * (.55 + .6 * Relief.Smooth(0, 9, y - 243.0)), Relief.Smooth(-.9, -.1, c));
                px[k] = Byte(p.R); px[k + 1] = Byte(p.G); px[k + 2] = Byte(p.B);
            }
    }

    private static byte Byte(double v) => (byte)Math.Max(0, Math.Min(255, v * 255 + .5));
}
