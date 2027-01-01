using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>史事和時事的表單：經過、每個做法和結果、出處。可以先看看地圖，右下角留一顆按鈕；馬陵可以親自指揮。</summary>
    internal sealed partial class Hud
    {
        /// <summary>右下角：還有事沒決定，點了再看一次。</summary>
        private Button pending;
        /// <summary>剛換季，這件事說完要接著說別國的提議和這一季的消息。</summary>
        private bool fresh;

        private void MakePending()
        {
            pending = Btn(realm, "", () => { if (game.OnMap && !Modal && MyTurn) ShowPending(); });
            pending.style.position = Position.Absolute;
            pending.style.right = 18; pending.style.bottom = 82; pending.style.width = 210;
            pending.style.color = Gilt;
            Border(pending, 1, Gilt);
            Visible(pending, false);
        }

        /// <summary>還沒決定的事寫在右下角；局勢變了不用決定的，說一聲。</summary>
        private void Pending()
        {
            if (MyTurn && Era.Moot() is string gone) RealmSay($"情況變了，「{gone}」不用決定了。");
            Tale t = MyTurn ? Era.Matter : null;
            string text = t != null ? $"{Seal(t)}　{t.Title}" : !MyTurn || Era.Asks.Count == 0 ? null : Era.Asks.Count == 1 ? $"{Lords.Name(Era.Asks[0].From)}的提議" : $"{Era.Asks.Count} 國的提議";
            Visible(pending, text != null);
            pending.text = Wide(text ?? "");
        }

        private void ShowPending() { if (Era.Matter != null) ShowTale(); else AskDeal(new string[0]); }

        /// <summary>史書上有的蓋「史事」，其他的蓋「時事」。</summary>
        private static string Seal(Tale t) => t.Realm == null ? "時事" : "史事";

        /// <summary>標題左邊蓋一方朱印的表單。</summary>
        private VisualElement Stamped(string seal, string title, float wide)
        {
            VisualElement body = Form(title, wide);
            VisualElement head = Quiet(sheetBox), name = sheetBox[0];
            sheetBox.Insert(0, head);
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.flexShrink = 0;
            head.style.marginBottom = 10;
            Label s = Text(head, $"{seal[0]}\n{seal[1]}", 15, serif);
            s.style.backgroundColor = Cinnabar;
            s.style.color = Pale;
            s.style.width = 27;
            s.style.marginRight = 12;
            s.style.unityTextAlign = TextAnchor.MiddleCenter;
            Pad(s, 3, 0);
            Round(s, 3);
            s.style.rotate = new Rotate(-2);
            name.style.marginBottom = 0;
            head.Add(name);
            return body;
        }

        /// <summary>一種做法，一整排都可以點：上面是怎麼做，下面是結果。no 是現在為什麼不能選。</summary>
        private void Course(VisualElement parent, string text, string result, bool past, string no, Action go)
        {
            Button b = Btn(parent, "", go);
            b.style.alignItems = Align.Stretch;
            b.style.marginBottom = 8;
            Pad(b, 9, 14);
            VisualElement top = Row(b);
            top.style.alignItems = Align.Center;
            top.style.justifyContent = Justify.SpaceBetween;
            Label l = Text(top, text, 18, bold);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.flexShrink = 1;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            if (past)
            {
                Label p = Text(top, "史書如此", 13, bold);
                p.style.color = Gilt;
                p.style.marginLeft = 12;
                Border(p, 1, Gilt);
                Round(p, 3);
                Pad(p, 1, 6);
            }
            Label r = Text(b, result + (no == null ? "" : $"　{Alarm(no)}"), 15, plain);
            r.style.whiteSpace = WhiteSpace.Normal;
            r.style.unityTextAlign = TextAnchor.UpperLeft;
            r.style.marginTop = 3;
            r.style.opacity = .92f;
            Enable(b, no == null);
            if (no != null) b.style.opacity = .55f;      // 還要看得清楚為什麼不能選
        }

        /// <summary>表單最底下：左邊一行小字，右邊一顆按鈕。</summary>
        private void Foot(string text, string button, Action click)
        {
            VisualElement foot = Row(sheetBox);
            foot.style.alignItems = Align.Center;
            foot.style.justifyContent = Justify.SpaceBetween;
            foot.style.marginTop = 4;
            Label l = Text(foot, text, 13, plain);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.flexShrink = 1;
            l.style.marginRight = 16;
            l.style.opacity = .7f;
            Btn(foot, button, click);
            dismiss = click;
        }

        private string Gains(Option o)
        {
            string[] all = o.Deeds.Select(d => d.Say(Era, Me)).Where(s => s != null).ToArray();
            return all.Length == 0 ? "沒有影響" : string.Join("　", all);
        }

        /// <summary>等玩家決定的史事或時事。</summary>
        internal void ShowTale()
        {
            Tale t = Era.Matter;
            if (t == null) { Later(); return; }
            VisualElement b = Stamped(Seal(t), t.Title, 720);
            Para(b, t.Story(Era, Me), 17, 14);
            var acts = new List<(string, Action)>();
            for (int i = 0; i < t.Options.Length; i++)
            {
                int one = i;
                Option o = t.Options[i];
                Action go = t.Id == "maling" && i == 0 ? ShowMaling : (Action)(() => Decide(one));
                Course(b, o.Text, Gains(o), o.Past, Era.Bar(o), go);
                acts.Add((o.Text, go));
            }
            if (t.Source != null) Para(b, "出處：" + t.Source, 13, 4).style.opacity = .7f;
            Foot("沒有決定就結束這一季的話，朝臣會替你選。", "先看看地圖", Later);
            acts.Add(("先看看地圖", Later));
            Acts = acts.ToArray();
        }

        /// <summary>馬陵：親自指揮，還是交給齊國的將軍。</summary>
        private void ShowMaling()
        {
            Trap t = Era.Maling();
            if (t == null) { ShowTale(); return; }
            VisualElement b = Stamped("史事", "馬陵設伏", 720);
            Para(b, "馬陵的路很窄，兩旁險要，可以埋伏。孫臏算過龐涓的腳程，天黑的時候會走到那裡。這一仗誰來指揮？", 17, 14);
            string who = t.Ambushers.Hero == t.Sage ? "交給孫臏" : $"交給{t.Lead}和孫臏";
            Course(b, "親自指揮", t.Stakes, false, null, game.FightMaling);
            Course(b, who, Era.Matter.Options[0].Deeds.Last().Say(Era, Me), false, null, () => Decide(0));
            Foot("", "再想想", ShowTale);
            Acts = new (string, Action)[] { ("親自指揮", game.FightMaling), (who, () => Decide(0)), ("再想想", ShowTale) };
        }

        private void Decide(int option)
        {
            string news = Era.Matter?.Options[option].Words(Era, Me), epic = Era.Epic.LastOrDefault().Text;
            string no = Era.Answer(option);
            if (no != null) { RealmSay(no); return; }
            CloseSheet();
            game.Did(null);
            string last = Era.Epic.LastOrDefault().Text;
            if (last != epic && last != news && last.StartsWith("馬陵之戰"))      // 打了一仗，結果要看清楚
            {
                VisualElement b = Form("馬陵之戰", 480, ("知道了", Later));
                Para(b, news + "。" + last.Substring(last.IndexOf('：') + 1) + "。", 17, 4);
                dismiss = Later;
                return;
            }
            if (fresh) Later(); else RealmSay(news + "。");
        }

        /// <summary>這件事先放著，或已經答完：剛換季的話，接著說別國的提議和這一季的消息。</summary>
        internal void Later()
        {
            CloseSheet();
            if (!fresh) return;
            fresh = false;
            Tidings();
        }
    }
}
