using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 部隊牌（兵符）破到什麼程度：士氣掉到動搖就裂開，快潰逃時缺角、裂得更開，潰逃就斷成兩截，士氣回來又補好。
    /// </summary>
    public static class Tally
    {
        public const int Whole = 0, Cracked = 1, Ruined = 2, Snapped = 3;
        /// <summary>士氣低於 Ruin 是快要潰逃；要比界線多回升 Heal 才補得回來，士氣在界線上下跳時牌才不會一直換。</summary>
        public const double Ruin = 27, Heal = 6;

        /// <summary>現在是 now 的樣子，士氣變成 morale 之後該是什麼樣子。</summary>
        public static int Next(int now, double morale, bool rout)
        {
            if (rout) return Snapped;
            if (morale < Ruin + (now >= Ruined ? Heal : 0)) return Ruined;
            return morale < Pace.Waver + (now >= Cracked ? Heal : 0) ? Cracked : Whole;
        }
    }

    /// <summary>牌上的狀態詞。平常的詞至少留一秒，急的（動搖、潰逃這些）馬上換。</summary>
    public sealed class Word
    {
        public string Now { get; private set; } = "";

        private double since = -1e9;

        public string Say(string word, bool urgent, double time)
        {
            if (word == Now || !urgent && time - since < 1) return Now;
            since = time;
            return Now = word;
        }
    }
}
