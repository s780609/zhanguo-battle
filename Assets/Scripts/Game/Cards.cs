using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 部隊牌是彩繪的漆木牌：國色的漆底上畫著那個兵種，左上角名牌寫名字，右上角是兵種的徽，主將鑲鎏金框。
    /// 動搖就裂開，快潰逃時缺角，潰逃斷成兩截，士氣回來又補好（Art/Tally.cs）。戰鬥選隊、編制部隊、大地圖都用同一種。
    /// 原圖在 tools/cards/tally，由 tools/cards 加上破損，怎麼排看 Art/CardSheet.cs。
    /// </summary>
    internal sealed partial class Hud
    {
        /// <summary>戰鬥時一張牌多寬；高是寬的一倍半。</summary>
        private const float CardWide = 84;

        /* ---- 圖 ---- */

        private static readonly Dictionary<string, Task<byte[]>> casting = new Dictionary<string, Task<byte[]>>();
        private static readonly Dictionary<string, Texture2D> sheets = new Dictionary<string, Texture2D>();
        private static Texture2D aura;

        /// <summary>在背景把一國的牌解開。交給顯示卡以後就從 casting 拿掉。</summary>
        private static Task<byte[]> Cast(string state)
        {
            if (casting.TryGetValue(state, out Task<byte[]> t)) return t;
            byte[] file = Resources.Load<TextAsset>("Art/" + CardSheet.File(state)).bytes;
            return casting[state] = Task.Run(() => CardSheet.Open(file));
        }

        /// <summary>開遊戲就把七國的都先解開，之後換國家、開戰才不會頓一下。</summary>
        private static void WarmCards()
        {
            foreach (string s in States.Order) if (!sheets.ContainsKey(s)) Cast(s);
            WarmWorks();
        }

        /// <summary>解好的牌一幀最多交一張給顯示卡。</summary>
        private static void WarmSheet()
        {
            foreach (string s in States.Order) if (casting.TryGetValue(s, out Task<byte[]> t) && t.IsCompleted) { Sheet(s); return; }
        }

        private static Texture2D Sheet(string state)
        {
            if (sheets.TryGetValue(state, out Texture2D t) && t != null) return t;
            byte[] px = Cast(state).Result;
            casting.Remove(state);
            // 牌比圖小一點，往清楚的那一層偏，才不會糊
            t = new Texture2D(CardSheet.SizeX, CardSheet.SizeY, TextureFormat.DXT5, CardSheet.Levels, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.6f };
            t.LoadRawTextureData(px);
            t.Apply(false, true);
            return sheets[state] = t;
        }

        private static Texture2D Aura()
        {
            if (aura != null) return aura;
            const int w = CardSheet.GlowWide, h = CardSheet.GlowHigh;
            byte[] a = Resources.Load<TextAsset>("Art/" + CardSheet.Glow).bytes;
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[(h - 1 - i / w) * w + i % w] = new Color32(255, 255, 255, a[i]);
            return aura = Kit.Paint(w, h, px);
        }

        /// <summary>這一隊的牌現在破成什麼樣子，自動檢查用。</summary>
        internal int CardCount => cardViews.Count;
        internal int TallyOf(Unit u) => cardViews.First(c => c.U == u).Card.Look;

        /// <summary>這一隊的牌中間沒有字的那一塊在畫面上的哪裡，單位是像素，左下角是原點。自動檢查用。</summary>
        internal RectInt CardFace(Unit u)
        {
            Rect r = cardViews.First(c => c.U == u).Card.Box.worldBound;
            return new RectInt((int)((r.x + r.width * .28f) * Scale), Screen.height - (int)((r.y + r.height * .76f) * Scale), (int)(r.width * .42f * Scale), (int)(r.height * .36f * Scale));
        }

        /* ---- 一張牌 ---- */

        private sealed class Card
        {
            public Button Box;
            public Image Art, Light;
            /// <summary>右上角兵種徽下面的字（編號、幾隊）、底下的數字。</summary>
            public Label Corner, Foot;
            /// <summary>數字底下：剩多少人（紅漆）、士氣（金線）和它的槽。</summary>
            public VisualElement Men, Morale, Groove;
            /// <summary>右下角的狀態印，和右上角開著的選項。</summary>
            public VisualElement Seal, Marks;
            public string State, Type;
            public float Wide;
            private readonly Word word = new Word();
            private string shown = "", marks = "";
            private bool on, rout, lost;

            /// <summary>現在是哪一種樣子（Tally）。</summary>
            public int Look { get; private set; } = -1;

            /// <summary>換成破損或完整的樣子。rout 是正在逃，lost 是整隊都不在了。</summary>
            public void Break(int look, bool rout = false, bool lost = false)
            {
                if (look != Look)
                {
                    Look = look;
                    const float w = CardSheet.SizeX, h = CardSheet.SizeY;
                    (int x, int y) = CardSheet.Cell(State, Type, look);
                    Art.uv = new Rect(x / w, 1 - (y + CardSheet.High) / h, CardSheet.Wide / w, CardSheet.High / h);
                    Art.MarkDirtyRepaint();      // 只換 uv，Unity 不會自己重畫
                }
                this.rout = rout; this.lost = lost;
                Dye();
            }

            /// <summary>選到的牌發亮，往上抽出來一點。滑鼠指到時不能動（lift 是 false），不然在邊緣會一直抖。</summary>
            public void Choose(bool on, bool lift = true)
            {
                this.on = on;
                Visible(Light, on);
                Box.style.translate = new Translate(0, on && lift ? -8 : 0);
                Dye();
            }

            private void Dye() => Art.tintColor = lost ? new Color(.36f, .35f, .35f, .75f) : rout ? new Color(.66f, .62f, .6f) : on ? Color.white : new Color(.87f, .87f, .87f);

            /// <summary>士氣和剩下的人，0 到 1；士氣給負的就不畫。</summary>
            public void Bars(float morale, float men)
            {
                Visible(Groove, morale >= 0);
                Morale.style.width = Length.Percent(Mathf.Clamp01(morale) * 100);
                Morale.style.backgroundColor = morale * 100 < Pace.Waver ? Kit.Hex(0xff6a3c) : Kit.Hex(0xf2c65c);
                Men.style.width = Wide * .68f * Mathf.Clamp01(men);
            }

            /// <summary>蓋上兩個字的狀態印。急的是朱紅，平常的是暗的；平常的至少留一秒，不會一直跳。</summary>
            public void Say(string text, bool urgent, double time)
            {
                string now = word.Say(text, urgent, time);
                if (now == shown) return;
                shown = now;
                Visible(Seal, now.Length > 0);
                for (int i = 0; i < Seal.childCount; i++) ((Label)Seal[i]).text = i < now.Length ? now[i].ToString() : "";
                Seal.style.backgroundColor = urgent ? Cinnabar : Kit.Hex(0x120d0b, .82f);
                Border(Seal, 1, urgent ? Gilt : Kit.Hex(0x8f7440));
            }

            /// <summary>開著的選項，一個字一顆小圓印。</summary>
            public void Seals(string on)
            {
                if (on == marks) return;
                marks = on;
                for (int i = 0; i < Marks.childCount; i++)
                {
                    Visible(Marks[i], i < on.Length);
                    if (i < on.Length) ((Label)Marks[i]).text = on[i].ToString();
                }
            }
        }

        private static readonly TextShadow Carved = new TextShadow { offset = new Vector2(.8f, 1), blurRadius = 1.5f, color = new Color(0, 0, 0, .95f) };

        /// <summary>做一張牌。type 用 CardSheet.General 就是主將。版面照圖的像素算，再縮成 wide 寬。</summary>
        private Card MakeCard(VisualElement parent, string state, string type, string name, float wide)
        {
            float k = wide / CardWide, u = wide / CardSheet.Wide, high = u * CardSheet.High;
            var c = new Card { Box = Btn(parent, "", null), Wide = wide, State = state, Type = type };
            c.Box.style.width = wide;
            c.Box.style.height = c.Box.style.minHeight = high;
            c.Box.style.backgroundColor = Color.clear;
            Pad(c.Box, 0, 0);
            Border(c.Box, 0, Color.clear);
            void At(VisualElement e, float x, float y, float w, float h)
            {
                e.style.position = Position.Absolute;
                e.style.left = x * u; e.style.top = y * u;
                e.style.width = w * u; e.style.height = h * u;
            }
            c.Light = Add(c.Box, new Image { image = Aura(), pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill, tintColor = new Color(1, .82f, .42f, .95f) });
            At(c.Light, -CardSheet.GlowEdge, -CardSheet.GlowEdge, CardSheet.Wide + 2 * CardSheet.GlowEdge, CardSheet.High + 2 * CardSheet.GlowEdge);
            c.Art = Add(c.Box, new Image { image = Sheet(state), pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill });
            Fill(c.Art);

            // 名牌上直書的名字，用墨寫；主將的名字三、四個字，就擠一點
            VisualElement title = Quiet(c.Box);
            At(title, 12, 20, 32, 81);
            title.style.justifyContent = Justify.Center;
            title.style.alignItems = Align.Center;
            float step = Mathf.Min(14.6f * k, 81 * u / Mathf.Max(1, name.Length));
            foreach (char ch in name)
            {
                Label l = Text(title, ch.ToString(), Mathf.Min(13 * k, step * 1.02f), serif);
                l.style.color = Kit.Hex(0x2a120a);
                l.style.height = step;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
            }

            // 底下的槽：紅漆是剩下的人，上面寫數字，最底一條金線是士氣
            c.Men = Quiet(c.Box);
            At(c.Men, 31, 245, 0, 26);
            c.Men.style.backgroundColor = Kit.Hex(0x9c2413, .8f);
            Round(c.Men, 2 * k);
            c.Groove = Quiet(c.Box);
            At(c.Groove, 31, 267, 130.6f, 4.6f);
            c.Groove.style.backgroundColor = Kit.Hex(0x0c0806, .85f);
            c.Morale = Quiet(c.Groove);
            c.Morale.style.height = Length.Percent(100);
            Visible(c.Groove, false);
            c.Foot = Text(c.Box, "", 14.5f * k, bold);
            At(c.Foot, 24, 241, 144, 29);
            c.Foot.style.color = Kit.Hex(0xfff0cc);
            c.Foot.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Foot.style.textShadow = Carved;

            c.Corner = Text(c.Box, "", 10.5f * k, bold);
            c.Corner.style.position = Position.Absolute;
            c.Corner.style.right = 11 * u; c.Corner.style.top = 64 * u;      // 兵種的徽下面
            c.Corner.style.color = Kit.Hex(0xffe08a);
            c.Corner.style.textShadow = Carved;

            c.Seal = Quiet(c.Box);
            At(c.Seal, 138, 163, 32, 61);
            c.Seal.style.justifyContent = Justify.Center;
            Round(c.Seal, 2 * k);
            for (int i = 0; i < 2; i++)
            {
                Label l = Text(c.Seal, "", 11 * k, serif);
                l.style.color = Kit.Hex(0xfff0d8);
                l.style.height = 12 * k;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            Visible(c.Seal, false);

            c.Marks = Quiet(c.Box);
            At(c.Marks, 141, 109, 29, 54);
            for (int i = 0; i < 2; i++)      // 最多兩顆，見 Abilities.Seals
            {
                Label l = Text(c.Marks, "", 9 * k, serif);
                l.style.width = l.style.height = 27 * u;
                l.style.marginBottom = u;
                l.style.color = Color.white;
                l.style.backgroundColor = Cinnabar;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                Border(l, 1, Gilt);
                Round(l, 13.5f * u);
                Visible(l, false);
            }
            c.Break(Tally.Whole);
            c.Choose(false);
            return c;
        }
    }
}
