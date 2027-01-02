using System;
using System.Collections.Generic;

namespace Zhanguo.Core
{
    public enum Arm { None, Pole, Blade, Bow }

    /// <summary>每個兵種自己的特色選項：弓弩避敵、大盾結盾牆、長兵器架戟、車騎輪衝、輕步兵奮擊。見 Abilities 和 Battle.Knacks。</summary>
    public enum Knack { Evade, Wall, Brace, Wheel, Fury }

    /// <summary>兵種數值。Arm 是兵器類別；騎兵和戰車看 Cav。</summary>
    public sealed class UnitType
    {
        public string Name;
        public Arm Arm;
        public double Hp, Atk, Def, Armor, Dmg, Reach, Speed, Body;
        /// <summary>
        /// 站位左右、前後的距離（中心到中心）：身體大小加上空隙，步兵空 0.5 公尺、騎兵 1、戰車 2。
        /// 身體的寬和長：步兵 0.6 × 0.5、馬 0.65 × 2.2、戰車連馬 3.1 × 4.2。
        /// </summary>
        public double Gap, Deep;
        /// <summary>正面擋箭的機率。</summary>
        public double Block;
        /// <summary>士氣壓力的倍率，越低越穩。</summary>
        public double Steady = 1;
        /// <summary>佔優勢時很穩，落下風容易潰散。</summary>
        public bool Fickle;
        public double Range, Bolt, Sharp = 1;
        public int Ammo;
        /// <summary>弩只是副武器（武卒）：進攻前先射一輪，近身就換長兵，其他規則都當步兵算。</summary>
        public bool SideArm => Range > 0 && Arm == Arm.Pole;
        /// <summary>靠弓弩打仗的隊伍。</summary>
        public bool Archer => Range > 0 && !SideArm;
        public bool Cav, Kite, Big;
        /// <summary>衝鋒的傷害倍率，只有車騎有。</summary>
        public double Charge = 2;
        /// <summary>一次能打倒幾個人。</summary>
        public int Sweep;
        /// <summary>出手的間隔是平常的幾倍；跑不跑得起來。特色打開時才會變。</summary>
        public double Swing = 1;
        public bool Plods;
        /// <summary>除了長兵器還帶著劍（武卒「冠冑帶劍」），近身時不會施展不開。</summary>
        public bool Girt;

        public Knack Knack => Archer ? Knack.Evade : Cav ? Knack.Wheel : Arm == Arm.Pole ? Knack.Brace : Block >= .3 ? Knack.Wall : Knack.Fury;

        public UnitType Copy() => (UnitType)MemberwiseClone();
    }

