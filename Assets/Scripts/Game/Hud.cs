using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>戰鬥中的介面：上方兵力條、名牌、部隊資料、下方名牌列和指令。選單在 Menus.cs。</summary>
    internal sealed partial class Hud
    {
        private static readonly Color Lacquer = Kit.Hex(0x1b0f0e), Lacquer2 = Kit.Hex(0x33191a), Cinnabar = Kit.Hex(0xc9341d), Gilt = Kit.Hex(0xe2bd74), Pale = Kit.Hex(0xf7ecd6), Rim = Kit.Hex(0x7a4a35), Gone = Kit.Hex(0x5b5150), Glass = Kit.Hex(0x1b0f0e, .9f);

        /// <summary>一個介面像素是幾個螢幕像素。</summary>
        public float Scale { get; private set; } = 1;

        private readonly ZhanguoGame game;
        private readonly PanelSettings panel;
        private readonly Font plain = Kit.Font("NotoSansTC-Regular"), bold = Kit.Font("NotoSansTC-Bold"), serif = Kit.Font("NotoSerifTC-Black");
        private readonly VisualElement root, tagLayer, box, info, keys, top, bar, barFill, hud, cards;
        private readonly Label left, right, say;
        private readonly Button main, hold, run, pause, fast, help, quality, again, menu, screen;
        private readonly List<Tag> tags = new List<Tag>();
        private readonly List<CardView> cardViews = new List<CardView>();
        private readonly Texture2D sword;
        private bool swordShown;
        private string infoText;

        private sealed class Tag { public Unit U; public VisualElement Box, Cloth, Bar; public Label Text; public Rect At; public Vector2 Want; public float Up; public bool On; }
        private sealed class CardView { public Unit U; public Button Box; public Label State; public VisualElement Bar; }

        public Hud(ZhanguoGame game, GameObject on)
        {
            this.game = game;
            panel = UnityEngine.Object.Instantiate(Kit.Panel());
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            var doc = on.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            root = doc.rootVisualElement;
            root.style.position = Position.Absolute;
            Fill(root);
            Font(root, plain, 16);
            root.style.color = Pale;

            VisualElement field = Add(root, new VisualElement());      // 戰場：收所有沒點到介面的指標
            Fill(field);
            game.Controls.Listen(field);

            tagLayer = Quiet(root);
            Fill(tagLayer);
            tagLayer.style.overflow = Overflow.Hidden;
            box = Quiet(root);
            box.style.position = Position.Absolute;
            box.style.backgroundColor = new Color(1, 1, 1, .12f);
            Border(box, 1.5f, Color.white);
            info = Quiet(root);
            info.style.position = Position.Absolute;
            info.style.left = 12; info.style.top = 96; info.style.width = 214;
            info.style.backgroundColor = Glass;
            Round(info, 6);
            info.style.overflow = Overflow.Hidden;

            top = Quiet(root);
            top.style.position = Position.Absolute;
            top.style.left = 0; top.style.right = 0; top.style.top = 0;
            Pad(top, 10, 12);
            top.style.alignItems = Align.Center;
            VisualElement meter = Quiet(top);
            meter.style.width = Length.Percent(100); meter.style.maxWidth = 520;
            meter.style.backgroundColor = Glass;
            Round(meter, 6);
            Pad(meter, 7, 12);
            VisualElement ends = Row(meter);
            ends.style.justifyContent = Justify.SpaceBetween;
            left = Text(ends, "", 15, bold);
            right = Text(ends, "", 15, bold);
            bar = Quiet(meter);
            bar.style.height = 9; bar.style.marginTop = 4;
            bar.style.overflow = Overflow.Hidden;
            Round(bar, 3);
            barFill = Quiet(bar);
            barFill.style.height = 9;
            say = Text(top, "", 15, plain);
            say.style.marginTop = 8; say.style.maxWidth = 520;
            say.style.backgroundColor = Kit.Hex(0x1b0f0e, .85f);
            say.style.whiteSpace = WhiteSpace.Normal;
            say.style.unityTextAlign = TextAnchor.MiddleCenter;
            Round(say, 6);
            Pad(say, 7, 14);

            hud = Add(root, new VisualElement { pickingMode = PickingMode.Ignore });
            hud.style.position = Position.Absolute;
            hud.style.left = 0; hud.style.right = 0; hud.style.bottom = 0;
            Pad(hud, 8, 10);
            hud.style.alignItems = Align.Center;
            hud.style.backgroundImage = Fade(0, .8f, .24f);
            cards = Row(hud);
            cards.pickingMode = PickingMode.Position;
            cards.style.width = Length.Percent(100); cards.style.maxWidth = 860;
            VisualElement acts = Row(hud);
            acts.style.flexWrap = Wrap.Wrap;
            acts.style.justifyContent = Justify.Center;
            acts.style.marginTop = 4;
            Button Act(string text, Action click)
            {
                Button b = Btn(acts, text, () => { click(); Refresh(); });
                Margin(b, 3);
                return b;
            }
            main = Act("放箭", game.MainOrder);
            main.style.backgroundColor = Cinnabar;
            Border(main, 1, Kit.Hex(0xf08a5c));
            main.style.fontSize = 18;
            main.style.paddingLeft = main.style.paddingRight = 22;
            hold = Act("固守", game.Hold);
            run = Act("跑步", game.Run);
            pause = Act("暫停", () => game.Paused = !game.Paused);
            fast = Act("1 倍速", () => game.Rate = game.Rate == 1 ? 2 : game.Rate == 2 ? .5 : 1);
            help = Act("操作說明", ShowKeys);
            quality = Act("畫質：高", () => game.SetQuality(!game.High));
            screen = Act("全螢幕", game.FullScreen);
            again = Act("重新開始", game.Begin);
            menu = Act("主選單", Menu);

            keys = Quiet(root);
            keys.style.position = Position.Absolute;
            keys.style.left = 12; keys.style.right = 12; keys.style.top = Length.Percent(24);
            keys.style.alignItems = Align.Center;
            MakeMenus();
            sword = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            sword.LoadRawTextureData(Resources.Load<TextAsset>("Art/sword").bytes);
            sword.Apply();
            Resize();
        }

        /* ---- 小工具 ---- */

        private static T Add<T>(VisualElement parent, T e) where T : VisualElement { parent.Add(e); return e; }
        private static VisualElement Quiet(VisualElement parent) => Add(parent, new VisualElement { pickingMode = PickingMode.Ignore });

        private static VisualElement Row(VisualElement parent)
        {
            VisualElement e = Quiet(parent);
            e.style.flexDirection = FlexDirection.Row;
            e.style.flexShrink = 0;
            return e;
        }

        private static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.right = e.style.top = e.style.bottom = 0;
        }

        private static void Font(VisualElement e, Font font, float size)
        {
            e.style.unityFontDefinition = FontDefinition.FromFont(font);
            e.style.fontSize = size;
        }

        private static void Pad(VisualElement e, float v, float h)
        {
            e.style.paddingTop = e.style.paddingBottom = v;
            e.style.paddingLeft = e.style.paddingRight = h;
        }

        private static void Margin(VisualElement e, float m) => e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = m;

        private static void Round(VisualElement e, float r) => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

        private static void Border(VisualElement e, float w, Color c)
        {
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = w;
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = c;
        }

        private static void Visible(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        private static Label Text(VisualElement parent, string text, float size, Font font)
        {
            var l = Add(parent, new Label(text) { pickingMode = PickingMode.Ignore });
            Font(l, font, size);
            l.style.flexShrink = 0;
            Margin(l, 0);
            Pad(l, 0, 0);
            return l;
        }

        private Button Btn(VisualElement parent, string text, Action click)
        {
            var b = Add(parent, new Button(click) { text = text, focusable = false });
            Font(b, bold, 16);
            b.style.color = Pale;
            b.style.backgroundColor = Lacquer2;
            b.style.minHeight = 44;
            b.style.flexShrink = 0;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            Margin(b, 0);
            Pad(b, 4, 13);
            Border(b, 1, Rim);
            Round(b, 5);
            return b;
        }

        private static void Pressed(Button b, bool on)
        {
            b.style.backgroundColor = on ? Gilt : Lacquer2;
            b.style.color = on ? Lacquer : Pale;
        }

        private static void Enable(Button b, bool on)
        {
            b.SetEnabled(on);
            b.style.opacity = on ? 1 : .4f;
        }

        /// <summary>由上到下從透明變成深漆色的底。start 之前全透明，在 mid 處達到 dark，最底全黑。</summary>
        private static Texture2D Fade(float start, float dark, float mid)
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
            {
                float k = 1 - i / 63f;
                t.SetPixel(0, i, Kit.Hex(0x1b0f0e, k < start ? 0 : k < mid ? Mathf.InverseLerp(start, mid, k) * dark : Mathf.Lerp(dark, 1, Mathf.InverseLerp(mid, 1, k))));
            }
            t.Apply();
            return t;
        }

        private static string Tint(string text) => $"<color=#E2BD74>{text}</color>";

        /* ---- 版面 ---- */

        /// <summary>介面照視窗大小縮放，4K 螢幕上字才不會太小。</summary>
        public void Resize()
        {
            Scale = Mathf.Clamp(Mathf.Min(Screen.height / 860f, Screen.width / 1080f), .6f, 4);
            if (!Mathf.Approximately(panel.scale, Scale)) panel.scale = Scale;
        }

        /// <summary>每場開始時重建名牌。</summary>
        public void Muster()
        {
            tagLayer.Clear();
            tags.Clear();
            foreach (Unit u in game.W.Units)
            {
                // 一面旗：左邊是杆，右邊是旗面（兵種的頭一個字、士氣），底下是名字和人數
                VisualElement o = Quiet(tagLayer);
                o.style.position = Position.Absolute;
                o.style.left = o.style.top = 0;
                o.style.width = TagWide; o.style.height = TagHigh;
                o.style.alignItems = Align.Center;
                o.style.translate = new Translate(-9999, 0);
                VisualElement cloth = Quiet(o);
                cloth.style.width = 46; cloth.style.height = 36;
                cloth.style.justifyContent = Justify.Center;
                cloth.style.borderTopRightRadius = cloth.style.borderBottomRightRadius = 5;
                Label big = Text(cloth, u.Name.Substring(0, 1), 21, bold);
                big.style.color = Color.white;
                big.style.unityTextAlign = TextAnchor.MiddleCenter;
                big.style.marginBottom = 3;
                VisualElement b = Quiet(cloth);
                b.style.position = Position.Absolute;
                b.style.left = b.style.bottom = 0;
                b.style.height = 4;
                b.style.backgroundColor = Gilt;
                VisualElement pole = Quiet(o);
                pole.style.position = Position.Absolute;
                pole.style.left = (TagWide - 46) / 2 - 3; pole.style.top = -4;
                pole.style.width = 3; pole.style.height = 44;
                pole.style.backgroundColor = Kit.Hex(0xc9a24e);
                Label l = Text(o, "", 12, bold);
                l.style.color = Color.white;
                l.style.backgroundColor = Kit.Hex(0x140b0a, .72f);
                l.style.paddingLeft = l.style.paddingRight = 4;
                Round(l, 3);
                tags.Add(new Tag { U = u, Box = o, Cloth = cloth, Text = l, Bar = b });
            }
            cards.Clear();
            cardViews.Clear();
            List<Unit> mine = game.Mine.ToList();
            Button all = Btn(cards, "全", () =>
            {
                List<Unit> live = game.Mine.Where(u => u.Live).ToList();
                if (game.Picked.Count == live.Count) game.Selected.Clear(); else game.Only(live);
                Refresh();
            });
            all.style.paddingLeft = all.style.paddingRight = 7;
            for (int i = 0; i < mine.Count; i++)
            {
                Unit u = mine[i];
                Button c = Btn(cards, "", null);
                c.RegisterCallback<ClickEvent>(e => { game.Controls.Card(u, e.shiftKey || e.ctrlKey); Refresh(); });
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.flexShrink = 1; c.style.minWidth = 0;
                c.style.minHeight = 56;
                c.style.marginLeft = 5;
                c.style.justifyContent = Justify.Center;
                c.style.overflow = Overflow.Hidden;
                Pad(c, 3, 0);
                Label name = Text(c, u.Name, 14, bold), state = Text(c, "", 13, plain);
                name.style.color = state.style.color = Color.white;
                name.style.unityTextAlign = state.style.unityTextAlign = TextAnchor.MiddleCenter;
                Label number = Text(c, (i + 1).ToString(), 12, plain);
                number.style.position = Position.Absolute;
                number.style.left = 4; number.style.top = 1;
                number.style.opacity = .8f;
                number.style.color = Color.white;
                VisualElement b = Quiet(c);
                b.style.position = Position.Absolute;
                b.style.left = b.style.bottom = 0;
                b.style.height = 4;
                b.style.backgroundColor = Gilt;
                cardViews.Add(new CardView { U = u, Box = c, State = state, Bar = b });
            }
        }

        public void Fight()
        {
            Visible(menus, false);
            Visible(top, true);
            Visible(hud, true);
            Visible(keys, false);
            Refresh();
        }

        /* ---- 更新 ---- */

        public void Refresh()
        {
            Battle w = game.W;
            bool sprung = w.Sprung, any = game.Picked.Count > 0;
            main.text = sprung ? "全軍出擊" : "放箭";
            Enable(hold, any);
            Enable(run, any);
            Pressed(run, game.Picked.Any(u => u.Run && (u.Goal != null || u.Foe != null)));
            Pressed(pause, game.Paused);
            pause.text = game.Paused ? "繼續" : "暫停";
            Pressed(fast, game.Rate != 1);
            fast.text = $"{game.Rate} 倍速";
            quality.text = "畫質：" + (game.High ? "高" : "低");
            screen.text = Screen.fullScreen ? "視窗" : "全螢幕";
            foreach (Button b in new[] { help, quality, screen, again, menu }) Visible(b, game.Paused);
            if (!game.Paused) Visible(keys, false);

            string a = game.Scen.Names[0], z = game.Scen.Names[1];
            int foes = w.Tick > 0 ? w.Alive[1] : w.Total[1], ours = w.Tick > 0 ? w.Alive[0] : w.Total[0];
            string Merit(int s) => w.Units.Any(u => u.Side == s && u.State == "qin") ? $"<size=13> 軍功 +{Math.Min(10, w.Merit[s] / 16)} </size>" : "";
            left.text = sprung ? $"{a} {ours}{Merit(0)}" : $"已入伏 {w.Trapped} 人";
            right.text = sprung ? $"{Merit(1)}{foes} {z}" : $"<size=13>魏軍共 {w.Total[1]} 人</size>";
            barFill.style.width = Length.Percent((sprung ? ours / (float)Math.Max(1, ours + foes) : w.Trapped / (float)w.Total[1]) * 100);
            barFill.style.backgroundColor = sprung ? Kit.Hex(Palette.Of[game.Scen.States[0]].Cloth) : Gilt;
            bar.style.backgroundColor = sprung ? Kit.Hex(Palette.Of[game.Scen.States[1]].Cloth) : Kit.Hex(0x5a4340);

            string t = game.MessageTime > 0 ? game.Message : Hint(w);
            Visible(say, t != null);
            say.text = t ?? "";
            foreach (CardView c in cardViews)
            {
                Unit u = c.U;
                int n = u.Men.Count;
                bool on = game.Selected.Contains(u);
                Border(c.Box, 2, on ? Color.white : Color.clear);
                c.Box.style.backgroundColor = u.Rout || n == 0 ? Gone : Kit.Hex(Palette.Of[u.State].Ui);
                c.State.text = n == 0 ? "離場" : u.Rout ? "潰逃" : u.Hidden ? $"埋伏 {n}" : u.Morale < Pace.Waver ? $"動搖 {n}" : u.Break > 0 ? $"脫戰 {n}" : u.Busy > 2 ? $"交戰 {n}" : u.T.Range > 0 && u.Ammo <= 0 ? $"箭盡 {n}" : w.Map.Wood(u.Cx, u.Cz) > .5 ? $"林中 {n}" : n.ToString();
                c.Bar.style.width = Length.Percent(n > 0 ? (float)u.Morale : 0);
            }
            Info();
            Rect? r = game.Controls.Box;
            Visible(box, r != null);
            Cursor();
        }

        private string Hint(Battle w)
        {
            if (game.Paused) return "暫停中，可以照常下令。";
            if (game.Scen.Field) return null;
            Unit head = w.Units.First(u => u.General == "龐涓");
            if (!w.Sprung) return head.Cz > 22 ? "龐涓快到白樹下了，再往前就會撞見堵口的戟兵！" : w.Trapped > w.Total[1] * .12 ? "前鋒已經入谷，後隊還在外面。再等等？" : "魏軍正沿山道走來。先別動，他們還沒發現你。";
            return !game.Attacked && w.Units.Any(u => u.Side == 1 && u.Wait <= 0 && u.Live) ? "魏軍開始反撲。按「全軍出擊」，或自己派兵擋住他們。" : null;
        }

        private void Info()
        {
            List<Unit> us = game.Picked;
            Unit u = game.Hover != null && game.Hover.Men.Count > 0 ? game.Hover : us.LastOrDefault();
            bool on = u != null;
            Visible(info, on);
            if (!on) return;
            UnitType t = u.T;
            (int hire, int keep) = Units.Cost[u.Type];
            var rows = new List<(string, string)> { ("攻擊", $"{t.Atk}"), ("防禦", $"{t.Def}"), ("減傷", $"{Math.Round(t.Armor * 100)}%"), ("速度", $"{t.Speed}") };
            if (t.Range > 0) { rows.Add(("射程", $"{t.Range}")); rows.Add(("箭", $"{Math.Max(0, u.Ammo)}")); }
            rows.Add(("士氣", $"{Math.Round(u.Morale)}"));
            rows.Add(("體力", u.Spent ? "力竭" : u.Tired < .3 ? "充沛" : u.Tired < .6 ? "微喘" : "疲憊"));
            rows.Add(("招募", $"{hire}"));
            rows.Add(("維護", $"{keep}"));
            string title = $"{game.Scen.Names[u.Side]} {u.Name}", count = $"{u.Men.Count} / {u.N0}", about = u.General != null ? "親衛重甲耐打，主將還在就幾乎不退。主將陣亡，全軍士氣大跌。" : Units.About[u.Type];
            string also = us.Count > 1 && u != game.Hover ? $"共選取 {us.Count} 隊" : "", all = title + count + also + string.Concat(rows.Select(r => r.Item1 + r.Item2));
            if (infoText == all) return;
            infoText = all;
            info.Clear();
            VisualElement head = Row(info);
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.backgroundColor = Kit.Hex(Palette.Of[u.State].Ui);
            Pad(head, 5, 10);
            Text(head, title, 15, bold).style.color = Color.white;
            Text(head, count, 15, bold).style.color = Color.white;
            Label p = Text(info, about, 14, plain);
            p.style.whiteSpace = WhiteSpace.Normal;
            Pad(p, 6, 10);
            VisualElement grid = Row(info);
            grid.style.flexWrap = Wrap.Wrap;
            Pad(grid, 0, 10);
            grid.style.paddingBottom = 8;
            for (int i = 0; i < rows.Count; i++)
            {
                VisualElement cell = Row(grid);
                cell.style.width = 90;
                cell.style.marginRight = i % 2 == 0 ? 14 : 0;
                cell.style.justifyContent = Justify.SpaceBetween;
                Text(cell, rows[i].Item1, 14, plain).style.color = Gilt;
                Text(cell, rows[i].Item2, 14, plain);
            }
            if (also.Length > 0) { Label m = Text(info, also, 14, plain); Pad(m, 0, 10); m.style.paddingBottom = 6; }
        }

        /// <summary>選了部隊又指著敵軍，游標變成劍。</summary>
        private void Cursor()
        {
            bool on = game.Hover != null && game.Hover.Side == 1 && game.Selected.Count > 0;
            if (on == swordShown) return;
            swordShown = on;
            UnityEngine.Cursor.SetCursor(on ? sword : null, new Vector2(2, 2), CursorMode.Auto);
        }

        /// <summary>每幀：把名牌移到部隊頭上，畫出框選範圍。</summary>
        public void Tags()
        {
            Rect? r = game.Controls.Box;
            Visible(box, r != null);
            if (r != null)
            {
                box.style.left = r.Value.x; box.style.top = r.Value.y;
                box.style.width = r.Value.width; box.style.height = r.Value.height;
            }
            float w = Screen.width / Scale, h = Screen.height / Scale;
            var seen = new List<Tag>();
            foreach (Tag t in tags)
            {
                Unit u = t.U;
                t.On = u.Men.Count > 0 && game.Phase == Phase.Play && game.ToScreen(u.Cx, game.W.Map.Height(u.Cx, u.Cz) + M.Mix(5, 7.4, game.Rig.Near), u.Cz, out t.Want) && t.Want.x > -30 && t.Want.x < w + 30 && t.Want.y > 76 && t.Want.y < h;
                Visible(t.Box, t.On);
                if (t.On) seen.Add(t); else t.Up = 0;
            }
            double[] up = Spread.Up(seen.ConvertAll(t => ((double)t.Want.x, (double)t.Want.y)).ToArray(), TagWide, TagHigh + 3);
            for (int i = 0; i < seen.Count; i++)
            {
                Tag t = seen[i];
                Unit u = t.U;
                t.Up = Mathf.Lerp(t.Up, (float)up[i], .2f);      // 慢慢讓開，不要跳來跳去
                t.At = new Rect(t.Want.x - TagWide / 2, t.Want.y - t.Up - TagHigh, TagWide, TagHigh);
                t.Box.style.translate = new Translate(t.At.x, t.At.y);
                t.Text.text = u.Name + (u.Rout ? " 潰逃" : u.Morale < Pace.Waver ? $" 動搖 {u.Men.Count}" : $" {u.Men.Count}");
                t.Cloth.style.backgroundColor = u.Rout ? Gone : Kit.Hex(Palette.Of[u.State].Ui);
                Border(t.Cloth, 2, game.Selected.Contains(u) ? Color.white : u == game.Hover ? Gilt : u.Side == 1 ? Kit.Hex(0xe8432a) : Kit.Hex(0x140b0a, .8f));
                t.Bar.style.width = Length.Percent((float)u.Morale);
            }
        }

        private const float TagWide = 74, TagHigh = 56;

        /// <summary>這一點落在哪一隊頭上的旗。旗子比人好點，所以優先。</summary>
        public Unit FlagAt(Vector2 p)
        {
            if (game.Phase != Phase.Play) return null;
            foreach (Tag t in tags) if (t.On && !t.U.Rout && t.At.Contains(p)) return t.U;
            return null;
        }
    }
}
