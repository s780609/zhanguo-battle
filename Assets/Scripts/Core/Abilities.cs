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
            On = u => u.Haste || u.Run && !u.Own && !u.Kiting && (u.Goal != null || u.Foe != null),
            Set = (w, u, on) => { u.Haste = on; Orders.Run(u, on); },
        };

        /// <summary>固守：停在原地，部隊長不會自己離開去打。下了新命令就解除。</summary>
        public static readonly Ability Stand = new Ability
        {
            Seal = "守", Name = "固守", Key = 'H',
            Tip = u => "停在原地不動，敵人來了才打，不會自己追出去。",
            Fits = t => true,
            On = u => u.Stand,
            Set = (w, u, on) => { if (on) Orders.Hold(w, new List<Unit> { u }); else u.Stand = false; },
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

        public static readonly Ability[] All = { Rush, Stand, Evade };

        /// <summary>這幾隊加起來有哪些技能。</summary>
        public static List<Ability> Of(List<Unit> us) => All.Where(a => us.Any(u => a.Fits(u.T))).ToList();

        /// <summary>按一下：有哪一隊還沒開就全部打開，都開著就全部關掉。沒有這個技能的隊伍不受影響。</summary>
        public static void Press(Battle w, List<Unit> us, Ability a)
        {
            List<Unit> fit = us.Where(u => u.Live && a.Fits(u.T)).ToList();
            bool on = fit.Any(u => !a.On(u));
            foreach (Unit u in fit) a.Set(w, u, on);
        }
    }
}