    /// <summary>節奏與規則的旋鈕，想調整手感改這裡。</summary>
    public static class Pace
    {
        public const double Dt = 1.0 / 30;
        public const double Melee = .62, Swing = 2.3, Bolt = .5, Reload = 8.5, Calm = .09;
        // 步伐：每秒公尺數是兵種的 Speed 乘上這些。Speed 是全力奔跑的速度。
        public const double Walk = .5, WalkCav = .37, Run = .9, BackStep = .5;
        // 衝撞：騎兵和戰車撞倒一個人用掉多少衝勁（擋得住箭的盾更多），碰到敵陣後幾秒自然用完；撞飛的速度和傷害（兵種傷害的幾成）
        public const double Bump = .11, BumpBig = .016, BumpShield = 1, RushTime = 2, RushTimeBig = 3.4, Throw = 7, ThrowBig = 10.5, Trample = .3, TrampleBig = 1.1, RushSpeed = 4.8;
        // 體力：連續跑幾秒會累垮、近戰幾秒、站著和走路幾秒恢復。Spent 以下才能再跑。
        public const double RunFoot = 38, RunCav = 55, Fight = 170, RestStand = 70, RestWalk = 200, Spent = .55;
        public const double TiredHit = 10, TiredSlow = .3;
        // 攻擊時離多近開始衝；脫離戰鬥至少幾秒，有友軍在旁邊接戰就乘 Cover；時間到了還被纏著就走不了，最多拖到 BreakMost 倍；退的時候每秒走平常的幾成
        public const double ChargeFoot = 24, ChargeCav = 48, BreakFoot = 9, BreakCav = 5.5, Cover = .75, BreakMost = 1.6, BreakStep = .3;
        // 陣線：推擠的最快速度；前排離站位最多幾公尺；長兵器第二排多出來的觸及；包抄的人能離開站位多遠
        /// <summary>接戰時站位離腳下超過這麼多公尺才踏步補過去，不然就站穩了打。</summary>
        public const double Loose = 1, LooseCav = 1.8;
        public const double Shove = 1.6, Step = 1.4, SecondRank = 1.5, Wrap = 8;
        /// <summary>部隊長：敵人多近會轉過去看著、多近會主動迎上去，和離玩家放的位置多遠就不追了；做完玩家的命令先守幾秒。</summary>
        public const double Alert = 90, NoticeFoot = 55, NoticeCav = 85, LeashFoot = 80, LeashCav = 125, Settle = 8;
        /// <summary>隊和隊之間：停著疊到了每秒讓開幾公尺；側面的集合點多遠以內才繞；框選攻擊時，點到的敵隊最多派幾隊，多遠以內的敵隊可以分給其他人。</summary>
        public const double Part = 1.5, RoundFar = 70, ShareNear = 45;
        /// <summary>在後面等了 Patience 秒還沒位置，部隊長和敵將就先看別的對手，Shut 秒內不回頭。</summary>
        public const double Patience = 3, Shut = 20;
        public const int ShareMost = 2;
        /// <summary>夾擊：正面以外還有一隊、兩隊以上在打時，士氣最多再扣多少；每秒加深多少、解圍後每秒恢復多少。</summary>
        public const double PinchOne = 10, PinchBoth = 16, PinchGrow = .5, PinchEase = .6;
        /// <summary>被夾住的隊伍，推擠的速度剩幾成。</summary>
        public const double Pinned = .2;
        /// <summary>避敵：步兵、車騎多近就要躲（隊伍中心的距離），已經被我們的人頂住的敵隊多近才算；一次退多遠；躲騎兵時，多遠以內的友軍可以靠。</summary>
        public const double ShyFoot = 36, ShyCav = 80, ShyTied = 14, ShyStep = 30, ShyWall = 45;
        /// <summary>部隊長要那附近的贏面有幾倍才主動出手（人數乘上兵種相剋）。落單的敵人放寬成 Lone；敵人被友軍纏住、可以打側背時不受這個限制。</summary>
        public const double Odds = 1.5, Lone = .8;
        /// <summary>架戟：站定幾秒才架好；撞上戟尖受兵種傷害的幾倍（戰車更重，再乘 ImpaleBig）；馬衝著自己來、離多近要架。</summary>
        public const double Couch = 3, Impale = 3.5, ImpaleBig = 3.2, Hoofs = 62;
        /// <summary>輪衝：撞進去砍幾秒就拉開，拉開多遠再衝；比這還累就留下來打。</summary>
        public const double Hack = 4, Wheel = 50, WheelTired = .75;
        /// <summary>奮擊：一直打幾秒會把力氣用光，用到幾成就停。</summary>
        public const double Rage = 55, RageMost = .9;
        /// <summary>沒事了，部隊長過幾秒把自己架的戟、結的盾牆收起來。</summary>
        public const double Ease = 8;
        // 地形：每高一公尺射程加幾成、最多幾成，仰射每低一公尺減幾成、最多幾成；箭的力道每公尺差幾成
        public const double HighFar = .03, HighFarMost = .35, LowFar = .018, LowFarMost = .2, HighBolt = .018, HighBoltMost = .2;
        /// <summary>坡上近戰：每一公尺高低差加幾點命中、最多幾點；順坡推擠的份量每單位坡度加多少、最多多少。</summary>
        public const double SlopeHit = 40, SlopeHitMost = 12, LeanK = 1.4, LeanMost = .3;
        /// <summary>車騎在坡上衝撞：每單位坡度差多少、最多多少。往上跑多累（往下則省力）。高低差幾公尺以上才跟玩家說。</summary>
        public const double Plummet = 2, PlummetMost = .4, Uphill = 2.5, Notable = 2;
        /// <summary>武卒離敵隊多近就收弩換戈（隊伍中心的距離）。</summary>
        public const double Drop = 22;
        /// <summary>武卒進攻時，有幾成的人射過這一輪就往前衝。</summary>
        public const double Volley = .8;
        /// <summary>步行的弩手走得比這慢（每秒公尺）才算站定，站定了才能上弦和放箭。</summary>
        public const double Still = .45;
        /// <summary>射擊時離站位這麼近就站定；站定之後，站位挪開到平常的幾倍遠才放下弩去補。</summary>
        public const double Plant = .9, LooseShot = 1.7;
        // 士氣 = 100 − 折損比例 × Loss − min(壓力, Cap)，低於 RoutAt 並撐不過 RoutHold 秒就潰逃。
        // 壓力最大時約折損六成才會潰；完全沒壓力要折損九成。主將還在的將軍隊，折損與壓力都只算 Guard 成。
        public const double Loss = 95, Cap = 28, RoutAt = 14, RoutHold = 5, Waver = 42, RallyDist = 30, RallyWait = 7, Guard = .6;
        /// <summary>主將的能力圈：幾公尺內的友軍加多少士氣。將軍隊潰逃或全滅時，全軍扣多少，重整回來就恢復。</summary>
        public const double Aura = 45, Inspire = 10, Forsaken = 12;
        /// <summary>斷糧、被圍很久的軍隊：名單上扣一點開戰士氣（Squad.Spirit），戰場上實際少這麼多。扣 20 點的軍隊勝率約三成。</summary>
        public const double Hunger = .55;
        /// <summary>主將的統（0 到 100，50 是一般）讓能力圈多大、加多少士氣；勇讓主將有多少生命。親衛的攻防見 Units.GuardOf。</summary>
        public static double AuraOf(int command) => Aura * (1 + (command - 50) * .004);
        public static double InspireOf(int command) => Inspire * (1 + (command - 50) * .008);
        public static double LeadHp(int valor) => 420 * (1 + (valor - 50) * .006);

