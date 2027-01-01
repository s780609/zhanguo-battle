using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>新手引導：右下角一塊小牌子說現在做什麼，要按的東西外面有一圈慢慢閃的金框。教什麼在 Core 的 Guide。</summary>
    internal sealed partial class Hud
    {
        /// <summary>記到第幾步：0 是還沒教過，n 是教到第 n 步，Taught 是教完了或不用教了。</summary>
        private const string GuideKey = "zhanguo.guide";
        private const int Taught = 99;

        private Guide guide;
        private World pupil;      // 在教哪一局
        private VisualElement guideBox, ring;
        private readonly Eyes eyes = new Eyes();
        private Vector4 wasAt;
        private float nextLook;

        private void MakeGuide()
        {
            ring = Quiet(realm);
            ring.style.position = Position.Absolute;
            Round(ring, 7);
            Visible(ring, false);
            guideBox = Add(realm, new VisualElement());
            guideBox.style.position = Position.Absolute;
            guideBox.style.right = 18; guideBox.style.bottom = 140; guideBox.style.width = 310;
            guideBox.style.backgroundColor = Kit.Hex(0x1b0f0e, .94f);
            Border(guideBox, 1, Gilt);
            Round(guideBox, 6);
            Pad(guideBox, 10, 14);
            Visible(guideBox, false);
        }

        /// <summary>大地圖亮起來以後叫。新的一局：沒教完的接著教。讀檔：教到一半的才接著教，不打擾老玩家。</summary>
        internal void BeginGuide(bool opening)
        {
            int at = PlayerPrefs.GetInt(GuideKey, 0);
            guide = null;
            if (!game.Checking && at != Taught && (opening || at > 0)) Teach(at - 1); else ShowStep();
        }

        private void Reteach() { CloseSheet(); Teach(0); }

        /// <summary>教到第幾步，沒在教是 -1。自動檢查用。</summary>
        internal int Lesson => guide?.Now == null ? -1 : guide.At;
        /// <summary>金框現在框著的地方，沒有框是 null。自動檢查用。</summary>
        internal Rect? Ringed => ring.resolvedStyle.display == DisplayStyle.Flex ? ring.worldBound : (Rect?)null;

        /// <summary>從第幾步開始教。</summary>
        internal void Teach(int from)
        {
            pupil = Era;
            guide = new Guide(Era, from);
            eyes.Roamed = 0;
            wasAt = Bird();
            Turned();
        }

        private Vector4 Bird() => new Vector4((float)game.Bird.X, (float)game.Bird.Z, (float)game.Bird.D, (float)game.Bird.Yaw);

        /// <summary>換了一步：記下來，鏡頭帶到要點的地方，換牌子上的字。</summary>
        private void Turned()
        {
            Remember(guide.Now == null ? Taught : guide.At + 1);
            if (guide.Now?.Spot == "capital" && guide.Home != null) game.See(World.CellOf(guide.Home.Place));
            else if (guide.Now?.Spot == "host" && Era.HostsOf(Me).FirstOrDefault() is Host h) game.See(h.Cell);
            ShowStep();
        }

        private static void Remember(int at) { PlayerPrefs.SetInt(GuideKey, at); PlayerPrefs.Save(); }

        internal void Enough()
        {
            guide = null;
            Remember(Taught);
            ShowStep();
            RealmSay("想再看一次的話，按上面的「操作說明」。");
        }

        private void ShowStep()
        {
            Step s = guide?.Now;
            Visible(guideBox, s != null);
            Visible(ring, false);
            guideBox.Clear();
            if (s == null) return;
            Label n = Text(guideBox, $"新手引導　{guide.At + 1}／{Guide.Steps}", 13, plain);
            n.style.opacity = .75f;
            Label t = Text(guideBox, s.Title, 21, serif);
            t.style.color = Gilt;
            t.style.marginBottom = 4;
            Para(guideBox, s.Text, 15, 10);
            VisualElement acts = Row(guideBox);
            void Act(string text, Action click)
            {
                Button b = Mini(acts, text, true, click);
                b.style.flexGrow = 1; b.style.flexBasis = 0;
                b.style.marginRight = 6;
            }
            if (guide.At == Guide.Steps - 1) Act("知道了", () => { guide.Skip(); Turned(); });
            else
            {
                Act("跳過這一步", () => { guide.Skip(); Turned(); });
                Act("不用教了", Enough);
            }
            acts[acts.childCount - 1].style.marginRight = 0;
        }

        /// <summary>每一幀：看看做到了沒有，金框跟著要按的東西走。</summary>
        private void Teach()
        {
            if (guide?.Now == null) return;
            if (pupil != Era) { guide = null; ShowStep(); return; }      // 換了一局，等大地圖亮了再接著教
            Vector4 at = Bird(), d = at - wasAt;
            wasAt = at;
            eyes.Roamed += new Vector2(d.x, d.y).magnitude + Mathf.Abs(d.z) * .5f + Mathf.Abs(d.w) * 100;
            eyes.Town = game.PickedTown;
            eyes.Host = game.PickedHost;
            eyes.Sheet = Modal ? sheetTitle : null;
            if ((nextLook -= Time.unscaledDeltaTime) <= 0)
            {
                nextLook = .2f;
                if (guide.Look(eyes)) { Turned(); if (guide.Now == null) return; }
            }
            Rect? spot = Modal || game.Thinking || !game.OnMap ? null : Spot(guide.Now.Spot);
            Visible(ring, spot != null);
            if (!(spot is Rect r)) return;
            const float room = 5;
            ring.style.left = r.x - room; ring.style.top = r.y - room;
            ring.style.width = r.width + room * 2; ring.style.height = r.height + room * 2;
            Color c = Gilt;
            c.a = .6f + .4f * Mathf.Sin(Time.unscaledTime * 4);
            Border(ring, 3, c);
        }

        /// <summary>要按的東西現在在畫面上哪裡；看不到是 null。</summary>
        private Rect? Spot(string what)
        {
            Rect? Named(string name) => realm.Q(name) is VisualElement e && e.worldBound.width > 1 && (!side.Contains(e) || side.worldBound.Contains(e.worldBound.center)) ? e.worldBound : (Rect?)null;      // 面板捲到看不見的不框
            Rect? Home() => guide.Home is Town t && townSigns.TryGetValue(t.Place, out Sign s) && s.On ? s.Box.worldBound : (Rect?)null;
            Rect? Flag() => game.View.Banners.Where(b => Era.Find(b.Host)?.Realm == Me).Select(b => game.FlagBox(b.Foot, b.High)).FirstOrDefault(f => f != null);
            bool town = game.ChosenTown?.Realm == Me;
            switch (what)
            {
                case "capital": return Home();
                case "build": return !town ? Home() : hiring ? Named("建設") : Named("開工") ?? Named("空格") ?? Named("牌子");
                case "hire": return !town ? Home() : hiring ? Named("兵牌") : Named("招募");
                case "host": return Flag();
                case "march": return game.Chosen?.Realm == Me ? null : Flag();
                case "heroes": return Named("武將");
                case "courts": return Named("外交");
                case "end": return endSeason.worldBound;
                default: return null;
            }
        }
    }
}
