using System;

namespace Zhanguo.Core
{
    /// <summary>腳下的地勢和對手比：差不多高、居高臨下、仰攻。</summary>
    public enum Footing { Level, High, Low }

    /// <summary>
    /// 地形加成。弓弩看兩隊的高低差：居高射得遠、扎得深，仰射反過來。近戰看坡度：站在上坡的打得準、推得動。
    /// 車騎往下衝更猛，往上衝使不上力；上坡跑得慢、累得快。牆上的人不算，攻城另有女牆和城高的規則（Storm）。
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>比對手高 lift 公尺時射得多遠。</summary>
        public static double Reach(UnitType t, double lift) => t.Range * (1 + M.Clamp(lift * (lift > 0 ? Pace.HighFar : Pace.LowFar), -Pace.LowFarMost, Pace.HighFarMost));

        /// <summary>u 現在射得到多遠的 v。</summary>
        public double Reach(Unit u, Unit v) => Reach(u.T, Lift(u, v));

        /// <summary>u 腳下的地比 v 高多少。有一方在牆上就不算。</summary>
        public double Lift(Unit u, Unit v) => u.Up || v.Up ? 0 : Map.Height(u.Cx, u.Cz) - Map.Height(v.Cx, v.Cz);

        /// <summary>給玩家看的地勢：高低差大到用得上才算。</summary>
        public Footing Footing(Unit u, Unit v)
        {
            double h = Lift(u, v);
            return h > Pace.Notable ? Core.Footing.High : h < -Pace.Notable ? Core.Footing.Low : Core.Footing.Level;
        }

        /// <summary>地勢的好處或壞處，寫在部隊牌上。差不多高就沒有話說。</summary>
        public string Terrain(Unit u, Unit v)
        {
            Footing f = Footing(u, v);
            if (f == Core.Footing.Level) return null;
            bool high = f == Core.Footing.High;
            string what = u.T.Range > 0 && u.Ammo > 0 ? $"射程{(high ? "加" : "減")} {Math.Abs(Math.Round((Reach(u, v) / u.T.Range - 1) * 100))}%"
                : u.T.Cav ? high ? "往下衝更猛" : "往上衝使不上力" : high ? "打得準、推得動" : "難打中、推不動";
            return $"地勢：{(high ? "居高" : "仰攻")} {Math.Abs(Math.Round(Lift(u, v)))} 公尺，{what}。";
        }

        /// <summary>弓弩手在 (x, z) 附近找個高一點的地方站。好處要抵得過多走的路。</summary>
        internal static (double X, double Z) Perch(Map map, double x, double z, double wide = 24, double deep = 8)
        {
            double bx = x, bz = z, best = map.Height(x, z);
            for (int i = -3; i <= 3; i++)
                for (int j = -1; j <= 1; j++)
                {
                    double px = x + i * wide / 3, pz = z + j * deep, s = map.Height(px, pz) - M.Hyp(px - x, pz - z) * .07 - map.Wood(px, pz) * 4;
                    if (s > best + .3) { best = s; bx = px; bz = pz; }
                }
            return (bx, bz);
        }

        /// <summary>箭從 h0 高的地方射到 h 高的地方，力道乘上多少。</summary>
        private static double Plunge(double h0, double h) => 1 + M.Clamp((h0 - h) * Pace.HighBolt, -Pace.HighBoltMost, Pace.HighBoltMost);

        /// <summary>從 (x, z) 往 a 的方向走，每公尺升多少。</summary>
        private double Climb(double x, double z, double a)
        {
            double c = M.Cos(a) * 5, s = M.Sin(a) * 5;
            return (Map.Height(x + c, z + s) - Map.Height(x - c, z - s)) / 10;
        }

        /// <summary>順著坡往下推比較有力：u 推 v 的份量乘上多少。</summary>
        private double Lean(Unit u, Unit v) => 1 + M.Clamp(Lift(u, v) / Math.Max(8, u.Dist(v)) * Pace.LeanK, -Pace.LeanMost, Pace.LeanMost);

        /// <summary>車騎的衝撞在坡上乘上多少：下坡大於 1，上坡小於 1。</summary>
        private static double Plummet(Unit u) => 1 - M.Clamp(u.Grade * Pace.Plummet, -Pace.PlummetMost, Pace.PlummetMost);

        /// <summary>坡對行軍速度的影響，和每個人自己走時（MoveMan）一樣。</summary>
        private static double Slope(double grade) => M.Clamp(1 - grade * .75, .4, 1.15);
    }
}