        /// <summary>步幅：慢步也有兩成多，走路約 .5，全力跑約 1。.65 以上是跑步的姿勢，見 Strides。</summary>
        public static double Gait(double v, double top)
        {
            const double walk = .5, least = .24;
            double k = v / top;
            if (v < .1) return v / .1 * least;
            return k < walk ? Math.Max(least, k) : Math.Min(1.05, walk + (k - walk) / .4 * .5);
        }

        /// <summary>馬的步伐：.35 以下是走步，.55 起是小跑，.95 起是奔跑，中間漸變。照實際的速度換，不管這種馬能跑多快。</summary>
        public static double HorseGait(double v)
        {
            double[] at = { 0, 1.9, 2.4, 4.8, 5.8, 9 }, to = { 0, .35, .55, .65, .95, 1.05 };
            for (int i = 1; i < at.Length; i++) if (v < at[i]) return to[i - 1] + (to[i] - to[i - 1]) * (v - at[i - 1]) / (at[i] - at[i - 1]);
            return 1.05;
        }

        /// <summary>步伐裡小跑和奔跑各佔多少。</summary>
        public static (double Trot, double Run) Blend(double gait)
        {
            double Ease(double a, double b) { double t = Math.Max(0, Math.Min(1, (gait - a) / (b - a))); return t * t * (3 - 2 * t); }
            return (Ease(.35, .55), Ease(.65, .95));
        }

        /// <summary>一步裡蹄子著地佔幾分之幾，和著地時前後各掃多遠（模型的公尺）。</summary>
        public static (double Duty, double Half) Stance(double gait)
        {
            (double trot, double run) = Blend(gait);
            double duty = .62 + (.42 - .62) * trot, half = .33 * (.45 + .55 * Math.Min(1, gait / .35)) + .05 * trot;
            return (duty + (.23 - duty) * run, half + (.4 - half) * run);
        }

        /// <summary>馬每走一公尺的相位：著地時蹄子往後掃的速度正好等於前進的速度，才不會在地上滑。1.12 是人馬放大的倍數。</summary>
        private static double Hoofbeat(double gait)
        {
            (double duty, double half) = Stance(gait);
            return Math.PI * duty / (half * 1.12);
        }

        /// <summary>步兵跑步每前進一公尺，腳步相位前進多少：一步（左右腳各一次）約 2.4 公尺。腳落在哪裡見 Strides。</summary>
        public const double RunBeat = 2.6;

