using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 主選單背後的短片：公元前 341 年黃昏，魏軍舉火把走進馬陵道。先從白樹底下看他們走近，再換到山上伏著的齊國弩兵背後。
    /// 伏兵發動之前就重頭來。中間被竹簡蓋住，所以鏡頭往右轉一點，主角才會落在左邊空著的地方。
    /// </summary>
    public static class Film
    {
        /// <summary>隊伍的前頭從哪裡開始走（南北位置）。</summary>
        public const double Head = -46;

        /// <summary>竹簡擺在正中間，左右各蓋住多寬（介面座標，畫面高 860）。</summary>
        public const double Covered = 330;

        /// <summary>鏡頭對準目標後再往右轉多少，讓目標落在竹簡左邊的空地。寬高比不影響，因為竹簡的寬度跟著畫面的高度走。</summary>
        public static readonly double Aside = Math.Atan((Covered + 210) / 430 * Math.Tan(21 * Math.PI / 180));

        private struct Take { public double From, To; public double[] A, B; }

        /// <summary>每個鏡頭：起訖秒數，頭尾的位置、距離、方位、俯角微調。</summary>
        private static readonly Take[] takes =
        {
            new Take { From = 0, To = 14, A = new[] { 10, 34, 27, .19, -.3 }, B = new[] { 10, 34, 23, .17, -.3 } },
            new Take { From = 14, To = 27, A = new[] { -22.5, 1, 21, -1.27, -.1 }, B = new[] { -22.5, 3.2, 21, -1.27, -.1 } },
        };

        public static int Takes => takes.Length;
        public static double Length => takes[takes.Length - 1].To;

        /// <summary>第 t 秒是哪一個鏡頭。</summary>
        public static int At(double t)
        {
            int i = 0;
            while (i < takes.Length - 1 && t >= takes[i].To) i++;
            return i;
        }

        /// <summary>把鏡頭擺到那一秒的位置。過了頭就停在最後。</summary>
        public static void Aim(int take, double t, CameraRig rig)
        {
            Take k = takes[take];
            double s = M.Clamp((t - k.From) / (k.To - k.From), 0, 1);
            rig.X = M.Mix(k.A[0], k.B[0], s); rig.Z = M.Mix(k.A[1], k.B[1], s); rig.D = M.Mix(k.A[2], k.B[2], s); rig.Yaw = M.Mix(k.A[3], k.B[3], s); rig.Tilt = M.Mix(k.A[4], k.B[4], s);
        }
    }
}
