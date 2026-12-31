namespace Zhanguo.Core.Campaign
{
    /// <summary>存得下狀態的亂數。System.Random 的狀態存不了，讀檔後結果會不一樣。</summary>
    public sealed class Dice
    {
        public ulong State;
        public Dice(ulong seed) { State = seed; }

        /// <summary>0 到 1，不含 1。</summary>
        public double Next()
        {
            ulong z = State += 0x9E3779B97F4A7C15UL;
            z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ z >> 27) * 0x94D049BB133111EBUL;
            return ((z ^ z >> 31) >> 11) / (double)(1UL << 53);
        }
    }
}
