using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>旋轉（四元數）。</summary>
    public struct Turn
    {
        public double X, Y, Z, W;
        public Turn(double x, double y, double z, double w) { X = x; Y = y; Z = z; W = w; }
        public static readonly Turn None = new Turn(0, 0, 0, 1);

        public V3 Of(V3 v)
        {
            var q = new V3(X, Y, Z);
            return v + V3.Cross(q, V3.Cross(q, v) + v * W) * 2;
        }

        /// <summary>把 a 轉到 b 最短的那一種（都是單位長，不能剛好相反）。</summary>
        public static Turn Between(V3 a, V3 b)
        {
            V3 c = V3.Cross(a, b);
            return new Turn(c.X, c.Y, c.Z, 1 + V3.Dot(a, b)).Unit;
        }

        /// <summary>繞 axis 轉 a 弧度。</summary>
        public static Turn About(V3 axis, double a) => new Turn(axis.X * Math.Sin(a / 2), axis.Y * Math.Sin(a / 2), axis.Z * Math.Sin(a / 2), Math.Cos(a / 2));

        /// <summary>先轉 b 再轉 a。</summary>
        public static Turn operator *(Turn a, Turn b) => new Turn(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        private Turn Unit { get { double l = Math.Sqrt(X * X + Y * Y + Z * Z + W * W); return new Turn(X / l, Y / l, Z / l, W / l); } }

        public static Turn Mix(Turn a, Turn b, double t)
        {
            double k = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0 ? -t : t, s = 1 - t;      // 走近的那一邊
            return new Turn(a.X * s + b.X * k, a.Y * s + b.Y * k, a.Z * s + b.Z * k, a.W * s + b.W * k).Unit;
        }
    }

    /// <summary>
    /// 待命時每個人的樣子：劍有的舉著、有的垂下、有的扛在肩上、有的收進劍鞘；隔幾秒動動手腳、換重心、轉頭看看。
    /// 每個人照自己的編號排自己的時間表，同一時間各做各的。這裡決定手、腳、頭要去哪裡，手肘和膝蓋由著色器 ZgIdle 反算，關節的位置兩邊要一致。
    /// 座標是模型的：x 向前、y 向上、z 向右。
    /// </summary>
    public sealed class Idle
    {
        /// <summary>手上拿什麼：劍、雙手長劍、長兵、弩；Ge 是武卒，左手扶戟、右手提弩；Rider 只轉頭。</summary>
        public enum Arms { None, Sword, Great, Pole, Bow, Ge, Rider }
        public enum Hold { Carry, Low, Shoulder, Sheathed, Plant }
        private enum Off { Hang, Hilt, Hip, Helmet, Face }

        /// <summary>平常端著兵器的那隻手：肩、肘、腕、握點，和劍身（矛桿）的方向。Tip 是握點到劍尖多長。要和 tools/models 的姿勢、著色器的 ZG_ARM 一致。</summary>
        public struct Limb { public V3 S, E, W, G, A; public double Tip; }

        public static readonly Limb Blade = new Limb { S = new V3(0, 1.395, .185), E = new V3(.006, 1.104, .255), W = new V3(.258, 1.072, .308), G = new V3(.332, 1.037, .29), A = new V3(.423, .906, -.02).Normalized, Tip = .74 };
        public static readonly Limb Great = new Limb { S = new V3(0, 1.395, .185), E = new V3(.058, 1.107, .243), W = new V3(.315, 1.134, .216), G = new V3(.38, 1.11, .169), A = new V3(.381, .923, .05).Normalized, Tip = 1.0 };
        public static readonly Limb Pole = new Limb { S = new V3(0, 1.395, .185), E = new V3(.177, 1.167, .265), W = new V3(.364, 1.338, .322), G = new V3(.446, 1.338, .31), A = new V3(0, 1, 0), Tip = 2 };
        /// <summary>武卒的戟在左手，右手提著弩。</summary>
        public static readonly Limb Ge = new Limb { S = new V3(0, 1.395, -.185), E = new V3(-.035, 1.107, -.26), W = new V3(.192, 1.166, -.352), G = new V3(.276, 1.17, -.373), A = new V3(0, 1, 0), Tip = .82 };
        public static readonly Limb Left = new Limb { S = new V3(0, 1.395, -.185), E = new V3(-.006, 1.1, -.235), W = new V3(.025, .843, -.263), G = new V3(.016, .765, -.236), A = new V3(1, -.12, 0).Normalized };

        /// <summary>劍鞘口、往鞘裡的方向、鞘的寬邊朝哪裡；護手離握點多遠；收好以後劍身露出多少。</summary>
        public static readonly V3 Mouth = new V3(.131, .981, -.238), Down = new V3(-.8195, -.573, 0), Wide = new V3(-.573, .8195, 0);
        public const double Guard = .08, Shown = .02, Whole = 9;
        /// <summary>左手肘平常往外、往後撐；手抬到臉旁邊就往下垂，不然會架得和肩膀一樣高。握點從 Low 抬到 High 之間慢慢換過去。</summary>
        public static readonly V3 Out = new V3(-.45, -.25, -.8), Under = new V3(-.05, -1, -.7);
        public const double Low = 1.05, High = 1.45;
        /// <summary>手搆不到時，肩膀最多往前送多少。</summary>
        public const double Shrug = .06;

        /// <summary>收好的劍，握點在哪裡、和平常端著時差多少旋轉。</summary>
        public static readonly V3 Seat = Mouth - Down * (Guard + Shown);
        public static Turn SeatTurn(Limb l)
        {
            V3 w = (new V3(0, 0, 1) - l.A * l.A.Z).Normalized;
            Turn a = Turn.Between(l.A, Down);
            V3 now = a.Of(w), c = V3.Cross(now, Wide);      // 劍身對準之後，再繞劍身把護手轉到鞘的寬邊
            return Turn.About(Down, Math.Atan2(V3.Dot(c, Down), V3.Dot(now, Wide))) * a;
        }

        private readonly Arms arms;
        private readonly bool free;      // 左手空著
        private readonly int id;
        private readonly double h1, h2;
        private double wait, alarm;
        private bool begun;

        /// <summary>有多放鬆（兵器放下）、站得多定（腳、重心、左手）。0 是備戰或在走。</summary>
        public double Slack { get; private set; }
        public double Still { get; private set; }

        /// <summary>交給著色器的：左手和右手的握點（全 0 是不動），左手往前轉多少，右手兵器的旋轉，走路時右手多擺多少。</summary>
        public V3 LeftHand, RightHand;
        public double LeftTurn, Swing;
        public Turn Weapon = Turn.None;
        /// <summary>劍在鞘裡，手是空的。</summary>
        public bool Seated;
        /// <summary>劍身從護手算起還看得到多長；長兵的是手比平常握高多少；弩兵的是弩往上抬多少。</summary>
        public double Clip = Whole, Raise;
        /// <summary>重心往右多少（-1 到 1）、頭往左轉多少、低頭多少（弧度）。</summary>
        public double Weight, Look, Nod;
        /// <summary>兩隻腳往前踏多少；換腳時抬多高，正的是左腳、負的是右腳。</summary>
        public double FootL, FootR, Lift;

        /// <summary>扛旗的人兩手不能放，只轉頭。</summary>
        public bool Bearer;

        public Idle(Man m)
        {
            id = m.Id;
            arms = Of(m.U);
            free = arms == Arms.Pole || arms == Arms.Great || arms == Arms.Sword && !Shielded(m.U.Type);
            h1 = Hash(-1, 2); h2 = Hash(-1, 3);
        }

        public static bool Shielded(string type) => type == "dun" || type == "xijia" || type == "jiji";

        public static Arms Of(Unit u)
        {
            if (u.T.Big) return Arms.None;
            if (u.T.Cav || u.General != null) return Arms.Rider;
            switch (u.Type)
            {
                case "ji": return Arms.Pole;
                case "dao": case "dun": case "xijia": case "jiji": return Arms.Sword;
                case "ruishi": return Arms.Great;
                case "nu": case "jinnu": return Arms.Bow;
                default: return Arms.Ge;
            }
        }

        public static Limb Of(Arms a) => a == Arms.Great ? Great : a == Arms.Pole ? Pole : a == Arms.Ge ? Ge : Blade;

        /// <summary>附近沒有敵人、沒有在打也沒有挨箭的部隊才放鬆。</summary>
        public static bool Calm(Battle w, Unit u)
        {
            if (u.Rout || u.Touch > 0 || u.Break > 0 || u.Running || u.Form && !u.T.Archer && !u.T.Cav || w.T - u.Met < 6 || u.Foe != null && u.Dist(u.Foe) < Pace.Alert) return false;
            foreach (Unit v in w.Units) if (v.Side != u.Side && v.Live && !v.Hidden && u.Dist(v) < Near) return false;
            foreach (Man m in u.Men) if (m.Flinch > 0 || m.Down > 0) return false;
            return true;
        }

        /// <summary>敵隊多近就全體備戰（公尺）。</summary>
        public const double Near = 65;

        /// <summary>每一幀都要算的部分：慢慢放鬆，一有狀況馬上回到備戰。standing 是人站定了，busy 是手上有事（瞄準、出手、挨打）。</summary>
        public void Follow(double dt, bool calm, bool standing, bool busy)
        {
            if (!begun) { begun = true; if (calm && !busy) { Slack = 1; Still = standing ? 1 : 0; } }
            alarm = calm && !busy ? h2 * .25 : Math.Max(0, alarm - dt);      // 反應有快有慢
            if (calm && !busy)
            {
                wait = Math.Max(0, wait - dt);
                if (wait <= 0) Slack = Math.Min(1, Slack + dt / 1.7);
            }
            else if (alarm <= 0 || busy) { Slack = Math.Max(0, Slack - dt / (busy ? .35 : .75)); wait = .5 + 3.5 * h1; }
            Still = standing && calm && !busy ? Math.Min(1, Still + dt / 1.2) : Math.Max(0, Still - dt / .3);
        }

        /// <summary>忘掉一切，回到備戰的樣子（倒地的人）。</summary>
        public void Clear()
        {
            LeftHand = RightHand = default; Weapon = Turn.None; Seated = false; Clip = Whole;
            LeftTurn = Swing = Raise = Weight = Look = Nod = FootL = FootR = Lift = 0;
        }

        private double Hash(int k, int salt)
        {
            unchecked
            {
                uint h = (uint)(id * 73856093) ^ (uint)(k * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; h *= 0x85ebca6b; h ^= h >> 13;
                return h / 4294967296.0;
            }
        }

        private static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static V3 Lerp(V3 a, V3 b, double t) => a + (b - a) * t;

        /// <summary>自己的時間表：第幾格、進了這一格幾秒。每個人一格的長短和起點都不同。</summary>
        private void Slot(double now, double shortest, double longest, int salt, out int k, out double t, out double len)
        {
            len = Lerp(shortest, longest, Hash(-2, salt));
            double x = now / len + Hash(-3, salt) * 97;
            k = (int)Math.Floor(x);
            t = (x - k) * len;
        }

        /// <summary>第 k 格怎麼拿兵器。六成回到自己的習慣，其他的換一種。</summary>
        public Hold Holding(int k)
        {
            double r = Hash(k, 11) < .4 ? Hash(k, 12) : Hash(-4, 12);
            if (arms == Arms.Great) return r < .24 ? Hold.Carry : r < .56 ? Hold.Plant : r < .78 ? Hold.Shoulder : r < .88 ? Hold.Low : Hold.Sheathed;
            return r < .24 ? Hold.Carry : r < .54 ? Hold.Low : r < .68 ? Hold.Shoulder : Hold.Sheathed;
        }

        /// <summary>現在是哪一種拿法。</summary>
        public Hold Now(double now) { Slot(now, 14, 26, 1, out int k, out _, out _); return Holding(k); }

        /// <summary>算出這一刻的樣子。只有看得到的人才需要。</summary>
        public void Pose(double now)
        {
            Clear();
            if (arms == Arms.None || Slack <= 0 && Still <= 0) return;
            Body(now);
            if (Bearer || arms == Arms.Rider) return;
            if (arms == Arms.Bow) { Crossbow(now); return; }
            if (free) Spare(now);
            if (arms == Arms.Pole || arms == Arms.Ge) Lean(now); else Sword(now);
        }

        private void Body(double now)
        {
            Slot(now, 3.2, 7.5, 2, out int k, out double t, out _);
            double u = Smooth(t / .5);
            double Side(int n) => Hash(n, 21) < .5 ? (Hash(n, 22) - .5) * .3 : (Hash(n, 22) < .5 ? -1 : 1) * (.3 + .55 * Hash(n, 23));
            double keen = Slack * (arms == Arms.Rider ? 1 : .35 + .65 * Still);
            Look = Lerp(Side(k - 1), Side(k), u) * keen;
            Nod = Lerp(Hash(k - 1, 24), Hash(k, 24), u) * .24 * keen;
            if (Bearer || arms == Arms.Rider) { if (Bearer) Look *= .6; return; }
            Slot(now, 4.5, 10, 3, out k, out t, out _);
            double Lean(int n) => (Hash(n, 31) < .5 ? -1 : 1) * (.35 + .65 * Hash(n, 32));
            Weight = Lerp(Lean(k - 1), Lean(k), Smooth(t / 1.1)) * Still;
            // 雙數格換左腳、單數格換右腳；有四成的格子不動
            double Foot(int n, int salt) { for (int i = 0; i < 6 && Hash(n, 33) < .4; i++) n -= 2; return (Hash(n, salt) - .42) * .22; }
            int even = k & ~1, odd = (k & 1) == 0 ? k - 1 : k;
            bool leftMoves = even == k;
            double step = Smooth(t / .55), l0 = Foot(even - (leftMoves ? 2 : 0), 34), l1 = Foot(even, 34), r0 = Foot(odd - (leftMoves ? 0 : 2), 35), r1 = Foot(odd, 35);
            FootL = (leftMoves ? Lerp(l0, l1, step) : l1) * Still;
            FootR = (leftMoves ? r1 : Lerp(r0, r1, step)) * Still;
            double far = Math.Abs(leftMoves ? l1 - l0 : r1 - r0);
            Lift = (leftMoves ? 1 : -1) * Math.Sin(Math.Max(0, Math.Min(1, t / .55)) * Math.PI) * Math.Min(1, far / .05) * .05 * Still;
        }

        /// <summary>這一格和上一格之間：先從上一種樣子回到平常，再換成這一種。u 是做到幾成。</summary>
        private static Hold Change(Hold was, Hold next, double t, double back, double go, out double u)
        {
            if (was == next) { u = 1; return next; }
            if (t < back) { u = 1 - t / back; return was; }
            u = Math.Min(1, (t - back) / go);
            return next;
        }

        private static double Time(Hold h) => h == Hold.Sheathed ? 1.7 : h == Hold.Carry ? .5 : 1;

        private void Sword(double now)
        {
            Slot(now, 14, 26, 1, out int k, out double t, out _);
            Hold h = Change(Holding(k - 1), Holding(k), t, Time(Holding(k - 1)), Time(Holding(k)), out double u);
            Limb l = Of(arms);
            u = Math.Min(u, h == Hold.Plant ? Math.Min(Slack, Still) : Slack);
            double a = Hash(-5, 41), b = Hash(-5, 42), s = Smooth(u);
            if (u <= 0) return;
            Swing = h == Hold.Carry ? 0 : s;
            switch (h)
            {
                case Hold.Carry:
                    To(l, l.G + new V3((a - .5) * .06, (b - .5) * .09, (a - .5) * .05), Turn.About(new V3(0, 0, 1), (b - .5) * .34) * Turn.About(new V3(1, 0, 0), (a - .5) * .2), s, 0);
                    break;
                case Hold.Low:      // 垂下來，劍尖朝前下方
                {
                    double down = Lerp(.95, 1.28, a);
                    To(l, new V3(.12 + .06 * b, l.Tip * Math.Sin(down) > .8 ? .98 : .85, .27), Turn.Between(l.A, new V3(Math.Cos(down), -Math.Sin(down), .1 + .12 * b).Normalized), s, .5);
                    break;
                }
                case Hold.Shoulder:      // 劍身往後靠在右肩上
                    To(l, new V3(.23, 1.12 + .05 * b, .27), Turn.Between(l.A, new V3(-.42 - .2 * a, .83, .08).Normalized), s, 0);
                    break;
                case Hold.Plant:      // 劍尖拄地，兩手疊在劍首上
                    To(l, new V3(.3, l.Tip + .03, .03), Turn.Between(l.A, new V3(.06 + .06 * a, -1, 0).Normalized), s, .4);
                    LeftHand = Lerp(LeftHand.X == 0 ? Left.G : LeftHand, new V3(.27, l.Tip + .15, -.01), s);      // 左手不管正在做什麼，都過來搭上
                    LeftTurn = Lerp(LeftTurn, 1.45, s);
                    break;
                default: Sheathe(l, u, a); break;
            }
        }

        /// <summary>握點移到 g、兵器轉成 q。side 是中途往右繞開多少，劍才不會掃過前面的人。</summary>
        private void To(Limb l, V3 g, Turn q, double s, double side)
        {
            RightHand = Lerp(l.G, g, s) + new V3(-.05, .04, .06) * (side * Math.Sin(s * Math.PI));
            Weapon = Turn.About(new V3(0, 1, 0), -side * Math.Sin(s * Math.PI)) * Turn.Mix(Turn.None, q, s);
        }

        /// <summary>收劍：劍尖對準鞘口、滑進去，手再離開。倒過來就是拔劍。</summary>
        private void Sheathe(Limb l, double u, double a)
        {
            const double aim = .42, home = .72, reach = .2;
            Turn seat = SeatTurn(l);
            V3 At(double shown) => Mouth - Down * (Guard + shown);
            if (u < aim)
            {
                double s = Smooth(u / aim), arc = Math.Sin(s * Math.PI);
                RightHand = Lerp(l.G, At(reach), s) + new V3(0, .07, .03) * arc;
                Weapon = Turn.Mix(Turn.None, seat, s);
                Clip = Lerp(l.Tip, reach, Smooth((u / aim - .55) / .45));      // 劍尖這時候已經進鞘
                if (u / aim < .55) Clip = Whole;
            }
            else if (u < home)
            {
                Clip = Lerp(reach, Shown, Smooth((u - aim) / (home - aim)));
                RightHand = At(Clip);
                Weapon = seat;
            }
            else
            {
                double s = Smooth((u - home) / (1 - home));
                Seated = true;
                Clip = Shown;
                bool belt = a < .3;      // 有的人手垂著，有的搭在腰帶上
                RightHand = Lerp(Seat, belt ? new V3(.17, 1.0, .16) : new V3(.02 + .05 * a, .775, .245), s) + new V3(.1, .02, .06) * Math.Sin(s * Math.PI);
                Weapon = Turn.Mix(seat, Turn.Between(l.A, (belt ? new V3(.35, .5, -.8) : new V3(1, -.12, .1)).Normalized), s);
            }
        }

        /// <summary>戟柄末端一直頂在地上，只是斜一點、手握高一點或低一點。</summary>
        private void Lean(double now)
        {
            Slot(now, 9, 18, 4, out int k, out double t, out _);
            double s = Smooth(t / 1.2), e = Smooth(Math.Min(Still, Slack));
            if (e <= 0) return;
            double Mix(int salt) => Lerp(Hash(k - 1, salt), Hash(k, salt), s);
            V3 a = new V3((Mix(51) - .62) * .2 * e, 1, (Mix(52) - .4) * .16 * e).Normalized;
            if (arms == Arms.Ge) a = new V3(a.X * .8, 1, a.Z - .05 * e).Normalized;      // 在左邊，往外斜
            Limb l = Of(arms);
            Weapon = Turn.Between(l.A, a);
            double along = arms == Arms.Ge ? 0 : (Mix(53) - .6) * .22 * e;
            RightHand = new V3(l.G.X, 0, l.G.Z) + a * (l.G.Y + along);
            if (arms == Arms.Pole) Clip = along;
        }

        private void Crossbow(double now)
        {
            Slot(now, 10, 20, 5, out int k, out double t, out _);
            double At(int n) { double r = Hash(n, 61), v = Hash(n, 62) - .5; return r < .4 ? v * .2 : r < .7 ? -.22 + v * .15 : 1.12 + v * .25; }
            Raise = Lerp(At(k - 1), At(k), Smooth(t / 1.1)) * Smooth(Slack);
        }

        private Off Doing(int k)
        {
            double r = Hash(k, 71);
            return r < .3 ? Off.Hang : r < .62 ? Off.Hilt : r < .8 ? Off.Hip : r < .91 ? Off.Helmet : Off.Face;
        }

        /// <summary>空著的左手：垂著、按著劍、叉腰，偶爾扶一下冑、抹一把臉。</summary>
        private void Spare(double now)
        {
            Slot(now, 5.5, 12, 6, out int k, out double t, out double len);
            Off o = Doing(k);
            if (o == Off.Hang) return;
            double u = t / .8;
            if (o == Off.Helmet || o == Off.Face) u = Math.Min(u, (2.6 - t) / .8);
            else { if (Doing(k - 1) == o) u = 1; if (Doing(k + 1) != o) u = Math.Min(u, (len - t) / .8); }
            double s = Smooth(Math.Min(u, 1)) * Smooth(Math.Min(Still, Slack)), b = Hash(k, 72), rub = Math.Sin(t * 7) * .02;
            if (s <= 0) return;
            V3 to; double turn;
            switch (o)
            {
                case Off.Hilt: to = new V3(.19, 1.045, -.25); turn = .75; break;
                case Off.Hip: to = new V3(.05 + .04 * b, 1.0, -.235); turn = 1.0; break;
                case Off.Helmet: to = new V3(.135, 1.64 + rub * .5, -.115); turn = 3.3; break;
                default: to = new V3(.165, 1.565 + rub, -.045); turn = 2.9; break;
            }
            LeftHand = Lerp(Left.G, to, s) + new V3(to.Y > 1.4 ? .3 : .05, 0, -.05) * Math.Sin(s * Math.PI);      // 往臉上抬的手從身體前面繞
            LeftTurn = turn * s;
        }

        /// <summary>手腕現在在哪裡（測試用，著色器由它反算手肘）。</summary>
        public V3 Wrist(bool left)
        {
            Limb l = left ? Left : Of(arms);
            Turn q = left ? Turn.About(new V3(0, 0, 1), LeftTurn) : Weapon;
            return (left ? LeftHand : RightHand) + q.Of(l.W - l.G);
        }

        /// <summary>左手肘現在在哪裡（測試用，算法和著色器的 ZgReach 一樣）。</summary>
        public V3 Elbow()
        {
            V3 w = Wrist(true), d = w - Left.S, upper = Left.E - Left.S, line = (Left.W - Left.S).Normalized;
            double a0 = upper.Length, b0 = (Left.W - Left.E).Length, far = d.Length, l = Math.Max(.08, Math.Min(a0 + b0 - .0005, far)), a = (a0 * a0 - b0 * b0 + l * l) / (2 * l);
            d = d * (1 / Math.Max(far, .001));
            V3 rest = upper * (1 / a0);
            rest = (rest - line * V3.Dot(rest, line)).Normalized;
            V3 way = Lerp(Out, Under, Smooth((LeftHand.Y - Low) / (High - Low))), pole = Lerp(rest, way.Normalized, Smooth(((w - Left.W).Length - .02) / .28)).Normalized;
            return Left.S + d * (Math.Max(0, Math.Min(Shrug, far - l)) + a) + (pole - d * V3.Dot(pole, d)).Normalized * Math.Sqrt(Math.Max(0, a0 * a0 - a * a));
        }
    }

    /// <summary>每隊每四分之一秒看一次能不能放鬆。</summary>
    public sealed class Lookout
    {
        private readonly Battle w;
        private readonly Dictionary<Unit, bool> calm = new Dictionary<Unit, bool>();
        private double next = -1;

        public Lookout(Battle w) { this.w = w; }

        public void Update()
        {
            if (w.T < next && calm.Count > 0) return;
            next = w.T + .25;
            foreach (Unit u in w.Units) calm[u] = Idle.Calm(w, u);
        }

        public bool Calm(Unit u) => calm.TryGetValue(u, out bool c) && c;
    }
}
