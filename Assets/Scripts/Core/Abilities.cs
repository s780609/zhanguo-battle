using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>
    /// 部隊的技能，選到有技能的部隊時會在部隊卡上方跳出按鈕。現在只有開關型的；
    /// 要替別的部隊加技能，就在 Abilities 多寫一個、放進 All，介面和快捷鍵會自己接上。
    /// </summary>
    public sealed class Ability
    {
        /// <summary>按鈕上的大字（印章）、底下的名字。</summary>
        public string Seal, Name;
        /// <summary>滑鼠指到時的說明，照部隊不同。</summary>
        public Func<Unit, string> Tip;
        /// <summary>這個兵種有沒有；現在開著沒有。</summary>
        public Func<UnitType, bool> Fits;
        public Func<Unit, bool> On;
        internal Action<Battle, Unit, bool> Set;
    }

    public static class Abilities
    {
        /// <summary>避敵：敵人靠近就自己退開。固守的時候不算開著，因為固守就是不准退。</summary>
        public static readonly Ability Evade = new Ability
        {
            Seal = "避", Name = "避敵",
            Tip = u => u.T.Cav ? "步兵靠近就自己拉開，邊跑邊射。" : "敵人靠近就自己退開，退開了再停下來射。騎兵來了會躲到近戰友軍後面。",
            Fits = t => t.Archer,
            On = u => u.Evade && !u.Stand,
            Set = (w, u, on) =>
            {
                u.Evade = on;
                if (on) u.Stand = false; else if (u.Kiting) w.OrderHold(u);
            },
        };

        public static readonly Ability[] All = { Evade };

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
