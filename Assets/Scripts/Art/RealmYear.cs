using System;

namespace Zhanguo.Art
{
    /// <summary>四季各佔多少，加起來是 1。換季時慢慢變過去，地上的顏色才不會一下子跳掉。</summary>
    public sealed class RealmYear
    {
        /// <summary>換一季要幾秒。</summary>
        private const double Slow = 3;
        /// <summary>春、夏、秋、冬。</summary>
        public double[] Share { get; } = { 1, 0, 0, 0 };

        /// <summary>直接換到這一季，season 是 0 春到 3 冬。</summary>
        public void Set(int season) { for (int i = 0; i < 4; i++) Share[i] = i == season ? 1 : 0; }

        /// <summary>往這一季變 dt 秒。</summary>
        public void Turn(int season, double dt)
        {
            double left = 1 - Share[season], rest = 0;
            if (left <= 0) return;
            for (int i = 0; i < 4; i++) if (i != season) rest += Share[i] *= Math.Max(0, left - dt / Slow) / left;
            Share[season] = 1 - rest;
        }
    }
}
