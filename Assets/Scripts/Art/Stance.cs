using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 結陣的姿勢（特色選項打開時）。盾牆：前排蹲在盾後，後排把盾舉過頭，一片接一片像屋頂。架戟：前排把戟放平，越後面的排舉得越高。
    /// 從前排往後傳，每個人快慢差一點。和 Idle 一樣只決定手要去哪裡，手肘和膝蓋由著色器 ZgIdle 反算，關節的位置兩邊要一致。
    /// </summary>
    public sealed class Stance
    {
        private enum Kind { None, Wall, Pole, Ge }

        /// <summary>持盾的左手。盾整面跟著握點轉；上臂在模型裡是身體的一部分，載入時由 ModelFile 分出來（Part.Sleeve）。</summary>
        public static readonly Idle.Limb Strap = new Idle.Limb { S = new V3(0, 1.395, -.185), E = new V3(.029, 1.106, -.26), W = new V3(.199, .914, -.304), G = new V3(.24, .85, -.29), A = new V3(0, 1, 0) };
        /// <summary>盾在握點上面、下面各多長。</summary>
        public const double Above = .58, Below = .5;
        /// <summary>舉盾的手肘朝外，不要擋到臉。</summary>
        public static readonly V3 Flare = new V3(.3, -.5, -.8);

        // 架戟時每一排：戟桿離垂直多少、右手在哪裡、比平常握低多少、左手在右手前面多遠
        private static readonly double[] Tilt = { 1.38, 1.24, 1.0, .74, .5 }, Slide = { -.5, -.5, -.36, -.2, 0 }, Apart = { .42, .4, .36, -.34, -.36 };
        private static readonly V3[] Grip = { new V3(-.02, .92, .25), new V3(0, 1.14, .26), new V3(.05, 1.16, .26), new V3(.26, 1.28, .27), new V3(.32, 1.32, .29) };
        private static readonly double[] Level = { 1, .78, .58, .4, .12 };      // 武卒單手持戈，用備戰的姿勢放平多少

        private readonly Man m;
        private readonly Kind kind;
        private readonly double h1, h2, h3;
        private double wait, near, low;

        /// <summary>擺好了幾成。</summary>
        public double Set { get; private set; }
        /// <summary>交給著色器 _Form 的：蹲多低，結陣的姿勢做到幾成（蓋過備戰時手的動作）。</summary>
        public double Bend, Hold;
        /// <summary>還沒接戰就先把兵器舉起來：架戟的武卒，和奮擊的步兵。0 到 1，和 Figure.Ready 一樣。</summary>
        public double Raised { get; private set; }

        public Stance(Man m)
        {
            this.m = m;
            Knack k = m.U.T.Knack;
            kind = k == Knack.Wall ? Kind.Wall : k != Knack.Brace ? Kind.None : Idle.Of(m.U) == Idle.Arms.Ge ? Kind.Ge : Kind.Pole;
            h1 = m.Id * 7907L % 101 / 100.0; h2 = m.Id * 104659L % 103 / 102.0; h3 = m.Id * 15486719L % 97 / 96.0;
        }

        private int Rank => Math.Min(m.Row, Tilt.Length - 1);

        /// <summary>每一幀都要算的部分。standing 是人站定了。</summary>
        public void Follow(double dt, bool standing)
        {
            Unit u = m.U;
            bool on = u.Form && !u.Rout && m.Dead <= 0 && m.Down <= .45;
            Raised = !on ? 0 : u.T.Knack == Knack.Fury ? 1 : kind == Kind.Ge && Set > 0 ? Level[Rank] : 0;
            if (kind == Kind.None) return;
            wait = on ? wait + dt : 0;
            if (!on) Set = Math.Max(0, Set - dt / (m.Dead > 0 || u.Rout ? .3 : .7));
            else if (wait >= Rank * .1 + .3 * h1) Set = Math.Min(1, Set + dt / (kind == Kind.Wall ? .8 : 1.1));
            double f = m.Row == 0 || m.Foe != null ? 1 : 0;      // 敵人到了跟前，後排也把盾放下來擋
            near = Set <= 0 ? f : near < f ? Math.Min(f, near + dt / .5) : Math.Max(f, near - dt / .9);
            low = standing ? Math.Min(1, low + dt / .5) : Math.Max(0, low - dt / .3);
        }

        /// <summary>蓋在 Idle 算好的姿勢上面。只有看得到的人才需要。</summary>
        public void Pose(Idle d, double now)
        {
            Bend = Hold = 0;
            double s = Smooth(Set);
            if (s <= 0 || d.Bearer) return;
            double sway = Math.Sin(now * (1.1 + .6 * h2) + h3 * 6.283);      // 撐著的手會微微晃動
            if (kind == Kind.Wall) Shields(d, s, sway); else Points(d, s, sway);
        }

        /// <summary>爬雲梯：持盾的把盾頂在頭上，空手的左手一格一格抓上去，兵器斜背在右肩。beat 每半圈換一次手。</summary>
        public void Climb(Idle d, double s, double beat)
        {
            if (d.Bearer) return;
            Hold = Math.Max(Hold, s);
            double up = Math.Sin(beat);
            bool shield = Idle.Shielded(m.U.Type);
            V3 left = d.LeftHand.X == 0 ? shield ? Strap.G : Idle.Left.G : d.LeftHand;
            d.LeftHand = Lerp(left, shield ? new V3(.16, 1.86, -.2) : new V3(.42, 1.42 + .2 * up, -.2), s);
            d.LeftTurn = Lerp(d.LeftTurn, shield ? 1.25 : 1.5, s);
            Idle.Limb l = Idle.Of(Idle.Of(m.U));
            V3 at = d.RightHand.X == 0 ? l.G : d.RightHand;
            d.RightHand = Lerp(at, new V3(.3, 1.3 - .12 * up, .28), s);
            d.Weapon = Turn.Mix(d.Weapon, Turn.Between(l.A, new V3(-.62, .78, .12).Normalized), s);
        }

        private void Shields(Idle d, double s, double sway)
        {
            double f = Smooth(near), arc = Math.Sin(s * Math.PI) * (1 - f);
            // 舉過頭的盾偏左，兩面盾的接縫剛好在頭頂，冑上的羽纓才不會穿過盾
            V3 over = new V3(.25 + .04 * (h1 - .5), 1.84 + .05 * (h2 - .5) + .01 * sway, -.33), before = new V3(.305 + .03 * low, .86 - .06 * low + .04 * (h1 - .5) + .006 * sway, .03);
            d.LeftHand = Lerp(Strap.G, Lerp(over, before, f), s) + new V3(.1, 0, 0) * arc;
            d.LeftTurn = Lerp((m.Row == 1 ? 1.1 : 1.28) + .14 * (h3 - .5) + .02 * sway, .1 + .08 * (h2 - .5), f) * s;
            Hold = s;
            Bend = Lerp(.22, .34, f) * s * Lerp(.3, 1, low);
            Step(d, .22 * Lerp(.6, 1, f), s);
            // 盾在頭上時劍垂在身側，才不會戳到前面的人和上面的盾；盾在身前時劍豎在右肩旁，從盾的後上方露出來，不會穿過盾面
            Idle.Limb l = Idle.Blade;
            double a = 1.12 + .14 * h1, b = .3 + .16 * (h1 - .5);
            V3 at = d.RightHand.X == 0 ? l.G : d.RightHand, axis = Lerp(new V3(Math.Cos(a), -Math.Sin(a), .1), new V3(Math.Sin(b), Math.Cos(b), .1 + .1 * (h2 - .5)), f).Normalized;
            d.RightHand = Lerp(at, Lerp(new V3(.13, .92, .28), new V3(.06 + .03 * (h3 - .5), 1.1 + .04 * (h2 - .5) + .005 * sway, .33), f), s);
            d.Weapon = Turn.Mix(d.Weapon, Turn.Between(l.A, axis), s);
        }

        private void Points(Idle d, double s, double sway)
        {
            int r = Rank;
            Bend = (r == 0 ? .34 : r < 3 ? .22 : .1) * s * Lerp(.3, 1, low);
            Step(d, r == 0 ? .27 : r < 3 ? .2 : .12, s);
            if (kind == Kind.Ge) return;      // 武卒單手，照備戰的姿勢放平
            Hold = s;
            Idle.Limb l = Idle.Pole;
            double a = Tilt[r] + .09 * (h1 - .5) + .012 * sway, was = d.RightHand.X == 0 ? 0 : d.Clip;
            V3 axis = new V3(Math.Sin(a), Math.Cos(a), -.1 * Math.Sin(a)).Normalized, grip = Grip[r] + new V3(0, .05 * (h2 - .5) + .004 * sway, 0), arc = new V3(.06, .04, .05) * Math.Sin(s * Math.PI);
            d.RightHand = Lerp(d.RightHand.X == 0 ? l.G : d.RightHand, grip, s) + arc;
            d.Weapon = Turn.Mix(d.Weapon, Turn.Between(l.A, axis), s);
            d.Clip = Lerp(was, Slide[r], s);
            // 左手跟著戟桿走，過一半才握上去
            double g = Smooth((Set - .35) / .65);
            V3 on = d.RightHand + d.Weapon.Of(l.A) * Apart[r];
            d.LeftHand = Lerp(d.LeftHand.X == 0 ? Idle.Left.G : d.LeftHand, on, g) + new V3(.05, 0, -.06) * Math.Sin(g * Math.PI);
            d.LeftTurn = Lerp(d.LeftTurn, r < 3 ? 1.45 : 1.1, g);
        }

        /// <summary>左腳往前、右腳往後站穩。</summary>
        private void Step(Idle d, double far, double s)
        {
            double k = s * low;
            d.FootL = Lerp(d.FootL, far + .05 * (h1 - .5), k);
            d.FootR = Lerp(d.FootR, -far + .05 * (h2 - .5), k);
            d.Lift *= 1 - k;
        }

        /// <summary>蹲下、前傾之後肩膀往哪裡移，和著色器的 ZgStoop 一樣。</summary>
        public static V3 Moved(double bend)
        {
            const double a = .88, b = 1.12;
            if (bend <= 0) return default;
            double k = 1.2 * bend / (b - a), f = k * (b - a), c = Math.Cos(f), n = Math.Sin(f);
            return new V3((1 - c) / k + (1.395 - b) * n - .14 * bend, a + n / k + (1.395 - b) * c - .22 * bend - 1.395, 0);
        }

        private static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static V3 Lerp(V3 a, V3 b, double t) => a + (b - a) * t;
    }
}
