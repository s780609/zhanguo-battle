using System;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>馬陵：什麼時候湊得成、伏擊的機會、成功和失手的結果、玩家是魏時的「減灶」、親自打完的結果。</summary>
    public class MalingTests
    {
        /// <summary>前 343 年，龐涓帶兵圍著韓國的新鄭，韓國向齊國求救；田忌帶著齊軍，孫臏在齊國。</summary>
        internal static World Siege(string me)
        {
            World w = Open(me); w.Season = 27; w.Pending.Clear(); w.EndSeason(); w.Affair = null;
            Assert.That(w.Declare("wei", "han"), Is.Null); w.Season++; Assert.That(w.Hostile("wei", "han"));
            Host h = Led(w, "龐涓"); h.Cell = World.CellOf(At(w, "新鄭").Place); h.Siege = At(w, "新鄭").Place; w.Told.Clear();
            w.Hail("太子申", "wei", 70); Assert.That(Led(w, "田忌").Realm, Is.EqualTo("qi")); return w;
        }
        private static Host Led(World w, string who) => w.HostOf(w.Who(who)) ?? throw new Exception(who + "沒有帶兵");
        private static int Men(Host h) => h.Troops.Sum(t => t.N);
        /// <summary>讓下一次擲骰小於或不小於 odds。</summary>
        private static void Roll(World w, double odds, bool hit) { for (ulong s = 1; ; s++) if (new Zhanguo.Core.Campaign.Dice(s).Next() < odds == hit) { w.Luck.State = s; return; } }

        [Test]
        public void Han_cries_for_help_and_the_trap_can_be_laid()
        {
            World w = Siege("qi"); Trap t = w.Maling();
            Assert.That((t.Prey, t.Bait.Name, t.Sage.Name, t.Chasers.General, t.Ambushers.General), Is.EqualTo(("han", "龐涓", "孫臏", "龐涓", "田忌"))); Assert.That(w.Ripe(Tales.Of("maling"), "qi"));
            Assert.That(Tales.Of("maling").Story(w, "qi"), Does.Contain("韓"));
        }

        [Test]
        public void Without_any_one_of_the_conditions_there_is_no_trap()
        {
            void No(string what, string why, Action<World> spoil) { World w = Siege("qi"); spoil(w); Assert.That(w.Maling(), Is.Null, what); Assert.That(w.Bar(Tales.Of("maling").Options[0]), Does.Contain(why), what); Assert.That(w.Ripe(Tales.Of("maling"), "qi"), Is.False, what); Assert.That(w.Bar(Tales.Of("maling").Options[1]), Is.Null, "不去總是可以"); Assert.That(Tales.Of("maling").Story(w, "qi"), Is.Not.Empty); }
            No("龐涓在城裡待命", "龐涓", w => { Host h = Led(w, "龐涓"); h.Siege = -1; h.Cell = World.CellOf(At(w, "大梁").Place); }); No("龐涓死了", "龐涓", w => w.Bury(w.Who("龐涓"))); No("龐涓投了別國", "龐涓", w => w.Who("龐涓").Realm = "chu");
            No("孫臏被俘", "孫臏", w => { w.Who("孫臏").Holder = "chu"; }); No("孫臏走了", "孫臏", w => w.LetGo(w.Who("孫臏")));
            No("齊、魏有約", "約", w => { w.Peace("qi", "wei"); w.Between("qi", "wei").TruceUntil = w.Season + 8; }); No("魏沒在打仗", "魏", w => w.Peace("wei", "han")); No("齊也在打韓國", "魏", w => { w.Declare("qi", "han"); });
            No("齊國沒有軍隊", "軍隊", w => { foreach (Host h in w.HostsOf("qi").ToArray()) h.Troops.Clear(); });
            World early = Siege("qi"); early.Season = 24; Assert.That(early.Ripe(Tales.Of("maling"), "qi"), Is.False); early.Season = 52; Assert.That(early.Ripe(Tales.Of("maling"), "qi"), Is.False, "過了前 338 年就不再有");
        }

        [Test]
        public void The_odds_come_from_the_two_minds()
        {
            World w = Siege("qi"); Trap t = w.Maling(); t.Sage.Skill[Hero.Wit] = 80; t.Bait.Skill[Hero.Wit] = 58; Assert.That(t.Odds, Is.EqualTo(.72).Within(1e-9));
            t.Sage.Skill[Hero.Wit] = 100; t.Bait.Skill[Hero.Wit] = 40; Assert.That(t.Odds, Is.EqualTo(.9)); t.Sage.Skill[Hero.Wit] = 40; t.Bait.Skill[Hero.Wit] = 90; Assert.That(t.Odds, Is.EqualTo(.3));
            t.Sage.Skill[Hero.Wit] = 80; t.Bait.Skill[Hero.Wit] = 58; Assert.That(Tales.Of("maling").Options[0].Deeds.Select(d => d.Say(w, "qi")), Has.Some.Contains("72%"), "玩家看得到機會");
            Assert.That(t.Stakes, Does.Contain($"−{World.Routed}%").And.Contain($"−{World.Beaten}%").And.Contain($"田忌的軍隊 −{World.Missed}%"), "親自指揮之前也看得到輸贏的代價");
        }

        [Test]
        public void When_the_trap_works_pang_juan_dies_and_his_army_is_broken()
        {
            World w = Siege("qi"); Host h = Led(w, "龐涓"), qi = Led(w, "田忌"); int men = Men(h), ours = Men(qi), mind = w.Regard("han", "qi"), merit = w.Who("田忌").Merit, sage = w.Who("孫臏").Merit;
            w.Affair = "maling"; Roll(w, w.Maling().Odds, true); Assert.That(w.Answer(0), Is.Null);
            Assert.That((w.Affair, w.Who("龐涓"), h.Hero, h.Siege), Is.EqualTo(((string)null, (Hero)null, (Hero)null, -1))); Assert.That(w.Lord(h.Cell), Is.EqualTo("wei"), "退回自己的城"); Assert.That(Men(h), Is.InRange(men * .28, men * .32)); Assert.That(Men(qi), Is.EqualTo(ours));
            Assert.That((w.Who("太子申").Holder, w.AtWar("qi", "wei"), w.Regard("han", "qi")), Is.EqualTo(("qi", true, mind + 25))); Assert.That((w.Who("田忌").Merit > merit, w.Who("孫臏").Merit > sage, w.Won), Is.EqualTo((true, true, 1)));
            Assert.That(w.Epic.Last().Text, Does.Contain("太子申被俘").And.Contain("齊"), "表單和換季的消息都看這一行"); Assert.That(w.Besieged(At(w, "新鄭")), Is.False); string[] epic = w.Epic.Where(e => e.Season == w.Season).Select(e => e.Text).ToArray(); Assert.That(epic, Does.Contain(Tales.Of("maling").Options[0].News)); Assert.That(epic.Last(), Does.Contain("馬陵").And.Contain("龐涓"));
            string text = SaveFile.Write(w); World back = SaveFile.Read(text, out string why); Assert.That(why, Is.Null); Assert.That(SaveFile.Write(back), Is.EqualTo(text)); w.Player = ""; for (int i = 0; i < 6000 && w.Season < 40; i++) Regent.Step(w);
        }

        [Test]
        public void When_it_fails_the_army_of_qi_pays()
        {
            World w = Siege("qi"); Host h = Led(w, "龐涓"), qi = Led(w, "田忌"); int men = Men(h), ours = Men(qi); w.Affair = "maling"; Roll(w, w.Maling().Odds, false); Assert.That(w.Answer(0), Is.Null);
            Assert.That(Men(qi), Is.InRange(ours * .58, ours * .62)); Assert.That((Men(h), h.General, h.Siege, w.Who("太子申").Holder, w.AtWar("qi", "wei"), w.Lost), Is.EqualTo((men, "龐涓", At(w, "新鄭").Place, (string)null, true, 1))); Assert.That(w.Epic.Last().Text, Does.Contain("馬陵"));
        }

        [Test]
        public void Refusing_to_help_costs_only_the_friendship()
        {
            World w = Siege("qi"); int mind = w.Regard("han", "qi"); w.Affair = "maling"; Assert.That(w.Answer(1), Is.Null); Assert.That((w.Regard("han", "qi"), w.AtWar("qi", "wei"), Led(w, "龐涓").Siege), Is.EqualTo((mind - 15, false, At(w, "新鄭").Place)));
        }

        [Test]
        public void It_works_without_the_crown_prince_and_without_tian_ji()
        {
            World w = Siege("qi"); w.Bury(w.Who("太子申")); Host qi = Led(w, "田忌"); w.Bury(w.Who("田忌")); Assert.That(w.Maling().Ambushers.Realm, Is.EqualTo("qi")); w.Affair = "maling"; Roll(w, w.Maling().Odds, true); Assert.That(w.Answer(0), Is.Null); Assert.That(w.Who("龐涓"), Is.Null);
            w = Siege("qi"); Host lone = Led(w, "龐涓"); foreach (Town t in w.Towns) if (t.Realm == "wei") t.Realm = "han"; w.Affair = "maling"; Roll(w, w.Maling().Odds, true); Assert.That(w.Answer(0), Is.Null); Assert.That(w.Hosts, Does.Not.Contain(lone), "沒有退路，全軍覆沒");
        }

        [Test]
        public void A_player_in_wei_is_asked_whether_to_give_chase()
        {
            World w = null; int asked = 0;
            for (ulong seed = 1; seed <= 40 && asked == 0; seed++) { w = Siege("wei"); w.Luck.State = seed; w.Of("qi").Told = w.Of("wei").Told = -99; for (int i = 0; i < 8 && w.Affair != "chase"; i++) { w.Pending.Clear(); w.Affair = null; w.Who("龐涓").Born = w.Who("孫臏").Born = 0; Host h = Led(w, "龐涓"); h.Cell = World.CellOf(At(w, "新鄭").Place); h.Siege = At(w, "新鄭").Place; w.Season--; w.EndSeason(); } if (w.Affair == "chase") asked++; }
            Assert.That(asked, Is.EqualTo(1), "電腦的齊國設了伏，問玩家追不追"); Assert.That((w.Who("龐涓") != null, w.AtWar("qi", "wei"), w.Of("wei").Told), Is.EqualTo((true, true, w.Season)));
            Assert.That(w.News.Where(n => n.Season == w.Season).Select(n => n.Text), Has.None.Contains("伏").And.None.Contains("馬陵"), "還沒回答，不能先說破"); Assert.That(w.Matter.Story(w, "wei"), Does.Contain("灶").And.Contain("孫臏"));
            string text = SaveFile.Write(w); World one = SaveFile.Read(text, out _), two = SaveFile.Read(text, out _), three = SaveFile.Read(text, out _); Assert.That(one.Affair, Is.EqualTo("chase"));
            Roll(one, one.Maling().Odds, true); Assert.That(one.Answer(0), Is.Null); Assert.That((one.Who("龐涓"), one.Lost, one.Affair), Is.EqualTo(((Hero)null, 1, (string)null)));
            int loyal = two.Who("龐涓").Loyal, men = Men(Led(two, "龐涓")); Assert.That(two.Answer(1), Is.Null); Host safe = Led(two, "龐涓"); Assert.That((Men(safe), safe.Siege, two.Lord(safe.Cell), two.Who("龐涓").Loyal), Is.EqualTo((men, -1, "wei", loyal - 15)), "等大軍到齊：撤圍回去，沒有伏擊");
            Assert.That(Regent.Choose(three, "wei", three.Matter), Is.EqualTo(1), "交給朝臣決定的話，不會去追"); Roll(three, three.Maling().Odds, false); Host qi = Led(three, "田忌"); int theirs = Men(qi); Assert.That(three.Answer(0), Is.Null); Assert.That((Men(qi) < theirs * .65, three.Who("龐涓") != null, three.Won), Is.EqualTo((true, true, 1)));
        }

        [Test]
        public void Changing_the_board_before_answering_is_no_way_to_cheat()
        {
            World w = Siege("wei"); w.Ambush(false); Host h = Led(w, "龐涓"); int loyal = w.Who("龐涓").Loyal; h.Cell = World.ZoneOf(h.Cell).First(c => c != h.Cell); Assert.That(w.Appoint(w.Who("龐涓"), -1, -1), Is.Null); Assert.That(w.Bar(w.Matter.Options[0]), Does.Contain("龐涓")); Assert.That(w.Matter.Story(w, "wei"), Is.Not.Empty); Assert.That(w.Answer(0), Is.Not.Null);
            World back = SaveFile.Read(SaveFile.Write(w), out string why); Assert.That(why, Is.Null); foreach (World x in new[] { w, back }) { Host left = x.Find(h.Id); Assert.That(left.Siege, Is.EqualTo(At(x, "新鄭").Place)); Assert.That(x.Answer(1), Is.Null); Assert.That((left.Siege, x.Lord(left.Cell), x.Who("龐涓").Loyal), Is.EqualTo((-1, "wei", loyal - 15)), "先把龐涓調走，那支軍隊還是要撤圍"); }
            w = Siege("qi"); w.Affair = "maling"; w.LetGo(w.Who("孫臏")); Assert.That(w.Answer(0), Does.Contain("孫臏")); Assert.That(w.Affair, Is.EqualTo("maling")); Assert.That(w.Spring(true, true, false), Is.Null, "湊不成就打不了"); Assert.That(w.Who("龐涓"), Is.Not.Null);
        }

        [Test]
        public void Fighting_it_yourself_has_three_endings()
        {
            World Fought(bool won, bool slain, bool lost, out string said) { World x = Siege("qi"); x.Affair = "maling"; x.Luck.State = 5; said = x.Spring(won, slain, lost); Assert.That(said, Is.Not.Empty); Assert.That((x.Affair, x.AtWar("qi", "wei")), Is.EqualTo(((string)null, true))); Assert.That(x.Epic.Select(e => e.Text), Does.Contain(Tales.Of("maling").Options[0].News)); Assert.That(x.Spring(won, slain, lost), Is.Null, "只能打一次"); Assert.That(SaveFile.Read(SaveFile.Write(x), out _), Is.Not.Null); return x; }
            World before = Siege("qi"); int men = Men(Led(before, "龐涓")), ours = Men(Led(before, "田忌")); string text;
            World w = Fought(true, true, false, out text); Assert.That((w.Who("龐涓"), w.Who("太子申").Holder, w.Won), Is.EqualTo(((Hero)null, "qi", 1))); Assert.That(text, Does.Contain("龐涓").And.Contain("太子申"));
            w = Fought(true, false, false, out text); Assert.That(Men(Led(w, "龐涓")), Is.InRange(men * .48, men * .52)); Assert.That((Led(w, "龐涓").Siege, w.Who("太子申").Holder, w.Won), Is.EqualTo((-1, (string)null, 1)));
            w = Fought(false, false, false, out text); Assert.That(Men(Led(w, "田忌")), Is.InRange(ours * .58, ours * .62)); Assert.That((Men(Led(w, "龐涓")), w.Lost), Is.EqualTo((men, 1)));
            w = Fought(false, true, false, out text); Assert.That((w.Who("龐涓"), w.Who("太子申").Holder, w.Lost, Men(Led(w, "田忌")) < ours * .62), Is.EqualTo(((Hero)null, (string)null, 1, true)), "仗打輸了，可是戰場上看到龐涓死了，他就真的死了"); Assert.That(text, Does.Contain("龐涓").And.Contain("戰死")); Assert.That(w.Epic.Last().Text, Does.Contain("龐涓"));
            w = Fought(false, false, true, out text); Assert.That(w.Who("田忌"), Is.Null, "主將戰死就真的戰死"); Assert.That(text, Does.Contain("田忌")); w = Fought(true, true, true, out text); Assert.That((w.Who("田忌"), w.Who("龐涓")), Is.EqualTo(((Hero)null, (Hero)null)), "同歸於盡");
        }

        [Test]
        public void The_computers_settle_it_by_the_dice()
        {
            int won = 0, all = 0;
            for (ulong seed = 1; seed <= 60; seed++) { World w = Siege("yan"); w.Luck.State = seed * 7919; w.Hail("孫臏", "qi", 80); if (Regent.Choose(w, "qi", Tales.Of("maling")) != 0) continue; all++; w.Affair = null; foreach (Deed d in Tales.Of("maling").Options[0].Deeds) d.Do(w, "qi"); if (w.Who("龐涓") == null) won++; }
            Assert.That(all, Is.GreaterThan(30), "電腦的齊國多半會去"); Assert.That(won, Is.InRange(all * .7, all), "孫臏的智高得多，十次有八九次會成");
        }
    }
}
