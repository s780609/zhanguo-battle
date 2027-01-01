using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>用計的介面：派誰去、哪一種計、對誰，機會一項一項怎麼來的，成了和失手各會怎樣。</summary>
    internal sealed partial class Hud
    {
        /// <summary>表單上現在挑的：誰去、對誰、哪一種計。</summary>
        private string spy, aimed;
        private int trick = Plots.Divide;

        /// <summary>可以去那一國用計，按鈕才亮。</summary>
        private bool Shady(string id) => !Era.Of(id).Minor && !Era.Of(id).Dead && id != Me && !Era.Kin(Me, id);

        /// <summary>到這一國用計。who 是先幫玩家挑好的人。</summary>
        internal void ShowPlots(string at, string who = null)
        {
            string name = Lords.Name(at), title = Era.AtWar(Me, at) ? $"派人潛入{name}" : $"在{name}用計";
            void Back() => ShowCourts(at);
            Hero[] can = Era.HeroesOf(Me).Where(x => Era.NoSpy(x, at) == null).OrderByDescending(x => x.Skill[Hero.Wit]).ThenBy(x => x.Name, StringComparer.Ordinal).ToArray();
            Hero h = can.FirstOrDefault(x => x.Name == (who ?? spy)) ?? can.FirstOrDefault();
            if (h == null)
            {
                VisualElement none = Form(title, 560, ("看武將", () => ShowHeroes()), ("返回", Back));
                Para(none, "沒有人可以派。用計的人要閒著，或已經在那裡當使者；帶兵、守城的，要先召回都城。", 16, 4);
                return;
            }
            spy = h.Name;
            var all = Era.Aims(Me, at, trick).Select(a => (Aim: a, No: Era.NoPlot(h, at, trick, a), Odds: Era.Likely(h, at, trick, a))).OrderBy(x => x.No == null || x.No == "金不夠" ? 0 : 1).ThenByDescending(x => x.Odds).ThenBy(x => x.Aim, StringComparer.Ordinal).ToArray();
            if (all.All(x => x.Aim != aimed)) aimed = all.FirstOrDefault().Aim;
            string aim = aimed, no = aim == null ? "沒有對象" : Era.NoPlot(h, at, trick, aim);
            int price = aim == null ? 0 : Era.PriceOf(at, trick, aim);
            void Go()
            {
                if (!game.Did(Era.Scheme(h, at, trick, aim))) return;
                Back();
                RealmSay($"{h.Name}去{Era.Deed(at, trick, aim)}，下一季見分曉。");
            }
            VisualElement b = Form(title, 930, (aim == null ? "動手" : $"動手　{price:N0} 金", Go), ("返回", Back));
            Enable((Button)sheetBox[sheetBox.childCount - 1][0], MyTurn && no == null);

            VisualElement who_ = Row(b);
            who_.style.alignItems = Align.Center;
            who_.style.flexWrap = Wrap.Wrap;
            Text(who_, "派誰去", 15, bold).style.marginRight = 10;
            foreach (Hero x in can)
            {
                Hero one = x;
                Button p = Mini(who_, $"{x.Name}　智 {x.Skill[Hero.Wit]}{(x.Trait == Core.Campaign.Trait.Ruse ? "，善謀" : "")}", true, () => ShowPlots(at, one.Name));
                p.style.marginRight = 6; p.style.marginBottom = 4;
                Pressed(p, x == h);
            }
            if (h.Envoy == at) Text(who_, "他是我們在那裡的使者", 14, plain).style.opacity = .8f;

            VisualElement kinds = Row(b);
            kinds.style.marginTop = 6;
            foreach (int k in new[] { Plots.Divide, Plots.Court, Plots.Rumor, Plots.Discord })
            {
                int one = k;
                Button p = Btn(kinds, Plots.Name(k), () => { trick = one; aimed = null; ShowPlots(at); });
                p.style.flexGrow = 1; p.style.flexBasis = 0; p.style.minHeight = 38;
                if (k > 1) p.style.marginLeft = 6;
                Pressed(p, k == trick);
            }
            Label note = Para(b, Plots.Note(trick), 14, 6);
            note.style.marginTop = 6; note.style.opacity = .85f;

            VisualElement two = Row(b), left = Quiet(two), right = Quiet(two);
            left.style.width = 470; left.style.marginRight = 24;
            left.style.height = right.style.height = 380;
            right.style.flexGrow = 1; right.style.flexBasis = 0;
            left.pickingMode = right.pickingMode = PickingMode.Position;
            VisualElement list = Scroller(left, "計" + at + trick);
            foreach ((string one, string bar, int odds) in all) AimLine(list, one, at, odds, bar, one == aim, () => { aimed = one; ShowPlots(at); });
            if (all.Length == 0) Para(list, trick == Plots.Court ? $"{name}現在沒有忠誠 {World.Restless} 以下的人。先離間，讓國君疑心他，就招攬得動。" : "沒有可以下手的對象。", 15, 4);
            if (aim == null) return;
            Forecast(Scroller(right, "機會"), h, at, aim, no);
        }

        /// <summary>對象的一行：名字、現在怎樣、機會；不能下手的寫原因。</summary>
        private void AimLine(VisualElement parent, string aim, string at, int odds, string no, bool on, Action click)
        {
            Button r = Btn(parent, "", click);
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.minHeight = 32;
            r.style.backgroundColor = on ? Lacquer2 : Color.clear;
            Border(r, 1, on ? Gilt : Color.clear);
            Pad(r, 1, 8);
            r.style.unityTextAlign = TextAnchor.MiddleLeft;
            Text(r, Era.AimName(trick, aim), 15, bold).style.width = 82;
            Label now = Text(r, Standing(at, aim), 14, plain);
            now.style.flexGrow = 1; now.style.flexShrink = 1; now.style.overflow = Overflow.Hidden;
            bool open = no == null || no == "金不夠";
            Label end = Text(r, open ? $"{odds}%" : "不行", 15, bold);
            end.style.color = open ? Gilt : Pale;
            end.style.opacity = open ? 1 : .6f;
        }

        /// <summary>這個對象現在怎樣。</summary>
        private string Standing(string at, string aim)
        {
            switch (trick)
            {
                case Plots.Rumor:
                    Town t = Era.Towns[int.Parse(aim, CultureInfo.InvariantCulture)];
                    return $"民心 {t.Mood}，{(t.Keeper == null ? "沒有郡守" : $"郡守{t.Keeper.Name}")}{(Era.Inside(t).Any() ? "，有軍隊" : "")}";
                case Plots.Discord: return $"{Lords.Name(at)}對他 {Signed(Era.Regard(at, aim))}，他對{Lords.Name(at)} {Signed(Era.Regard(aim, at))}{(Era.Between(at, aim)?.Signed[(int)Treaty.Ally] == true ? "，同盟" : "")}";
                default:
                    Hero h = Era.Who(aim);
                    return $"忠誠 {h.Loyal}，" + (Era.HostOf(h) != null ? "帶兵" : Era.TownOf(h) is Town k ? $"守{k.Name}" : h.Envoy != null ? $"出使{Lords.Name(h.Envoy)}" : "沒有差事") + $"，{Native(h)}";
            }
        }

        /// <summary>挑到的那一個：機會一項一項寫，成了和失手各會怎樣。</summary>
        private void Forecast(VisualElement body, Hero h, string at, string aim, string no)
        {
            string name = Lords.Name(at);
            Text(body, Era.Deed(at, trick, aim), 20, serif).style.color = Gilt;
            VisualElement big = Row(body);
            big.style.alignItems = Align.FlexEnd; big.style.marginBottom = 4;
            Text(big, "機會", 15, bold).style.marginRight = 8;
            Text(big, $"{Era.Likely(h, at, trick, aim)}%", 26, bold);
            if (no != null) { Label l = Text(big, Alarm(no), 15, bold); l.style.marginLeft = 12; l.style.marginBottom = 3; }
            foreach ((string why, int points) in Era.Chances(h, at, trick, aim))
            {
                VisualElement r = Row(body);
                Text(r, why, 14, plain).style.width = 200;
                Text(r, points < 0 ? Alarm(Signed(points)) : Signed(points), 14, bold);
            }
            Fact(body, "成了", Won(h, at, aim)).style.marginTop = 6;
            Fact(body, "失手", $"信用少 {World.Disgrace}，{name}對我們的態度少 {World.Offence}，接下來一年查得更緊。金拿不回來，{h.Name}有一半的機會被關起來。");
            Para(body, Era.AtWar(Me, at) ? "打仗的時候他是偷偷進去的，辦完就回都城。" : "辦完以後，他留在那裡當使者。", 13, 0).style.opacity = .75f;
        }

        /// <summary>這一計成了會怎樣。</summary>
        private string Won(Hero h, string at, string aim)
        {
            int bite = Plots.Bite(trick, h.Skill[Hero.Wit]); string name = Era.AimName(trick, aim);
            switch (trick)
            {
                case Plots.Divide:
                    int was = Era.Who(aim).Loyal, left = Math.Max(0, was - bite);
                    return $"{name}的忠誠從 {was} 掉到 {left}。" + (left < World.Leaves ? "春天他可能會走，也招攬得動。" : left <= World.Restless ? "這時候就招攬得動。" : $"掉到 {World.Restless} 以下就招攬得動。");
                case Plots.Court: return $"{name}放下手上的差事，來替我們做事，忠誠 60。{Lords.Name(at)}對我們的態度少 {World.Poached}。";
                case Plots.Rumor:
                    int mood = Era.Towns[int.Parse(aim, CultureInfo.InvariantCulture)].Mood;
                    return $"{name}的民心從 {mood} 掉到 {Math.Max(0, mood - bite)}。低於 {World.Breaking(Era.Of(at))}，又沒有軍隊守著，就會叛變。";
                default: return $"{Lords.Name(at)}和{name}對彼此的態度各少 {bite}。" + (Era.Between(at, aim)?.Signed[(int)Treaty.Ally] == true ? "交情冷了，他們的同盟就會解除。" : "");
            }
        }
    }
}
