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
        private readonly VisualElement root, tagLayer, box, info, keys, top, meter, bar, barFill, hud, cards;
        private readonly Label left, right, say;
        private readonly Button main, pause, fast, help, quality, again, menu, screen;
        private readonly List<Tag> tags = new List<Tag>();
        private readonly List<CardView> cardViews = new List<CardView>();
        private readonly Texture2D sword, hand;
        private Cue cue;
        private string infoText;

        private sealed class Tag { public Unit U; public VisualElement Box, Cloth, Rag, Bar, Glow; public Label Text; public Rect At; public Vector2 Want; public float Up, Size = Small; public bool On, Big; }
        private sealed class CardView { public Unit U; public Card Card; }

        public Hud(ZhanguoGame game, GameObject on)
        {
            this.game = game;
            panel = UnityEngine.Object.Instantiate(Kit.Panel());
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            var doc = on.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            root = doc.rootVisualElement;
            Scroll.Warm();
            WarmCards();
            root.style.position = Position.Absolute;
            Fill(root);
            Font(root, plain, 16);
            root.style.color = Pale;

            VisualElement field = Add(root, new VisualElement());      // 戰場：收所有沒點到介面的指標
            Fill(field);
            game.Controls.Listen(field);
            MakeRealm();
            MakeOld();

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
            MakeTheater();

            top = Quiet(root);
            top.style.position = Position.Absolute;
            top.style.left = 0; top.style.right = 0; top.style.top = 0;
            Pad(top, 10, 12);
            top.style.alignItems = Align.Center;
            meter = Quiet(top);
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

            MakeWarBar();

            hud = Add(root, new VisualElement { pickingMode = PickingMode.Ignore });
            hud.style.position = Position.Absolute;
            hud.style.left = 0; hud.style.right = 0; hud.style.bottom = 0;
            Pad(hud, 8, 10);
            hud.style.alignItems = Align.Center;
            hud.style.backgroundImage = Fade(0, .8f, .24f);
            cards = Row(hud);
            cards.pickingMode = PickingMode.Position;
            cards.style.width = Length.Percent(100);
            cards.style.justifyContent = Justify.Center;
            cards.style.alignItems = Align.FlexEnd;
            MakeSkills();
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
            pause = Act("暫停", () => game.Paused = !game.Paused);
            fast = Act("1 倍速", () => game.Rate = game.Rate == 1 ? 2 : game.Rate == 2 ? .5 : 1);
            for (int i = 0; i < paces.Length; i++) { double rate = ZhanguoGame.Paces[i]; paces[i] = Act($"{rate} 倍", () => { game.Rate = rate; game.Paused = false; }); }
            help = Act("操作說明", ShowKeys);
            quality = Act("畫質：高", () => game.SetQuality(!game.High));
            screen = Act("全螢幕", game.FullScreen);
            again = Act("重新開始", game.Begin);
            menu = Act("主選單", () => { if (game.InClash) game.RetreatClash(); else Menu(); });

            keys = Quiet(root);
            keys.style.position = Position.Absolute;
            keys.style.left = 12; keys.style.right = 12; keys.style.top = Length.Percent(24);
            keys.style.alignItems = Align.Center;
            MakeSiege();
            MakeMenus();
            MakeVeil();
            Texture2D Icon(string name)
            {
                var t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                t.LoadRawTextureData(Resources.Load<TextAsset>("Art/" + name).bytes);
                t.Apply();
                return t;
            }
            sword = Icon("sword");
            hand = Icon("hand");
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

        /// <summary>介面會把全形空格縮成半形，兩段字就黏在一起，所以換成固定寬度的空白。</summary>
        private static string Wide(string text) => text?.Replace("　", "<space=0.6em>");

        private static Label Text(VisualElement parent, string text, float size, Font font)
        {
            var l = Add(parent, new Label(Wide(text)) { pickingMode = PickingMode.Ignore });
            Font(l, font, size);
            l.style.flexShrink = 0;
            Margin(l, 0);
            Pad(l, 0, 0);
            return l;
        }

        private Button Btn(VisualElement parent, string text, Action click)
        {
            var b = Add(parent, new Button(click) { text = Wide(text), focusable = false });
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
            hosts.Clear();
            foreach (Unit u in game.W.Units)
            {
                // 一面旗：左邊是杆，右邊是旗面（兵種的頭一個字、士氣），底下是名字和人數。平常縮小，只有選到或指到的才放大發亮
                VisualElement o = Quiet(tagLayer);
                o.style.position = Position.Absolute;
                o.style.left = o.style.top = 0;
                o.style.width = TagWide; o.style.height = TagHigh;
                o.style.alignItems = Align.Center;
                o.style.justifyContent = Justify.FlexEnd;
                o.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
                o.style.translate = new Translate(-9999, 0);
                VisualElement glow = Quiet(o);
                glow.style.position = Position.Absolute;
                glow.style.left = (TagWide - 46) / 2 - 24; glow.style.top = -22;
                glow.style.width = 94; glow.style.height = 82;
                glow.style.backgroundImage = halo ??= Halo();
                VisualElement cloth = Quiet(o);
                cloth.style.width = 46; cloth.style.height = 36;
                cloth.style.flexShrink = 0;
                cloth.style.justifyContent = Justify.Center;
                cloth.style.borderTopRightRadius = cloth.style.borderBottomRightRadius = 5;
                VisualElement rag = Quiet(cloth);      // 潰逃時換成破旗
                rag.style.position = Position.Absolute;
                rag.style.left = rag.style.top = rag.style.right = rag.style.bottom = 0;
                rag.style.backgroundImage = Rag(tags.Count % 3);
                Visible(rag, false);
                Label big = Text(cloth, u.Name.Substring(0, 1), 21, bold);
                big.style.color = Color.white;
                big.style.unityTextAlign = TextAnchor.MiddleCenter;
                big.style.marginBottom = 3;
                VisualElement b = Quiet(cloth);
                b.style.position = Position.Absolute;
                b.style.left = b.style.bottom = 0;
                b.style.height = 4;
                b.style.backgroundColor = Gilt;
                VisualElement pole = Quiet(cloth);
                pole.style.position = Position.Absolute;
                pole.style.left = -5; pole.style.top = -6;
                pole.style.width = 3; pole.style.height = 44;
                pole.style.backgroundColor = Kit.Hex(0xc9a24e);
                Label l = Text(o, "", 12, bold);
                l.style.color = Color.white;
                l.style.backgroundColor = Kit.Hex(0x140b0a, .72f);
                l.style.paddingLeft = l.style.paddingRight = 4;
                Round(l, 3);
                tags.Add(new Tag { U = u, Box = o, Cloth = cloth, Rag = rag, Text = l, Bar = b, Glow = glow });
            }
            cards.Clear();
            cardViews.Clear();
            List<Unit> mine = game.Mine.ToList();
            // 有援軍時隊伍多，牌縮小一點才排得進一列；縮到看不清就改排兩列
            float wide = Mathf.Clamp((Screen.width / Scale - 90) / mine.Count - 4, 58, CardWide);
            cards.style.flexWrap = Wrap.Wrap;
            Button all = Btn(cards, "全", () =>
            {
                List<Unit> live = game.Mine.Where(u => u.Live).ToList();
                if (game.Picked.Count == live.Count) game.Selected.Clear(); else game.Only(live);
                Refresh();
            });
            all.style.paddingLeft = all.style.paddingRight = 9;
            all.style.height = wide * 1.02f;      // 和牌身一樣高，不算上面的虎
            all.style.marginBottom = 3;
            Font(all, serif, 20);
            Border(all, 2, Rim);
            for (int i = 0; i < mine.Count; i++)
            {
                Unit u = mine[i];
                Card c = MakeCard(cards, u.State, u.General != null ? CardSheet.General : u.Type, u.Name, wide);
                c.Box.RegisterCallback<ClickEvent>(e => { game.Controls.Card(u, e.shiftKey || e.ctrlKey); Refresh(); });
                c.Box.style.marginLeft = 4;
                c.Corner.text = (i + 1).ToString();
                cardViews.Add(new CardView { U = u, Card = c });
            }
        }

        public void Fight()
        {
            NoPages();
            Show(top, true, .5f);
            Show(hud, true, .5f);
            Visible(keys, false);
            Refresh();
        }

        /* ---- 更新 ---- */

        public void Refresh()
        {
            Battle w = game.W;
            bool sprung = w.Sprung;
            bool guard = w.Fort != null && w.Fort.Holder == 0, war = game.War != null;
            main.text = (war ? game.Besieged != null : w.Fort != null) ? "全軍攻城" : sprung ? "全軍出擊" : "放箭";
            Visible(main, war ? game.MayCharge : !guard);      // 守城沒有出擊這回事，要出城自己點
            RefreshSiege(w);
            RefreshRelief(w);
            RefreshWar();
            Pressed(pause, game.Paused);
            pause.text = game.Paused ? "繼續" : "暫停";
            Pressed(fast, game.Rate != 1);
            fast.text = $"{game.Rate} 倍速";
            quality.text = "畫質：" + (game.High ? "高" : "低");
            screen.text = Screen.fullScreen ? "視窗" : "全螢幕";
            foreach (Button b in new[] { help, quality, screen, again, menu }) Visible(b, game.Paused && (b != again || !game.InClash));
            menu.text = !game.InClash ? "主選單" : w.Fort?.Holder == 0 || game.AtStake ? "棄城" : "撤退";
            if (!game.Paused) Visible(keys, false);

            string a = game.Scen.Names[0], z = game.Scen.Names[1];
            int foes = w.Tick > 0 ? w.Alive[1] : w.Total[1], ours = w.Tick > 0 ? w.Alive[0] : w.Total[0];
            string Merit(int s) => w.Units.Any(u => u.Side == s && u.State == "qin") ? $"<size=13> 軍功 +{Math.Min(10, w.Merit[s] / 16)} </size>" : "";
            left.text = sprung ? $"{a} {ours}{Merit(0)}" : $"已入伏 {w.Trapped} 人";
            right.text = sprung ? $"{Merit(1)}{foes} {z}" : $"<size=13>魏軍共 {w.Total[1]} 人</size>";
            barFill.style.width = Length.Percent((sprung ? ours / (float)Math.Max(1, ours + foes) : w.Trapped / (float)w.Total[1]) * 100);
            barFill.style.backgroundColor = sprung ? Kit.Hex(Palette.Of[game.Scen.States[0]].Cloth) : Gilt;
            bar.style.backgroundColor = sprung ? Kit.Hex(Palette.Of[game.Scen.States[1]].Cloth) : Kit.Hex(0x5a4340);

            string t = game.MessageTime > 0 ? game.Message : war ? WarHint() : Hint(w);
            Visible(say, t != null);
            say.text = t ?? "";
            foreach (CardView c in cardViews)
            {
                Unit u = c.U;
                int n = u.Men.Count;
                bool on = game.Selected.Contains(u);
                Card k = c.Card;
                k.Choose(on);
                k.Break(Tally.Next(k.Look, u.Morale, u.Rout || n == 0), u.Rout, n == 0);
                (string word, bool urgent) = Doing(u);
                k.Say(word, urgent, Time.unscaledTimeAsDouble);
                k.Foot.text = n > 0 ? n.ToString() : "";
                k.Bars(n > 0 ? (float)u.Morale / 100 : 0, n / (float)Math.Max(1, u.N0));
                k.Seals(Abilities.Seals(u));
            }
            RefreshSkills();
            Info();
            Rect? r = game.Controls.Box;
            Visible(box, r != null);
        }

        /// <summary>這一隊現在怎麼了，兩個字；急的要馬上看到。</summary>
        private (string, bool) Doing(Unit u)
        {
            if (u.Men.Count == 0) return ("", true);
            if (u.Rout) return ("潰逃", true);
            if (u.Hidden) return ("埋伏", false);
            if (u.Morale < Pace.Waver) return ("動搖", true);
            if (u.Break > 0) return ("脫戰", false);
            if (Officers.Say(u) is { } now) return (now.Short, u.Pinch > 3);
            if (u.Busy > 2) return ("交戰", false);
            if (u.T.Range > 0 && u.Ammo <= 0) return ("箭盡", true);
            return (game.W.Map.Wood(u.Cx, u.Cz) > .5 ? "林中" : "", false);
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
            string title = $"{game.Scen.Names[u.Side]} {u.Name}", count = $"{u.Men.Count} / {u.N0}", about = u.General != null ? $"親衛重甲耐打。主將在，圈內友軍士氣加 {u.Inspire:0}；主將隊潰逃，全軍士氣減 {Pace.Forsaken}。" : Units.About[u.Type];
            if (u.Inspired) about += $"\n在主將的能力圈內，士氣加 {u.Cheer:0}。";
            if (u.Gloom > 0) about += $"\n開戰前就軍心不振，士氣少 {u.Gloom:0}。";
            if (u.Side == 0 && Officers.Say(u) is { } says) about += $"\n部隊長：{says.Long}";
            string also = us.Count > 1 && u != game.Hover ? $"共選取 {us.Count} 隊" : "", all = title + count + also + string.Concat(rows.Select(r => r.Item1 + r.Item2)) + about;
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

        /// <summary>每幀：把名牌移到部隊頭上，畫出框選範圍。</summary>
        public void Tags()
        {
            WarmSheet();
            PlaceSkills();
            Rect? r = game.Controls.Box;
            Visible(box, r != null);
            if (r != null)
            {
                box.style.left = r.Value.x; box.style.top = r.Value.y;
                box.style.width = r.Value.width; box.style.height = r.Value.height;
            }
            float w = Screen.width / Scale, h = Screen.height / Scale;
            TagGate(w, h);
            Plates(w, h);
            Hosts(w, h);
            bool afar = game.War != null && game.Rig.D > ZhanguoGame.Afar;
            var seen = new List<Tag>();
            foreach (Tag t in tags)
            {
                Unit u = t.U;
                t.On = u.Men.Count > 0 && !afar && game.Phase == Phase.Play && game.ToScreen(u.Cx, (u.Up ? game.W.Map.Surface(u.Cx, u.Cz) : game.W.Map.Height(u.Cx, u.Cz)) + M.Mix(5, 7.4, game.Rig.Near), u.Cz, out t.Want) && t.Want.x > -30 && t.Want.x < w + 30 && t.Want.y > 76 && t.Want.y < h;
                Visible(t.Box, t.On);
                if (!t.On) { t.Up = 0; continue; }
                seen.Add(t);
                bool big = game.Selected.Contains(u) || u == game.Hover;
                if (big && !t.Big) t.Box.BringToFront();
                t.Big = big;
            }
            // 小旗之間錯開，但最多疊兩層；放大的旗畫在最上面，只和別的大旗錯開
            foreach (bool big in new[] { false, true })
            {
                List<Tag> some = seen.FindAll(t => t.Big == big);
                double[] up = big ? Spread.Up(some.ConvertAll(t => ((double)t.Want.x, (double)t.Want.y)).ToArray(), TagWide, TagHigh + 6) : Spread.Up(some.ConvertAll(t => ((double)t.Want.x, (double)t.Want.y)).ToArray(), 30, 24, 48);
                for (int i = 0; i < some.Count; i++) Place(some[i], (float)up[i]);
            }
        }

        private void Place(Tag t, float up)
        {
            Unit u = t.U;
            bool chosen = game.Selected.Contains(u);
            t.Up = Mathf.Lerp(t.Up, up, .2f);      // 慢慢讓開，不要跳來跳去
            t.Size = Mathf.Lerp(t.Size, t.Big ? 1.1f : Small, .25f);
            float wide = Mathf.Max(30, 52 * t.Size), high = Mathf.Max(28, (t.Big ? TagHigh : 40) * t.Size);
            t.At = new Rect(t.Want.x - wide / 2, t.Want.y - t.Up - high, wide, high);
            t.Box.style.translate = new Translate(t.Want.x - TagWide / 2, t.Want.y - t.Up - TagHigh);
            t.Box.style.scale = new Scale(new Vector3(t.Size, t.Size, 1));
            Visible(t.Text, t.Big);
            Visible(t.Glow, chosen);
            if (chosen) t.Glow.style.opacity = .8f + .2f * Mathf.Sin(Time.unscaledTime * 3.4f);
            if (t.Big) t.Text.text = u.Name + (u.Rout ? " 潰逃" : u.Morale < Pace.Waver ? $" 動搖 {u.Men.Count}" : u.Side == 0 && Officers.Say(u) is { } says ? $" {says.Short} {u.Men.Count}" : $" {u.Men.Count}");
            Color dye = u.Rout ? Color.Lerp(Kit.Hex(Palette.Of[u.State].Ui), Gone, .55f) : Kit.Hex(Palette.Of[u.State].Ui);
            t.Cloth.style.backgroundColor = u.Rout ? Color.clear : dye;
            t.Rag.style.unityBackgroundImageTintColor = dye;
            Visible(t.Rag, u.Rout);
            Visible(t.Bar, !u.Rout);
            Border(t.Cloth, u.Rout ? 0 : 2, chosen ? Kit.Hex(0xffe9a8) : u == game.Hover ? Gilt : u.Side == 1 ? Kit.Hex(0xe8432a) : Kit.Hex(0x140b0a, .8f));
            t.Bar.style.width = Length.Percent((float)u.Morale);
        }

        private const float TagWide = 74, TagHigh = 56, Small = .58f;
        private Texture2D halo;

        private readonly Texture2D[] rags = new Texture2D[3];

        /// <summary>撕破的旗面：右緣和下緣裂成一條一條，中間有破洞。白色的，用的時候再染。</summary>
        private Texture2D Rag(int kind)
        {
            if (rags[kind] != null) return rags[kind];
            const int w = 138, h = 108;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float keep = (float)Tatter.Keep(x / (float)w, y / (float)h, kind) * 26, a = Mathf.Clamp01(keep + .5f), edge = Mathf.Clamp01(keep / 1.6f);
                    byte c = (byte)(255 * Mathf.Lerp(.42f, 1, edge) * (1 - .12f * Mathf.PerlinNoise(x * .12f, y * .12f + kind * 9)));
                    px[y * w + x] = new Color32(c, c, c, (byte)(a * 255));
                }
            return rags[kind] = Kit.Paint(w, h, px);
        }

        /// <summary>選到的旗後面一團金光。</summary>
        private static Texture2D Halo()
        {
            const int n = 48;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x - 23.5f) / 23.5f - .4f) / .6f, dy = Mathf.Max(0, Mathf.Abs(y - 23.5f) / 23.5f - .36f) / .64f, k = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 214, 110, (byte)(k * k * 255));
                }
            return Kit.Paint(n, n, px);
        }

        /// <summary>這一點落在哪一隊頭上的旗。旗子比人好點，所以優先。</summary>
        public Unit FlagAt(Vector2 p)
        {
            if (game.Phase != Phase.Play) return null;
            foreach (Banner b in hosts) if (b.On && b.At.Contains(p)) return b.Units[0];
            Tag best = null;
            foreach (Tag t in tags) if (t.On && !t.U.Rout && t.At.Contains(p) && (best == null || t.Big && !best.Big || t.Big == best.Big && (t.At.center - p).sqrMagnitude < (best.At.center - p).sqrMagnitude)) best = t;
            return best?.U;
        }
    }
}
