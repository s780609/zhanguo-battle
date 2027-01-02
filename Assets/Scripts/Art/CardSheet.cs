using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 部隊牌（漆木牌）的圖怎麼放：一國一張（Assets/Resources/Art/tally-國名.bytes），一欄一個兵種，一列一種破損的樣子。
    /// 原圖在 tools/cards/tally，破損的樣子由 tools/cards 畫上去，存的是壓過的 DXT5，解開就能直接給顯示卡。
    /// </summary>
    public static class CardSheet
    {
        public const int Wide = 192, High = 288, Across = 8, Down = 4, SizeX = Across * Wide, SizeY = Down * High;
        /// <summary>原尺寸加上三層縮小的。</summary>
        public const int Levels = 4;
        /// <summary>主將隊。</summary>
        public const string General = "lead";
        /// <summary>選到時背後那圈光：牌的外形糊開，比牌多出 GlowEdge，存一半大小、只有透明度。</summary>
        public const string Glow = "tally-glow";
        public const int GlowEdge = 32, GlowWide = (Wide + 2 * GlowEdge) / 2, GlowHigh = (High + 2 * GlowEdge) / 2;

        /// <summary>牌上方選項的小圓牌：關著的、開著的各一張，每點四個位元組，由上到下。</summary>
        public const string Coin = "tally-coin";
        public const int CoinSize = 96;

        public static string File(string state) => "tally-" + state;

        /// <summary>左上角的像素位置。crack 是 Tally 的四種樣子。</summary>
        public static (int X, int Y) Cell(string state, string type, int crack)
        {
            int column = type == General ? Across - 1 : Array.IndexOf(Army.Roster(state), type);
            return (Math.Max(0, column) * Wide, crack * High);
        }

        /// <summary>解開後多少位元組：DXT5 一點剛好一個。</summary>
        public static int Bytes => Enumerable.Range(0, Levels).Sum(l => (SizeX >> l) * (SizeY >> l));

        private const int Head = 16;

        public static byte[] Pack(byte[] raw, string stamp)
        {
            using var o = new MemoryStream();
            o.Write(Encoding.ASCII.GetBytes(stamp), 0, Head);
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

        /// <summary>存在檔案開頭的指紋。</summary>
        public static string StampOf(byte[] file) => Encoding.ASCII.GetString(file, 0, Head);

        /// <summary>一張牌的原圖，在 tools/cards 底下。name 是「國-兵種」。</summary>
        public static string Picture(string name) => $"tally/{name}-0.png";

        /// <summary>這一國八張原圖的指紋。圖換了、牌沒重算，測試就會發現。</summary>
        public static string Stamp(string state, Func<string, byte[]> picture)
        {
            ulong h = 14695981039346656037;
            foreach (string type in Army.Roster(state).Append(General))
                foreach (byte x in picture(state + "-" + type)) h = (h ^ x) * 1099511628211;
            return h.ToString("x16");
        }
    }
}
