using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 近戰的動作：每一下先蓄力、再踏步轉腰打出去，最後收回來。劍有劈、刺、橫砍，長兵有刺、啄、掃，每個人、每一下都不同；
    /// 擋的時候把盾頂出去或橫劍架開，挨打時身體被打歪。蓋在 Idle 算好的姿勢上面，手肘和膝蓋由著色器反算，腰怎麼轉在 ZgTwist。
    /// 出手的那一刻由規則決定（Man.Cd 數到 0、Man.Swing 變成 1），所以蓄力是看著 Cd 提早做的，打中的聲音和畫面才對得上。
    /// </summary>
    public sealed class Duel
    {
        /// <summary>蓄力、打出去、停一下、收回來各幾秒。</summary>
        public const double Wind = .42, Strike = .1, Stay = .1, Back = .42;

        /// <summary>一個姿勢：右手在哪裡、兵器朝哪裡、長兵的手往上滑多少、左手、左手轉多少、腰往左轉多少、蹲多低、左右腳往前多少、兵器繞自己的桿子轉多少。</summary>
        internal struct Key
        {
            public V3 Hand, Axis, Left;
            public double Slide, Turn, Twist, Bend, FootL, FootR, Roll;

            public Key(V3 hand, V3 axis, V3 left, double turn, double twist, double bend, double footL, double footR, double slide = 0, double roll = 0)
            { Hand = hand; Axis = axis.Normalized; Left = left; Turn = turn; Twist = twist; Bend = bend; FootL = footL; FootR = footR; Slide = slide; Roll = roll; }

            public static Key Mix(Key a, Key b, double t) => new Key(Lerp(a.Hand, b.Hand, t), Lerp(a.Axis, b.Axis, t), Lerp(a.Left, b.Left, t), Lerp(a.Turn, b.Turn, t), Lerp(a.Twist, b.Twist, t), Lerp(a.Bend, b.Bend, t), Lerp(a.FootL, b.FootL, t), Lerp(a.FootR, b.FootR, t), Lerp(a.Slide, b.Slide, t), Lerp(a.Roll, b.Roll, t));
        }

        /// <summary>一招：蓄力、打到底，中間經過哪裡（揮砍才有弧線，不是直直戳過去）。</summary>
        internal struct Move { public Key Up, Through, Hit; }

        private static V3 V(double x, double y, double z) => new V3(x, y, z);

        // 座標是模型的：x 向前、y 向上、z 向右，以腳下為準；腰往左轉是正的，手跟著腰轉，所以送出去之前先轉回來（Loose）
        private static readonly V3 Free = V(.16, .98, -.34), Flung = V(-.18, 1.0, -.46);      // 空著的左手：平常護在身前，出手時甩到後面
        private static readonly Key SwordReady = new Key(V(.34, 1.1, .2), V(.55, .8, -.2), Free, 1.0, -.22, .14, .16, -.16);
        private static readonly Move[] Swords =
        {
            new Move { Up = new Key(V(-.02, 1.66, .3), V(-.55, .8, .1), V(.3, 1.12, -.26), 1.2, -.5, .1, .14, -.2), Through = new Key(V(.42, 1.62, .18), V(.5, .86, -.05), V(.05, 1.0, -.4), 1, .1, .16, .2, -.1), Hit = new Key(V(.5, 1.02, .02), V(.93, -.34, -.12), Flung, .6, .42, .3, .26, -.22) },      // 劈
            new Move { Up = new Key(V(.0, 1.12, .36), V(.99, .1, -.12), V(.34, 1.1, -.24), 1.2, -.62, .2, .14, -.22), Through = new Key(V(.34, 1.2, .2), V(1, .04, -.06), V(.05, 1.0, -.4), 1, .1, .26, .24, -.22), Hit = new Key(V(.52, 1.24, .06), V(1, .02, -.06), Flung, .6, .5, .34, .32, -.26) },      // 刺
            new Move { Up = new Key(V(.1, 1.34, .46), V(-.2, .5, .84), V(.32, 1.08, -.26), 1.2, -.72, .12, .14, -.18), Through = new Key(V(.46, 1.28, .24), V(.9, .1, .42), V(.05, 1.0, -.4), 1, 0, .2, .2, -.18), Hit = new Key(V(.44, 1.14, -.06), V(.62, -.08, -.78), Flung, .6, .6, .28, .26, -.22) },      // 橫砍
            new Move { Up = new Key(V(.24, 1.2, -.1), V(-.1, .55, -.83), V(-.02, .95, -.42), .8, .45, .16, .14, -.18), Through = new Key(V(.46, 1.26, .1), V(.9, .2, -.4), V(-.1, 1.0, -.44), .7, 0, .22, .2, -.18), Hit = new Key(V(.42, 1.3, .36), V(.66, .2, .72), Flung, .6, -.34, .24, .24, -.22) },      // 反手
        };
        // 雙手長劍：左手在右手下面，所以左手的位置由兵器決定，這裡的 Left 用不到
        private static readonly Key GreatReady = new Key(V(.3, 1.12, .08), V(.5, .86, -.06), default, 1.3, -.18, .16, .18, -.18);
        private static readonly Move[] Greats =
        {
            new Move { Up = new Key(V(.06, 1.68, .14), V(-.62, .76, .1), default, 1.6, -.36, .08, .14, -.2), Through = new Key(V(.42, 1.58, .08), V(.55, .82, 0), default, 1.4, .05, .18, .2, -.12), Hit = new Key(V(.46, .98, .02), V(.92, -.38, -.05), default, 1.3, .24, .36, .28, -.26) },
            new Move { Up = new Key(V(.14, 1.3, .32), V(-.3, .42, .85), default, 1.4, -.7, .14, .16, -.2), Through = new Key(V(.42, 1.26, .12), V(.95, .08, .3), default, 1.4, 0, .22, .2, -.2), Hit = new Key(V(.36, 1.14, -.1), V(.5, -.1, -.86), default, 1.3, .6, .3, .26, -.24) },
            new Move { Up = new Key(V(.2, 1.14, .24), V(.97, .2, -.1), default, 1.4, -.5, .22, .14, -.22), Through = new Key(V(.34, 1.2, .14), V(1, .08, -.05), default, 1.4, .1, .28, .24, -.24), Hit = new Key(V(.5, 1.24, .05), V(1, .03, -.04), default, 1.4, .36, .34, .32, -.28) },
        };
        // 長兵：右手在後、左手在前，左手也由桿子決定
        private static readonly Key PoleReady = new Key(V(.1, 1.1, .25), V(.9, .42, -.12), default, 1.4, -.34, .18, .2, -.2, -.42);
        private static readonly Move[] Poles =
        {
            new Move { Up = new Key(V(-.08, 1.16, .28), V(1, .1, -.1), default, 1.4, -.55, .2, .16, -.24, -.42), Through = new Key(V(.14, 1.2, .24), V(1, .04, -.07), default, 1.4, 0, .28, .24, -.24, -.42), Hit = new Key(V(.34, 1.22, .18), V(1, 0, -.05), default, 1.4, .3, .34, .34, -.28, -.42) },      // 刺
            new Move { Up = new Key(V(.1, 1.36, .24), V(.28, .95, .05), default, 1.3, -.3, .1, .16, -.2, -.36), Through = new Key(V(.2, 1.36, .22), V(.8, .6, 0), default, 1.4, 0, .2, .2, -.2, -.36), Hit = new Key(V(.26, 1.12, .18), V(.99, -.13, -.06), default, 1.4, .24, .34, .28, -.26, -.36) },      // 啄：從上面鉤下來
            new Move { Up = new Key(V(.02, 1.14, .32), V(.8, .25, .55), default, 1.4, -.6, .18, .18, -.2, -.4), Through = new Key(V(.14, 1.16, .25), V(.98, .1, .16), default, 1.4, 0, .24, .22, -.22, -.4), Hit = new Key(V(.2, 1.12, .17), V(.88, .02, -.46), default, 1.4, .4, .28, .26, -.24, -.4) },      // 掃
        };
        // 武卒的戈在左手，弩揹在背後
        private const double Peck = -Math.PI / 2, Sweep = -Math.PI * .9;      // 戈的援平常朝左：啄的時候朝下，橫掃時朝著掃過去的那邊
        private static readonly Key GeReady = new Key(V(.34, 1.2, -.22), V(.5, .86, .08), default, 0, .2, .14, -.14, .18, 0, Peck);
        private static readonly Move[] Ges =
        {
            new Move { Up = new Key(V(.04, 1.6, -.28), V(-.42, .9, -.06), default, 0, .5, .1, -.2, .14, 0, Peck), Through = new Key(V(.42, 1.58, -.2), V(.55, .83, .03), default, 0, 0, .18, -.12, .2, 0, Peck), Hit = new Key(V(.46, 1.1, -.08), V(.96, -.26, .1), default, 0, -.42, .32, -.24, .28, 0, Peck) },
            new Move { Up = new Key(V(.1, 1.34, -.42), V(-.15, .56, -.8), default, 0, .66, .12, -.18, .14, 0, Sweep), Through = new Key(V(.44, 1.28, -.24), V(.92, .12, -.36), default, 0, 0, .2, -.18, .2, 0, Sweep), Hit = new Key(V(.42, 1.16, .04), V(.66, -.06, .74), default, 0, -.52, .28, -.22, .26, 0, Sweep) },
        };

        private readonly Man m;
        private double since = 9, last, fly;
        private int blow;

        /// <summary>腰往左轉多少（弧度）；這套動作蓋過著色器裡舊的手勢幾成。著色器 _Form 的 z、w。</summary>
        public double Twist { get; private set; }
        public double On { get; private set; }

        public Duel(Man m) { this.m = m; blow = (int)(m.Id * 7919L % 64); }

        /// <summary>每一幀：記住上一下是多久以前打的。</summary>
        public void Follow(double dt)
        {
            if (m.Swing > last + .3 && !m.Aim) { since = 0; blow++; }
            else since += dt;
            last = m.Swing;
            fly = m.Flinch > fly ? Math.Min(m.Flinch, fly + dt / .05) : Math.Max(m.Flinch, fly - dt / .4);
        }

        /// <summary>第 n 下用哪一招。不會連著兩下一樣。</summary>
        internal static int Choose(int id, int n, int count)
        {
            int Raw(int k) { unchecked { uint h = (uint)(id * 73856093) ^ (uint)(k * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (int)(h % (uint)count); } }
            int now = Raw(n), was = Raw(n - 1);
            return now == was ? (now + 1) % count : now;
        }

        /// <summary>ready 是戒備到幾成（Figure.Ready），drawn 是弩兵拔了劍，steady 是站定了多少。</summary>
        public void Pose(Idle d, Stance stance, double ready, bool drawn, double steady, double running)
        {
            Twist = On = 0;
            Idle.Arms arms = drawn ? Idle.Arms.Sword : Idle.Of(m.U);
            if (d.Bearer || arms == Idle.Arms.None || arms == Idle.Arms.Rider || arms == Idle.Arms.Bow) return;
            double on = Smooth(ready) * (1 - Smooth(stance.Set)) * (1 - running) * (1 - Smooth(d.Slack * 2));
            if (on <= 0) return;
            bool shield = !drawn && Idle.Shielded(m.U.Type);
            Move[] moves = arms == Idle.Arms.Great ? Greats : arms == Idle.Arms.Pole ? Poles : arms == Idle.Arms.Ge ? Ges : Swords;
            Key k = At(moves, arms == Idle.Arms.Great ? GreatReady : arms == Idle.Arms.Pole ? PoleReady : arms == Idle.Arms.Ge ? GeReady : SwordReady);

            // 擋：持盾的把盾頂出去，其他人橫過兵器架開；挨打：上身被打歪，手跟著甩
            double ward = Smooth(Math.Max(0, Math.Min(1, m.Guard * 1.25))), side = m.Id % 2 == 0 ? 1 : -1, hurt = Smooth(Math.Max(0, Math.Min(1, fly)));
            if (!shield && ward > 0)
            {
                double z = arms == Idle.Arms.Ge ? -1 : 1;
                Key cross = k;
                cross.Hand = arms == Idle.Arms.Pole ? V(.2, 1.26, .26) : V(.38, 1.42, .2 * z);
                cross.Axis = (arms == Idle.Arms.Pole ? V(.72, .68, -.3) : V(.3, .42, -.86 * z)).Normalized;
                cross.Twist = .12 * z; cross.Bend = .3;
                k = Key.Mix(k, cross, ward * .85);
            }
            if (shield) k.Twist *= .7;      // 盾不能跟著甩到背後
            k.Twist += side * .55 * hurt;
            k.Bend = Math.Max(k.Bend, .22 * hurt);
            k.Hand += V(-.1, -.05, 0) * hurt;

            Idle.Limb l = drawn ? Idle.Blade : Idle.Of(arms);
            bool held = d.RightHand.X != 0;
            V3 axis = Loose(k.Axis.Normalized, k.Twist);
            Turn q = Turn.Between(l.A, axis);
            if (k.Roll != 0) q = Turn.About(axis, k.Roll) * q;
            d.RightHand = Lerp(held ? d.RightHand : l.G, Loose(k.Hand, k.Twist), on);
            d.Weapon = Turn.Mix(d.Weapon, q, on);
            d.Seated = false;
            d.Swing = 0;
            if (arms == Idle.Arms.Pole) d.Clip = Lerp(held ? d.Clip : 0, k.Slide, on);
            else d.Clip = Idle.Whole;

            if (shield)
            {
                // 盾護在身前；打出去的時候往左讓開，擋下一擊時往前頂
                double open = Math.Max(0, Math.Min(1, (k.Twist + .2) * 1.4));
                V3 at = Lerp(V(.34, 1.02, -.1), V(.24, 1.0, -.3), open * (1 - ward));
                at = Lerp(at, V(.44, 1.16, -.06), ward);
                d.LeftHand = Lerp(d.LeftHand.X == 0 ? Stance.Strap.G : d.LeftHand, Loose(at, k.Twist), on);
                d.LeftTurn = Lerp(d.LeftTurn, .06 - .2 * ward + .3 * hurt, on);
            }
            else if (arms != Idle.Arms.Ge)
            {
                V3 left = arms == Idle.Arms.Great ? k.Hand - k.Axis.Normalized * .15 + V(0, 0, -.02) : arms == Idle.Arms.Pole ? k.Hand + k.Axis.Normalized * .46 : k.Left;
                d.LeftHand = Lerp(d.LeftHand.X == 0 ? Idle.Left.G : d.LeftHand, Loose(left, k.Twist), on);
                d.LeftTurn = Lerp(d.LeftTurn, k.Turn, on);
            }
            double s = on * steady;
            d.FootL = Lerp(d.FootL, k.FootL, s); d.FootR = Lerp(d.FootR, k.FootR, s);
            d.Lift *= 1 - s;
            stance.Bend = Math.Max(stance.Bend, k.Bend * on * (.45 + .55 * steady));
            Twist = k.Twist * on;
            On = on;
            d.Look -= Twist * .65;      // 臉還是對著敵人
        }

        /// <summary>腳下座標裡的一點，在腰往左轉了 a 的上身看來是哪裡。</summary>
        internal static V3 Loose(V3 p, double a) { double c = Math.Cos(a), s = Math.Sin(a); return new V3(p.X * c - p.Z * s, p.Y, p.X * s + p.Z * c); }

        /// <summary>反過來：上身的一點轉出去以後在哪裡，和著色器 ZgTwist 一樣。</summary>
        internal static V3 Turned(V3 p, double a) => Loose(p, -a);

        /// <summary>這一刻的姿勢。</summary>
        private Key At(Move[] moves, Key ready)
        {
            double h = m.Id * 15486719L % 97 / 96.0, g = m.Id * 104659L % 103 / 102.0;
            ready.Hand += V((h - .5) * .08, (g - .5) * .14, (h - .5) * .06);      // 每個人的架勢差一點
            ready.Axis = (ready.Axis + V((g - .5) * .3, 0, (h - .5) * .24)).Normalized;
            if (since < Strike + Stay + Back)
            {
                Move a = moves[Choose(m.Id, blow, moves.Length)];
                if (since < Strike)
                {
                    double t = since / Strike;
                    return t < .5 ? Key.Mix(a.Up, a.Through, t * 2) : Key.Mix(a.Through, a.Hit, t * 2 - 1);
                }
                return Key.Mix(a.Hit, ready, Smooth((since - Strike - Stay) / Back));
            }
            if (m.Foe == null || m.Cd > Wind) return ready;
            return Key.Mix(ready, moves[Choose(m.Id, blow + 1, moves.Length)].Up, Smooth(1 - m.Cd / Wind));
        }

        private static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
        private static V3 Lerp(V3 a, V3 b, double t) => a + (b - a) * t;
    }
}
