using System;
using System.Linq;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>部隊卡的圖（Assets/Resources/Art/cards.bytes）裡，每一塊放在哪裡。圖由 tools/cards 產生。</summary>
    public static class CardSheet
    {
        public const int Size = 2048, Wide = 192, High = 288;
        /// <summary>主將隊的肖像。</summary>
        public const string General = "lead";

        /// <summary>左上角的像素位置：一國一列，七個兵種加主將。</summary>
        public static (int X, int Y) Portrait(string state, string type)
        {
            int row = Array.IndexOf(States.Order, state), column = type == General ? 7 : Array.IndexOf(Army.Roster(state), type);
            return column < 0 ? (0, row * High) : (column * Wide, row * High);
        }

        public static readonly (int X, int Y) Silk = (8 * Wide, 0), Frame = (8 * Wide, High), Chosen = (9 * Wide, High);

        /// <summary>畫肖像用的模型檔的指紋，存在圖裡。模型換了、圖沒重算，測試就會發現。</summary>
        public static string Stamp(Func<string, byte[]> read)
        {
            ulong h = 14695981039346656037;
            foreach (string state in States.Order)
                foreach (string type in Army.Roster(state).Append(General))
                {
                    byte[] b = ModelFile.Find(type == General ? "qi" : type, state, type == General, read);
                    if (b != null) foreach (byte x in b) h = (h ^ x) * 1099511628211;
                }
            return h.ToString("x16");
        }
    }
}
