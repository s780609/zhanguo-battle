using System;

namespace Zhanguo.Core
{
    /// <summary>「避敵」：弓弩隊開著時，敵人靠近就自己退開。玩家的移動命令和固守優先。</summary>
    public sealed partial class Battle
    {
        /// <summary>每半秒看一次要不要退。</summary>
        private void Shy(Unit u)
        {
            if (!u.Evade || u.Up || u.Via != null || !Sprung || u.March || u.Stand || u.Ammo <= 0 && u.Foe != null || u.Goal != null && !u.Kiting) return;      // 沒箭了還奉命進攻，就是要他們上去打
            if (u.T.Cav) { Kite(u); return; }
            if (u.Kiting && u.Goal != null && M.Hyp(u.Goal.Value.X - u.X, u.Goal.Value.Z - u.Z) > 5) return;      // 先退完這一段
            Unit f = Menace(u);
            if (f == null || !(f.T.Cav ? Hide(u, f, out double x, out double z) : Slip(u, f, Pace.ShyStep, out x, out z))) return;
            OrderMove(u, x, z, null, 0, false, true);
            u.Kiting = true;
        }

        /// <summary>最近的威脅。被我們的人頂住的、站在遠處放箭的不算。</summary>
        private Unit Menace(Unit u)
        {
            Unit best = null;
            double low = 1e9;
            foreach (Unit v in Units)
            {
                if (v.Side == u.Side || !v.Live || v.Hidden || !Beside(u, v)) continue;
                double d = u.Dist(v), near = v.T.Cav ? Pace.ShyCav : v.T.Archer || v.Locked && v.Front != u ? Pace.ShyTied : Pace.ShyFoot;
                if (d < near && d < low) { low = d; best = v; }
            }
            return best;
        }

        /// <summary>步兵追來：往離所有敵人都遠的方向退 step 公尺，盡量直直往後；不出界、不下深水，也不把自己逼到邊上。</summary>
        private bool Slip(Unit u, Unit f, double step, out double x, out double z)
        {
            double away = M.Atan2(u.Cz - f.Cz, u.Cx - f.Cx), best = -1e9;
            x = z = 0;
            for (int k = 0; k < 11; k++)
            {
                double turn = (k + 1) / 2 * .35 * (k % 2 == 0 ? 1 : -1), tx = u.Cx + M.Cos(away + turn) * step, tz = u.Cz + M.Sin(away + turn) * step;
                double edge = Sc.Bounds.Outside(tx, tz);
                if (edge > -8 || Map.Deep(tx, tz) > .3 || Fort != null && Fort.At(tx, tz) != Place(u)) continue;
                double s = -Math.Abs(turn) * 12 - Math.Max(0, 50 + edge) * .6;
                foreach (Unit v in Units)
                {
                    if (v == u || !v.Live || v.Hidden) continue;
                    double d = M.Hyp(v.Cx - tx, v.Cz - tz);
                    if (v.Side != u.Side) s -= Math.Max(0, 60 - d); else if (d < 12) s -= 12 - d;
                }
                if (s > best) { best = s; x = tx; z = tz; }
            }
            return best > -1e9;
        }

        /// <summary>騎兵和戰車跑不過：旁邊有近戰的友軍、又來得及，就躲到他們後面；不然就站著射，總比背對著跑好。</summary>
        private bool Hide(Unit u, Unit f, out double x, out double z)
        {
            Unit wall = null;
            double low = Pace.ShyWall;
            x = z = 0;
            foreach (Unit v in Units)
            {
                if (v == u || v.Side != u.Side || !v.Live || v.Hidden || v.T.Archer || v.T.Cav || !Beside(u, v)) continue;
                double d = u.Dist(v) - (v.T.Arm == Arm.Pole ? 15 : 0);      // 長兵器擋得住馬，遠一點也值得
                if (d < low) { low = d; wall = v; }
            }
            if (wall == null) return false;
            double k = Math.Max(1, wall.Dist(f)), back = 14;
            x = wall.Cx + (wall.Cx - f.Cx) / k * back; z = wall.Cz + (wall.Cz - f.Cz) / k * back;
            double far = M.Hyp(x - u.Cx, z - u.Cz);
            return far > 8 && far / u.T.Speed < (u.Dist(f) - 6) / f.T.Speed && Sc.Bounds.Outside(x, z) < -4;
        }
    }
}
