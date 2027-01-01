using System;

namespace Zhanguo.Core
{
    /// <summary>
    /// 特色選項（Abilities）的規則：盾牆和奮擊是換一組數值，架戟看擺好了沒有，輪衝是衝進去、拉開、再衝。
    /// 每一種都有代價：盾牆走得慢、殺傷低，架戟不能動，輪衝很累，奮擊不設防、會力竭。
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>打開或收起這一隊的特色。habit 是部隊長自己開的，沒事了他會自己收。</summary>
        internal void Form(Unit u, bool on, bool habit = false)
        {
            if (on == u.Form) { if (on && !habit) u.Habit = false; return; }
            u.Form = on; u.Habit = on && habit; u.Prey = null;
            if (!on || u.T.Knack == Knack.Brace) u.Poise = 0;
            UnitType t = u.General != null ? Core.Units.Guard : Core.Units.Types[u.Type];
            double gap = u.T.Gap;
            u.T = !on ? t : t.Knack == Knack.Wall ? Core.Units.Walled[u.Type] : t.Knack == Knack.Fury ? Core.Units.Raging[u.Type] : t;
            if (u.T.Gap == gap) return;
            // 靠攏時多站幾路、少站幾排，正面一樣寬，旁邊才不會露出空隙；散開時照原來的路數
            if (on) u.Loose = u.Files;
            u.Files = !on && u.Packed == u.Files ? u.Loose : (int)Math.Round(u.Files * gap / u.T.Gap);
            if (on) u.Packed = u.Files;
            AssignSlots(u);
        }

        /// <summary>要走開或去進攻：架著的戟收起來，輪衝也不回頭了。</summary>
        private void Unset(Unit u)
        {
            u.Prey = null;
            if (u.Form && u.T.Knack == Knack.Brace) { Form(u, false); u.Stand = false; }
        }

        /// <summary>陣腳穩不穩，用在推擠。</summary>
        private static double Root(Unit u) => u.Form && u.T.Knack == Knack.Wall ? 1.3 : u.Stand || u.Form && u.T.Knack == Knack.Brace ? 1.15 : 1;

        /// <summary>這個人的戟已經架好，正對著來的人。</summary>
        private static bool Pointed(Man o, int dir) => dir == 0 && o.Down <= 0 && o.U.Form && o.U.Poise >= 1 && !o.U.Rout && o.U.T.Knack == Knack.Brace;

        /// <summary>撞在架好的戟上：馬越重、戟扎得越深。一次衝鋒只算一下。</summary>
        private void Spear(Man m, Man o)
        {
            if (T - m.Speared < 4) return;
            m.Speared = T; o.Swing = 1;
            Aimed(m, o.X, o.Z);
            m.U.Stress += 22.0 * (m.U.T.Big ? 3 : 1) / m.U.N0;
            Hurt(m, Pace.Impale * (m.U.T.Big ? Pace.ImpaleBig : 1) * o.U.T.Dmg * Luck() * (1 - m.U.T.Armor), 0, false);
            if (m.Hp <= 0) Merit[o.U.Side]++;
            Events.Add(new BattleEvent { Kind = EventKind.Crash, X = m.X, Z = m.Z, H = m.H, U = m.U, By = o.U });
        }

        /// <summary>每一步：擺好了幾成、這一次接戰多久了、奮擊的力氣用完沒有、輪衝該不該拉開。</summary>
        private void Keep(Unit u, int busy)
        {
            u.Poise = u.Form ? Math.Min(1, u.Poise + Dt / (u.T.Knack == Knack.Brace ? Pace.Couch : 1.5)) : 0;
            if (u.Touch > 0 || busy > 2) { if (u.Since < 0) u.Since = T; u.Fought = T; } else if (T - u.Fought > 1) u.Since = -1;
            if (!u.Form) return;
            if (u.T.Knack == Knack.Fury && u.Tired >= Pace.RageMost) Form(u, false);
            if (u.T.Knack == Knack.Wheel) Wheel(u);
        }

        /// <summary>輪衝：撞進去砍幾秒就拉開，離得夠遠再回頭衝同一隊。對手垮了就停下來等命令。</summary>
        private void Wheel(Unit u)
        {
            if (u.Prey != null)
            {
                Unit v = u.Prey;
                if (!v.Live) OrderHold(u);
                else if (u.Goal == null) OrderAttack(u, v, true);
                return;
            }
            Unit f = u.Foe;
            if (f == null || !f.Live || u.Since < 0 || T - u.Since < Pace.Hack || u.Burst || u.Break > 0 || u.Tired > Pace.WheelTired) return;
            if (!Slip(u, f, Pace.Wheel, out double x, out double z)) return;
            bool own = u.Own;
            OrderMove(u, x, z, M.Atan2(f.Cz - z, f.Cx - x), 0, false, true);
            u.Prey = f; u.Own = own;
        }

        /* ---- 部隊長和敵將自己會做的 ---- */

        /// <summary>正衝著這一隊來的騎兵或戰車，沒有就是 null。</summary>
        private Unit Rider(Unit u)
        {
            Unit best = null;
            double low = Pace.Hoofs;
            foreach (Unit v in Units)
            {
                if (v.Side == u.Side || !v.Live || v.Hidden || !v.T.Cav || v.T.Archer) continue;
                double d = u.Dist(v);
                if (d < low && (v.Front == u || v.Running && !(v.Locked && v.Front != u) && Off(M.Atan2(u.Cz - v.Cz, u.Cx - v.Cx), v.A) < .5)) { low = d; best = v; }
            }
            return best;
        }

        /// <summary>
        /// 閒著的隊伍自己會做的：有馬衝過來就轉過去架戟，站著挨箭或被圍住就結盾牆，沒事了就收起來。
        /// 傳回真表示正架著戟等馬，先別叫他們做別的。玩家自己開的不會動。
        /// </summary>
        internal bool Habits(Unit u)
        {
            bool still = u.Goal == null && u.Foe == null;
            if (u.T.Knack == Knack.Brace)
            {
                Unit v = u.Busy > 2 && u.Front != null && !u.Front.T.Cav ? null : Rider(u);      // 正和步兵打，騰不出手
                if (v != null)
                {
                    u.Alarm = T;
                    if (!u.Form)
                    {
                        if (!still) OrderHold(u);
                        Face(u, M.Atan2(v.Cz - u.Cz, v.Cx - u.Cx));
                        Form(u, true, true);
                    }
                }
                else if (u.Form && u.Habit && (T - u.Alarm > Pace.Ease || u.Busy > 2)) Form(u, false);
                return u.Form;
            }
            if (u.T.Knack != Knack.Wall) return false;
            bool ring = u.Busy > 2 && u.Sides > 0;
            if (!u.Form && (ring || still && u.Busy < 3 && T - u.Pelted < 2)) Form(u, true, true);
            else if (u.Form && u.Habit && !ring && (T - u.Pelted > Pace.Ease || u.Busy > 2)) Form(u, false);
            return false;
        }
    }
}
