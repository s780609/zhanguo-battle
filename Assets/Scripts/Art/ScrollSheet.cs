using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Zhanguo.Art
{
    /// <summary>
    /// 主選單的竹簡：每支簡寫什麼、圖怎麼放。全部在一張圖（Assets/Resources/Art/scroll.bytes），由 tools/cards 產生，存的是壓過的 DXT5。
    /// 圖都畫成介面座標的兩倍大，螢幕放大時才清楚；圖上的位置從左上角量，單位是像素。
    /// </summary>
    public static class ScrollSheet
    {
        /* ---- 字 ---- */

        /// <summary>怎麼寫：選項、次要的選項、文章。</summary>
        public enum Hand { Choice, Minor, Prose }

        /// <summary>一支簡上的字。選項：Upper 是大字，Lower、Next 是底下的小字，先右後左。文章：上下兩截各一句。</summary>
        public sealed class Strip
        {
            public readonly string Id, Upper, Lower, Next;
            public readonly Hand Hand;
            /// <summary>用哪一支空白的簡：挑竹節不會從字中間穿過去的。</summary>
            public readonly int Front;
            public Strip(string id, Hand hand, int front, string upper, string lower = "", string next = "") { Id = id; Hand = hand; Front = front; Upper = upper; Lower = lower; Next = next; }
        }

        public static readonly Strip[] Strips =
        {
            new Strip("realm", Hand.Choice, 2, "大戰略", "選一國建城養兵", "一統天下"),
            new Strip("theater", Hand.Choice, 3, "一張天下", "建城行軍打仗", "都在同一塊地上"),
            new Strip("free", Hand.Choice, 1, "自由會戰", "自己編兩軍", "任選戰場開打"),
            new Strip("maling", Hand.Choice, 0, "馬陵之戰", "公元前三四一年", "孫臏伏擊龐涓"),
            new Strip("keys", Hand.Minor, 4, "操作說明", "滑鼠與按鍵"),
            new Strip("settings", Hand.Minor, 6, "設定", "聲音與畫面"),
            new Strip("quit", Hand.Minor, 5, "離開遊戲"),
            new Strip("resume", Hand.Choice, 2, "繼續作戰", "回到戰場"),
            new Strip("again", Hand.Minor, 1, "重新開始", "重打這一場"),
            new Strip("leave", Hand.Minor, 0, "離開戰場", "回主選單"),
            new Strip("retreat", Hand.Minor, 0, "撤退", "鳴金收兵"),
            new Strip("abandon", Hand.Minor, 0, "棄城", "突圍而走"),
            new Strip("map", Hand.Choice, 2, "繼續", "回到大地圖"),
            new Strip("save", Hand.Minor, 1, "保存", "記下這一季"),
            new Strip("load", Hand.Minor, 3, "讀取", "回到從前"),
            new Strip("home", Hand.Minor, 0, "回主選單", "沒存的會不見"),
            new Strip("story-1", Hand.Prose, 3, "公元前三四一年", "魏將龐涓率精兵"),
            new Strip("story-2", Hand.Prose, 7, "日夜追擊齊軍", "黃昏時走進馬陵道"),
            new Strip("story-3", Hand.Prose, 1, "孫臏設伏兩側", "全軍聽候君令"),
            new Strip("story-4", Hand.Prose, 0, "待魏軍深入谷中", "再下令放箭"),
            new Strip("ambush", Hand.Choice, 5, "開始埋伏", "指揮齊軍"),
            new Strip("back", Hand.Minor, 2, "返回"),
        };

        /// <summary>直書的一行：中心離簡的中線多遠（右邊是正的）、從哪裡開始、字多大、一個字佔多高。介面座標。</summary>
        public struct Column { public string Text; public double X, Top, Size, Pitch; }

        public static IEnumerable<Column> Columns(Strip s)
        {
            Column At(string text, double x, double top, double size, double pitch) => new Column { Text = text, X = x, Top = top, Size = size, Pitch = pitch };
            switch (s.Hand)
            {
                case Hand.Prose: yield return At(s.Upper, 0, 92, 31, 37); yield return At(s.Lower, 0, 428, 31, 34.5); yield break;
            }
            yield return s.Hand == Hand.Choice ? At(s.Upper, 0, 98, 47, 54) : At(s.Upper, 0, 98, 34, 42);
            if (s.Lower != "") yield return At(s.Lower, s.Next != "" ? 11 : 0, 446, 19, 23);
            if (s.Next != "") yield return At(s.Next, -12, 469, 19, 23);      // 第二句低一個字
        }

        /// <summary>白樹上的字，和主選單的字一起畫。</summary>
        public static readonly Column Epitaph = new Column { Text = "龐涓死于此樹之下", Top = 9, Size = 86, Pitch = 95 };

        /* ---- 圖 ---- */

        public struct Cell
        {
            public int X, Y, W, H;
            public Cell(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        }

        public const string File = "scroll";
        /// <summary>原尺寸加上三層縮小的。</summary>
        public const int SizeX = 5376, SizeY = 1632, Levels = 4;
        /// <summary>圖是介面座標的幾倍大。</summary>
        public const double Scale = 2;
        /// <summary>一支簡在畫面上多寬多高。</summary>
        public const double SlipWide = 60, SlipHigh = 780;
        /// <summary>空白的簡、簡背各有幾種。</summary>
        public const int Fronts = 8, Backs = 3;
        /// <summary>柔邊的影子：四周這麼寬是漸層，中間是實的。</summary>
        public const int Soft = 48;
        /// <summary>編繩連著這麼多格，每格一支簡寬，左右各多畫一段才接得起來。</summary>
        public const int Knots = 10;

        private static Cell Slip(int column) => new Cell(column * 128 + 4, 4, 120, 1560);
        public static Cell Front(int i) => Slip(i % Fronts);
        public static Cell Back(int i) => Slip(Fronts + i % Backs);
        /// <summary>寫在簡上的墨，只有透明度，顏色由遊戲染。</summary>
        public static Cell Ink(string id) => Slip(Fronts + Backs + Array.FindIndex(Strips, s => s.Id == id));
        public static readonly Cell Cord = new Cell(16, 1572, Knots * 128, 52), Board = new Cell(4484, 4, 312, 1624);
        /// <summary>木楬連著上面的繩子：0 音效、1 音樂。</summary>
        public static Cell Tag(int which, bool on) => new Cell(4804 + (on ? 140 : 0), 4 + which * 356, 132, 348);
        public static readonly Cell Seal = new Cell(5084, 4, 108, 108), Shade = new Cell(5084, 120, 128, 128);
        /// <summary>白樹上的字和木頭的裂紋，和 Ink 一樣只有透明度。</summary>
        public static readonly Cell Tree = new Cell(4236, 4, 232, 1560);

        public static IEnumerable<Cell> Cells => Enumerable.Range(0, Fronts).Select(Front).Concat(Enumerable.Range(0, Backs).Select(Back)).Concat(Strips.Select(s => Ink(s.Id)))
            .Concat(new[] { Cord, Board, Tag(0, false), Tag(0, true), Tag(1, false), Tag(1, true), Seal, Shade, Tree });

        /// <summary>解開後多少位元組：DXT5 一點剛好一個。</summary>
        public static int Bytes => Enumerable.Range(0, Levels).Sum(l => (SizeX >> l) * (SizeY >> l));

        private const int Head = 16;

        /// <summary>字和排法的指紋，存在檔案開頭。改了字、沒重畫圖，測試就會發現。</summary>
        public static string Stamp()
        {
            ulong h = 14695981039346656037;
            void Add(string id, Column c) { foreach (byte b in Encoding.UTF8.GetBytes(FormattableString.Invariant($"{id}|{c.Text}|{c.X:F1}|{c.Top:F1}|{c.Size:F1}|{c.Pitch:F1};"))) h = (h ^ b) * 1099511628211; }
            foreach (Strip s in Strips) foreach (Column c in Columns(s)) Add(s.Id, c);
            Add("tree", Epitaph);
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
