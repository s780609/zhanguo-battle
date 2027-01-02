using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>「合軍」：兩支自己的軍隊走到一起，上下兩排兵牌，點一張就過去對面，也可以整支併過去、把殘隊補滿。</summary>
    internal sealed partial class Hud
    {
        /// <summary>有軍隊走到要會合的地方了（軍旗也走到了），就把面板打開。每幀看一次，開著別的表單就等它關掉。</summary>
        private void Meeting()
        {
            if (Modal || !MyTurn || !game.OnMap || game.Veil.Busy || game.View.Moving || Era.Pending.Count > 0 || !(Era.Met(Me) is (Host from, Host to))) return;
            game.See(to.Cell);
            ShowMerge(from.Id, to.Id, null);
        }

        internal void ShowMerge(int upper, int lower, string said)
        {
            Host a = Era.Find(upper), b = Era.Find(lower);
            string no = Era.Unmerged(a, b);
            if (no != null) { CloseSheet(); RealmSay(no); return; }
            VisualElement body = Form("合軍", 900, ("就這樣", () => Merged(upper, lower)));
            dismiss = () => Merged(upper, lower);
            void Again(string why) => ShowMerge(upper, lower, why);
            Rank(body, a, b, Again);
            VisualElement mid = Row(body);
            mid.style.justifyContent = Justify.Center;
            mid.style.marginTop = mid.style.marginBottom = 8;
            void Act(string text, bool on, Action click) { Button x = Mini(mid, text, on && MyTurn, click); x.style.marginLeft = x.style.marginRight = 4; x.style.minHeight = 36; x.style.fontSize = 15; }
            void Whole(Host from, Host to)
            {
                string why = Era.Absorb(from.Id, to.Id);
                if (Era.Find(from.Id) == null) { Merged(from.Id, to.Id); return; }
                int left = from.Troops.Count;
                game.Did(null);
                ShowMerge(upper, lower, why ?? (left > 0 ? $"一支軍隊最多 {Army.MaxUnits} 隊，還有 {left} 隊留在{Called(from)}那裡。" : $"城被圍著，{from.General}出不去，兵都過去了。"));
            }
            Act("全部併到下面 ↓", a.Troops.Count > 0 && (b.Troops.Count < Army.MaxUnits || Era.Ragged(a, b)), () => Whole(a, b));
            Act("全部併到上面 ↑", b.Troops.Count > 0 && (a.Troops.Count < Army.MaxUnits || Era.Ragged(a, b)), () => Whole(b, a));
            Act("整併殘隊", Era.Ragged(a, b), () => { string why = Era.Mend(upper, lower); game.Did(null); ShowMerge(upper, lower, why ?? "同兵種的殘隊補滿了。"); });
            Act("主將對調", a.Hero != null || b.Hero != null, () => { string why = Era.Trade(upper, lower); game.Did(null); ShowMerge(upper, lower, why); });
            Rank(body, b, a, Again);
            Label note = Para(body, said ?? "點一張兵牌，就過去另一支軍隊。沒有兵的那支會收掉，親衛編過來，多出來的主將回都城待命。", 15, 0);
            note.style.marginTop = 10;
            note.style.unityTextAlign = TextAnchor.MiddleCenter;
            note.style.color = said == null ? Kit.Hex(0xcdb78e) : Gilt;
        }

        /// <summary>合好了：沒有兵的那支收掉，選到剩下的那支，說一聲現在是誰帶、有多少人。</summary>
        private void Merged(int one, int two)
        {
            CloseSheet();
            Host a = Era.Find(one), b = Era.Find(two);
            string no = null;
            if (a != null && b != null && (a.Troops.Count == 0 || b.Troops.Count == 0))
            {
                Host gone = a.Troops.Count == 0 ? a : b, stays = gone == a ? b : a;
                no = Era.Fold(gone.Id, stays.Id);
                if (no == null) { a = null; b = stays; }
            }
            Host left = b ?? a;
            game.Did(null);
            if (left != null) game.PickHost(left.Id);
            if (no != null) RealmSay(no + "，空的軍隊先留著。");
            else if (left != null && (a == null || b == null)) RealmSay($"合軍了：{Called(left)}帶 {left.Troops.Count} 隊，{left.Troops.Sum(t => t.N) + left.Guard} 人。");
        }

        private static string Called(Host h) => h.General ?? Clash.Nameless;

        /// <summary>一支軍隊：主將、幾隊、幾人、補給，下面一排十個位置的兵牌。</summary>
        private void Rank(VisualElement body, Host h, Host other, Action<string> again)
        {
            VisualElement box = Quiet(body);
            Paned(box, 10, 16);
            box.style.flexShrink = 0;
            VisualElement head = Row(box);
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            Text(head, Called(h) + (h.Hero != null ? $"　統 {h.Hero.Skill[Hero.Lead]}　勇 {h.Hero.Skill[Hero.Valor]}" : ""), 19, serif).style.color = Gilt;
            Text(head, $"{h.Troops.Count}／{Army.MaxUnits} 隊　{h.Troops.Sum(t => t.N) + h.Guard} 人　補給 {h.Supply}　{(h.Points <= 0 ? "這一季不能再動" : $"還能走 {Math.Round(h.Points)}")}", 15, plain);
            VisualElement row = Row(box);
            row.style.marginTop = 6;
            row.style.justifyContent = Justify.Center;
            const float wide = 74;
            bool full = other.Troops.Count >= Army.MaxUnits;
            string look = Lords.Look(h.Realm, null);
            foreach (Troop t in h.Troops)
            {
                Troop one = t;
                Card c = MakeCard(row, look, t.Type, Units.Types[t.Type].Name, wide);
                Margin(c.Box, 2);
                c.Box.name = "合軍兵牌";
                c.Foot.text = $"{t.N}／{t.Full}";
                c.Bars(-1, t.N / (float)t.Full);
                c.Box.clicked += () =>
                {
                    if (!MyTurn) return;
                    string no = full ? $"{Called(other)}已經滿 {Army.MaxUnits} 隊，過不去。" : Era.Shift(h.Id, other.Id, one.Id);
                    game.Did(null);
                    again(no);
                };
            }
            for (int i = h.Troops.Count; i < Army.MaxUnits; i++)
            {
                VisualElement slot = Quiet(row);      // 空著的位置
                slot.style.width = wide; slot.style.height = wide * CardSheet.High / CardSheet.Wide;
                Margin(slot, 2);
                slot.style.backgroundColor = Kit.Hex(0x0c0706, .55f);
                Border(slot, 1, Kit.Hex(0x5a4630, .7f));
                Round(slot, 4);
            }
        }
    }
}
