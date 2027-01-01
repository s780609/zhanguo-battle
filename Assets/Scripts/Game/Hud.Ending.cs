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
    /// <summary>結局的表單，和「大事」那張表：近來的消息、大事年表、各國的興衰、戰績。</summary>
    internal sealed partial class Hud
    {
        /* ---- 各國的興衰：一年一片，照各國的城數疊起來，像一卷竹簡 ---- */

        /// <summary>從下往上疊的順序。玩家的國家搬到最底下，其餘照這個順序，相鄰的兩色色弱的人也分得開。</summary>
        private static readonly string[] Stack = { "zhao", "qin", "chu", "qi", "han", "wei", "yan" };

        /// <summary>自己畫的一塊：只有長方形。</summary>
        private sealed class Plot : VisualElement
        {
            private readonly List<Vertex> points = new List<Vertex>();
            private readonly Action<Plot> paint;

            public Plot(Action<Plot> paint)
            {
                this.paint = paint;
                generateVisualContent += Draw;
            }

            public void Box(float x, float y, float w, float h, Color32 c)
            {
                void P(float px, float py) => points.Add(new Vertex { position = new Vector3(px, py, Vertex.nearZ), tint = c });
                P(x, y + h); P(x, y); P(x + w, y); P(x + w, y + h);
            }

            private void Draw(MeshGenerationContext m)
            {
                points.Clear();
                paint(this);
                if (points.Count == 0) return;
                MeshWriteData d = m.Allocate(points.Count, points.Count / 4 * 6);
                foreach (Vertex p in points) d.SetNextVertex(p);
                for (int i = 0; i < points.Count; i += 4) foreach (int k in new[] { 0, 1, 2, 2, 3, 0 }) d.SetNextIndex((ushort)(i + k));
            }
        }

        /// <summary>深色底上寫白字，淺色底上寫黑字。</summary>
        private static Color InkOn(int ground)
        {
            Color c = Kit.Hex(ground);
            return c.r * .3f + c.g * .59f + c.b * .11f > .56f ? Kit.Hex(0x1b0f0e) : Color.white;
        }

        /// <summary>左邊是圖，右邊是各國的城數；指到哪一年，右邊就換成那一年的。</summary>
        private void Ages(VisualElement parent, float wide, float tall)
        {
            string[] order = Stack.Where(r => r != Me).Prepend(Me).Append(Lords.Rebels).ToArray();      // 最上面是小國，叛民也算在裡面
            List<Year> years = Era.Years.ToList();
            if (years.Count == 0 || years[years.Count - 1].Season != Era.Season) years.Add(Era.Census());
            int first = years[0].Season, span = Math.Max(124, years[years.Count - 1].Season + 4 - first), all = Era.Towns.Count, look = -1;
            float unit = tall / all, each = 4f * wide / span;
            int Of(Year y, string r) => y.Towns[r == Lords.Rebels ? States.Order.Length : Array.IndexOf(States.Order, r)];
            float X(int season) => (season - first) * wide / span;
            float End(int i) => i + 1 < years.Count ? X(years[i + 1].Season) : X(years[i].Season) + each;
            float Gap(int i) => End(i) - X(years[i].Season) > 7 ? 2 : 0;

            VisualElement row = Row(parent);
            VisualElement left = Quiet(row);
            left.style.width = 36; left.style.height = tall + 22;
            for (int v = 0; v <= all; v += 10)
            {
                Label l = Text(left, v + 10 > all ? $"{v} 城" : $"{v}", 12, plain);
                l.style.position = Position.Absolute;
                l.style.right = 7; l.style.top = tall - v * unit - 9;
                l.style.opacity = .7f;
            }
            var plot = new Plot(p =>
            {
                p.Box(0, tall, wide, 1, Rim);
                for (int i = 0; i < years.Count; i++)
                {
                    float x = X(years[i].Season), w = End(i) - x - Gap(i), y = tall;
                    foreach (string r in order)
                    {
                        float h = Of(years[i], r) * unit;
                        if (h <= 0) continue;
                        y -= h;
                        Color c = Kit.Hex(RealmProps.Band(r));
                        c.a = look < 0 || look == i ? 1 : .42f;
                        p.Box(x, y + 1, w, h - 2, c);      // 上下各讓一點，兩段之間露出底色
                    }
                }
            });
            Add(row, plot);
            plot.style.width = wide; plot.style.height = tall + 22; plot.style.flexShrink = 0;
            int step = new[] { 1, 2, 5, 10, 20, 50, 100 }.First(s => span / 4 / s <= 7 || s == 100);
            for (int year = (350 - first / 4) / step * step; year > 0 && (350 - year) * 4 < first + span; year -= step)
            {
                Label l = Text(plot, $"前 {year}", 12, plain);
                l.style.position = Position.Absolute;
                l.style.left = X((350 - year) * 4) + each / 2 - 30; l.style.width = 60; l.style.top = tall + 4;
                l.style.unityTextAlign = TextAnchor.UpperCenter;
                l.style.opacity = .7f;
            }
            foreach (string r in order.Where(r => r != Lords.Rebels))      // 國名寫在最厚的那一年
            {
                int most = years.Max(y => Of(y, r));
                int[] thick = Enumerable.Range(0, years.Count).Where(i => Of(years[i], r) == most && End(i) - X(years[i].Season) > 15).ToArray();
                if (most * unit < 19 || thick.Length == 0) continue;
                int at = thick[thick.Length / 2];
                float under = order.TakeWhile(o => o != r).Sum(o => Of(years[at], o)) * unit;
                Label l = Text(plot, Lords.Name(r), 14, serif);
                l.style.position = Position.Absolute;
                l.style.left = X(years[at].Season); l.style.width = End(at) - X(years[at].Season) - Gap(at);
                l.style.top = tall - under - most * unit / 2 - 10;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.color = InkOn(RealmProps.Band(r));
            }

            VisualElement key = Quiet(row);
            key.style.width = 172; key.style.marginLeft = 16;
            Label when = Text(key, "", 15, bold);
            when.style.color = Gilt;
            when.style.marginBottom = 5;
            var counts = new List<(string Realm, Label Now)>();
            foreach (string r in order.Reverse())      // 和圖上由上往下一樣
            {
                VisualElement line = Row(key);
                line.style.alignItems = Align.Center;
                line.style.height = 25;
                Label chip = Text(line, r == Lords.Rebels ? "小國" : Lords.Name(r), 14, serif);
                chip.style.width = 38;
                chip.style.marginRight = 10;
                chip.style.backgroundColor = Kit.Hex(RealmProps.Band(r));
                chip.style.color = InkOn(RealmProps.Band(r));
                chip.style.unityTextAlign = TextAnchor.MiddleCenter;
                Round(chip, 3);
                Label n = Text(line, "", 15, bold);
                n.style.width = 56;
                if (r == Me) n.style.color = Gilt;
                Text(line, $"{(first == 0 ? "開局" : "起初")} {Of(years[0], r)}", 13, plain).style.opacity = .7f;
                counts.Add((r, n));
            }
            void Look(int i)
            {
                look = i;
                Year y = years[i < 0 ? years.Count - 1 : i];
                when.text = Wide($"{(i >= 0 ? "" : Era.End == Ending.None ? "現在　" : "最後　")}{World.DateOf(y.Season)}");
                foreach ((string r, Label n) in counts) n.text = Of(y, r) == 0 && r != Lords.Rebels ? "亡國" : $"{Of(y, r)} 城";
                plot.MarkDirtyRepaint();
            }
            plot.pickingMode = PickingMode.Position;
            plot.RegisterCallback<PointerMoveEvent>(e =>
            {
                float season = first + e.localPosition.x * span / wide;
                int i = season >= years[years.Count - 1].Season + 4 ? -1 : years.FindLastIndex(y => y.Season <= season);
                if (i != look) Look(i);
            });
            plot.RegisterCallback<PointerLeaveEvent>(_ => Look(-1));
            Look(-1);
        }

        /* ---- 大事 ---- */

        private int newsPage;

        internal void ShowNews() => ShowNews(newsPage);

        internal void ShowNews(int page)
        {
            newsPage = page;
            VisualElement b = Form("大事", 840, ("關閉", CloseSheet));
            VisualElement tabs = Row(b);
            tabs.style.marginBottom = 10;
            string[] names = { "近來的消息", "大事年表", "各國的興衰" };
            for (int i = 0; i < names.Length; i++)
            {
                int one = i;
                Button t = Mini(tabs, names[i], true, () => ShowNews(one));
                t.style.flexGrow = 1; t.style.flexBasis = 0;
                Pressed(t, page == i);
            }
            if (page == 2)
            {
                Para(b, "一年一片，照各國的城數疊起來。指著哪一年，右邊就寫那一年的城數。", 14, 12).style.opacity = .8f;
                Ages(b, 560, 240);
                Heading(b, "戰績");
                Record(b);
            }
            else Dated(b, Enumerable.Reverse(page == 0 ? Era.News : Era.Epic), page == 0 ? "還沒有大事。" : "還沒有值得寫進史書的事。");
        }

        private void Dated(VisualElement parent, IEnumerable<(int Season, string Text)> lines, string none)
        {
            bool any = false;
            foreach ((int season, string text) in lines) { any = true; Para(parent, $"{Tint(World.DateOf(season))}　{text}", 15, 5); }
            if (!any) Para(parent, none, 15, 0);
        }

        /// <summary>這一局打得怎麼樣。</summary>
        private void Record(VisualElement parent)
        {
            Fact(parent, "歷時", $"{World.DateOf(0)}到{World.DateOf(Era.Season)}");
            Fact(parent, "打仗", $"贏 {Era.Won} 場，輸 {Era.Lost} 場");
            Fact(parent, "城", $"得到 {Era.Took} 座，失去 {Era.Gave} 座");
            Fact(parent, "變法", $"推行了 {World.LawsOf(Era.Of(Me)).Count()} 條");
            Fact(parent, "首功", Era.Star == null ? "還沒有人立功" : $"{Era.Star}，功勞 {Era.StarMerit}");
            Fact(parent, "敵將", Foe(Era.Skill));
        }

        private static string Foe(Skill s) => s == Skill.Easy ? "平庸" : s == Skill.Hard ? "名將" : "老練";

        /* ---- 結局 ---- */

        public void RealmEnd(Ending e)
        {
            (string title, string text) = Epilogue.Of(Era);
            var buttons = new List<(string, Action)> { ("回主選單", game.ToMenu) };
            if (e == Ending.Hegemon || e == Ending.TimeUp) buttons.Add(("繼續打下去", () => { Era.Onward = true; CloseSheet(); game.Resume(); }));
            VisualElement b = Form(title, 1060, buttons.ToArray());
            Para(b, text, 17, 14);
            VisualElement row = Row(b);
            Ages(row, 560, 236);
            VisualElement right = Quiet(row);
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0;
            right.style.marginLeft = 14;
            Record(right);
            Heading(b, "大事年表");
            Dated(Scroller(b, "結局"), Era.Epic, "沒有值得寫進史書的事。");
            b[b.childCount - 1].style.maxHeight = 168;
        }
    }
}
