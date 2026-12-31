using System;
using System.Collections.Generic;

namespace Zhanguo.Art
{
    /// <summary>
    /// 竹簡攤開到一半時每樣東西在哪裡。單位是介面座標，x 從竹簡最右邊往左量。
    /// 還捲著的那一段是一個多邊形的筒，貼著攤平的部分滾，走多遠就轉多少。
    /// </summary>
    public static class Unroll
    {
        /// <summary>一支簡連同縫隙多寬、捲筒的半徑、繞一圈看得到幾支簡背、捲筒壓住攤平的部分多少。</summary>
        public const double Pitch = 64, Radius = 62, Tuck = 14;
        public const int Staves = 10;

        /// <summary>三道編繩離竹簡頂端多遠。</summary>
        public static readonly double[] Cords = { 75, 410, 720 };

        /// <summary>捲筒的一個面。左右從捲筒中心量，右邊是正的；From、To 是左右兩緣多亮。</summary>
        public struct Face { public double Left, Right, From, To; public int Stave; }

        /// <summary>筒面朝這個方向時多亮：0 是正對畫面，正的往右轉。光從左前方來。</summary>
        private static double Lit(double angle) => .15 + Math.Pow(Math.Max(0, Math.Cos(angle + .26)), 1.25);

        /// <summary>攤平的部分多長。share 是 0（全捲著）到 1（全攤開）。</summary>
        public static double Length(int slips, double share) => slips * Pitch * share;

        /// <summary>捲筒中心離最右邊多遠。</summary>
        public static double Middle(double length) => length + Radius - Math.Min(Tuck, length);

        /// <summary>從右邊數第 slip 支（0 起算）要不要畫。還沒攤平的時候整支都在捲筒底下。</summary>
        public static bool Shows(int slip, double length) => slip * Pitch < length;

        /// <summary>看得見的面，由左到右。</summary>
        public static List<Face> Faces(double length)
        {
            const double one = 2 * Math.PI / Staves;
            double turned = length / Radius;      // 往左滾，看得見的這一面跟著往左轉
            var o = new List<Face>();
            for (int k = (int)Math.Floor((turned - Math.PI) / one); ; k++)
            {
                double a = k * one - turned, b = a + one, middle = (a + b) / 2;
                if (middle >= Math.PI / 2) return o;
                if (middle <= -Math.PI / 2) continue;
                o.Add(new Face { Left = Radius * Math.Sin(a), Right = Radius * Math.Sin(b), Stave = (k % Staves + Staves) % Staves, From = Shade(a), To = Shade(b) });
                // 一半照整支簡的方向、一半照這個位置的方向：看得出一支一支，又是圓的
                double Shade(double at) => (Lit(middle) + Lit(Math.Max(-Math.PI / 2, Math.Min(Math.PI / 2, at)))) / 2;
            }
        }
    }

    /// <summary>竹簡攤開、捲起來、換一篇的進度。</summary>
    public sealed class Rolling
    {
        /// <summary>第一次攤開、換一篇以後再攤開、捲起來，各要幾秒。</summary>
        public const double First = 1.05, Again = .62, Back = .26;

        private double seconds;
        private bool up;

        /// <summary>quick：不是剛開遊戲，是從別的頁面回來，攤快一點。</summary>
        public Rolling(bool quick = false) { seconds = quick ? Again : First; }

        /// <summary>攤開多少：0 全捲著，1 全攤開。</summary>
        public double Share { get; private set; }
        /// <summary>起步和停下都放慢。</summary>
        public double Eased => Share * Share * (3 - 2 * Share);
        public bool Open => !up && Share >= 1;

        /// <summary>捲起來。</summary>
        public void Up() => up = true;

        /// <summary>往前一步。剛捲到底回傳 true，這時換字，接下來就會再攤開。</summary>
        public bool Step(double dt)
        {
            if (!up) { Share = Math.Min(1, Share + dt / seconds); return false; }
            Share = Math.Max(0, Share - dt / Back);
            if (Share > 0) return false;
            up = false;
            seconds = Again;
            return true;
        }
    }
}
