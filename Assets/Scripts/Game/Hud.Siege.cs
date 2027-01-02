using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>攻城戰才有的介面：上方的城門、奪旗、時間，和城門頭上的牌子。</summary>
    internal sealed partial class Hud
    {
        private VisualElement siege, gateFill, flagFill, gateTag, tagFill;
        private Label gateText, flagText, timeText, tagText, relief;
        private Rect gateAt;
        private bool gateOn;

        private void MakeSiege()
        {
            siege = Row(top);
            top.Insert(1, siege);
            siege.style.marginTop = 6;
            siege.style.alignItems = Align.Center;
            siege.style.backgroundColor = Glass;
            Round(siege, 6);
            Pad(siege, 5, 12);
            (Label, VisualElement) Gauge(string name, Color color)
            {
                VisualElement r = Row(siege);
                r.style.alignItems = Align.Center;
                r.style.marginRight = 18;
                Label l = Text(r, name, 14, bold);
                l.style.marginRight = 7;
                VisualElement b = Quiet(r);
                b.style.width = 96; b.style.height = 8;
                b.style.backgroundColor = Kit.Hex(0x0e0907, .8f);
                b.style.overflow = Overflow.Hidden;
                Round(b, 3);
                VisualElement f = Quiet(b);
                f.style.height = 8;
                f.style.backgroundColor = color;
                return (l, f);
            }
            (gateText, gateFill) = Gauge("城門", Gilt);
            (flagText, flagFill) = Gauge("鼓臺", Kit.Hex(0xe8432a));
            timeText = Text(siege, "", 14, bold);
            timeText.style.minWidth = 76;
            Visible(siege, false);
            relief = Text(top, "", 14, bold);
            top.Insert(2, relief);
            relief.style.marginTop = 6;
            relief.style.alignSelf = Align.Center;
            relief.style.backgroundColor = Glass;
            Round(relief, 6);
            Pad(relief, 4, 12);
            Visible(relief, false);

            // 城門上的牌子：一塊漆木牌，底下是門還剩多少
            gateTag = Quiet(tagLayer.parent);
            gateTag.PlaceBehind(tagLayer);
            gateTag.style.position = Position.Absolute;
            gateTag.style.left = gateTag.style.top = 0;
            gateTag.style.width = 58; gateTag.style.height = 40;
            gateTag.style.backgroundColor = Kit.Hex(0x2a1512, .94f);
            gateTag.style.justifyContent = Justify.Center;
            Border(gateTag, 2, Gilt);
            Round(gateTag, 4);
            tagText = Text(gateTag, "城門", 17, serif);
            tagText.style.color = Gilt;
            tagText.style.unityTextAlign = TextAnchor.MiddleCenter;
            tagText.style.marginBottom = 4;
            tagFill = Quiet(gateTag);
            tagFill.style.position = Position.Absolute;
            tagFill.style.left = tagFill.style.bottom = 0;
            tagFill.style.height = 4;
            tagFill.style.backgroundColor = Gilt;
            Visible(gateTag, false);
        }

        private void RefreshSiege(Battle w)
        {
            Visible(siege, w.Fort != null);
            if (w.Fort == null) return;
            Gate g = w.Gate;
            float left = (float)(g.Hp / g.Full);
            gateText.text = g.Broken ? "城門已破" : g.Seized ? "城門已開" : "城門";
            gateFill.style.width = Length.Percent(g.Broken || g.Seized ? 0 : left * 100);
            tagFill.style.width = Length.Percent(left * 100);
            flagText.text = w.Hold > 0 ? w.Fort.Holder == 0 ? "敵軍正在佔鼓臺" : "正在佔鼓臺" : "鼓臺";
            flagFill.style.width = Length.Percent((float)w.Hold * 100);
            int rest = Mathf.Max(0, Mathf.CeilToInt((float)(game.Scen.Limit - w.T)));
            timeText.text = game.Scen.Limit > 0 ? $"剩 {rest / 60}:{rest % 60:00}" : game.War != null ? Besieging(w) : "";
        }

        /// <summary>援軍從哪裡來，照玩家面向敵人的方向說。</summary>
        public static string Where(Battle w, int side, Approach from) => Where(w.Fort != null, side, from);
        public static string Where(bool fort, int side, Approach from)
        {
            if (from == Approach.Left || from == Approach.Right) return from == Approach.Left == (side == 0) ? "左邊" : "右邊";
            if (fort) return "城外";
            return from == Approach.Same == (side == 0) ? "後方" : "前方";
        }

        private void RefreshRelief(Battle w)
        {
            Visible(relief, w.Coming.Count > 0);
            if (w.Coming.Count == 0) return;
            string all = "";
            foreach (Relief r in w.Coming)
            {
                int s = Mathf.Max(0, Mathf.CeilToInt((float)(r.At - w.T)));
                all += (all.Length > 0 ? "　" : "") + $"{(r.Side == 0 ? "我方" : "敵方")}援軍 {s / 60}:{s % 60:00} 後從{Where(w, r.Side, r.From)}到";
            }
            relief.text = all;
        }

        /// <summary>牌子跟著城門走；門開了、或我方守城就不必點它。</summary>
        private void TagGate(float w, float h)
        {
            Battle b = game.W;
            gateOn = b.Fort != null && game.Phase == Phase.Play && b.Fort.Holder == 1 && !b.Gate.Free
                && game.ToScreen(b.Fort.Gate, b.Fort.Top + 6.5, b.Fort.ZOf(Fort.Block), out Vector2 p) && p.x > 20 && p.x < w - 20 && p.y > 96 && p.y < h - 200;
            Visible(gateTag, gateOn);
            if (!gateOn) return;
            game.ToScreen(b.Fort.Gate, b.Fort.Top + 6.5, b.Fort.ZOf(Fort.Block), out p);
            gateAt = new Rect(p.x - 29, p.y - 40, 58, 40);
            gateTag.style.translate = new Translate(gateAt.x, gateAt.y);
            Border(gateTag, 2, b.T - b.Gate.Struck < .4 ? Color.white : Gilt);
        }

        public bool GateAt(Vector2 p) => gateOn && gateAt.Contains(p);
    }
}
