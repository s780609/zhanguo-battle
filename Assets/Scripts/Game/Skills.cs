using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 部隊技能的按鈕：選到有技能的部隊時，從它的卡片上方浮出來。一個技能一枚印章，
    /// 開著是朱紅底、金框、亮燈，關著是暗的，選的隊伍有開有關時只亮金框。有哪些技能看 Core/Abilities.cs。
    /// </summary>
    internal sealed partial class Hud
    {
        private sealed class SkillView { public Ability A; public Button Box; public VisualElement Lamp, Glow; public Label Seal; }

        private readonly List<SkillView> skillViews = new List<SkillView>();
        private VisualElement skills, skillRow;
        private Label skillTip;
        private Ability pointed;
        private const float SkillsWide = 340;
        /// <summary>第幾個技能的快捷鍵，和 Controls 的 SkillKeys 同一個順序。</summary>
        internal const string SkillLetters = "FGVB";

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

        private void MakeSkill(Ability a, int i)
        {
            var v = new SkillView { A = a, Box = Btn(skillRow, "", () => { game.UseSkill(i); Refresh(); }) };
            Button b = v.Box;
            b.style.width = 60; b.style.height = 64; b.style.minHeight = 64;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.FlexEnd;
            Pad(b, 3, 0);
            Margin(b, 0);
            b.style.marginLeft = b.style.marginRight = 4;
            Border(b, 2, Rim);
            Round(b, 4);
            v.Glow = Quiet(b);
            v.Glow.style.position = Position.Absolute;
            v.Glow.style.left = v.Glow.style.right = -20; v.Glow.style.top = v.Glow.style.bottom = -18;
            v.Glow.style.backgroundImage = halo ??= Halo();
            v.Seal = Text(b, a.Seal, 29, serif);
            v.Seal.style.height = 38;
            v.Seal.style.unityTextAlign = TextAnchor.MiddleCenter;
            Label name = Text(b, a.Name, 12.5f, bold);
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            Label key = Text(b, SkillLetters.Substring(i, 1), 11, bold);
            key.style.position = Position.Absolute;
            key.style.left = 4; key.style.top = 1;
            key.style.color = Gilt;
            v.Lamp = Quiet(b);
            v.Lamp.style.position = Position.Absolute;
            v.Lamp.style.right = 5; v.Lamp.style.top = 5;
            v.Lamp.style.width = v.Lamp.style.height = 7;
            Round(v.Lamp, 4);
            b.RegisterCallback<PointerEnterEvent>(_ => { pointed = a; Refresh(); });
            b.RegisterCallback<PointerLeaveEvent>(_ => { if (pointed == a) pointed = null; Refresh(); });
            skillViews.Add(v);
        }

        /// <summary>照現在選的部隊換按鈕、亮燈。</summary>
        private void RefreshSkills()
        {
            List<Unit> us = game.Picked;
            List<Ability> have = game.Phase == Phase.Play ? Abilities.Of(us).Take(SkillLetters.Length).ToList() : new List<Ability>();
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
                for (int i = 0; i < have.Count; i++) MakeSkill(have[i], i);
            }
            foreach (SkillView v in skillViews)
            {
                List<Unit> fit = us.Where(u => v.A.Fits(u.T)).ToList();
                bool any = fit.Any(v.A.On), all = fit.All(v.A.On);
                v.Box.style.backgroundColor = all ? Cinnabar : Lacquer2;
                Border(v.Box, 2, any ? Gilt : Rim);
                v.Seal.style.color = all ? Color.white : any ? Gilt : Kit.Hex(0xb9a488);
                v.Lamp.style.backgroundColor = all ? Kit.Hex(0xffe9a8) : any ? Gilt : Kit.Hex(0x4a3a34);
                Visible(v.Glow, all);
            }
            Visible(skillTip, pointed != null);
            if (pointed != null)
            {
                Unit u = us.First(x => pointed.Fits(x.T));
                bool on = us.Where(x => pointed.Fits(x.T)).All(pointed.On);
                skillTip.text = $"{Tint(pointed.Name + (on ? "：開著" : "：關著"))}　{pointed.Tip(u)}按一下{(on ? "關掉" : "打開")}，或按 {SkillLetters[skillViews.FindIndex(v => v.A == pointed)]}。";
            }
            Show(skills, true, .16f, rise: 12);
        }

        /// <summary>每幀：對準選到的那幾張卡的正上方，不超出畫面。</summary>
        private void PlaceSkills()
        {
            if (skills.style.display == DisplayStyle.None || float.IsNaN(cards.layout.width)) return;
            float low = 1e9f, high = -1e9f;
            foreach (CardView c in cardViews)
            {
                if (!game.Selected.Contains(c.U) || !c.U.Live || !Abilities.All.Any(a => a.Fits(c.U.T))) continue;
                Rect at = c.Card.Box.layout;
                low = Mathf.Min(low, at.xMin); high = Mathf.Max(high, at.xMax);
            }
            if (low > high) return;      // 正在淡出，留在原地
            float mid = cards.layout.x + (low + high) / 2;
            skills.style.left = Mathf.Clamp(mid - SkillsWide / 2, 4, Mathf.Max(4, hud.layout.width - SkillsWide - 4));
            skills.style.bottom = hud.layout.height - cards.layout.y + 16;
        }
    }
}
