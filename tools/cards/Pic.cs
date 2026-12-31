using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Zhanguo.Art;

/// <summary>一張 RGBA 圖，會疊色、會存成 PNG。</summary>
internal sealed class Pic
{
    public readonly int W, H;
    private readonly double[] v;      // r g b a，顏色沒有乘上 a

    public Pic(int w, int h) { W = w; H = h; v = new double[w * h * 4]; }

    public void Set(int x, int y, Rgb c, double a) { int i = (y * W + x) * 4; v[i] = c.R; v[i + 1] = c.G; v[i + 2] = c.B; v[i + 3] = a; }

    /// <summary>疊上一層半透明的顏色。</summary>
    public void Over(int x, int y, Rgb c, double a)
    {
        if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return;
        a = Math.Min(1, a);
        int i = (y * W + x) * 4;
        double b = v[i + 3], o = a + b * (1 - a);
        v[i] = (c.R * a + v[i] * b * (1 - a)) / o; v[i + 1] = (c.G * a + v[i + 1] * b * (1 - a)) / o; v[i + 2] = (c.B * a + v[i + 2] * b * (1 - a)) / o; v[i + 3] = o;
    }

    public void Paste(Pic p, (int X, int Y) at)
    {
        for (int y = 0; y < p.H; y++) Array.Copy(p.v, y * p.W * 4, v, ((at.Y + y) * W + at.X) * 4, p.W * 4);
    }

    public byte[] Png((string Key, string Text) note)
    {
        var raw = new byte[(W * 4 + 1) * H];
        var prior = new byte[W * 4];
        var line = new byte[W * 4];
        for (int y = 0; y < H; y++)
        {
            for (int i = 0; i < line.Length; i++) line[i] = (byte)Math.Max(0, Math.Min(255, v[y * W * 4 + i] * 255 + .5));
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
        Chunk("tEXt", Encoding.ASCII.GetBytes(note.Key + "\0" + note.Text));
        using var z = new MemoryStream();
        using (var d = new ZLibStream(z, CompressionLevel.SmallestSize, true)) d.Write(raw);
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return file.ToArray();
    }
}
