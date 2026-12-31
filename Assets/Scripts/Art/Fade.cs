using System;

namespace Zhanguo.Art
{
    /// <summary>
    /// 一個介面元件慢慢出現或消失到哪裡了。介面每 0.1 秒重算一次，每次都會再喊一聲「要看得見」，
    /// 所以同一個方向可以一直重複喊；畫的部分在 Hud。
    /// </summary>
    public sealed class Fade
    {
        private double seconds = 1;

        public Fade(bool shown) { On = shown; Now = shown ? 1 : 0; }

        /// <summary>0 完全看不見，1 完全看得見。</summary>
        public double Now { get; private set; }
        public bool On { get; private set; }
        /// <summary>到了，不用再動。</summary>
        public bool Done => Now == (On ? 1 : 0);
        /// <summary>畫面上用的透明度，頭尾放慢。</summary>
        public double Share => Now * Now * (3 - 2 * Now);

        /// <summary>從現在的樣子往那個方向走。已經到了就什麼都不會發生。</summary>
        public void Turn(bool on, double seconds)
        {
            On = on;
            this.seconds = seconds;
        }

        public void Step(double dt) => Now = On ? Math.Min(1, Now + dt / seconds) : Math.Max(0, Now - dt / seconds);
    }
}
