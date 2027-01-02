using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Zhanguo.Art;

/// <summary>一張 RGBA 圖。</summary>
internal sealed class Pic
{
    public readonly int W, H;
    private readonly double[] v;      // r g b a，顏色沒有乘上 a

    public Pic(int w, int h) { W = w; H = h; v = new double[w * h * 4]; }

    public void Set(int x, int y, Rgb c, double a) { int i = (y * W + x) * 4; v[i] = c.R; v[i + 1] = c.G; v[i + 2] = c.B; v[i + 3] = a; }

    /// <summary>每點四個位元組。透明的地方填上最近的邊緣顏色，縮小、內插時才不會混進黑邊。</summary>
    public byte[] Rgba(int reach = 6)
    {
        var o = new byte[W * H * 4];
        for (int i = 0; i < o.Length; i++) o[i] = (byte)Math.Max(0, Math.Min(255, v[i] * 255 + .5));
        var known = new bool[W * H];
        for (int i = 0; i < known.Length; i++) known[i] = o[i * 4 + 3] > 0;
        for (int step = 0; step < reach; step++)
        {
            var next = (bool[])known.Clone();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, n = 0, r = 0, g = 0, b = 0;
                    if (known[i]) continue;
                    for (int j = 0; j < 9; j++)
                    {
                        int xx = x + j % 3 - 1, yy = y + j / 3 - 1, k = yy * W + xx;
                        if (xx < 0 || yy < 0 || xx >= W || yy >= H || !known[k]) continue;
                        r += o[k * 4]; g += o[k * 4 + 1]; b += o[k * 4 + 2]; n++;
                    }
                    if (n == 0) continue;
                    o[i * 4] = (byte)(r / n); o[i * 4 + 1] = (byte)(g / n); o[i * 4 + 2] = (byte)(b / n); next[i] = true;
                }
            known = next;
        }
        return o;
    }

    public byte[] Png()
    {
        var o = new byte[W * H * 4];
        for (int i = 0; i < o.Length; i++) o[i] = (byte)Math.Max(0, Math.Min(255, v[i] * 255 + .5));
        return Png(o, W, H);
    }

    /// <summary>讀 PNG：只認得每色八位元、沒有交錯的 RGB 和 RGBA。回傳由上到下、每點四個位元組。</summary>
    public static byte[] Read(byte[] png, out int w, out int h)
    {
        int U4(int at) => png[at] << 24 | png[at + 1] << 16 | png[at + 2] << 8 | png[at + 3];
        w = U4(16); h = U4(20);
        int n = png[25] == 6 ? 4 : png[25] == 2 ? 3 : 0;
        if (png[24] != 8 || n == 0 || png[28] != 0) throw new InvalidDataException("看不懂這種 PNG");
        using var body = new MemoryStream();
        for (int at = 8; at < png.Length; at += 12 + U4(at)) if (Encoding.ASCII.GetString(png, at + 4, 4) == "IDAT") body.Write(png, at + 8, U4(at));
        body.Position = 2;
        using var z = new DeflateStream(body, CompressionMode.Decompress);
        using var all = new MemoryStream();
        z.CopyTo(all);
        byte[] raw = all.ToArray(), o = new byte[w * h * 4];
        int row = w * n;
        for (int y = 0; y < h; y++)
            for (int x = 0, s = y * (row + 1); x < row; x++)
            {
                int i = s + 1 + x, a = x >= n ? raw[i - n] : 0, b = y > 0 ? raw[i - row - 1] : 0, c = x >= n && y > 0 ? raw[i - row - 1 - n] : 0, p = a + b - c;
                int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                raw[i] += (byte)(raw[s] switch { 1 => a, 2 => b, 3 => (a + b) / 2, 4 => pa <= pb && pa <= pc ? a : pb <= pc ? b : c, _ => 0 });
                int to = (y * w + x / n) * 4;
                o[to + x % n] = raw[i];
                if (n == 3) o[to + 3] = 255;
            }
        return o;
    }

    /// <summary>由上到下、每點四個位元組的圖存成 PNG。</summary>
    public static byte[] Png(byte[] rgba, int W, int H)
    {
        var raw = new byte[(W * 4 + 1) * H];
        var prior = new byte[W * 4];
        var line = new byte[W * 4];
        for (int y = 0; y < H; y++)
        {
            Array.Copy(rgba, y * W * 4, line, 0, line.Length);
            int o = y * (W * 4 + 1);
            raw[o] = 2;      // 和上一列相減，壓得比較小
            for (int i = 0; i < line.Length; i++) raw[o + 1 + i] = (byte)(line[i] - prior[i]);
            (prior, line) = (line, prior);
        }
        using var file = new MemoryStream();
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        byte[] Be(int n) => new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
        void Chunk(string kind, byte[] data)
        {
            var body = new byte[4 + data.Length];
            Encoding.ASCII.GetBytes(kind).CopyTo(body, 0); data.CopyTo(body, 4);
            uint crc = ~0u;
            foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xedb88320 : crc >> 1; }
            file.Write(Be(data.Length)); file.Write(body); file.Write(Be((int)~crc));
        }
        var head = new byte[13];
        Be(W).CopyTo(head, 0); Be(H).CopyTo(head, 4); head[8] = 8; head[9] = 6;
        Chunk("IHDR", head);
        using var z = new MemoryStream();
        using (var d = new ZLibStream(z, CompressionLevel.SmallestSize, true)) d.Write(raw);
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return file.ToArray();
    }
}
