using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>史事和天災：什麼時候找上門、怎麼答、電腦怎麼選，寫的和做的一不一樣。</summary>
    public class TaleTests
    {
        private static Option Pick(string tale, int option) => Tales.Of(tale).Options[option];
        /// <summary>不讓電腦動，只有一季一季過。</summary>
        private static void Pass(World w, int seasons) { for (int i = 0; i < seasons; i++) { w.Pending.Clear(); w.EndSeason(); } }

        /* ---- 什麼時候來 ---- */

        [Test]
        public void A_story_from_the_histories_comes_once_and_only_in_its_years()
        {
            var when = new HashSet<int>(); Tale t = Tales.Of("mirror");
            for (ulong seed = 1; seed <= 12; seed++)
            {
                World w = World.Open("", seed); w.Who("鄒忌").Born = 0; Pass(w, 45);
                Assert.That(w.Told.ContainsKey("mirror"), $"種子 {seed}：條件一直都成立，最後一季以前一定會發生");
                Assert.That(w.Told["mirror"], Is.InRange((350 - t.From) * 4, (350 - t.Until) * 4 + 3)); when.Add(w.Told["mirror"]);
                Assert.That(w.Epic.Count(e => Tales.Of("mirror").Options.Any(o => o.News == e.Text)), Is.EqualTo(1), "只有一次，而且寫進年表");
            }
            Assert.That(when.Count, Is.GreaterThan(5), "不會每一局都在同一季");
            World gone = World.Open("", 3); gone.Release(gone.Who("鄒忌")); foreach (Hero h in gone.Heroes.Where(h => h.Name == "鄒忌").ToArray()) gone.Heroes.Remove(h); Pass(gone, 45);
            Assert.That(gone.Told.ContainsKey("mirror"), Is.False, "人不在就沒有這回事");
        }

        [Test]
        public void A_realm_is_left_alone_for_a_while_after_each_event()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                World w = World.Open("", seed); var last = States.Order.ToDictionary(r => r, r => -99); int all = 0;
                for (int i = 0; i < 100; i++)
                {
                    Pass(w, 1);
                    foreach (string r in States.Order)
                    {
                        if (w.Of(r).Told != w.Season) continue;
                        Assert.That(w.Season - last[r], Is.GreaterThanOrEqualTo(World.Lull), $"{r} 第 {w.Season} 季"); last[r] = w.Season; all++;
                    }
                }
                Assert.That(all, Is.InRange(40, 7 * 34), "百季裡七國加起來總會遇到幾十件");
            }
        }

        [Test]
        public void Every_disaster_comes_in_its_own_season()
        {
            var seen = new Dictionary<string, HashSet<int>>();
            for (ulong seed = 1; seed <= 8; seed++)
            {
                World w = World.Open("yan", seed);
                for (int i = 0; i < 110; i++) { w.Affair = null; Pass(w, 1); if (w.Affair != null && w.Matter.Realm == null) { if (!seen.TryGetValue(w.Affair, out HashSet<int> s)) seen[w.Affair] = s = new HashSet<int>(); s.Add(w.Season % 4); } }
            }
            Assert.That(seen.Count, Is.GreaterThan(2));
            foreach (var s in seen) Assert.That(s.Value, Is.SubsetOf(Tales.Of(s.Key).Seasons ?? new[] { 0, 1, 2, 3 }), s.Key);
        }

        /* ---- 怎麼答 ---- */

        [Test]
        public void The_players_affair_waits_for_an_answer_and_the_rest_are_settled_at_once()
        {
            World w = Open("qi"); w.Affair = "mirror"; int gold = w.Of("qi").Gold, cost = -w.Levy("qi", -.25);
            Assert.That(w.Matter.Title, Is.Not.Empty); Assert.That(cost, Is.GreaterThan(100)); Assert.That(cost % 10, Is.Zero);
            int mood = At(w, "臨淄").Mood, mind = w.Regard("yan", "qi");
            Assert.That(w.Answer(0), Is.Null);
            Assert.That((w.Affair, w.Of("qi").Gold, At(w, "臨淄").Mood, w.Regard("yan", "qi")), Is.EqualTo(((string)null, gold - cost, mood + 10, mind + 8)));
            Assert.That(w.Epic.Last().Text, Is.EqualTo(Pick("mirror", 0).News)); Assert.That(w.Answer(0), Is.Not.Null, "答過就沒有了");
            // 別國的不會停下來等玩家
            w = World.Open("yan", 5); for (int i = 0; i < 60; i++) { w.Affair = null; Pass(w, 1); if (w.Affair != null) Assert.That(w.Matter.Realm, Is.Null.Or.EqualTo("yan")); }
            Assert.That(w.Told.Keys.Count(k => Tales.Of(k).Realm != "yan"), Is.GreaterThan(1));
        }

        [Test]
        public void What_cannot_be_paid_cannot_be_chosen()
        {
            World w = Open("qi"); w.Affair = "mirror"; w.Of("qi").Gold = 90;
            Assert.That(w.Bar(Pick("mirror", 0)), Does.Contain("金不夠")); Assert.That(w.Answer(0), Is.EqualTo(w.Bar(Pick("mirror", 0))));
            Assert.That((w.Of("qi").Gold, w.Affair, w.Epic.Count), Is.EqualTo((90, "mirror", 0)), "沒選成就什麼都沒發生");
            Assert.That(w.Bar(Pick("mirror", 1)), Is.Null); Assert.That(w.Answer(1), Is.Null); Assert.That(w.Answer(7), Is.Not.Null);
        }

        [Test]
        public void The_ministers_decide_when_the_player_does_not()
        {
            World w = Open("qi"); w.Affair = "mirror"; w.Of("qi").Gold = 20;
            Assert.That(w.EndTurn(), Is.Null); Assert.That(w.Affair, Is.Null); Assert.That(w.Epic.Last().Text, Is.EqualTo(Pick("mirror", 1).News), "付不起第一個，只能選第二個");
            w = Open("qi"); w.Affair = "mirror"; int best = Regent.Choose(w, "qi", w.Matter); w.EndTurn(); Assert.That(w.Epic.Last().Text, Is.EqualTo(Pick("mirror", best).News), "和電腦用同一把尺");
        }

        [Test]
        public void Someone_who_left_before_the_answer_is_not_touched()
        {
            World w = Open("qi"); w.Affair = "mirror"; Assert.That(Pick("mirror", 1).Deeds.Select(d => d.Say(w, "qi")), Has.Some.Contains("鄒忌"));
            Hero zou = w.Who("鄒忌"); int loyal = zou.Loyal; Assert.That(w.Release(zou), Is.Null);
            Assert.That(Pick("mirror", 1).Deeds.Select(d => d.Say(w, "qi")).Where(s => s != null), Is.Empty, "不在的人不寫"); Assert.That(w.Answer(1), Is.Null); Assert.That(zou.Loyal, Is.EqualTo(loyal));
        }

        [Test]
        public void An_affair_dies_with_its_realm()
        {
            World w = Open("qi"); w.Affair = "mirror"; foreach (Town t in w.TownsOf("qi").ToArray()) w.Capture(t, "yan", null);
            Assert.That(w.Of("qi").Dead); Assert.That(w.Affair, Is.Null); Assert.That(w.Answer(0), Is.Not.Null);
            foreach (Town t in w.Towns) t.Mood = 100;      // 沒有人造反，齊不會復國
            Pass(w, 8); Assert.That((w.Of("qi").Dead, w.Affair), Is.EqualTo((true, (string)null)), "亡了國，不會再有事找上門");
        }

        [Test]
        public void Affairs_and_what_has_been_told_are_saved()
        {
            World w = Open("qi"); Pass(w, 20); w.Affair = "drought"; w.Told["mirror"] = 9; w.Of("qi").Told = 19; string text = SaveFile.Write(w);
            World r = SaveFile.Read(text, out string why); Assert.That(why, Is.Null); Assert.That(SaveFile.Write(r), Is.EqualTo(text));
            Assert.That((r.Affair, r.Told["mirror"], r.Of("qi").Told, r.Told.Count), Is.EqualTo(("drought", 9, 19, w.Told.Count)));
            foreach (string bad in new[] { text.Replace(" drought", " nothing"), text.Replace("told mirror 9", "told mirrors 9"), text.Replace("told mirror 9", "told mirror 99"), text.Replace("told mirror 9", "told mirror 9\ntold mirror 9"), text.Replace(" drought", " fengze") })
            { Assert.That(bad, Is.Not.EqualTo(text)); Assert.That(SaveFile.Read(bad, out why), Is.Null); Assert.That(why, Is.Not.Empty); }
            // 從第四階段的檔讀進來：沒說過任何事，過了年份的不會補說
            World old = SaveFile.Read(SaveFileTests.Fourth, out _); Assert.That((old.Affair, old.Told.Count), Is.EqualTo(((string)null, 0))); old.Player = ""; Pass(old, 30);
            Assert.That(old.Told.Keys.Where(k => 350 - Tales.Of(k).Until < 75 / 4), Is.Empty);
        }

        /* ---- 寫的和做的一樣 ---- */

        private static (string Say, World After) Do(string me, Deed d, Action<World> before = null)
        {
            World w = Open(me); before?.Invoke(w); string say = d.Say(w, me); d.Do(w, me);
            Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, $"{say}：{why}");
            return (say, w);
        }

        [Test]
        public void Gold_and_grain_scale_with_the_realm_and_never_go_below_zero()
        {
            World w = Open("qin"); int levy = w.TownsOf("qin").Sum(t => t.People) / 16, crop = w.TownsOf("qin").Sum(w.CropOf);
            Assert.That(w.Levy("qin", .5), Is.EqualTo(levy / 2).Within(6)); Assert.That(w.Harvest("qin", .5), Is.EqualTo(crop / 2).Within(6)); Assert.That(w.Levy("qin", .001), Is.EqualTo(10), "再少也有 10");
            (string say, World a) = Do("qin", Deed.Gold(.5)); Assert.That(a.Of("qin").Gold, Is.EqualTo(1000 + w.Levy("qin", .5))); Assert.That(say, Is.EqualTo($"金 +{w.Levy("qin", .5)}"));
            (say, a) = Do("qin", Deed.Grain(-.1)); Assert.That(a.Of("qin").Grain, Is.EqualTo(300 + w.Harvest("qin", -.1))); Assert.That(say, Is.EqualTo($"糧 −{-w.Harvest("qin", -.1)}"));
            Deed dear = Deed.Gold(-2); Assert.That(dear.Bar(w, "qin"), Does.Contain("金不夠")); Assert.That(Deed.Gold(-.1).Bar(w, "qin"), Is.Null); w.Of("qin").Grain = 0; Assert.That(Deed.Grain(-.1).Bar(w, "qin"), Does.Contain("糧不夠"));
        }

        [Test]
        public void Mood_and_people_move_within_their_limits()
        {
            (string say, World w) = Do("wei", Deed.Mood(30), x => At(x, "大梁").Mood = 90); Assert.That((say, At(w, "大梁").Mood, At(w, "鄴").Mood), Is.EqualTo(("民心 +30", 100, 90)));
            (say, w) = Do("wei", Deed.Mood(-8), x => At(x, "大梁").Mood = 5); Assert.That((say, At(w, "大梁").Mood, At(w, "安邑").Mood), Is.EqualTo(("民心 −8", 0, 52))); Assert.That(At(w, "新鄭").Mood, Is.EqualTo(60), "別國的不變");
            (say, w) = Do("wei", Deed.MoodAt((x, r) => At(x, "鄴"), -20)); Assert.That((say, At(w, "鄴").Mood, At(w, "大梁").Mood), Is.EqualTo(("鄴的民心 −20", 40, 60)));
            (say, w) = Do("wei", Deed.MoodAt((x, r) => null, -20)); Assert.That(say, Is.Null);
            int at = At(Open("wei"), "鄴").People; (say, w) = Do("wei", Deed.Folk(-10), x => At(x, "安邑").People = 610); Assert.That((say, At(w, "鄴").People, At(w, "安邑").People), Is.EqualTo(("人口 −10%", at - at / 10, World.Stay)));
            (say, w) = Do("wei", Deed.FolkAt((x, r) => At(x, "鄴"), 400)); Assert.That((say, At(w, "鄴").People), Is.EqualTo(("鄴的人口 +400 戶", at + 400)));
        }

        [Test]
        public void Loyalty_reaches_only_those_who_are_here()
        {
            World o = Open("chu"); int zhao = o.Who("昭奚恤").Loyal, jiang = o.Who("江乙").Loyal, zifa = o.Who("子發").Loyal;
            (string say, World w) = Do("chu", Deed.Faith("昭奚恤", -25)); Assert.That((say, w.Who("昭奚恤").Loyal, w.Who("江乙").Loyal), Is.EqualTo(("昭奚恤的忠誠 −25", zhao - 25, jiang)));
            (say, w) = Do("chu", Deed.Others(-6, "江乙")); Assert.That((say, w.Who("昭奚恤").Loyal, w.Who("江乙").Loyal, w.Who("子發").Loyal), Is.EqualTo(("其他人的忠誠 −6", zhao - 6, jiang, zifa - 6)));
            (say, w) = Do("chu", Deed.Others(4)); Assert.That((say, w.Who("江乙").Loyal), Is.EqualTo(("所有人的忠誠 +4", jiang + 4)));
            (say, w) = Do("chu", Deed.Natives(9)); Assert.That((say, w.Who("江乙").Loyal, w.Who("子發").Loyal), Is.EqualTo(("本國人的忠誠 +9", jiang, zifa + 9)), "江乙是魏國人");
            (say, w) = Do("chu", Deed.Faith("昭奚恤", -25), x => { x.Who("昭奚恤").Holder = "qin"; x.Who("昭奚恤").Since = 0; foreach (Town t in x.Towns) if (t.Keeper?.Name == "昭奚恤") t.Keeper = null; }); Assert.That((say, w.Who("昭奚恤").Loyal), Is.EqualTo(((string)null, zhao)), "被關著的碰不到");
        }

        [Test]
        public void Attitudes_trust_and_truces()
        {
            (string say, World w) = Do("wei", Deed.Mind(-20, "qi", "chu", "wei"), x => { foreach (Town t in x.TownsOf("chu").ToArray()) x.Capture(t, "qin", null); x.Nudge("qi", "wei", -x.Regard("qi", "wei")); });
            Assert.That((say, w.Regard("qi", "wei"), w.Regard("wei", "qi")), Is.EqualTo(("齊的態度 −20", -20, 0)), "楚亡了，自己不算");
            (say, w) = Do("wei", Deed.Both(15, "han", "zhao")); Assert.That((say, w.Regard("han", "wei"), w.Regard("wei", "han"), w.Regard("zhao", "wei")), Is.EqualTo(("和韓、趙的交情 +15", 15, 15, 15)));
            (say, w) = Do("qin", Deed.Trust(-20)); Assert.That((say, w.Of("qin").Trust), Is.EqualTo(("信用 −20", 50)));
            (say, w) = Do("wei", Deed.Truce("qi"), x => { x.Declare("wei", "qi"); x.Season++; }); Assert.That((say, w.AtWar("wei", "qi")), Is.EqualTo(("和齊停戰", false)));
            (say, w) = Do("wei", Deed.Truce("qi")); Assert.That((say, w.Breaks("wei", "qi")), Is.EqualTo(("和齊四季內互不宣戰", "停戰（還有 4 季）")));
        }

        [Test]
        public void People_come_and_go()
        {
            (string say, World w) = Do("qin", Deed.Slain("商鞅", "車裂")); Assert.That((say, w.Who("商鞅"), First(w, "qin").Hero), Is.EqualTo(("商鞅車裂", (Hero)null, (Hero)null)));
            (say, w) = Do("qin", Deed.Gone("商鞅")); Assert.That((say, w.Who("商鞅").Realm, First(w, "qin").Hero), Is.EqualTo(("商鞅離開", "", (Hero)null)));
            (say, w) = Do("chu", Deed.Come("張儀", 65)); Hero z = w.Who("張儀"); Assert.That((say, z.Realm, z.Loyal, w.AgeOf(z)), Is.EqualTo(("張儀替我們做事", "chu", 65, 36 - 21)), "比名冊早來，年紀照算");
            z.Realm = "chu"; Assert.That(w.Execute(z), Is.Not.Null); w.Heroes.Remove(z); w.Season = 83; w.EndSeason(); Assert.That(w.Season, Is.EqualTo(84)); Assert.That(w.Who("張儀"), Is.Null, "來過又死了，時候到了不會再來一個");
            (say, w) = Do("qi", Deed.Lure(2)); Assert.That(say, Is.EqualTo("兩位能人來求見")); Assert.That(w.Guests("qi").Count(), Is.EqualTo(Open("qi").Guests("qi").Count() + 2)); Assert.That(w.Guests("qi").Count(h => h.Skill.Max() >= 65), Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void Walls_and_troops()
        {
            World o = Open("zhao"); (string say, World w) = Do("zhao", Deed.Walls(2)); Town[] up = w.TownsOf("zhao").Where(t => t.Wall > At(o, t.Name).Wall).ToArray();
            Assert.That(up.Length, Is.EqualTo(2)); foreach (Town t in up) { Assert.That(say, Does.Contain(t.Name)); Assert.That(t.Wall, Is.EqualTo(1)); Assert.That(t.Stores, Is.EqualTo(w.MostStores(t))); Assert.That(w.Borders("zhao", w.Towns[Atlas.Next[t.Place].First(n => w.Towns[n].Realm != "zhao")].Realm)); }
            (say, w) = Do("zhao", Deed.Walls(2), x => { foreach (Town t in x.TownsOf("zhao")) t.Wall = 3; }); Assert.That(say, Is.Null);
            // 牆已經到頂、正在蓋第三級、被圍住的，都不能硬塞
            (say, w) = Do("zhao", Deed.Walls(9), x => { foreach (Town t in x.TownsOf("zhao")) { if (World.Capital(t)) { t.Wall = 2; t.Building = World.Wall; t.Began = 0; t.Due = 3; t.Paid = 100; } else if (t.Name == "代") { x.Declare("yan", "zhao"); First(x, "yan").Siege = t.Place; } else t.Wall = 3; } }); Assert.That(say, Is.Null);
            int men = o.HostsOf("zhao").SelectMany(h => h.Troops).Sum(t => t.N); (say, w) = Do("zhao", Deed.Troops(-10)); Assert.That(say, Is.EqualTo("軍隊 −10%")); Assert.That(w.HostsOf("zhao").SelectMany(h => h.Troops).Sum(t => t.N), Is.InRange(men * .88, men * .92));
        }
    }
}