        /// <summary>每走一公尺，腳步相位前進多少。步子小就踏得密，腳才踩得住地。</summary>
        public static double Beat(double v, UnitType t) => t.Cav ? Hoofbeat(HorseGait(v)) : v > t.Speed * .68 ? RunBeat : 1.7 / Math.Max(.24, Gait(v, t.Speed));
    }

    /// <summary>
    /// 相剋：騎馬剋持劍步兵和弓弩兵；槍矛步兵剋騎馬，正面還架得住衝鋒，觸及長；持劍步兵剋槍矛步兵，觸及短。
    /// </summary>
    public static class Counter
    {
        /// <summary>長兵器有兩排打得到人，所以短兵剋長兵要兩邊都算：砍得更重（BladePole），近了身長兵器施展不開（PoleBlade）。帶劍的武卒只吃一點虧（BladeGirt）。</summary>
        public const double CavBlade = 2, CavBow = 2, PoleCav = 1.8, BladePole = 2, PoleBlade = .65, BladeGirt = 1.35, Brace = .3;

        public static double Edge(UnitType a, UnitType d)
        {
            if (a.Cav) return d.Arm == Arm.Blade ? CavBlade : d.Arm == Arm.Bow ? CavBow : 1;
            if (a.Arm == Arm.Pole) return d.Cav ? PoleCav : d.Arm == Arm.Blade && !a.Girt ? PoleBlade : 1;
            return a.Arm != Arm.Blade || d.Arm != Arm.Pole ? 1 : d.Girt ? BladeGirt : BladePole;
        }

        /// <summary>衝鋒的傷害倍率。槍矛步兵正面（dir 0）迎著衝鋒只吃到 Brace 成的加成，側面和背後照樣吃滿。</summary>
        public static double ChargeOf(UnitType a, UnitType d, int dir) =>
            d.Arm == Arm.Pole && dir == 0 ? 1 + (a.Charge - 1) * Brace : a.Charge;
    }

    public static class Units
    {
        public static readonly Dictionary<string, UnitType> Types = new Dictionary<string, UnitType>
        {
            ["ji"] = new UnitType { Name = "戟兵", Arm = Arm.Pole, Hp = 100, Atk = 33, Def = 38, Armor = .15, Dmg = 34, Reach = 2.7, Speed = 3.5, Gap = 1.1, Deep = 1, Body = .45 },
            // 短兵：《商君書·境內》記各級軍官配短兵若干人。用劍，不用刀（環首刀到漢代才普及）。代號沿用 dao，舊的編制存檔才讀得到
            ["dao"] = new UnitType { Name = "短兵", Arm = Arm.Blade, Hp = 100, Atk = 38, Def = 34, Armor = .12, Dmg = 36, Reach = 1.9, Speed = 3.8, Gap = 1.1, Deep = 1, Body = .45 },
            ["dun"] = new UnitType { Name = "盾兵", Arm = Arm.Blade, Hp = 110, Atk = 28, Def = 46, Armor = .22, Dmg = 28, Reach = 1.8, Speed = 3.3, Gap = 1.1, Deep = 1, Body = .45, Block = .5, Steady = .85 },
            ["nu"] = new UnitType { Name = "弩兵", Arm = Arm.Bow, Hp = 85, Atk = 16, Def = 16, Armor = .05, Dmg = 24, Reach = 1.9, Speed = 3.5, Gap = 1.1, Deep = 1, Body = .45, Range = 78, Ammo = 18, Bolt = 74 },
            ["jiji"] = new UnitType { Name = "技擊", Arm = Arm.Blade, Hp = 158, Atk = 49, Def = 40, Armor = .3, Dmg = 38, Reach = 2, Speed = 4.4, Gap = 1.1, Deep = 1, Body = .45, Block = .15, Fickle = true },
            // 七國特色兵
            ["wuzu"] = new UnitType { Name = "武卒", Arm = Arm.Pole, Hp = 125, Atk = 38, Def = 43, Armor = .38, Dmg = 38, Reach = 2.6, Speed = 3.5, Gap = 1.1, Deep = 1, Body = .45, Block = .4, Steady = .7, Range = 45, Ammo = 2, Bolt = 60, Girt = true },
            ["ruishi"] = new UnitType { Name = "銳士", Arm = Arm.Blade, Hp = 133, Atk = 47, Def = 36, Armor = .23, Dmg = 42, Reach = 2.1, Speed = 4.2, Gap = 1.1, Deep = 1, Body = .45, Steady = .8 },
            ["xijia"] = new UnitType { Name = "犀甲", Arm = Arm.Blade, Hp = 140, Atk = 35, Def = 47, Armor = .35, Dmg = 34, Reach = 2, Speed = 3.2, Gap = 1.1, Deep = 1, Body = .45, Block = .3 },
            ["jinnu"] = new UnitType { Name = "勁弩", Arm = Arm.Bow, Hp = 100, Atk = 15, Def = 15, Armor = .18, Dmg = 23, Reach = 1.9, Speed = 3.4, Gap = 1.1, Deep = 1, Body = .45, Range = 86, Ammo = 13, Bolt = 58, Sharp = .85 },
            ["beidi"] = new UnitType { Name = "北騎", Hp = 200, Atk = 43, Def = 38, Armor = .16, Dmg = 45, Reach = 2.7, Speed = 8.8, Gap = 1.65, Deep = 3.2, Body = .8, Cav = true, Charge = 2.9, Steady = .6 },
            ["qishe"] = new UnitType { Name = "騎射", Hp = 140, Atk = 29, Def = 26, Armor = .06, Dmg = 34, Reach = 2.4, Speed = 9.2, Gap = 1.65, Deep = 3.2, Body = .8, Cav = true, Charge = 2, Range = 48, Ammo = 22, Bolt = 72, Kite = true },
            ["che"] = new UnitType { Name = "戰車", Hp = 640, Atk = 42, Def = 34, Armor = .25, Dmg = 70, Reach = 4.2, Speed = 7.4, Gap = 5.1, Deep = 6.2, Body = 2.4, Cav = true, Charge = 2.4, Sweep = 3, Big = true },
            ["qi"] = new UnitType { Name = "騎兵", Hp = 150, Atk = 37, Def = 28, Armor = .12, Dmg = 42, Reach = 2.7, Speed = 8.5, Gap = 1.65, Deep = 3.2, Body = .8, Cav = true, Charge = 2 },
        };

