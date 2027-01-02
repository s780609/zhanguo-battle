using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>
    /// 大地圖的建設圖：每一種建設、每一級各一張，設色的和還沒蓋時的白描，加上青銅邊框、漆板、毛筆字的名字。
    /// 全部在一張圖（Assets/Resources/Art/works.bytes）：畫由 art-source/works 算好，tools/cards -- --works 拼起來，存的是壓過的 DXT5。
    /// 圖上的位置從左上角量，單位是像素，畫成介面座標的兩倍多。
    /// </summary>
    public static class WorkSheet
    {
        public const string File = "works";
        /// <summary>原尺寸加上三層縮小的。</summary>
        public const int SizeX = 4096, SizeY = 1280, Levels = 4;
        /// <summary>一張畫多大；一列放幾張。</summary>
        public const int Wide = 256, High = 192, Across = 16;
        /// <summary>邊框的外緣多大，畫在裡面哪裡，名牌在裡面哪裡。</summary>
        public const int Frame = 288, Rim = 16, PlateTop = 218, PlateHigh = 54;
        /// <summary>漆板的四個角不伸縮，角有這麼大。</summary>
        public const int Corner = 72;

        /// <summary>空地的畫。</summary>
        public const string Empty = "empty0";

        /// <summary>每一張畫，照圖上的順序。檔名是 art-source/works/png 裡的。</summary>
        public static readonly string[] Pictures = new[] { ("farm", 3), ("camp", 3), ("wall", 3), ("smith", 3), ("market", 3), ("stable", 2), ("office", 3), ("barn", 2), ("grain", 2), ("iron", 2), ("salt", 2), ("well", 2), ("horse", 2), ("wood", 2) }
            .SelectMany(k => Enumerable.Range(1, k.Item2).Select(n => k.Item1 + n)).Append(Empty).ToArray();

        private static readonly string[] kinds = { "", "farm", "camp", "wall", "smith", "market", "stable", "office", "barn" };

        /// <summary>這座城的這一種建設、這一級用哪一張。巴蜀的鹽是從井裡打上來的。</summary>
        public static string Picture(Town t, int kind, int level)
        {
            if (kind != World.Site) return kinds[kind] + level;
            Yield y = World.SiteOf(t);
            return (y == Yield.Salt && RealmKit.Wells(t.Name) ? "well" : y.ToString().ToLowerInvariant()) + level;
        }

        /// <summary>用毛筆寫好的字：建設的名字、空地、面板的兩頁。</summary>
        public static readonly string[] Words = Works.All.Where(k => k.Kind != World.Site).Select(k => k.Name).Concat(Works.Sites.Values.Select(v => v.Name)).Concat(new[] { "空地", "建設", "招募" }).ToArray();

        /// <summary>一張畫的位置。line 是白描。</summary>
        public static ScrollSheet.Cell At(string picture, bool line)
        {
            int i = Array.IndexOf(Pictures, picture);
            if (i < 0) throw new ArgumentException($"沒有「{picture}」這張畫");
            if (line) i += Pictures.Length;
            return new ScrollSheet.Cell(i % Across * Wide, i / Across * High, Wide, High);
        }

        private const int Below = 5 * High + 4;

        /// <summary>青銅邊框，中間是空的。lit 是選到的：鎏金。</summary>
        public static ScrollSheet.Cell Edge(bool lit) => new ScrollSheet.Cell(4 + (lit ? Frame + 8 : 0), Below, Frame, Frame);
        /// <summary>黑漆的底板，四邊朱線。用的時候切成九塊，四個角不伸縮。</summary>
        public static readonly ScrollSheet.Cell Board = new ScrollSheet.Cell(4 + 2 * (Frame + 8), Below, 640, Frame);
        /// <summary>毛筆字，只有透明度，顏色由遊戲染。</summary>
        public static ScrollSheet.Cell Word(string text)
        {
            int i = Array.IndexOf(Words, text);
            if (i < 0) throw new ArgumentException($"沒有寫過「{text}」");
            return new ScrollSheet.Cell(1248 + i % Columns * (WordWide + 8), Below + i / Columns * (WordHigh + 8), WordWide, WordHigh);
        }
        public const int WordWide = 168, WordHigh = 56;
        /// <summary>一個字佔多寬；字從格子中間往兩邊排。</summary>
        public static int Pitch(string text) => text.Length > 2 ? 48 : 52;
        private const int Columns = 16;

        public static IEnumerable<ScrollSheet.Cell> Cells => Pictures.SelectMany(p => new[] { At(p, false), At(p, true) }).Concat(new[] { Edge(false), Edge(true), Board }).Concat(Words.Select(Word));

        /// <summary>解開後多少位元組：DXT5 一點剛好一個。</summary>
        public static int Bytes => Enumerable.Range(0, Levels).Sum(l => (SizeX >> l) * (SizeY >> l));

        private const int Head = 16;

        /// <summary>有哪些畫、寫了哪些字的指紋，存在檔案開頭。加了建設、改了名字卻沒重拼，測試就會發現。</summary>
        public static string Stamp()
        {
            ulong h = 14695981039346656037;
            foreach (byte b in Encoding.UTF8.GetBytes(string.Join("|", Pictures) + "#" + string.Join("|", Words))) h = (h ^ b) * 1099511628211;
            return h.ToString("x16");
        }

        public static string StampOf(byte[] file) => Encoding.ASCII.GetString(file, 0, Head);

        public static byte[] Pack(byte[] raw)
        {
            using var o = new MemoryStream();
            o.Write(Encoding.ASCII.GetBytes(Stamp()), 0, Head);
            using (var z = new DeflateStream(o, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
            return o.ToArray();
        }

        public static byte[] Open(byte[] file)
        {
            var o = new byte[Bytes];
            using var z = new DeflateStream(new MemoryStream(file, Head, file.Length - Head), CompressionMode.Decompress);
            for (int n = 0, k; n < o.Length && (k = z.Read(o, n, o.Length - n)) > 0; n += k) { }
            return o;
        }
    }
}
