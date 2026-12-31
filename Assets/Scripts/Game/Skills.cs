using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 部隊的小選項：選到部隊時，牌的上方浮出一排小圓牌，按一下開、再按一下關。
    /// 開著是朱紅底、亮金邊，關著是暗的，選的隊伍有開有關時只亮金邊。有哪些看 Core/Abilities.cs。
    /// </summary>
    internal sealed partial class Hud
    {
        private sealed class SkillView { public Ability A; public Button Box; public VisualElement Glow; public Label Seal; }

        private readonly List<SkillView> skillViews = new List<SkillView>();
        private VisualElement skills, skillRow;
        private Label skillTip;
        private Ability pointed;
        private const float SkillsWide = 340, Coin = 31;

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

        private void MakeSkill(Ability a)
        {
            var v = new SkillView { A = a, Box = Btn(skillRow, "", () => { game.UseSkill(a); Refresh(); }) };
            Button b = v.Box;
            b.style.width = b.style.height = b.style.minHeight = Coin;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            Pad(b, 0, 0);
            b.style.marginLeft = b.style.marginRight = 3;
            Border(b, 2, Rim);
            Round(b, Coin / 2);
            v.Glow = Quiet(b);
            v.Glow.style.position = Position.Absolute;
            v.Glow.style.left = v.Glow.style.right = v.Glow.style.top = v.Glow.style.bottom = -14;
            v.Glow.style.backgroundImage = halo ??= Halo();
            v.Seal = Text(b, a.Seal, 16, serif);
            v.Seal.style.unityTextAlign = TextAnchor.MiddleCenter;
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
                v.Box.style.backgroundColor = all ? Cinnabar : Lacquer2;
                Border(v.Box, 2, any ? Gilt : v.A == pointed ? Kit.Hex(0xb08a4a) : Rim);
                v.Seal.style.color = all ? Color.white : any || v.A == pointed ? Gilt : Kit.Hex(0xb9a488);
                Visible(v.Glow, all);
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
