using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 部隊的小選項：選到部隊時，牌的上方浮出一排小圓牌，按一下開、再按一下關。
    /// 開著是朱漆鎏金、背後發亮，關著是暗的，選的隊伍有開有關時只有字亮。有哪些看 Core/Abilities.cs，圖由 tools/cards 產生。
    /// </summary>
    internal sealed partial class Hud
    {
        private sealed class SkillView { public Ability A; public Button Box; public VisualElement Glow; public Image Off, On; public Label Seal; }

        private readonly List<SkillView> skillViews = new List<SkillView>();
        private VisualElement skills, skillRow;
        private Label skillTip;
        private Ability pointed;
        private const float SkillsWide = 340, Coin = 34;
        private static Texture2D coinOff, coinOn;

        private void MakeSkills()
        {
            skills = Quiet(hud);
            skills.style.position = Position.Absolute;
            skills.style.width = SkillsWide;
            skills.style.alignItems = Align.Center;
            skillTip = Text(skills, "", 14, plain);
            skillTip.style.whiteSpace = WhiteSpace.Normal;
            skillTip.style.backgroundColor = Glass;
            skillTip.style.marginBottom = 6;
            Round(skillTip, 5);
            Pad(skillTip, 6, 11);
            Visible(skillTip, false);
            skillRow = Row(skills);
            Visible(skills, false);
        }

        /// <summary>小圓牌的圖：0 是關著的，1 是開著的。</summary>
        private static Texture2D CoinArt(int which)
        {
            const int n = CardSheet.CoinSize;
            byte[] v = Resources.Load<TextAsset>("Art/" + CardSheet.Coin).bytes;
            var px = new Color32[n * n];
            for (int i = 0, o = which * n * n * 4; i < px.Length; i++, o += 4) px[(n - 1 - i / n) * n + i % n] = new Color32(v[o], v[o + 1], v[o + 2], v[o + 3]);
            return Kit.Paint(n, n, px);
        }

        private void MakeSkill(Ability a)
        {
            if (coinOff == null) { coinOff = CoinArt(0); coinOn = CoinArt(1); }
            VisualElement slot = Quiet(skillRow);
            slot.style.width = slot.style.height = Coin;
            slot.style.marginLeft = slot.style.marginRight = 2.5f;
            VisualElement glow = Quiet(slot);      // 光在牌的後面，才不會把字蓋掉
            glow.style.position = Position.Absolute;
            glow.style.left = glow.style.right = glow.style.top = glow.style.bottom = -11;
            glow.style.backgroundImage = halo ??= Halo();
            var v = new SkillView { A = a, Glow = glow, Box = Btn(slot, "", () => { game.UseSkill(a); Refresh(); }) };
            Button b = v.Box;
            b.style.width = b.style.height = b.style.minHeight = Coin;
            b.style.backgroundColor = Color.clear;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            Pad(b, 0, 0);
            Border(b, 0, Color.clear);
            Image Face(Texture2D t) { Image i = Add(b, new Image { image = t, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill }); Fill(i); return i; }
            v.Off = Face(coinOff); v.On = Face(coinOn);
            v.Seal = Text(b, a.Seal, 16.5f, serif);
            v.Seal.style.unityTextAlign = TextAnchor.MiddleCenter;
            v.Seal.style.textShadow = Carved;
            b.RegisterCallback<PointerEnterEvent>(_ => { pointed = a; Refresh(); });
            b.RegisterCallback<PointerLeaveEvent>(_ => { if (pointed == a) pointed = null; Refresh(); });
            skillViews.Add(v);
        }

        /// <summary>照現在選的部隊換選項、亮燈。</summary>
        private void RefreshSkills()
        {
            List<Unit> us = game.Picked;
            List<Ability> have = game.Phase == Phase.Play ? Abilities.Of(us) : new List<Ability>();
            if (have.Count == 0)
            {
                pointed = null;
                Show(skills, false, .12f);
                return;
            }
            if (!have.SequenceEqual(skillViews.Select(v => v.A)))
            {
                skillRow.Clear();
                skillViews.Clear();
                pointed = null;
                foreach (Ability a in have) MakeSkill(a);
            }
            foreach (SkillView v in skillViews)
            {
                List<Unit> fit = us.Where(u => v.A.Fits(u.T)).ToList();
                bool any = fit.Any(v.A.On), all = fit.All(v.A.On);
                Visible(v.On, all); Visible(v.Off, !all); Visible(v.Glow, all);
                v.Off.tintColor = v.A == pointed ? Color.white : new Color(.85f, .85f, .85f);
                v.Seal.style.color = all ? Kit.Hex(0xfff3d6) : any || v.A == pointed ? Kit.Hex(0xffd97e) : Kit.Hex(0xc9b48c);
            }
            Visible(skillTip, pointed != null);
            if (pointed != null)
            {
                Unit u = us.First(x => pointed.Fits(x.T));
                bool on = us.Where(x => pointed.Fits(x.T)).All(pointed.On);
                skillTip.text = $"{Tint(pointed.Name + (on ? "：開著" : "：關著"))}　{pointed.Tip(u)}按一下{(on ? "關掉" : "打開")}，或按 {pointed.Key}。";
            }
            Show(skills, true, .16f, rise: 12);
        }

        /// <summary>選項現在看得見多少，自動檢查用。</summary>
        internal float SkillsShown => skills.resolvedStyle.display == DisplayStyle.None ? 0 : skills.resolvedStyle.opacity;

        /// <summary>每幀：對準選到的那幾張牌的正上方，不超出畫面。</summary>
        private void PlaceSkills()
        {
            if (skills.style.display == DisplayStyle.None || float.IsNaN(cards.layout.width)) return;
            float low = 1e9f, high = -1e9f;
            foreach (CardView c in cardViews)
            {
                if (!game.Selected.Contains(c.U) || !c.U.Live) continue;
                Rect at = c.Card.Box.layout;
                low = Mathf.Min(low, at.xMin); high = Mathf.Max(high, at.xMax);
            }
            if (low > high) return;      // 正在淡出，留在原地
            float mid = cards.layout.x + (low + high) / 2;
            skills.style.left = Mathf.Clamp(mid - SkillsWide / 2, 4, Mathf.Max(4, hud.layout.width - SkillsWide - 4));
            skills.style.bottom = hud.layout.height - cards.layout.y + 14;
        }
    }
}
