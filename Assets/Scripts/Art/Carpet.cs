using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 鏡頭腳下的密草。整片戰場都種的話太多，所以切成一塊一塊，鏡頭到哪裡才算哪裡。
    /// 分兩層：疏的鋪得遠，密的只在眼前補滿。不碰引擎，可以在背景執行緒算；同一塊每次長得一樣。
    /// </summary>
    public static class Carpet
    {
        /// <summary>一塊的邊長（公尺）。</summary>
        public const int Size = 12;
        /// <summary>各層看得到多遠：x 開始縮短，y 完全縮進地裡。和 Lit 著色器的 _Carpet 一樣。</summary>
        public static readonly (double From, double To)[] Range = { (34, 64), (14, 30) };
        /// <summary>各層每平方公尺幾叢。</summary>
        private static readonly double[] Thick = { 1.7, 4.2 };

        /// <summary>這一格各層的草，x、z 是格子的編號。layer 0 是疏的，1 是密的。</summary>
        public static Vtx[] Tile(FieldArt art, int ix, int iz, int layer)
        {
            var rnd = new Lehmer(1 + (ix * 7919 + iz * 104729 + layer * 15485863 & 0x3fffffff));
            var v = new List<Vtx>();
            int n = (int)(Size * Size * Thick[layer]);
            var green = new Rgb(art.Look.Grass);
            for (int i = 0; i < n; i++)
            {
                double x = (ix + rnd.Next()) * Size, z = (iz + rnd.Next()) * Size, want = rnd.Next(), tall = rnd.Next(), turn = rnd.Next() * 7, tone = rnd.Next();
                double lush = art.Lush(x, z);
                if (lush <= want * .84 + .15) continue;
                // 一片高一片矮，才不像修過的草皮
                double wave = .5 + .5 * Math.Sin(x * .31 + Math.Sin(z * .23) * 2) * Math.Sin(z * .27 + 1), h = (layer == 0 ? .24 : .17) * (.55 + tall * .7 + wave * .8) * (.55 + lush * .45);
                V3 up = art.Slope(x, z);
                Rgb c = art.Soil(x, z).Lerp(green, .18) * (.86 + tone * .32);
                if (tone > .86) c = c.Lerp(new Rgb(0xc2b36a), .35);      // 夾幾根枯的
                Clump(v, new V3(x, art.Rise(x, z) - .02, z), up, h, turn, c, layer);
            }
            return v.ToArray();
        }

        /// <summary>一叢幾片草葉，往四面彎。葉尖的 a 小，風吹得動，也照它縮短；根部是 1，不動。</summary>
        private static void Clump(List<Vtx> v, V3 at, V3 up, double h, double turn, Rgb c, int layer)
        {
            int blades = layer == 0 ? 5 : 4;
            Rgb root = c * .58, mid = c * .98, top = new Rgb(c.R * 1.46, c.G * 1.42, c.B * 1.16);
            for (int b = 0; b < blades; b++)
            {
                double a = turn + b * 2.4, tall = h * (1 - b * .11), lean = tall * (.25 + b % 3 * .17), wide = layer == 0 ? .022 : .016;
                var d = new V3(Math.Cos(a), 0, Math.Sin(a));
                V3 side = new V3(-d.Z, 0, d.X) * wide, foot = at + d * (.03 + b * .018), bend = foot + d * (lean * .32) + new V3(0, tall * .6, 0), tip = foot + d * lean + new V3(0, tall, 0);
                Vtx P(V3 p, Rgb q, double still) => Packing.Make(p, up, q, (byte)(still * 255));
                // a 是還剩多少沒動：葉尖的高度換算成 (1 − a)，著色器才知道要縮多少
                double ms = 1 - tall * .6, ts = 1 - tall;
                v.Add(P(foot - side, root, 1)); v.Add(P(foot + side, root, 1)); v.Add(P(bend - side * .8, mid, ms));
                v.Add(P(foot + side, root, 1)); v.Add(P(bend + side * .8, mid, ms)); v.Add(P(bend - side * .8, mid, ms));
                v.Add(P(bend - side * .8, mid, ms)); v.Add(P(bend + side * .8, mid, ms)); v.Add(P(tip, top, ts));
            }
        }
    }
}
