using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Theater
{
    /// <summary>
    /// 野戰的將領。一張天下裡敵人可能從任何方向來，所以先看敵人在哪一邊，面向他們擺開：
    /// 步兵一線、弓弩在後、車騎在兩翼；敵人近了，或擺好了，就各自挑對手打。
    /// </summary>
    public sealed class Marshal
    {
        /// <summary>多近的敵人算這一仗的。</summary>
        public const double Sight = 420;
        private const double Strike = 115;

        private readonly Battle w;
        private readonly int side;
        private readonly Skill skill;
        private readonly Dictionary<Unit, double> next = new Dictionary<Unit, double>();
        private double formed = -99, seen = -99, px, pz;

        public Marshal(Battle battle, int side, Skill skill) { w = battle; this.side = side; this.skill = skill; }

        /// <summary>這一隊跟這一仗有關的敵人：在野外、看得到。</summary>
        private bool Foe(Unit v) => v.Side != side && v.Live && !v.Inside && (w.Fort == null || w.Place(v) == Ward.Out);

        /// <summary>指揮 host 一秒。附近沒有敵人就什麼都不做，傳回 false。</summary>
        public bool Step(List<Unit> host)
        {
            List<Unit> mine = host.Where(u => u.Live && !u.Inside && u.Via == null && !u.Up).ToList();
            if (mine.Count == 0) return false;
            double cx = mine.Average(u => u.Cx), cz = mine.Average(u => u.Cz);
            List<Unit> foes = w.Units.Where(v => Foe(v) && (M.Hyp(v.Cx - cx, v.Cz - cz) < Sight || mine.Any(u => u.Dist(v) < 120))).ToList();
            if (foes.Count == 0) return false;
            double fx = foes.Average(v => v.Cx), fz = foes.Average(v => v.Cz), gap = mine.Min(u => foes.Min(v => u.Dist(v)));
            if (w.T - seen > 30) { formed = -99; next.Clear(); }
            seen = w.T;
            if (formed < 0 || gap > Strike + 40 && M.Hyp(fx - px, fz - pz) > 130) Line(mine, cx, cz, fx, fz);
            bool set = gap < Strike || w.T - formed > 40;
            if (!set) return true;
            double line = mine.Where(u => !u.T.Cav && !u.T.Archer).Select(u => foes.Min(v => u.Dist(v))).DefaultIfEmpty(gap).Min();
            foreach (Unit u in mine)
            {
                next.TryGetValue(u, out double at);
                if (w.T < at) continue;
                next[u] = w.T + (skill == Skill.Easy ? 4 : skill == Skill.Normal ? 2.4 : 1.2) * (.8 + w.Roll() * .4);
                Think(u, foes, line, fx, fz);
            }
            return true;
        }

        /// <summary>面向敵人擺開。</summary>
        private void Line(List<Unit> mine, double cx, double cz, double fx, double fz)
        {
            formed = w.T; px = fx; pz = fz;
            double d = Math.Max(1, M.Hyp(fx - cx, fz - cz)), dx = (fx - cx) / d, dz = (fz - cz) / d, ex = -dz, ez = dx;
            // 靠太近就先往後站一點，才來得及擺
            double back = Math.Max(0, 110 - d) * .5, x = cx - dx * back, z = cz - dz * back;
            List<Unit> feet = mine.Where(u => !u.T.Cav || u.General != null).ToList(), rides = mine.Where(u => u.T.Cav && u.General == null).ToList();
            double wide = Math.Max(20, feet.Where(u => !u.T.Archer && u.General == null).Sum(u => u.Files * u.T.Gap + 4));
            List<LineSlot> plan = Orders.Line(feet, x - ex * wide / 2, z - ez * wide / 2, x + ex * wide / 2, z + ez * wide / 2);
            if (plan != null) foreach (LineSlot o in plan) if (w.Map.Deep(o.X, o.Z) < .3 && o.U.Busy < 3) w.OrderMove(o.U, o.X, o.Z, o.A, o.Files);
            M.StableSort(rides, u => (u.Cx - x) * ex + (u.Cz - z) * ez);
            for (int i = 0; i < rides.Count; i++)
            {
                int hand = i * 2 < rides.Count ? -1 : 1, k = hand < 0 ? i : rides.Count - 1 - i;
                double off = hand * (wide / 2 + 16 + k * 20);
                if (rides[i].Busy < 3) w.OrderMove(rides[i], x + ex * off - dx * 8, z + ez * off - dz * 8, M.Atan2(dz, dx));
            }
        }

        private void Think(Unit u, List<Unit> foes, double line, double fx, double fz)
        {
            if (u.Busy > 2 && !(u.T.Archer && u.Ammo > 0) || u.Break > 0) return;
            if (u.Engine != null && foes.Min(v => u.Dist(v)) > 45) return;      // 正推著攻城器械，敵人沒到跟前就別放下
            if (w.Habits(u)) return;
            if (u.T.Archer && u.Ammo > 0)
            {
                u.Evade = skill != Skill.Easy;
                Unit near = foes.OrderBy(v => u.Dist(v) * (v.T.Armor > .3 ? 1.2 : 1)).First();
                if (u.Foe != near || u.Goal != null && !u.Kiting) w.OrderAttack(u, near);
                return;
            }
            if (u.General != null)
            {
                // 主將跟在陣後，能力圈罩得到前線；只有敵人衝到面前才動手
                Unit close = foes.OrderBy(v => u.Dist(v)).First();
                if (u.Dist(close) < 32) { if (u.Foe != close) w.OrderAttack(u, close, true); return; }
                List<Unit> feet = w.Units.Where(o => o.Side == side && o.Live && o != u && !o.Inside && o.Dist(u) < 250).ToList();
                if (feet.Count == 0) return;
                double mx = feet.Average(o => o.Cx), mz = feet.Average(o => o.Cz), d = Math.Max(1, M.Hyp(fx - mx, fz - mz)), tx = mx - (fx - mx) / d * 28, tz = mz - (fz - mz) / d * 28;
                if (u.Foe != null || M.Hyp(tx - u.Cx, tz - u.Cz) > 18 && (u.Goal == null || M.Hyp(tx - u.Goal.Value.X, tz - u.Goal.Value.Z) > 18)) w.OrderMove(u, tx, tz, M.Atan2(fz - tz, fx - tx));
                return;
            }
            // 車騎等步兵快接上了再從側面進去
            if (u.T.Cav && skill != Skill.Easy && line > 45 && foes.Min(v => u.Dist(v)) > 60) return;
            Unit best = null;
            double most = -1e9;
            foreach (Unit v in foes)
            {
                double d = u.Dist(v);
                int gang = 0;
                foreach (Unit o in w.Units) if (o != u && o.Side == side && o.Foe == v && o.Live) gang++;
                bool held = v.Locked && v.Front != u;
                double s = Commander.Even(u, v) - d / (u.T.Cav ? 75 : 30) - gang * (u.T.Cav ? .3 : .55) + (held ? u.T.Cav ? 1.5 : .8 : 0) + (v == u.Foe ? .5 : 0);
                if (u.T.Cav && v.T.Archer) s += 1;
                if (u.T.Cav && v.T.Arm == Arm.Pole && !held) s -= 1.6;
                if (v.General != null) s -= .4;
                if (s > most) { most = s; best = v; }
            }
            if (best != null && best != u.Foe) w.OrderAttack(u, best, u.T.Cav && u.Dist(best) < 90);
        }
    }
}
