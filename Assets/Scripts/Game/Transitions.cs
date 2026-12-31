using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 讓介面切換時不要跳：換頁淡出淡入、換場景時舊畫面慢慢淡掉、開戰有切換畫面。滑鼠游標也在這裡，因為要每幀看它指著什麼。
    /// </summary>
    internal sealed partial class Hud
    {
        /* ---- 淡入淡出 ---- */

        private sealed class Fading { public VisualElement E; public readonly Fade F; public bool Drop; public float Rise; public Fading(VisualElement e, bool shown) { E = e; F = new Fade(shown); } }

        /// <summary>正在動的。動完就移出去，元件自己（userData）還記得它現在看不看得見。</summary>
        private readonly List<Fading> fadings = new List<Fading>();

        /// <summary>慢慢出現或消失，同一個方向可以一直喊。drop 是消失以後整個拿掉；rise 是出現時從下面多少像素浮上來。</summary>
        private void Show(VisualElement e, bool on, float seconds, bool drop = false, float rise = 0)
        {
            bool hidden = e.style.display == DisplayStyle.None;
            var f = e.userData as Fading;
            if (f == null || hidden && f.F.Done && f.F.On) e.userData = f = new Fading(e, !on && !hidden);      // 第一次用，或是被別的地方直接藏起來了
            f.F.Turn(on, seconds);
            f.Drop = drop; f.Rise = rise;
            if (f.F.Done && (on || hidden)) return;
            if (!fadings.Contains(f)) fadings.Add(f);
            if (on) Visible(e, true);
            Set(f);
        }

        private static void Set(Fading f)
        {
            float k = (float)f.F.Share;
            f.E.style.opacity = k;
            if (f.Rise > 0) f.E.style.translate = new Translate(0, (1 - k) * f.Rise);
        }

        private void Step(float dt)
        {
            for (int i = fadings.Count - 1; i >= 0; i--)
            {
                Fading f = fadings[i];
                f.F.Step(dt);
                Set(f);
                if (!f.F.Done) continue;
                fadings.RemoveAt(i);
                if (f.F.On) continue;
                if (f.Drop) f.E.RemoveFromHierarchy(); else Visible(f.E, false);
            }
        }

        /* ---- 換頁 ---- */

        private VisualElement sheet;
        private Texture2D shadeSmall, shadeBig;
        private Scroll scroll, leaving;      // 現在這一頁是竹簡的話；正在收掉的那卷

        /// <summary>舊的一頁淡出；是竹簡就邊捲起來邊淡出。</summary>
        private void Leave()
        {
            Visible(menus, true);
            if (sheet == null) return;
            sheet.Query<Button>().ForEach(b => b.pickingMode = PickingMode.Ignore);      // 正在消失的按鈕不能再按
            scroll?.Close();
            Show(sheet, false, scroll != null ? .32f : .18f, true);
            leaving = scroll;
            scroll = null;
            sheet = page = null;
        }

        /// <summary>竹簡的一頁。本來就攤著竹簡，就捲起來換一篇再攤開；不然先讓舊的那頁淡掉。</summary>
        private void Unfurl(string title, params (string Id, Action Do)[] strips)
        {
            pageTitle = title;
            if (scroll == null)
            {
                Leave();
                sheet = Quiet(menus);
                Fill(sheet);
                scroll = Add(sheet, new Scroll(ScrollArt(), i => i == 0 ? game.Sounds.On : game.Sounds.Music, i =>
                {
                    if (i == 0) game.Sounds.On = !game.Sounds.On; else game.Sounds.Music = !game.Sounds.Music;
                    game.Save();
                }, game.Sounds.Tap));
                Label n = Text(sheet, $"第 {Application.version} 版。兩軍人數是縮小後的遊戲設定，不是史料數字。\n音效和音樂改自 0 A.D.（Wildfire Games），授權 CC BY-SA 3.0。", 13, plain);
                n.style.position = Position.Absolute;
                n.style.left = 22; n.style.bottom = 16;
                n.style.opacity = .72f;
                n.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .9f), offset = new Vector2(0, 1), blurRadius = 3 };
                Show(sheet, true, .3f);
                NoOrders();
            }
            scroll.Write(strips);
        }

        /// <summary>主選單攤著竹簡，而且全攤開了。自動檢查用。</summary>
        internal bool Unfurled => scroll != null && scroll.Open;

        /// <summary>自動檢查用：主選單的其他兩頁。</summary>
        internal void ShowStory() => Story();
        internal void ShowHowTo() => HowTo();

        private static Task<byte[]> scrollOpening;
        private static Texture2D scrollArt;

        /// <summary>開遊戲就在背景把竹簡的圖解開。</summary>
        private static void WarmScroll()
        {
            if (scrollArt != null || scrollOpening != null) return;
            byte[] file = Resources.Load<TextAsset>("Art/" + ScrollSheet.File).bytes;
            scrollOpening = Task.Run(() => ScrollSheet.Open(file));
        }

        private static Texture2D ScrollArt()
        {
            if (scrollArt != null) return scrollArt;
            WarmScroll();
            scrollArt = new Texture2D(ScrollSheet.SizeX, ScrollSheet.SizeY, TextureFormat.DXT5, ScrollSheet.Levels, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.6f };
            scrollArt.LoadRawTextureData(scrollOpening.Result);
            scrollArt.Apply(false, true);
            scrollOpening = null;
            return scrollArt;
        }

        /// <summary>主選單的鍵盤：左右換一支簡，Enter 選，Esc 回上一頁。</summary>
        private void MenuKeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null || sheet == null || game.Starting || game.Phase != Phase.Title) return;
            if (k.escapeKey.wasPressedThisFrame && (pageTitle == "馬陵之戰" || pageTitle == "操作說明")) { Menu(); return; }
            if (scroll == null) return;
            if (k.leftArrowKey.wasPressedThisFrame) scroll.Move(1);
            if (k.rightArrowKey.wasPressedThisFrame) scroll.Move(-1);
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) scroll.Enter();
        }

        /// <summary>舊的一頁淡出，新的一頁浮上來。每一頁自己帶著漸層底。</summary>
        private void Turn(string title, bool small)
        {
            Leave();
            pageTitle = title;
            sheet = Quiet(menus);
            Fill(sheet);
            sheet.style.alignItems = Align.Center;
            sheet.style.justifyContent = Justify.FlexEnd;
            Pad(sheet, 16, 16);
            sheet.style.backgroundImage = small ? shadeSmall ??= Fade(.22f, .88f, .4f) : shadeBig ??= Fade(.25f, .82f, .6f);
            page = Quiet(sheet);
            page.style.width = Length.Percent(100); page.style.maxWidth = small ? 492 : 460;
            if (small)      // 選項多的設定頁會頂到畫面上方，那裡的漸層還很淡，字會跟草地混在一起，所以另外墊一塊底
            {
                Color back = Lacquer;
                back.a = .66f;
                page.style.backgroundColor = back;
                Round(page, 8);
                page.style.paddingTop = 8;
                page.style.paddingLeft = page.style.paddingRight = 16;
            }
            Show(sheet, true, .3f);
            Show(page, true, .34f, false, 22);
        }

        /// <summary>開打時在切換畫面後面收掉選單。</summary>
        private void NoPages()
        {
            fadings.RemoveAll(f => f.E == sheet || f.E == page || f.Drop);
            menus.Clear();
            sheet = page = null;
            scroll = leaving = null;
            pageTitle = null;
            Visible(menus, false);
        }

        /* ---- 換場景 ---- */

        private Image old;
        private float oldLeft, oldSeconds;

        public bool Dissolving => oldLeft > 0;

        private void MakeOld()
        {
            old = Add(root, new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill });
            Fill(old);
            Visible(old, false);
        }

        /// <summary>把換場前的畫面疊在新的戰場上，慢慢淡掉。</summary>
        public void Dissolve(Texture picture, float seconds = .55f)
        {
            oldSeconds = seconds;
            old.image = picture;
            old.MarkDirtyRepaint();
            old.style.opacity = 1;
            Visible(old, true);
            oldLeft = 1;
        }

        /* ---- 切換畫面 ---- */

        private VisualElement veil, veilFill, veilArms;
        private Label veilPlace, veilTip;

        private void MakeVeil()
        {
            veil = Add(root, new VisualElement());      // 蓋住所有東西，切換中按什麼都沒有作用
            Fill(veil);
            veil.style.backgroundColor = Lacquer;
            veil.style.alignItems = Align.Center;
            veil.style.justifyContent = Justify.Center;
            veilArms = Row(veil);
            veilArms.style.alignItems = Align.Center;
            veilPlace = Text(veil, "", 20, bold);
            veilPlace.style.color = Gilt;
            veilPlace.style.marginTop = 26;
            VisualElement line = Quiet(veil);
            line.style.width = 300; line.style.height = 4;
            line.style.marginTop = 22;
            line.style.backgroundColor = Lacquer2;
            line.style.overflow = Overflow.Hidden;
            Round(line, 2);
            veilFill = Quiet(line);
            veilFill.style.height = 4;
            veilFill.style.backgroundColor = Cinnabar;
            veilTip = Text(veil, "", 15, plain);
            veilTip.style.marginTop = 20;
            veilTip.style.opacity = .75f;
            foreach (VisualElement e in new[] { veilArms, veilPlace, line, veilTip }) e.style.visibility = Visibility.Hidden;      // 剛開遊戲時只有底色
        }

        /// <summary>切換畫面的內容：兩國的國號、地點、一則操作提示。</summary>
        public void Drape(Scenario sc)
        {
            veilArms.Clear();
            void Arm(int i)
            {
                VisualElement b = Quiet(veilArms);
                b.style.width = b.style.height = 104;
                b.style.backgroundColor = Kit.Hex(Palette.Of[sc.States[i]].Ui);
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                Border(b, 2, Gilt);
                Round(b, 6);
                Label l = Text(b, sc.Names[i], 62, serif);
                l.style.color = Color.white;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            Arm(0);
            Label against = Text(veilArms, "對", 30, serif);
            against.style.marginLeft = against.style.marginRight = 28;
            Arm(1);
            veilPlace.text = sc.Field ? $"{sc.Map.Name}　{sc.Budget:N0} 金" : "馬陵之戰";
            (string what, string does) = How[UnityEngine.Random.Range(0, How.Length)];
            veilTip.text = $"{Tint(what)}　{does}";
            foreach (VisualElement e in veil.Children()) e.style.visibility = Visibility.Visible;
        }

        /* ---- 每幀 ---- */

        public void Animate(float dt)
        {
            Step(dt);
            if (oldLeft > 0)
            {
                oldLeft = Mathf.Max(0, oldLeft - dt / oldSeconds);
                old.style.opacity = Mathf.SmoothStep(0, 1, oldLeft);
                if (oldLeft <= 0) Visible(old, false);
            }
            Curtain c = game.Veil;
            scroll?.Step(dt, !c.Busy || c.Lifting);      // 切換畫面亮起來才攤開
            leaving?.Step(dt, true);
            if (leaving != null && leaving.Gone) leaving = null;
            MenuKeys();
            Visible(veil, c.Busy);
            if (c.Busy)
            {
                veil.style.opacity = (float)c.Cover;
                veil.pickingMode = c.Lifting ? PickingMode.Ignore : PickingMode.Position;      // 開始亮起來就可以下令
                veilFill.style.width = Length.Percent((float)c.Bar * 100);
            }
            Cursor();
        }

        /// <summary>滑鼠指著能點的東西時換成手指，能進攻的敵人換成劍，其他時候是系統的箭頭。</summary>
        private void Cursor()
        {
            Cue want = Cue.Arrow;
            if (Mouse.current != null && root.panel != null)
            {
                Vector2 at = Mouse.current.position.ReadValue();
                VisualElement e = root.panel.Pick(new Vector2(at.x / Scale, (Screen.height - at.y) / Scale));
                while (e != null && !(e is Button)) e = e.parent;
                want = Pointing.Of(e != null && e.enabledInHierarchy, game.Hover?.Side, game.Picked.Count > 0, game.Controls.Dragging);
            }
            if (want == cue) return;
            cue = want;
            UnityEngine.Cursor.SetCursor(want == Cue.Hand ? hand : want == Cue.Sword ? sword : null, want == Cue.Hand ? new Vector2(11, 1) : new Vector2(2, 2), CursorMode.Auto);
        }
    }
}
