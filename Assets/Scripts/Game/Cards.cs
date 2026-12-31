using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>部隊卡：絹本肖像、黑紅漆框描金、直書名牌。戰鬥時選隊、選單裡編制都用同一種。</summary>
    internal sealed partial class Hud
    {
        /// <summary>戰鬥時一張卡多寬；高是寬的一倍半。</summary>
        private const float CardWide = 78;

        private Texture2D sheetArt;

        private Texture2D Sheet
        {
            get
            {
                if (sheetArt != null) return sheetArt;
                sheetArt = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                sheetArt.LoadImage(Resources.Load<TextAsset>("Art/cards").bytes);
                sheetArt.Compress(true);
                return sheetArt;
            }
        }

        /// <summary>大圖裡的一塊。</summary>
        private Image Cut(VisualElement parent, (int X, int Y) at)
        {
            const float n = CardSheet.Size;
            var i = Add(parent, new Image { image = Sheet, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill });
            i.uv = new Rect(at.X / n, 1 - (at.Y + CardSheet.High) / n, CardSheet.Wide / n, CardSheet.High / n);
            Fill(i);
            return i;
        }

        private sealed class Card
        {
            public Button Box;
            public Image Silk, Man, Frame, Chosen;
            public VisualElement Name, Morale, Count, Strip;
            public float Wide;
            private bool folded;
            /// <summary>右上角（編號、幾隊）和底下的一行字。</summary>
            public Label Corner, Foot;
            /// <summary>編號底下的小印：開著的技能。</summary>
            public Label Mark;

            public void Seals(string on)
            {
                Mark.text = on;
                Visible(Mark, on.Length > 0 && !folded);
            }

            /// <summary>選到的卡換成亮的框，往上抽出來一點。滑鼠指到時不能動（lift 是 false），不然在邊緣會一直抖。</summary>
            public void Choose(bool on, bool lift = true)
            {
                Visible(Frame, !on);
                Visible(Chosen, on);
                Box.style.translate = new Translate(0, on && lift ? -8 : 0);
            }

            /// <summary>潰逃、離場的變成灰的。</summary>
            public void Fade(bool on)
            {
                Man.tintColor = on ? new Color(.45f, .43f, .42f, .8f) : Color.white;
                Silk.tintColor = on ? new Color(.36f, .34f, .32f) : Cloth;
            }

            /// <summary>整隊離場後收成窄窄一條，只留名字，位置讓給還在打的部隊。</summary>
            public void Fold(bool on)
            {
                if (on == folded) return;
                folded = on;
                float k = Wide / CardWide;
                Box.style.width = on ? 28 * k : Wide;
                Box.style.opacity = on ? .6f : 1;
                foreach (VisualElement v in new VisualElement[] { Silk, Man, Frame, Strip, Corner }) Visible(v, !on);
                if (on) { Visible(Chosen, false); Name.style.backgroundColor = Kit.Hex(0x4a403a); }
            }

            /// <summary>士氣和剩下的人，0 到 1。</summary>
            public void Bars(float morale, float men)
            {
                Morale.style.width = Length.Percent(Mathf.Clamp01(morale) * 100);
                Count.style.width = Length.Percent(Mathf.Clamp01(men) * 100);
            }
        }

        private static readonly Color Cloth = Kit.Hex(0xd8c194);      // 放久了的絹

        /// <summary>做一張卡。type 用 CardSheet.General 就是主將。</summary>
        private Card MakeCard(VisualElement parent, string state, string type, string name, float wide)
        {
            float k = wide / CardWide, high = wide * CardSheet.High / CardSheet.Wide;
            var c = new Card { Box = Btn(parent, "", null), Wide = wide };
            c.Box.style.width = wide; c.Box.style.height = high;
            c.Box.style.minHeight = high;
            c.Box.style.flexShrink = 0;
            c.Box.style.backgroundColor = Lacquer;
            c.Box.style.overflow = Overflow.Hidden;
            Pad(c.Box, 0, 0);
            Border(c.Box, 0, Color.clear);
            Round(c.Box, 2);
            c.Silk = Cut(c.Box, CardSheet.Silk);
            c.Silk.tintColor = Cloth;
            c.Man = Cut(c.Box, CardSheet.Portrait(state, type));

            // 底下一條漆：狀態、士氣（金）、剩下的人（紅）
            VisualElement foot = c.Strip = Quiet(c.Box);
            foot.style.position = Position.Absolute;
            foot.style.left = foot.style.right = 4 * k; foot.style.bottom = 4 * k;
            foot.style.height = 27 * k;
            foot.style.backgroundColor = Kit.Hex(0x17100e, .86f);
            c.Foot = Text(foot, "", 12.5f * k, bold);
            c.Foot.style.color = Pale;
            c.Foot.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Foot.style.height = 18 * k;
            VisualElement Bar(float bottom, Color color, bool full = false)
            {
                if (!full) Bar(bottom, Kit.Hex(0x4a3a34), true).style.width = Length.Percent(100);      // 底槽，才看得出少了多少
                VisualElement b = Quiet(foot);
                b.style.position = Position.Absolute;
                b.style.left = 0; b.style.bottom = bottom * k;
                b.style.height = 3.5f * k;
                b.style.backgroundColor = color;
                return b;
            }
            c.Morale = Bar(4.5f, Gilt);
            c.Count = Bar(0, Cinnabar);
            c.Frame = Cut(c.Box, CardSheet.Frame);
            c.Chosen = Cut(c.Box, CardSheet.Chosen);

            // 直書名牌：國色底、金邊，一字一行
            c.Name = Quiet(c.Box);
            c.Name.style.position = Position.Absolute;
            c.Name.style.left = 5 * k; c.Name.style.top = 13 * k;
            c.Name.style.width = 18 * k;
            c.Name.style.backgroundColor = Kit.Hex(Palette.Of[state].Ui);
            c.Name.style.paddingTop = c.Name.style.paddingBottom = 2 * k;
            Border(c.Name, 1, Gilt);
            foreach (char ch in name)
            {
                Label l = Text(c.Name, ch.ToString(), 12.5f * k, serif);
                l.style.color = Color.white;
                l.style.height = 15 * k;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            c.Corner = Text(c.Box, "", 12 * k, bold);
            c.Corner.style.position = Position.Absolute;
            c.Corner.style.right = 5 * k; c.Corner.style.top = 13 * k;
            c.Corner.style.color = Gilt;
            c.Corner.style.backgroundColor = Kit.Hex(0x17100e, .86f);
            Pad(c.Corner, 0, 3 * k);
            c.Corner.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Mark = Text(c.Box, "", 11.5f * k, serif);
            c.Mark.style.position = Position.Absolute;
            c.Mark.style.right = 5 * k; c.Mark.style.top = 32 * k;
            c.Mark.style.width = 17 * k;
            c.Mark.style.whiteSpace = WhiteSpace.Normal;
            c.Mark.style.color = Color.white;
            c.Mark.style.backgroundColor = Cinnabar;
            Border(c.Mark, 1, Gilt);
            c.Mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            Visible(c.Mark, false);
            c.Choose(false);
            return c;
        }
    }
}