        /// <summary>結盾牆時的數值：肩並肩，正面的箭幾乎射不進來、很難打倒；走得慢、跑不起來、打不死人。</summary>
        public static readonly Dictionary<string, UnitType> Walled = Turned(Knack.Wall, t =>
        {
            t.Block = Math.Min(.92, t.Block + .5); t.Def += 14; t.Atk -= 14; t.Swing = 1.25; t.Speed *= .7; t.Plods = true;
            t.Gap = .82; t.Deep = .9; t.Body = .39;
        });

        /// <summary>奮擊時的數值：出手又快又狠，不管防守。</summary>
        public static readonly Dictionary<string, UnitType> Raging = Turned(Knack.Fury, t => { t.Atk += 16; t.Def -= 12; t.Swing = .6; t.Speed *= 1.06; });

        private static Dictionary<string, UnitType> Turned(Knack knack, Action<UnitType> change)
        {
            var all = new Dictionary<string, UnitType>();
            foreach (KeyValuePair<string, UnitType> e in Types)
            {
                if (e.Value.Knack != knack) continue;
                UnitType t = e.Value.Copy();
                change(t);
                all[e.Key] = t;
            }
            return all;
        }

        /// <summary>將軍隊的親衛：騎兵的樣子，但生命、防、甲都高。</summary>
        public static readonly UnitType Guard = MakeGuard();

        /// <summary>主將的勇（50 是一般）讓親衛命中、防禦更高或更低。</summary>
        public static UnitType GuardOf(int valor)
        {
            if (valor == 50) return Guard;
            UnitType g = Guard.Copy();
            g.Atk += (valor - 50) * .15; g.Def += (valor - 50) * .15;
            return g;
        }

        /// <summary>招募價與每回合維護。</summary>
        public static readonly Dictionary<string, (int Hire, int Keep)> Cost = new Dictionary<string, (int, int)>
        {
            ["ji"] = (100, 20), ["nu"] = (120, 25), ["qi"] = (160, 50), ["che"] = (250, 70), ["jiji"] = (175, 32), ["wuzu"] = (230, 55), ["dao"] = (100, 20),
            ["dun"] = (110, 22), ["ruishi"] = (195, 42), ["xijia"] = (175, 44), ["jinnu"] = (175, 40), ["beidi"] = (205, 75), ["qishe"] = (200, 68),
        };

