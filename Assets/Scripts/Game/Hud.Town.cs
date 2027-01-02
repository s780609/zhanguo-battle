using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>治理的介面：左邊城的面板、國庫、各城一覽，和指著數字時浮出來的明細。建設和招募在畫面下方，見 Hud.Works.cs。</summary>
    internal sealed partial class Hud
    {
        private static readonly Color Warn = Kit.Hex(0xff9a7a);
        private static string Alarm(string text) => $"<color=#FF9A7A>{text}</color>";
        private static string Signed(int n) => n > 0 ? $"+{n:N0}" : n < 0 ? $"−{-n:N0}" : "0";

        /// <summary>指著一個數字時，浮在旁邊的明細。</summary>
        private VisualElement note;
        private void MakeNote()
        {
            note = Quiet(realm);
            note.style.position = Position.Absolute;
            note.style.width = 252;
            note.style.backgroundColor = Kit.Hex(0x140b0a, .96f);
            Border(note, 1, Rim);
            Round(note, 5);
            Pad(note, 8, 12);
            Visible(note, false);
        }

        /// <summary>指著 on 就浮出明細。在左側面板裡的貼在面板右邊，在上方的貼在下面，在下方的貼在上面。</summary>
        private void Explain(VisualElement on, string title, Func<IEnumerable<(string, string)>> rows, string more = null)
        {
            on.pickingMode = PickingMode.Position;
            on.RegisterCallback<PointerLeaveEvent>(_ => Visible(note, false));
            on.RegisterCallback<PointerEnterEvent>(_ =>
            {
                note.Clear();
                Text(note, title, 16, serif).style.color = Gilt;
                int lines = 0;
                foreach ((string a, string b) in rows?.Invoke() ?? Enumerable.Empty<(string, string)>())
                {
                    VisualElement r = Row(note);
                    r.style.justifyContent = Justify.SpaceBetween;
                    r.style.marginTop = 2;
                    Text(r, a, 14, plain);
                    Text(r, b, 14, bold);
                    lines++;
                }
                if (more != null) Para(note, more, 14, 0).style.marginTop = 5;
                Visible(note, true);
                Rect at = on.worldBound;
                bool below = foot.Contains(on);
                note.style.bottom = below ? root.worldBound.height - at.y + 8 : new StyleLength(StyleKeyword.Auto);
                if (below) { note.style.top = new StyleLength(StyleKeyword.Auto); note.style.left = Mathf.Clamp(at.center.x - 126, 12, Mathf.Max(12, root.worldBound.width - 264)); return; }
                bool above = at.yMax < 60;
                note.style.left = above ? at.x : side.worldBound.xMax + 8;
                float high = 48 + 21 * lines + (more == null ? 0 : 20 * (1 + more.Length / 16));
                note.style.top = above ? at.yMax + 8 : Mathf.Clamp(at.y - 8, 62, Mathf.Max(62, root.worldBound.height - high - 10));
            });
        }

        private static IEnumerable<(string, string)> Lines(IEnumerable<(string, int)> parts, string total)
        {
            int sum = 0;
            foreach ((string what, int n) in parts) { sum += n; yield return (what, Signed(n)); }
            if (total != null) yield return (total, $"{sum:N0}");
        }

        /* ---- 上方 ---- */

        private readonly List<(Button Box, Func<string> Say)> chips = new List<(Button, Func<string>)>();

        /// <summary>上方的金、糧、城、軍，點了看明細。</summary>
        private void MakePurse(VisualElement row)
        {
            Button Chip(Func<string> say, Action click)
            {
                Button b = Btn(row, "", () => { if (game.OnMap && !Modal) click(); });
                b.style.backgroundColor = Color.clear;
                Border(b, 0, Color.clear);
                b.style.minHeight = 34;
                Font(b, plain, 16);
                Pad(b, 2, 9);
                chips.Add((b, say));
                return b;
            }
            Button gold = Chip(() =>
            {
                Realm r = Era.Of(Me);
                int net = Era.Change(Me).Gold;
                return $"{Tint("金")} {r.Gold:N0}　{(r.Gold + net < 0 ? Alarm(Signed(net)) : Signed(net))}{(r.Broke ? Alarm("　欠餉") : "")}";
            }, ShowBooks);
            Explain(gold, "金，這一季結算", () => Lines(Era.Ledger(Me).Where(l => l.Gold != 0 && !World.Shortfall(l.What)).Select(l => (l.What, l.Gold)), "合計"), "點一下打開國庫，可以改稅。");
            Button grain = Chip(() =>
            {
                Realm r = Era.Of(Me);
                bool low = Era.Lacks(Me) > 0;
                string text = $"{r.Grain:N0}　{Signed(Era.Change(Me).Grain)}{(r.Hungry ? "　缺糧" : low ? "　撐不到秋收" : "")}";
                return $"{Tint("糧")} {(low || r.Hungry ? Alarm(text) : text)}";
            }, ShowBooks);
            Explain(grain, "糧，這一季結算", () => Lines(Era.Ledger(Me).Where(l => l.Grain != 0 && !World.Shortfall(l.What)).Select(l => (l.What, l.Grain)), "合計"), "每年秋天收一次，軍隊每季都要吃。");
            Explain(Chip(() => $"{Tint("城")} {Era.TownsOf(Me).Count()}", ShowTowns), "城", null, "點一下看每座城的民心和收入。");
            Explain(Chip(() => $"{Tint("軍")} {Era.HostsOf(Me).Count()}／{Era.MostHosts(Me)}", game.NextHost), "軍隊", null, "點一下換看下一支軍隊。兩支軍隊起，每多三座城可以多立一支；推行材官選練再多一支。");
        }

        /* ---- 城的面板 ---- */

        private string Heart(Town t)
        {
            int goal = Era.Goal(t);
            if (Era.Rises(t)) return Alarm($"{t.Mood}，這一季就會叛變");      // 說它會升到多少只會誤導
            string text = goal == t.Mood ? $"{t.Mood}" : $"{t.Mood}，會{(goal > t.Mood ? "升" : "掉")}到 {goal}";
            return Era.Shaky(t) ? Alarm(text + "，快叛變") : Era.Bandits(t) ? Alarm(text + "，鬧盜賊") : text;
        }

        private void TownPanel(Town t)
        {
            bool mine = t.Realm == Me;
            VisualElement body = Head(t.Realm, t.Name, Lords.Name(t.Realm) + (Atlas.Places[t.Place].Kind == PlaceKind.Capital ? "　都城" : ""));
            Explain(Fact(body, "人口", $"{t.People:N0}／{Era.MostPeople(t):N0} 戶"), "人口", null, "每年春天長一次，民心越好長得越快。招兵和補員會用掉人口，農田讓城裡住得下更多人。");
            if (mine) Explain(Fact(body, "民心", Heart(t)), "民心會走向", () => Lines(Era.Causes(t), null).Append(("合計", $"{Era.Goal(t)}")), $"每季慢慢往那個數字走。{(Era.Of(Me).Has(Laws.Bail) ? "有連坐法，不會鬧盜賊" : $"低於 {World.Unrest} 會鬧盜賊")}；低於 {World.Breaking(Era.Of(Me))}，又沒有軍隊守著，就會叛變。");
            if (mine)
            {
                VisualElement r = Row(body);
                r.style.alignItems = Align.Center;
                VisualElement left = Quiet(r);
                left.style.flexGrow = 1; left.style.flexShrink = 1;
                Leader(left, "郡守", t.Keeper, "沒有");
                Mini(r, t.Keeper == null ? "派人" : "換人", MyTurn, () => ShowPick(null, t));
            }
            Explain(Fact(body, "收入", $"每季 {Era.IncomeOf(t)} 金{(Era.Besieged(t) ? "（被圍）" : "")}"), "這座城的收入", () => Lines(Era.Earn(t), "合計"));
            if (mine) Fact(body, "秋收", $"{Era.CropOf(t)} 糧{(Era.Season % 4 == World.Autumn ? "，這一季結束時入倉" : "")}");
            Explain(Fact(body, "守備", $"城牆 {t.Wall} 級，存糧 {t.Stores} 季"), "守軍", () => t.Watch.Where(x => x.N > 0).GroupBy(x => x.Type).Select(g => (Units.Types[g.Key].Name, $"{g.Count()} 隊　{g.Sum(x => x.N)} 人")), "被圍之後，存糧吃完就得出城決戰或投降。");
            if (!mine && World.SiteOf(t) != Yield.None) Fact(body, "出產", Works.Sites[World.SiteOf(t)].Name);
            foreach (Host h in Era.Inside(t))
            {
                Host one = h;
                Mini(body, $"城裡的軍隊：{h.General ?? Clash.Nameless}　{h.Troops.Sum(x => x.N) + h.Guard} 人", true, () => game.PickHost(one.Id)).style.marginTop = 4;
            }
            if (!mine) { Relation(body, t.Realm); return; }
        }

        private static string NameOf(Town t, int kind) => kind == World.Site ? Works.Sites[World.SiteOf(t)].Name : Works.Of(kind).Name;
        private string Gives(Town t, int kind) => (kind == World.Site ? Works.Sites[World.SiteOf(t)].Gives : World.Gives(Era.Of(t.Realm), kind)) + "。";

        /* ---- 國庫、各城 ---- */

        internal void ShowBooks()
        {
            Realm r = Era.Of(Me);
            VisualElement b = Form("國庫", 640, ("關閉", CloseSheet));
            VisualElement two = Row(b), left = Quiet(two), right = Quiet(two);
            left.style.width = 270; left.style.marginRight = 26;
            right.style.flexGrow = 1; right.style.flexBasis = 0;

            Heading(left, "這一季結算");
            void Line(string what, string gold, string grain, Color? color = null)
            {
                VisualElement l = Row(left);
                Pad(l, 2, 0);
                Text(l, what, 15, bold).style.flexGrow = 1;
                foreach (string s in new[] { gold, grain })
                {
                    Label v = Text(l, s, 15, plain);
                    v.style.width = 82;
                    v.style.unityTextAlign = TextAnchor.MiddleRight;
                    if (color is Color c) v.style.color = c;
                }
            }
            Line("", "金", "糧", Gilt);
            Line("現在", $"{r.Gold:N0}", $"{r.Grain:N0}");
            List<(string What, int Gold, int Grain)> book = Era.Ledger(Me);
            foreach ((string what, int g, int f) in book)
            {
                if (World.Shortfall(what)) Line(what, g == 0 ? "" : $"差 {g:N0}", f == 0 ? "" : $"差 {f:N0}", Kit.Hex(0xff8a5a));
                else Line(what, g == 0 ? "" : Signed(g), f == 0 ? "" : Signed(f));
            }
            VisualElement rule = Quiet(left);
            rule.style.height = 1; rule.style.backgroundColor = Rim;
            rule.style.marginTop = rule.style.marginBottom = 4;
            Line("結算後", $"{r.Gold + book.Sum(x => x.Gold):N0}", $"{r.Grain + book.Sum(x => x.Grain):N0}", Gilt);
            Para(left, "補員和開工的錢另外算。", 13, 0).style.opacity = .7f;

            Heading(right, "稅");
            VisualElement taxes = Row(right);
            for (int i = 0; i < World.Taxes.Length; i++)
            {
                int k = i;
                Button o = Choice(taxes, $"{World.Taxes[i]}\n{Era.IncomeAt(Me, i):N0} 金", i == r.Tax, null, () => { game.Did(Era.SetTax(Me, k)); ShowBooks(); });
                o.style.minHeight = 58;
                Enable(o, MyTurn);
            }
            Town worst = Era.TownsOf(Me).OrderBy(Era.Goal).ThenBy(t => t.Place).FirstOrDefault();
            Para(right, $"{(r.Tax == 0 ? "田賦少四分之一，每座城的民心多 12。" : r.Tax == 2 ? "田賦多三成，每座城的民心少 24。" : "民心不增不減。")}{(worst == null ? "" : $"這樣下去，民心最低的是{worst.Name}：現在 {Heart(worst)}。")}", 15, 4).style.marginTop = 6;
            int graft = Era.Graft(Me);
            if (graft > 0) Para(right, $"城多了管不住，每座城少收 {graft}%。官署會減少那座城的貪耗。", 15, 4);

            Heading(right, "糧");
            int lack = Era.Lacks(Me);
            Para(right, $"倉裡 {r.Grain:N0}，最多放 {Era.Barn(Me):N0}。軍隊一季吃 {Era.EatOf(Me):N0}。" + (lack > 0 ? Alarm($"到秋收還差 {lack:N0}。") : "夠吃到秋收。"), 15, 4);
            (double buy, double sell) = World.Grains(r);
            Para(right, $"不夠時自動去買，{buy} 金一糧；買不起，每支軍隊逃掉一成人。放不下的自動賣掉，{(sell < 1 ? "兩糧" : "一糧")}換 1 金。", 15, 0);
        }

        internal void ShowTowns()
        {
            VisualElement b = Form("各城", 760, ("關閉", CloseSheet));
            void Line(string[] cells, Color? color, Town t)
            {
                VisualElement l = Row(b);
                l.style.alignItems = Align.Center;
                Pad(l, 2, 0);
                int[] wide = { 62, 104, 178, 66, 82 };
                for (int i = 0; i < cells.Length; i++)
                {
                    Label c = Text(l, cells[i], 15, i == 0 ? bold : plain);
                    if (i < wide.Length) c.style.width = wide[i]; else c.style.flexGrow = 1;
                    if (color is Color q) c.style.color = q;
                }
                if (t != null) Mini(l, "去看", true, () => { CloseSheet(); LookAt(t); });
            }
            string Doing(Town t)
            {
                if (Era.Besieged(t)) return Alarm("被圍");
                if (t.Building == 0) return t.Queue.Count == 0 ? "沒有" : $"{NameOf(t, t.Queue[0])}，等錢開工";
                return NameOf(t, t.Building) + (t.Queue.Count > 0 ? $"，還排 {t.Queue.Count} 樣" : "");
            }
            Line(new[] { "", "人口", "民心", "收入", "郡守", "施工" }, Gilt, null);
            foreach (Town t in Era.TownsOf(Me).OrderBy(t => Era.Goal(t) < World.Unrest ? 0 : 1).ThenByDescending(Era.IncomeOf))
                Line(new[] { t.Name, $"{t.People:N0}", Heart(t), $"{Era.IncomeOf(t)} 金", t.Keeper?.Name ?? "沒有", Doing(t) }, null, t);
        }

        private void LookAt(Town t) { game.PickTown(t.Place); game.See(World.CellOf(t.Place)); }

        /* ---- 結束這一季之前 ---- */

        /// <summary>該提醒的事，和按了「去看」要看哪裡。</summary>
        private List<(string Text, Action See)> Reminders()
        {
            var left = new List<(string, Action)>();
            string Some(IEnumerable<string> names) { string[] n = names.ToArray(); return string.Join("、", n.Take(4)) + (n.Length > 4 ? $"等 {n.Length} 座" : ""); }
            if (Era.Matter is Tale affair) left.Add(($"「{affair.Title}」還沒決定。就這樣結束的話，朝臣會替你選：{affair.Options[Math.Max(0, Regent.Choose(Era, Me, affair))].Text}", ShowTale));
            Town[] mine = Era.TownsOf(Me).ToArray(), ringed = mine.Where(Era.Besieged).ToArray(), rising = mine.Where(Era.Rises).ToArray(), shaky = mine.Where(Era.Shaky).Except(rising).ToArray();
            if (ringed.Length > 0) left.Add(("被圍的城：" + Some(ringed.Select(t => $"{t.Name}（糧 {t.Stores} 季）")), () => LookAt(ringed[0])));
            if (rising.Length > 0) left.Add(($"這一季結束就會叛變的城：{Some(rising.Select(t => $"{t.Name}（民心 {t.Mood}）"))}。要派軍隊去守，減稅多半來不及", () => LookAt(rising[0])));
            if (shaky.Length > 0) left.Add(($"快叛變的城：{Some(shaky.Select(t => $"{t.Name}（民心 {t.Mood}）"))}。派軍隊去守，或是減稅、蓋官署", () => LookAt(shaky[0])));
            List<(string What, int Gold, int Grain)> book = Era.Ledger(Me);
            if (book.Any(l => l.What == "欠餉")) left.Add(("這一季付不出維護費，士兵會逃掉一成", ShowBooks));
            else if (book.Any(l => l.What == "缺糧")) left.Add(("這一季的糧不夠吃，也買不起，士兵會逃掉一成", ShowBooks));
            else if (book.FirstOrDefault(l => l.What == "買糧") is var buy && buy.Gold != 0) left.Add(($"糧吃完了，這一季要花 {-buy.Gold} 金買糧", ShowBooks));
            if (book.All(l => !World.Shortfall(l.What)) && Era.Season % 4 == 0 && Era.Lacks(Me) is int lack && lack > 0) left.Add(($"照現在的軍隊，糧撐不到秋收，還差 {lack:N0}。可以蓋糧倉、農田，或先存錢買", ShowBooks));
            Host[] thin = Era.HostsOf(Me).Where(h => h.Supply + Era.Ration(h) < World.Thin && Era.TownAt(h) == null).ToArray();
            if (thin.Length > 0) left.Add(($"快斷糧的軍隊：{string.Join("、", thin.Select(h => $"{h.General ?? Clash.Nameless}（{h.Supply}）"))}", () => { game.PickHost(thin[0].Id); game.See(thin[0].Cell); }));
            Host[] idle = game.Idle.Where(h => h.Troops.Count > 0 && Era.Realms.Any(r => !r.Dead && Era.AtWar(Me, r.Id))).ToArray();
            if (idle.Length > 0) left.Add(($"{idle.Length} 支軍隊還沒動：{string.Join("、", idle.Select(h => h.General ?? Clash.Nameless))}", () => { game.PickHost(idle[0].Id); game.See(idle[0].Cell); }));
            int gold = Era.Of(Me).Gold;
            if (gold >= 400)      // 錢不多時不要每季都念
            {
                Town[] bare = mine.Where(t => t.Building == 0 && t.Queue.Count == 0 && !Era.Besieged(t) && Works.All.Any(k => Era.Bars(t, k.Kind) == null && Era.PriceOf(t, k.Kind).Gold <= gold)).ToArray();
                if (bare.Length > 0) left.Add(($"沒在蓋東西的城：{Some(bare.Select(t => t.Name))}", () => { hiring = false; LookAt(bare[0]); }));
            }
            left.AddRange(Staff());
            left.AddRange(Envoys());
            left.AddRange(Edicts());
            if (Era.Asks.Count > 0) left.Add(($"{string.Join("、", Era.Asks.Select(d => Lords.Name(d.From)))}有提議，還沒答覆", () => AskDeal(new string[0])));
            return left;
        }
    }
}
