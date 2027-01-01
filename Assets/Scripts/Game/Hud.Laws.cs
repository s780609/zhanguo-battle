using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>變法的介面：農、兵、法三欄，各四條法令，寫好處、代價和出處；名字旁邊的色塊是推行過的國家。</summary>
    internal sealed partial class Hud
    {
        internal void ShowLaws()
        {
            Realm r = Era.Of(Me);
            int done = World.LawsOf(r).Count(), cost = Era.LawCost(Me);
            VisualElement b = Form("變法", 1100, ("關閉", CloseSheet));
            Para(b, (r.Law != 0 ? $"正在推行{Tint(Laws.Of(r.Law).Name)}，還要 {r.LawDue - Era.Season} 季。這段時間每座城的民心少 {World.Upheaval}。"
                : done == Laws.All.Length ? "十二條都推行過了。"
                : $"一次推行一條，要 {World.Reforming} 季，這段時間每座城的民心少 {World.Upheaval}。推行過 {done} 條，下一條 {Tint($"{cost:N0} 金")}，越多越貴。推行了就不能反悔。")
                + (Era.Scorned(Me) ? $"各國把秦當夷狄看，對我們的態度都少 {World.Disdain}，推行滿 {World.Civil} 條就不會了。" : ""), 15, 0);
            VisualElement three = Row(b);
            foreach (IGrouping<string, Law> branch in Laws.All.GroupBy(l => l.Branch))
            {
                VisualElement c = Quiet(three);
                c.style.flexGrow = 1; c.style.flexBasis = 0;
                if (three.childCount < 3) c.style.marginRight = 14;
                Heading(c, branch.Key);
                foreach (Law l in branch) Statute(c, r, l);
            }
        }

        /// <summary>一條法令。</summary>
        private void Statute(VisualElement c, Realm r, Law l)
        {
            bool has = r.Has(l.Id), now = r.Law == l.Id;
            VisualElement box = Quiet(c);
            box.style.backgroundColor = has ? Kit.Hex(0x47170f) : Kit.Hex(0x1c1211);
            Border(box, 1, now ? Cinnabar : has ? Gilt : Rim);
            Round(box, 4);
            Pad(box, 4, 9);
            box.style.marginBottom = 5;
            VisualElement top = Row(box);
            top.style.alignItems = Align.Center;
            top.style.minHeight = 32;
            Label name = Text(top, l.Name, 19, serif);
            name.style.color = has ? Gilt : Pale;
            name.style.marginRight = 8;
            foreach (string o in Era.Great.Where(o => o != Me && Era.Of(o).Has(l.Id))) Crest(top, o, 13, 22).style.marginRight = 3;      // 別國推行過的
            Quiet(top).style.flexGrow = 1;
            if (has || now) Text(top, has ? "已經推行" : $"還要 {r.LawDue - Era.Season} 季", 14, bold).style.color = has ? Gilt : Warn;
            else
            {
                Button go = Twice(top, "變法" + l.Id, "推行", "真的推行", () => { if (game.Did(Era.Enact(Me, l.Id))) RealmSay($"開始推行{l.Name}，一年後生效。"); ShowLaws(); }, ShowLaws);
                Enable(go, MyTurn && Era.NoEnact(Me, l.Id) == null);
            }
            Para(box, l.Gives, 14, 1);
            Para(box, Alarm(l.Costs), 14, 3);
            Para(box, l.Note + "。", 12, 0).style.opacity = .65f;
        }

        /// <summary>存夠了錢又沒在變法，一年提醒一次。</summary>
        private IEnumerable<(string Text, Action See)> Edicts()
        {
            if (Era.Season % 4 == 0 && Laws.All.Any(l => Era.NoEnact(Me, l.Id) == null)) yield return ($"存夠了錢，可以變法：下一條 {Era.LawCost(Me):N0} 金", ShowLaws);
        }
    }
}