        public static readonly Dictionary<string, string> About = new Dictionary<string, string>
        {
            ["ji"] = "長戟剋騎兵和戰車，正面架得住衝鋒，觸及長。怕短兵近身。",
            ["dao"] = "持劍近戰，剋槍矛步兵，觸及短。怕騎兵。",
            ["dun"] = "大盾擋箭，頂得住正面，殺傷低。怕騎兵。",
            ["nu"] = "遠程主力，近戰很弱。被近身纏住就放不了箭，怕騎兵。",
            ["jiji"] = "持劍，攻擊犀利，剋槍矛步兵；落下風容易潰散。",
            ["wuzu"] = "重甲執戈，正面擋得住箭，不易潰散，剋騎兵。進攻時先停下來齊射一輪弩再衝；守著不動可以射兩輪。跑步進攻就直接衝上去。",
            ["ruishi"] = "輕甲長劍，剋槍矛步兵，斬首累積軍功。",
            ["xijia"] = "甲堅盾厚持劍，適合頂正面。",
            ["jinnu"] = "射程最遠，怕近身、怕騎兵。",
            ["beidi"] = "騎兵裡衝鋒最猛，衝得比一般騎兵深，不易潰散。剋短兵和弩兵，怕槍矛。",
            ["qishe"] = "邊跑邊射，會自動拉開距離。",
            ["che"] = "衝鋒最猛，整排輾過去，撞倒一大片。剋短兵和弩兵，怕槍矛正面架住。",
            ["qi"] = "機動快，全速衝鋒撞得開步兵。剋短兵和弩兵，別正面衝槍矛。",
        };

        private static UnitType MakeGuard()
        {
            UnitType g = Types["qi"].Copy();
            g.Name = "親衛"; g.Hp = 230; g.Atk = 42; g.Def = 44; g.Armor = .34; g.Dmg = 44; g.Steady = .7;
            return g;
        }
    }

    public sealed class State
    {
        public string Name, General, Elite, Mount, Trait, Text;
        /// <summary>多帶一隊不花錢的戟兵。</summary>
        public bool Extra;
        public double Slow = 1;
    }

    public static class States
    {
        public static readonly string[] Order = { "qin", "chu", "qi", "yan", "zhao", "wei", "han" };

        public static readonly Dictionary<string, State> All = new Dictionary<string, State>
        {
            ["qin"] = new State { Name = "秦", General = "白起", Elite = "ruishi", Mount = "che", Trait = "軍功授爵", Text = "銳士輕甲長劍。近戰每斬十六人，全軍攻擊加一，最多加十。" },
            ["chu"] = new State { Name = "楚", General = "項燕", Elite = "xijia", Mount = "che", Trait = "帶甲百萬", Text = "犀甲兵甲堅盾厚。比別國多帶一隊戟兵，但行動較慢。", Extra = true, Slow = .96 },
            ["qi"] = new State { Name = "齊", General = "田單", Elite = "jiji", Mount = "qi", Trait = "技擊之士", Text = "技擊攻擊犀利。佔優勢時士氣很穩，落下風就容易潰散。" },
            ["yan"] = new State { Name = "燕", General = "樂毅", Elite = "beidi", Mount = "che", Trait = "北地騎兵", Text = "北地騎兵衝鋒勝過一般騎兵，也不易潰散。步兵沒有特色，要靠騎兵決勝。" },
            ["zhao"] = new State { Name = "趙", General = "李牧", Elite = "qishe", Mount = "qi", Trait = "胡服騎射", Text = "騎射能邊跑邊射，敵人靠近會自動拉開。近身很弱。" },
            ["wei"] = new State { Name = "魏", General = "吳起", Elite = "wuzu", Mount = "che", Trait = "武卒", Text = "武卒重甲執戈，不易潰散，正面架得住騎兵衝鋒。側面和背後擋不到箭。" },
            ["han"] = new State { Name = "韓", General = "暴鳶", Elite = "jinnu", Mount = "qi", Trait = "天下勁弩", Text = "勁弩射程最遠、最準。近戰很弱，要有人擋在前面。" },
        };
    }
}
