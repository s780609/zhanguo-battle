using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Zhanguo.Art
{
    /// <summary>
    /// 每一頁選單共用的幾塊料：漆板、漆鈕、竹片。四邊和角落照原樣畫，中間拉長，所以一塊料什麼尺寸都能用。
    /// 圖畫成介面座標的兩倍大，由 tools/cards 產生（-- --trim），存在 Assets/Resources/Art/trim.bytes。
    /// </summary>
    public static class TrimSheet
    {
        public sealed class Piece
        {
            public readonly string Name;
            /// <summary>多寬多高；左右、上下各留多少不拉長。單位是圖上的像素。</summary>
            public readonly int W, H, Side, Cap;
            public Piece(string name, int w, int h, int side, int cap) { Name = name; W = w; H = h; Side = side; Cap = cap; }
            public int Bytes => W * H * 4;
        }

        /// <summary>整頁的漆板，四角有朱漆的雲紋。</summary>
        public static readonly Piece Board = new Piece("board", 400, 360, 180, 160);
        /// <summary>小塊的漆板：戰場上的資料欄、提示。</summary>
        public static readonly Piece Pane = new Piece("pane", 96, 96, 40, 40);
        /// <summary>主要的動作：朱漆鈕。一頁只有一顆。</summary>
        public static readonly Piece Main = new Piece("main", 128, 104, 44, 40);
        /// <summary>其他動作：黑漆鈕。</summary>
        public static readonly Piece Plain = new Piece("plain", 128, 104, 44, 40);
        /// <summary>白底的漆鈕，國色由遊戲染。</summary>
        public static readonly Piece Dye = new Piece("dye", 104, 104, 40, 40);
        /// <summary>選項：橫放的竹片，三種木紋輪著用。</summary>
        public static readonly Piece[] Slips = Enumerable.Range(0, 3).Select(i => new Piece("slip" + i, 200, 96, 80, 40)).ToArray();

        public static readonly Piece[] All = new[] { Board, Pane, Main, Plain, Dye }.Concat(Slips).ToArray();

        public const string File = "trim";

        public static byte[] Pack(byte[][] raw)
        {
            using var o = new MemoryStream();
            using (var z = new DeflateStream(o, CompressionLevel.Optimal, true)) foreach (byte[] r in raw) z.Write(r, 0, r.Length);
            return o.ToArray();
        }

        /// <summary>解開，順序和 All 一樣，每塊從左上角開始一行一行排。</summary>
        public static byte[][] Open(byte[] file)
        {
            using var z = new DeflateStream(new MemoryStream(file), CompressionMode.Decompress);
            return All.Select(p =>
            {
                var b = new byte[p.Bytes];
                for (int at = 0; at < b.Length;)
                {
                    int n = z.Read(b, at, b.Length - at);
                    if (n == 0) throw new EndOfStreamException("trim.bytes 不完整，重跑 tools/cards -- --trim");
                    at += n;
                }
                return b;
            }).ToArray();
        }
    }
}
