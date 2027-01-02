using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;

namespace Zhanguo.Game
{
    /// <summary>
    /// 每一頁共用的樣子，只有三種料：漆板是一頁，竹片是可以選的東西（選到的亮起來、字變朱紅），漆鈕是動作（朱漆的那顆是主要動作，一頁一顆）。
    /// 主要動作一律在右下角，返回一律在左下角，Esc 等於返回。
    /// </summary>
    internal sealed partial class Hud
    {
        private static Texture2D[] trim;

        private static Texture2D Stuff(TrimSheet.Piece p)
        {
            if (trim == null)
            {
                byte[][] raw = TrimSheet.Open(Resources.Load<TextAsset>("Art/" + TrimSheet.File).bytes);
                trim = new Texture2D[raw.Length];
                for (int i = 0; i < raw.Length; i++)
                {
                    TrimSheet.Piece a = TrimSheet.All[i];
                    var up = new byte[raw[i].Length];      // Unity 的貼圖從最底下一列排起
                    for (int y = 0; y < a.H; y++) Buffer.BlockCopy(raw[i], y * a.W * 4, up, (a.H - 1 - y) * a.W * 4, a.W * 4);
                    trim[i] = new Texture2D(a.W, a.H, TextureFormat.RGBA32, true) { name = a.Name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.5f };
                    trim[i].SetPixelData(up, 0);
                    trim[i].Apply(true, true);
                }
            }
            return trim[Array.IndexOf(TrimSheet.All, p)];
        }

        /// <summary>貼上一塊料，原來的底色、框、圓角都拿掉。</summary>
        private static void Skin(VisualElement e, TrimSheet.Piece p, Color? tint = null)
        {
            e.style.backgroundColor = Color.clear;
            Border(e, 0, Color.clear);
            Round(e, 0);
            e.style.backgroundImage = Stuff(p);
            e.style.unitySliceLeft = e.style.unitySliceRight = p.Side;
            e.style.unitySliceTop = e.style.unitySliceBottom = p.Cap;
            e.style.unitySliceScale = .5f;
            e.style.unityBackgroundImageTintColor = tint ?? Color.white;
        }

        /// <summary>會隨滑鼠亮起來的按鈕。沒有貼料的（牌、清單的一列）就只是普通按鈕。</summary>
        private sealed class Key : Button
        {
            private Color rest, lit;
            private bool worn, over;
            /// <summary>竹片的木紋，輪著用才不會一排都一樣。</summary>
            public int Grain;

            public Key(Action click) : base(click)
            {
                RegisterCallback<PointerEnterEvent>(_ => { over = true; Paint(); });
                RegisterCallback<PointerLeaveEvent>(_ => { over = false; Paint(); });
            }

            public void Wear(TrimSheet.Piece p, Color rest, Color lit, Color ink)
            {
                this.rest = rest; this.lit = lit;
                Skin(this, p);
                style.color = ink;
                worn = true;
                Paint();
            }

            private void Paint() { if (worn) style.unityBackgroundImageTintColor = over ? lit : rest; }
        }

        private static int grain;
        private static readonly Color Ash = new Color(.86f, .86f, .86f), SlatOn = Kit.Hex(0x9a1a0a), SlatOff = Kit.Hex(0x140b06);

        /// <summary>主要的動作，一頁一顆。</summary>
        private static void Lead(Button b, float size = 20)
        {
            ((Key)b).Wear(TrimSheet.Main, new Color(.93f, .93f, .93f), Color.white, Kit.Hex(0xffefcf));
            b.style.fontSize = size;
        }

        private static void Plainly(Button b) => ((Key)b).Wear(TrimSheet.Plain, Ash, new Color(1, .93f, .86f), Pale);

        /// <summary>竹片：on 是現在選的這個。</summary>
        private static void Slat(Button b, bool on)
        {
            var k = (Key)b;
            k.Wear(TrimSheet.Slips[k.Grain % TrimSheet.Slips.Length], on ? Color.white : new Color(.66f, .63f, .6f), on ? Color.white : new Color(.86f, .84f, .8f), on ? SlatOn : SlatOff);
        }

        /// <summary>一塊漆板，中間放東西。</summary>
        private static void Lacquered(VisualElement e, float v = 30, float h = 46)
        {
            Skin(e, TrimSheet.Board);
            Pad(e, v, h);
        }

        /// <summary>小塊的漆板。</summary>
        private static void Paned(VisualElement e, float v, float h)
        {
            Skin(e, TrimSheet.Pane);
            Pad(e, v, h);
        }

        /// <summary>這一頁的主要動作。</summary>
        private Button leading;

        /// <summary>一頁底下那排按鈕：buttons 的第一個是主要動作，放最右邊；最後一個放最左邊。</summary>
        private VisualElement Feet(VisualElement on, (string Text, Action Do)[] buttons)
        {
            VisualElement acts = Row(on);
            acts.style.justifyContent = Justify.SpaceBetween;
            acts.style.alignItems = Align.FlexEnd;
            acts.style.marginTop = 14;
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                Button b = Btn(acts, buttons[i].Text, buttons[i].Do);
                if (buttons.Length == 1) { b.style.marginLeft = b.style.marginRight = StyleKeyword.Auto; b.style.minWidth = 200; }
                else { b.style.flexGrow = i == 0 ? 1.5f : 1; b.style.flexBasis = 0; b.style.maxWidth = i == 0 ? 300 : 200; b.style.marginLeft = i == buttons.Length - 1 ? 0 : 10; }
                if (i > 0) continue;
                Lead(b);
                leading = b;
                b.style.minHeight = 52;
            }
            return acts;
        }

        /* ---- 小地圖 ---- */

        private static Texture2D chart;
        private static string charted;
        private static Task<byte[]> drawing;

        /// <summary>現在選的這張戰場。在背景畫，好了才換上。</summary>
        private void Chart(VisualElement on, Core.Map map)
        {
            on.style.backgroundImage = chart;
            if (charted == map.Key) return;
            charted = map.Key;
            Task<byte[]> mine = drawing = Task.Run(() => MapPicture.Paint(map));
            async void Wait()
            {
                byte[] b = await mine;
                if (drawing != mine) return;      // 又換了一張
                chart = chart != null ? chart : new Texture2D(MapPicture.Wide, MapPicture.High, TextureFormat.RGBA32, true) { name = "chart", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                chart.SetPixelData(b, 0);
                chart.Apply();
                on.style.backgroundImage = chart;
                on.MarkDirtyRepaint();
            }
            Wait();
        }
    }
}
