using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>
    /// 部隊的開關：選到部隊時，牌的上方跳出一排小小的選項。跑步、固守人人都有，其他的看兵種。
    /// 要替別的部隊加特技，就在 Abilities 多寫一個、放進 All，介面和快捷鍵會自己接上。
    /// </summary>
    public sealed class Ability
    {
        /// <summary>選項上的一個字、完整的名字。</summary>
        public string Seal, Name;
        /// <summary>快捷鍵，一個大寫字母。</summary>
        public char Key;
        /// <summary>滑鼠指到時的說明，照部隊不同。</summary>
        public Func<Unit, string> Tip;
        /// <summary>這個兵種有沒有；現在開著沒有。</summary>
        public Func<UnitType, bool> Fits;
        public Func<Unit, bool> On;
        internal Action<Battle, Unit, bool> Set;
    }

    public static class Abilities
    {
        /// <summary>跑步：開著時下的命令都用跑的。連點兩下只跑那一趟，也會亮，到了就暗。</summary>
        public static readonly Ability Rush = new Ability
        {
            Seal = "跑", Name = "跑步", Key = 'R',
            Tip = u => "移動和進攻都用跑的，比較快，可是會累。",
            Fits = t => true,
            On = u => u.Haste || u.Run && !u.Own && !u.Kiting && u.Prey == null && (u.Goal != null || u.Foe != null),
            Set = (w, u, on) => { u.Haste = on; Orders.Run(u, on); },
        };

        /// <summary>固守：停在原地，部隊長不會自己離開去打。下了新命令就解除。</summary>
        public static readonly Ability Stand = new Ability
        {
            Seal = "守", Name = "固守", Key = 'H',
            Tip = u => "停在原地不動，敵人來了才打，不會自己追出去。",
            Fits = t => true,
            On = u => u.Stand,
            Set = (w, u, on) =>
            {
                if (on) { Orders.Hold(w, new List<Unit> { u }); return; }
                u.Stand = false;
                if (u.T.Knack == Knack.Brace) w.Form(u, false);      // 架戟就是站著不動，不守了也就收起來
            },
        };

        /// <summary>避敵：敵人靠近就自己退開。固守的時候不算開著，因為固守就是不准退。</summary>
        public static readonly Ability Evade = new Ability
        {
            Seal = "避", Name = "避敵", Key = 'F',
            Tip = u => u.T.Cav ? "步兵靠近就自己拉開，邊跑邊射。" : "敵人靠近就自己退開，退開了再停下來射。騎兵來了會躲到近戰友軍後面。",
            Fits = t => t.Archer,
            On = u => u.Evade && !u.Stand,
            Set = (w, u, on) =>
            {
                u.Evade = on;
                if (on) u.Stand = false; else if (u.Kiting) w.OrderHold(u);
            },
        };

        /// <summary>盾牆：慢慢走也能維持，跑不起來。</summary>
        public static readonly Ability Wall = new Ability
        {
            Seal = "牆", Name = "盾牆", Key = 'T',
            Tip = u => "肩並肩，盾擋在前面：正面的箭幾乎射不進來，也很難打倒。走得慢、不能跑，殺傷變低。",
            Fits = t => t.Knack == Knack.Wall,
            On = u => u.Form && u.T.Knack == Knack.Wall,
            Set = (w, u, on) => w.Form(u, on),
        };

        /// <summary>架戟：停下來、固守，過幾秒才架好。下了新命令就收起來。</summary>
        public static readonly Ability Brace = new Ability
        {
            Seal = "架", Name = "架戟", Key = 'G',
            Tip = u => "停下來把長兵器架好，要三秒。騎兵和戰車從正面衝過來，自己撞在戟尖上。架著不能動，側面和背後照樣怕。",
            Fits = t => t.Knack == Knack.Brace,
            On = u => u.Form && u.T.Knack == Knack.Brace,
            Set = (w, u, on) =>
            {
                if (on) Orders.Hold(w, new List<Unit> { u }); else u.Stand = false;
                w.Form(u, on);
            },
        };

        /// <summary>輪衝：開著時，進攻都是衝進去、拉開、再衝。</summary>
        public static readonly Ability Wheel = new Ability
        {
            Seal = "輪", Name = "輪衝", Key = 'V',
            Tip = u => "衝進去砍幾下就拉開，跑遠了再回頭衝，不留在人堆裡磨。跑來跑去很累。",
            Fits = t => t.Knack == Knack.Wheel,
            On = u => u.Form && u.T.Knack == Knack.Wheel,
            Set = (w, u, on) =>
            {
                Unit back = u.Prey;
                w.Form(u, on);
                if (!on && back != null && back.Live) w.OrderAttack(u, back, true);      // 正在拉開時關掉：回頭去打，不再拉開
            },
        };

        /// <summary>奮擊：打到沒力氣就自己停，喘過來才能再開。</summary>
        public static readonly Ability Fury = new Ability
        {
            Seal = "奮", Name = "奮擊", Key = 'B',
            Tip = u => (!u.Form && u.Tired >= Pace.Spent ? "現在太累了，要先喘口氣。" : "") + "不管防守，全力砍殺：出手又快又狠，自己也容易受傷。打不到一分鐘就會力竭，喘過來才能再用。",
            Fits = t => t.Knack == Knack.Fury,
            On = u => u.Form && u.T.Knack == Knack.Fury,
            Set = (w, u, on) => w.Form(u, on && u.Tired < Pace.Spent),
        };

        /// <summary>特色放最後，一個兵種只有一種。</summary>
        public static readonly Ability[] All = { Rush, Stand, Evade, Wall, Brace, Wheel, Fury };

        /// <summary>這幾隊加起來有哪些技能。</summary>
        public static List<Ability> Of(List<Unit> us) => All.Where(a => us.Any(u => a.Fits(u.T))).ToList();

        /// <summary>牌上蓋的小印：最多兩顆，特色優先。架戟本來就是守著不動，不用再寫一個守。</summary>
        public static string Seals(Unit u)
        {
            if (!u.Live) return "";
            string s = "";
            for (int i = All.Length - 1; i >= 0 && s.Length < 2; i--)
                if (All[i].Fits(u.T) && All[i].On(u) && !(All[i] == Stand && Brace.On(u))) s += All[i].Seal;
            return s;
        }

        /// <summary>按一下：有哪一隊還沒開就全部打開，都開著就全部關掉。沒有這個技能的隊伍不受影響。</summary>
        public static void Press(Battle w, List<Unit> us, Ability a)
        {
            List<Unit> fit = us.Where(u => u.Live && a.Fits(u.T)).ToList();
            bool on = fit.Any(u => !a.On(u));
            foreach (Unit u in fit) a.Set(w, u, on);
        }
    }
}
