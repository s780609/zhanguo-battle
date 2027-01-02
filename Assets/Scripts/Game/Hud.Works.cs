using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>
    /// 選到自己的城時，畫面下方的面板：一塊地一張圖卡，或是招募的兵符。點了圖卡，上面直接列出能蓋什麼、每一級多少錢。
    /// 圖、邊框、漆板和毛筆字都在 WorkSheet 那一張；每張卡要寫什麼由 World.Lots 算，這裡只負責擺。
    /// </summary>
    internal sealed partial class Hud
    {
        /* ---- 圖 ---- */

        private static Task<byte[]> painting;
        private static Texture2D works;

        /// <summary>開遊戲就在背景把圖解開。</summary>
        private static void WarmWorks()
        {
            if (works != null || painting != null) return;
            byte[] file = Resources.Load<TextAsset>("Art/" + WorkSheet.File).bytes;
            painting = Task.Run(() => WorkSheet.Open(file));
        }

        private static Texture2D WorkArt()
        {
            if (works != null) return works;
            WarmWorks();
            works = new Texture2D(WorkSheet.SizeX, WorkSheet.SizeY, TextureFormat.DXT5, WorkSheet.Levels, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.6f };
            works.LoadRawTextureData(painting.Result);
            works.Apply(false, true);
            painting = null;
            return works;
        }

        private static Image Painted(VisualElement parent, ScrollSheet.Cell c)
        {
            const float w = WorkSheet.SizeX, h = WorkSheet.SizeY;
            return Add(parent, new Image { image = WorkArt(), uv = new Rect(c.X / w, 1 - (c.Y + c.H) / h, c.W / w, c.H / h), pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill });
        }

        /// <summary>毛筆寫的名字，hue 是顏色，high 是字格多高。</summary>
        private static Image Brushed(VisualElement parent, string text, Color hue, float high)
        {
            Image i = Painted(parent, WorkSheet.Word(text));
            i.tintColor = hue;
            i.style.height = high; i.style.width = high * WorkSheet.WordWide / WorkSheet.WordHigh;
            i.style.flexShrink = 0;
            return i;
        }

        /// <summary>鋪上黑漆朱線的底板。切成九塊，四個角不伸縮；half 是角畫多大。</summary>
        private static void Lacquered(VisualElement e, float half = WorkSheet.Corner * .42f)
        {
            Texture2D art = WorkArt();
            e.generateVisualContent += m =>
            {
                ScrollSheet.Cell c = WorkSheet.Board;
                float w = e.layout.width, h = e.layout.height, q = Mathf.Min(half, w / 2, h / 2);
                if (!(w > 1 && h > 1)) return;
                float[] x = { 0, q, w - q, w }, y = { 0, q, h - q, h }, u = { c.X, c.X + WorkSheet.Corner, c.X + c.W - WorkSheet.Corner, c.X + c.W }, v = { c.Y, c.Y + WorkSheet.Corner, c.Y + c.H - WorkSheet.Corner, c.Y + c.H };
                MeshWriteData d = m.Allocate(16, 54, art);
                Rect r = d.uvRegion;
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++)
                        d.SetNextVertex(new Vertex { position = new Vector3(x[i], y[j], Vertex.nearZ), uv = new Vector2(r.x + u[i] / WorkSheet.SizeX * r.width, r.y + (1 - v[j] / WorkSheet.SizeY) * r.height), tint = Color.white });
                for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) foreach (int k in new[] { 0, 1, 5, 5, 4, 0 }) d.SetNextIndex((ushort)(j * 4 + i + k));
            };
        }

        /* ---- 面板 ---- */

        private VisualElement foot, strip, shelf, lot;
        /// <summary>翻到招募那一頁。</summary>
        private bool hiring;
        /// <summary>點到的圖卡：建設的編號，0 是空地，−1 沒點。bare 是第幾塊空地。</summary>
        private int tile = -1, bare;
        private bool razing;      // 拆掉要按兩次
        private Vector2 fitted;      // 照多大的畫面排的

        private const float Left = 12, Right = 240, Inner = 16, StripHigh = 34, Gap = 6;
        private float RealmWide => Screen.width / Scale;
        private float RealmHigh => Screen.height / Scale;

        private void MakeFoot()
        {
            VisualElement Plate()
            {
                VisualElement e = Add(foot, new VisualElement());
                e.style.position = Position.Absolute;
                Lacquered(e);
                return e;
            }
            foot = Quiet(realm);      // 下方面板和它上面的選項
            Fill(foot);
            lot = Plate();
            VisualElement bar = Plate();
            bar.style.left = Left; bar.style.right = Right; bar.style.bottom = 12;
            Pad(bar, 12, Inner);
            strip = Row(bar);
            strip.style.alignItems = Align.Center;
            strip.style.height = StripHigh;
            shelf = Row(bar);
            shelf.style.marginTop = Gap;
            shelf.style.justifyContent = Justify.Center;
            NoFoot();
        }

        private void NoFoot() { Visible(foot, false); side.style.maxHeight = RealmHigh - 76; PlaceGuide(0); }

        /// <summary>視窗換了大小，圖卡要重排。</summary>
        private void Refit()
        {
            if (foot.style.display != DisplayStyle.None && fitted != new Vector2(RealmWide, RealmHigh)) RealmRefresh();
        }

        /// <summary>引導的牌子讓到面板上面。</summary>
        private void PlaceGuide(float high) => guideBox.style.bottom = high > 0 ? high + 20 : 140;

        private void Foot(Town t)
        {
            fitted = new Vector2(RealmWide, RealmHigh);
            Visible(foot, true);
            strip.Clear(); shelf.Clear(); lot.Clear();
            Visible(lot, false);
            void Tab(string text, bool page)
            {
                bool on = hiring == page;
                Button b = Btn(strip, "", () => { hiring = page; RealmRefresh(); });
                b.name = text;
                b.style.minHeight = b.style.height = 32;
                b.style.width = 92;
                Pad(b, 0, 0);
                Margin(b, 0);
                b.style.marginRight = 6;
                b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
                b.style.backgroundColor = on ? Kit.Hex(0x7d2012) : Kit.Hex(0x120b09);
                Border(b, 1, on ? Gilt : Rim);
                Round(b, 3);
                Brushed(b, text, on ? Kit.Hex(0xffdf8e) : Kit.Hex(0xa8906a), 27);
            }
            Tab("建設", false);
            Tab("招募", true);
            float room = RealmWide - Left - Right - 2 * Inner, high = hiring ? Hiring(t, room) : Building(t, room);
            high += StripHigh + Gap + 24 + 12;      // 面板上緣離畫面底多高
            float top = high;
            if (!hiring && tile >= 0) top += 8 + Offer(t, high);
            side.style.maxHeight = RealmHigh - 64 - top - 10;
            PlaceGuide(top);
        }

        private Label Said(string text)
        {
            Label l = Text(strip, text, 15, plain);
            l.style.marginLeft = 8;
            l.style.flexShrink = 1; l.style.flexGrow = 1;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            return l;
        }

        /* ---- 圖卡 ---- */

        /// <summary>一張圖卡。line 是白描；share 是從底下往上已經上了幾成色，負的就不畫。回傳外框和露出畫的那扇窗。</summary>
        private (Button Box, VisualElement Window) Plaque(VisualElement parent, float wide, string picture, bool line, float share, bool lit, string word, int level, int most, Action click)
        {
            float k = wide / WorkSheet.Frame;
            Button b = Btn(parent, "", click);
            b.style.width = b.style.height = b.style.minHeight = wide;
            b.style.backgroundColor = Color.clear;
            Pad(b, 0, 0);
            Border(b, 0, Color.clear);
            VisualElement window = Quiet(b);
            window.style.position = Position.Absolute;
            window.style.left = window.style.top = WorkSheet.Rim * k;
            window.style.width = WorkSheet.Wide * k; window.style.height = WorkSheet.High * k;
            window.style.overflow = Overflow.Hidden;
            Fill(Painted(window, WorkSheet.At(picture, line)));
            if (share > 0)
            {
                VisualElement done = Quiet(window);      // 蓋到哪裡，顏色就上到哪裡
                done.style.position = Position.Absolute;
                done.style.left = done.style.right = done.style.bottom = 0;
                done.style.height = WorkSheet.High * k * share;
                done.style.overflow = Overflow.Hidden;
                done.style.borderTopWidth = 1.5f; done.style.borderTopColor = Gilt;
                Image whole = Painted(done, WorkSheet.At(picture, false));
                whole.style.position = Position.Absolute;
                whole.style.left = whole.style.right = whole.style.bottom = 0;
                whole.style.height = WorkSheet.High * k;
            }
            Fill(Painted(b, WorkSheet.Edge(lit)));
            // 名牌：毛筆字靠左，右邊一顆一顆的金釘是等級
            float long_ = WorkSheet.Pitch(word) * word.Length, room = WorkSheet.Frame - 52 - (most > 0 ? most * 24 : 0), small = Mathf.Min(1, room / long_);
            Image name = Brushed(b, word, Kit.Hex(level > 0 || most == 0 ? 0xffdc8a : 0xcdb78e), WorkSheet.WordHigh * k * small);
            name.style.position = Position.Absolute;
            name.style.left = most > 0 ? (26 - (WorkSheet.WordWide - long_) / 2 * small) * k : (WorkSheet.Frame - WorkSheet.WordWide * small) / 2 * k;
            name.style.top = (WorkSheet.PlateTop + (WorkSheet.PlateHigh - WorkSheet.WordHigh * small) / 2) * k;
            for (int i = 0; i < most; i++)
            {
                VisualElement p = Quiet(b);
                p.style.position = Position.Absolute;
                float s = 14 * k;
                p.style.width = p.style.height = s;
                p.style.left = (WorkSheet.Frame - 30 - (most - i) * 23) * k; p.style.top = (WorkSheet.PlateTop + WorkSheet.PlateHigh / 2f) * k - s / 2;
                p.style.rotate = new Rotate(45);
                p.style.backgroundColor = i < level ? Kit.Hex(0xf3c860) : Kit.Hex(0x0d0706);
                Border(p, 1, i < level ? Kit.Hex(0xffeeb8) : Kit.Hex(0x8a6a3c));
            }
            return (b, window);
        }

        /// <summary>畫的左上角貼一張小籤。</summary>
        private void Slip(VisualElement window, string text, Color ground, Color ink)
        {
            Label l = Text(window, text, 13, bold);
            l.style.position = Position.Absolute;
            l.style.left = 0; l.style.top = 0;
            l.style.backgroundColor = ground;
            l.style.color = ink;
            l.style.borderBottomRightRadius = 5;
            Pad(l, 1, 6);
        }

        private static readonly Color Dark = Kit.Hex(0x140b09, .86f);

        private static string NameOf(Town t, int kind, bool _) => kind == 0 ? "空地" : NameOf(t, kind);

        /// <summary>現在蓋得起來的話是 null，不然是差在哪裡。</summary>
        private static string Lacking(Lot l) => l.Why ?? (l.Short > 0 ? $"還差 {l.Short:N0} 金" : null);

        private const float Split = 26;      // 城裡和城外中間隔多寬
        private static float PlaqueWide(int many, float room) => Mathf.Clamp(Mathf.Floor((room - Split) / many) - 6, 72, 124);

        /// <summary>建設那一頁：一塊地一張圖卡。回傳圖卡多高。</summary>
        private float Building(Town t, float room)
        {
            Lot[] all = Era.Lots(t).ToArray();
            string next = string.Join("、", t.Queue.Select(k => NameOf(t, k)));
            Said(t.Building == 0 && t.Queue.Count == 0 ? $"<color=#CDB78E>城裡 {Era.Filled(t)}／{World.Slots(t)} 格。點空地挑要蓋什麼，點圖看說明和升級。</color>"
                : t.Building == 0 ? $"{Tint("等錢開工")}　{next}"
                : $"{Tint(Era.Besieged(t) ? "被圍，停工" : "施工")}　{NameOf(t, t.Building)}，還要 {Math.Max(1, t.Due - Era.Season)} 季{(next.Length > 0 ? $"。接著蓋 {next}" : "")}");
            if (tile == 0 && Era.Filled(t) >= World.Slots(t) || tile == World.Site && World.SiteOf(t) == Yield.None) tile = -1;
            bare = Mathf.Clamp(bare, 0, Mathf.Max(0, all.Count(l => l.Kind == 0) - 1));
            float wide = PlaqueWide(all.Length, room);
            int empty = 0;
            bool outside = false;
            foreach (Lot l in all)
            {
                if (!outside && l.Kind != 0 && !Works.Of(l.Kind).Slot)
                {
                    outside = true;      // 城外的和城裡的隔開
                    VisualElement bar = Quiet(shelf);
                    bar.style.width = 2; bar.style.backgroundColor = Kit.Hex(0x8a2c18);
                    bar.style.marginTop = bar.style.marginBottom = 8;
                    bar.style.marginLeft = bar.style.marginRight = (Split - 2) / 2;
                }
                int kind = l.Kind, nth = kind == 0 ? empty++ : 0;
                bool on = tile == kind && (kind != 0 || nth == bare);
                string picture = kind == 0 ? WorkSheet.Empty : WorkSheet.Picture(t, kind, l.State == LotState.Rising ? l.Level + 1 : Math.Max(1, l.Level));
                bool line = l.State == LotState.Rising || l.State == LotState.Bare || l.State == LotState.Waiting && l.Level == 0;
                (Button b, VisualElement window) = Plaque(shelf, wide, picture, line, l.State == LotState.Rising ? Mathf.Lerp(.12f, 1, (float)l.Share) : -1, on, NameOf(t, kind, true), l.Level, kind == 0 ? 0 : Works.Of(kind).Most, () => { tile = on ? -1 : kind; bare = nth; razing = false; RealmRefresh(); });
                b.name = kind == 0 ? "空格" : "牌子";
                b.style.marginLeft = b.style.marginRight = 3;
                if (on) b.style.translate = new Translate(0, -5);
                if (l.Halted) Slip(window, "停產", Kit.Hex(0xb03018), Color.white);
                else if (l.State == LotState.Rising) Slip(window, $"還 {l.Left} 季", Cinnabar, Color.white);
                else if (l.State == LotState.Waiting) Slip(window, "排隊", Dark, Gilt);
                else if (kind == 0)
                {
                    Label plus = Text(window, "+", wide * .36f, serif);
                    Fill(plus);
                    plus.style.unityTextAlign = TextAnchor.MiddleCenter;
                    plus.style.color = Kit.Hex(0xfff3cf);
                    plus.style.textShadow = Carved;
                    window.style.backgroundColor = Color.black;
                    window[0].style.opacity = .78f;
                }
                else if (l.Ready) Slip(window, l.Level == 0 ? "可以蓋" : "可升級", Kit.Hex(0x3d4f1c, .94f), Kit.Hex(0xffeeb0));
                else if (l.Short > 0) Slip(window, $"差 {l.Short:N0} 金", Dark, Warn);
                if (tile < 0) Explain(b, kind == 0 ? "空地" : $"{NameOf(t, kind)}　{(l.Level > 0 ? $"{l.Level} 級" : "還沒蓋")}", null, kind == 0 ? "點一下，挑要蓋什麼。" : Gives(t, kind));
            }
            return wide;
        }

        /// <summary>點到的那塊地，選項直接排在圖卡上面：空地列出能蓋的每一種，蓋了的列出每一級。回傳多高。</summary>
        private float Offer(Town t, float bottom)
        {
            const float words = 214, apart = 10, caption = 46, pad = 14;
            bool empty = tile == 0;
            Work[] kinds = Works.All.Where(k => k.Slot && World.Planned(t, k.Kind) == 0).ToArray();
            int many = empty ? kinds.Length : Works.Of(tile).Most;
            float room = RealmWide - Left - Right - words - 2 * Inner, wide = Mathf.Clamp(Mathf.Floor(room / many) - apart, 84, 124), all = words + many * (wide + apart) + 2 * Inner, high = wide + caption + (empty ? 20 : 0) + 2 * pad;
            Visible(lot, true);
            // 對齊點到的那張圖卡，但不要超出去
            Lot[] lots = Era.Lots(t).ToArray();
            int nth = Array.FindIndex(lots, l => l.Kind == tile) + (empty ? bare : 0);
            float step = PlaqueWide(lots.Length, RealmWide - Left - Right - 2 * Inner) + 6, x = (RealmWide - Right + Left) / 2 + (nth + .5f - lots.Length / 2f) * step + (empty || Works.Of(tile).Slot ? -Split / 2 : Split / 2);
            lot.style.left = Mathf.Clamp(x - all / 2, Left, Mathf.Max(Left, RealmWide - Right - all));
            lot.style.bottom = bottom + 8;
            lot.style.width = all; lot.style.height = high;
            lot.style.flexDirection = FlexDirection.Row;
            Pad(lot, pad, Inner);

            VisualElement text = Quiet(lot);
            text.style.width = words - 14; text.style.marginRight = 14; text.style.flexShrink = 0;
            Lot l = empty ? null : Era.LotOf(t, tile);
            Text(text, empty ? "這塊空地要蓋什麼" : NameOf(t, tile), 20, serif).style.color = Gilt;
            Label about = Para(text, empty ? "點一張就開工。前面還有在蓋的，會排在後面，輪到才付錢。" : Gives(t, tile) + (l.Halted ? Alarm(Era.Besieged(t) ? "城被圍著，停產中。" : "敵軍就在旁邊，停產中。") : ""), 14, 4);
            about.style.marginTop = 3;
            if (!empty)
            {
                if (l.Why != null && !l.Full) Para(text, Alarm(l.Why + "。"), 14, 4);
                VisualElement acts = Row(text);
                acts.style.flexWrap = Wrap.Wrap;
                acts.style.marginTop = StyleKeyword.Auto;
                int kind = tile;
                void Act(string what, Action click) { Button b = Mini(acts, what, MyTurn, click); b.style.marginRight = 5; b.style.marginTop = 4; b.style.minHeight = 28; }
                if (World.Planned(t, kind) > l.Level) Act(t.Queue.Contains(kind) ? "不排了" : t.Began == Era.Season ? $"取消，退 {t.Paid} 金" : $"停工，退 {t.Paid / 2} 金", () => game.Did(Era.Cancel(t.Place, kind)));
                if (Works.Of(kind).Slot && l.Level > 0 && t.Building != kind) Act(razing ? "真的拆掉，不退錢" : "拆掉", () => { if (!razing) { razing = true; RealmRefresh(); return; } razing = false; tile = -1; game.Did(Era.Raze(t.Place, kind)); });
            }

            // 一張選項：圖卡，下面寫價錢、季數，蓋不了的變暗並寫明差在哪裡
            void Choice(int kind, int level, StepState state, int gold, int seasons, string no, string brief)
            {
                VisualElement col = Quiet(lot);
                col.style.width = wide; col.style.marginRight = apart; col.style.flexShrink = 0;
                col.style.alignItems = Align.Center;
                bool can = state == StepState.Next && no == null;
                Action click = () => { if (can && MyTurn && game.Did(Era.Build(t.Place, kind))) { tile = kind; razing = false; RealmRefresh(); } };
                double share = state == StepState.Rising ? Era.LotOf(t, kind).Share : 0;
                (Button b, VisualElement window) = Plaque(col, wide, WorkSheet.Picture(t, kind, level), state != StepState.Done && !can, state == StepState.Rising ? Mathf.Lerp(.12f, 1, (float)share) : -1, can, NameOf(t, kind), level, Works.Of(kind).Most, click);
                b.name = can ? "開工" : "";
                if (state == StepState.Later || state == StepState.Next && no != null) b.style.opacity = .5f;
                if (state == StepState.Done) Slip(window, "已蓋好", Dark, Gilt);
                else if (state == StepState.Rising) Slip(window, $"還 {Era.LotOf(t, kind).Left} 季", Cinnabar, Color.white);
                else if (state == StepState.Waiting) Slip(window, "排隊", Dark, Gilt);
                Label Under(string what, float size, Font font, Color hue)
                {
                    Label c = Text(col, what, size, font);
                    c.style.color = hue;
                    c.style.width = wide + 8;
                    c.style.whiteSpace = WhiteSpace.Normal;
                    c.style.unityTextAlign = TextAnchor.MiddleCenter;
                    return c;
                }
                bool due = state == StepState.Next || state == StepState.Later;
                Under(due ? $"{gold:N0} 金　{seasons} 季" : $"{level} 級", 15, bold, can ? Kit.Hex(0xffe29a) : due ? Kit.Hex(0xb9a888) : Pale).style.marginTop = 2;
                if (brief != null) Under(brief, 13, plain, Kit.Hex(0xd9c8a4));
                if (state == StepState.Next) Under(no ?? (t.Building != 0 || t.Queue.Count > 0 ? "點圖，排在後面" : level == 1 ? "點圖開工" : $"點圖升到 {level} 級"), 13, bold, no != null ? Warn : Kit.Hex(0xbfd48a));
                Explain(b, NameOf(t, kind) + (empty ? "" : $"　{level} 級"), null, Gives(t, kind));
            }
            if (empty) foreach (Work k in kinds) { Lot o = Era.LotOf(t, k.Kind); Choice(k.Kind, 1, StepState.Next, o.Gold, o.Seasons, Lacking(o), k.Brief); }
            else
            {
                int n = 0;
                foreach ((StepState state, int gold, int seasons) in Era.Steps(t, tile)) Choice(tile, ++n, state, gold, seasons, Lacking(l), null);
            }
            return high;
        }

        /* ---- 招募 ---- */

        /// <summary>招募那一頁：一張兵符一種兵，點一張招一隊。回傳兵符多高。</summary>
        private float Hiring(Town t, float room)
        {
            Said($"一季 {t.Camp + 1} 隊，還能招 {Tint(Math.Max(0, t.Camp + 1 - t.Hired).ToString())} 隊。點一張就招一隊，下一季到。{(t.Coming.Count > 0 ? "等著編入：" + Count(t.Coming) + "。" : "")}");
            Mini(strip, "在這裡新立一軍", MyTurn, () => { if (game.Did(Era.Raise(t.Place))) game.PickHost(Era.Hosts[Era.Hosts.Count - 1].Id); });
            string look = Lords.Look(Me, null);
            string[] types = Army.Roster(Me).Where(x => x != null).ToArray();
            float wide = Mathf.Clamp(Mathf.Floor(room / types.Length) - 8, 66, 84), high = wide * 1.5f;
            foreach (string type in types)
            {
                string one = type, no = Era.NoHire(t, type);
                int cost = Era.HireCost(Me, type), lack = Math.Max(0, cost - Era.Of(Me).Gold);
                Card c = MakeCard(shelf, look, type, Units.Types[type].Name, wide);
                c.Box.style.marginLeft = c.Box.style.marginRight = 4;
                c.Foot.text = lack > 0 ? $"差 {lack} 金" : $"{cost} 金";
                if (no != null) c.Foot.style.color = Warn;
                c.Box.SetEnabled(MyTurn);
                c.Box.style.opacity = no == null ? 1 : .55f;
                c.Box.name = no == null ? "兵牌" : "";
                c.Box.clicked += () => game.Did(Era.Hire(t.Place, one));
                Explain(c.Box, Units.Types[one].Name, () => new[] { ("招一隊", $"{cost} 金"), ("從城裡徵", $"{Army.UnitSize(one)} 戶"), ("每季維護", $"{Era.KeepOf(Me, new Troop { Type = one, N = Army.UnitSize(one) })} 金") }, (no == null ? "" : Alarm(no + "。")) + Units.About[one]);
            }
            return high;
        }

        /// <summary>翻到招募那一頁，自動檢查用。</summary>
        internal void ShowHire() { hiring = true; RealmRefresh(); }
        /// <summary>點到一塊地，自動檢查用。0 是空地。</summary>
        internal void ShowLot(int kind) { hiring = false; tile = kind; bare = 0; razing = false; RealmRefresh(); }
        /// <summary>下方面板排得對不對：沒有問題就是空的。自動檢查用。</summary>
        internal IEnumerable<string> FootClash()
        {
            bool On(VisualElement e) => e.resolvedStyle.display == DisplayStyle.Flex && e.worldBound.width > 1;
            if (foot.style.display == DisplayStyle.None) { yield return "沒有出現"; yield break; }
            Rect all = root.worldBound;
            VisualElement bar = shelf.parent;
            foreach ((string name, VisualElement e) in new[] { ("面板", bar), ("選項", lot) })
            {
                if (!On(e)) continue;
                Rect r = e.worldBound;
                if (r.xMin < 0 || r.yMin < 0 || r.xMax > all.width + 1 || r.yMax > all.height + 1) yield return $"{name}超出畫面 {r}";
                foreach ((string other, VisualElement o) in new[] { ("左邊的城", side), ("結束這一季", endSeason), ("引導的牌子", guideBox) })
                    if (On(o) && o.worldBound.Overlaps(r)) yield return $"{name} {r} 蓋到{other} {o.worldBound}";
                foreach (Button b in e.Query<Button>().ToList())
                    if (b.worldBound.xMin < r.xMin - 1 || b.worldBound.xMax > r.xMax + 1 || b.worldBound.yMax > r.yMax + 1) yield return $"{name}裡的「{b.name}」跑到外面";
            }
            if (On(lot) && lot.worldBound.Overlaps(bar.worldBound)) yield return "選項蓋到圖卡";
        }
    }
}
