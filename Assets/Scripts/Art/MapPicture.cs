using System;
using System.Threading.Tasks;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>選戰場時給玩家看的小地圖：像畫在帛上，高地有暈染、樹林一叢一叢、河是一道青。北在上，和開戰時的鏡頭一樣。</summary>
    public static class MapPicture
    {
        /// <summary>多寬多高（像素），比例和戰場一樣。</summary>
        public const int Wide = 312, High = 360;

        private static readonly Rgb Silk = new Rgb(0xcdb384), Low = new Rgb(0xa98f5f), Top = new Rgb(0xe9d8ac), Ink = new Rgb(0x35251a), Leaf = new Rgb(0x4c5b34), Water = new Rgb(0x4f7f88), Road = new Rgb(0xf0e0b6), Wall = new Rgb(0x6d4a30);

        /// <summary>畫在哪裡換成戰場上的位置。</summary>
        public static (double X, double Z) At(double px, double py) => ((px / Wide * 2 - 1) * Map.FieldX, (py / High * 2 - 1) * Map.FieldZ);

        /// <summary>RGBA，從最底下一列排起（Unity 的貼圖就是這樣）。</summary>
        public static byte[] Paint(Map map)
        {
            var o = new byte[Wide * High * 4];
            const double step = 2 * Map.FieldX / Wide;
            Parallel.For(0, High, new ParallelOptions { MaxDegreeOfParallelism = 2 }, y =>
            {
                for (int x = 0; x < Wide; x++)
                {
                    (double wx, double wz) = At(x + .5, y + .5);
                    double h = map.Height(wx, wz), gx = (map.Height(wx + step, wz) - map.Height(wx - step, wz)) / (2 * step), gz = (map.Height(wx, wz + step) - map.Height(wx, wz - step)) / (2 * step);
                    double steep = M.Hyp(gx, gz), light = M.Clamp(.5 + (gx + gz) * 1.6, 0, 1);      // 光從左上角來
                    Rgb c = Silk.Lerp(Low, M.Clamp(.5 - light, 0, 1) * 1.5).Lerp(Top, M.Clamp(light - .5, 0, 1) * 1.5);
                    c = c.Lerp(new Rgb(0xb9855a), M.Smooth(5, 26, h) * .45);
                    c = c.Lerp(Ink, M.Smooth(.55, 1.5, steep) * .5);
                    double line = Math.Abs(h / 4 - Math.Round(h / 4)) * 4 / Math.Max(.02, steep) / step;      // 每四公尺一道等高線
                    if (h > 2) c = c.Lerp(Ink, M.Smooth(1.1, .3, line) * .16 * M.Smooth(.03, .12, steep));
                    if (!map.HasRiver || Math.Abs(wz - map.River(wx)) > 12) c = c.Lerp(Road, M.Smooth(5.5, 3, Math.Abs(wx - map.Road(wz))) * .7);
                    if (map.HasRiver)
                    {
                        double d = Math.Abs(wz - map.River(wx)), ford = map.FordAt(wx);
                        c = c.Lerp(Ink, M.Smooth(13, 10.5, d) * .35 * (1 - ford)).Lerp(Water.Lerp(Silk, ford * .55), M.Smooth(11, 9, d));
                    }
                    double wood = map.Wood(wx, wz);
                    if (wood > .05)
                    {
                        // 一棵一棵圓圓的樹冠，右下邊暗
                        const double one = 11;
                        int cx = (int)Math.Floor(wx / one), cz = (int)Math.Floor(wz / one);
                        double best = 0, rim = 0;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                double n = Hash(cx + i, cz + j), tx = (cx + i + .25 + .5 * n) * one, tz = (cz + j + .25 + .5 * Hash(cz + j, cx + i)) * one;
                                if (map.Wood(tx, tz) < .4) continue;
                                double q = M.Hyp(wx - tx, wz - tz) / (one * (.5 + .16 * n));
                                if (q < 1 && 1 - q * .2 > best) { best = 1 - q * .2; rim = M.Smooth(.55, 1, q) + .5 * M.Clamp((wx - tx + wz - tz) / one, -.6, 1); }
                            }
                        if (best > 0) c = Leaf.Lerp(new Rgb(0x77824d), .5 - rim * .5).Lerp(Ink, M.Clamp(rim - .5, 0, 1) * .6);
                    }
                    if (map.Fort is Fort f)
                    {
                        double side = f.O(wz);
                        if (Math.Abs(side) < 7 && Math.Abs(wx - f.Gate) > Fort.Door + 2) c = Wall.Lerp(Top, Math.Abs(side) < 4 ? .35 : 0);
                        else if (f.At(wx, wz) == Ward.In && Math.Abs(wx) < Fort.Edge) c = c.Lerp(Wall, Math.Abs(wx) > 9 && M.Clamp(wx / 17 - Math.Floor(wx / 17), .22, .86) == wx / 17 - Math.Floor(wx / 17) && M.Clamp(wz / 13 - Math.Floor(wz / 13), .25, .8) == wz / 13 - Math.Floor(wz / 13) ? .55 : .14);
                    }
                    double paper = (Hash(x, y) - .5) * .05 + (Hash(x / 3, y) - .5) * .03;      // 帛的經緯
                    c *= 1 + paper;
                    int k = ((High - 1 - y) * Wide + x) * 4;
                    o[k] = Byte(c.R); o[k + 1] = Byte(c.G); o[k + 2] = Byte(c.B); o[k + 3] = 255;
                }
            });
            return o;
        }

        private static byte Byte(double v) => (byte)(255 * M.Clamp(v, 0, 1));
        private static double Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xffff) / 65535.0; } }
    }
}
