using System;

namespace Zhanguo.Art
{
    /// <summary>
    /// 切換畫面：開戰、重打時先暗下來，全暗了才換場，準備好再亮起來。這裡只管時間和進度，畫的部分在 Hud。
    /// </summary>
    public sealed class Curtain
    {
        private const double Close = .3, Open = .6, Least = .8;      // 暗下來、亮起來、最少停留幾秒

        private double at = 1, shown;
        private int going;      // 1 正在暗下來或已經全暗，-1 正在亮起來，0 沒有在切換

        public Curtain() { going = 1; }

        /// <summary>遮住多少：0 完全看得到遊戲，1 全暗。</summary>
        public double Cover => at * at * (3 - 2 * at);
        /// <summary>全暗了，這時換場玩家看不到。</summary>
        public bool Shut => going > 0 && at >= 1;
        public bool Busy => going != 0;
        public bool Lifting => going < 0;
        /// <summary>進度條，只會往前。</summary>
        public double Bar { get; private set; }
        /// <summary>停留夠久、進度也滿了，可以亮起來。</summary>
        public bool MayLift => Shut && shown >= Least && Bar >= 1;

        /// <summary>開始暗下來。已經在切換就不理會，回傳 false。</summary>
        public bool Drop()
        {
            if (going > 0) return false;
            going = 1;
            shown = Bar = 0;
            return true;
        }

        public void Lift() { if (going > 0) going = -1; }

        /// <summary>share 是準備好多少，0 到 1。</summary>
        public void Update(double dt, double share)
        {
            if (going > 0)
            {
                if (at >= 1) shown += dt;
                at = Math.Min(1, at + dt / Close);
                // 還沒好的時候也慢慢往前爬，但不會到滿；好了就很快補滿
                if (share >= 1) Bar = Math.Min(1, Bar + (1.02 - Bar) * (1 - Math.Exp(-dt * 9)));
                else Bar = Math.Min(.96, Bar + Math.Max(0, share - Bar) * (1 - Math.Exp(-dt * 4)) + (.96 - Bar) * (1 - Math.Exp(-dt * .03)));
            }
            else if (going < 0)
            {
                at = Math.Max(0, at - dt / Open);
                if (at <= 0) going = 0;
            }
        }
    }

    public enum Cue { Arrow, Hand, Sword, Join }

    /// <summary>滑鼠游標的樣子：點得到的東西是手指，能進攻的敵人是劍，能合軍的自己人是一方「合」印。</summary>
    public static class Pointing
    {
        /// <summary>button 是游標下有能按的按鈕；side 是游標下的部隊或旗屬於哪一方，沒有是 null；picked 是已經選了部隊；mate 是大地圖上指著可以合軍的自己人。</summary>
        public static Cue Of(bool button, int? side, bool picked, bool dragging, bool mate = false) =>
            dragging ? Cue.Arrow : mate && !button ? Cue.Join : button || side == 0 ? Cue.Hand : side == 1 && picked ? Cue.Sword : Cue.Arrow;
    }
}
