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
                for (int i = 0; i < 110; i++) { w.Affair = null; Pass(w, 1); if (w.Affair != null && Tales.Of(w.Affair).Realm == null) { if (!seen.TryGetValue(w.Affair, out HashSet<int> s)) seen[w.Affair] = s = new HashSet<int>(); s.Add(w.Season % 4); } }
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
            w = World.Open("yan", 5); for (int i = 0; i < 60; i++) { w.Affair = null; Pass(w, 1); if (w.Affair != null) Assert.That(w.Matter?.Realm, Is.Null.Or.EqualTo("yan")); }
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
            Assert.That(Pick("mirror", 1).Deeds.Select(d => d.Say(w, "qi")).Where(s => s != null), Is.Empty, "不在的人不寫"); foreach (Deed d in Pick("mirror", 1).Deeds) d.Do(w, "qi"); Assert.That(zou.Loyal, Is.EqualTo(loyal));
        }

        [Test]
        public void When_things_change_before_the_answer_there_is_nothing_left_to_decide()
        {
            void Gone(string id, string what, Action<World> change)
            {
                Tale t = Tales.Of(id); World w = Stage(t); w.Affair = id; Assert.That((w.Matter, w.Moot()), Is.EqualTo((t, (string)null)), what); change(w); int epic = w.Epic.Count, news = w.News.Count;
                Assert.That(w.Matter, Is.Null, what); for (int i = 0; i < t.Options.Length; i++) Assert.That(w.Answer(i), Is.Not.Null, what); Assert.That((w.Epic.Count, w.News.Count), Is.EqualTo((epic, news)), what + "：沒發生的事不能寫進年表");
                World r = SaveFile.Read(SaveFile.Write(w), out string why); Assert.That(why, Is.Null); Assert.That((r.EndTurn(), r.Affair, r.Epic.Count(e => t.Options.Any(o => o.News == e.Text))), Is.EqualTo(((string)null, (string)null, 0)), what + "：朝臣也沒得選");
                Assert.That((w.Moot(), w.Affair, w.Moot()), Is.EqualTo((t.Title, (string)null, (string)null)), what + "：說一次就好");
            }
            Gone("shang", "商鞅走了", w => w.LetGo(w.Who("商鞅"))); Gone("mirror", "鄒忌走了", w => w.LetGo(w.Who("鄒忌"))); Gone("pact", "公子卬死了", w => w.Bury(w.Who("公子卬"))); Gone("pact", "秦、魏停戰", w => w.Peace("qin", "wei"));
            Gone("flood", "敵軍被打退了", w => First(w, "wei").Cell = World.CellOf(At(w, "大梁").Place)); Gone("flood", "趙、魏停戰", w => w.Peace("zhao", "wei")); Gone("refugee", "那兩國不打了", w => w.Peace("han", "qi"));
            Gone("breach", "決口的城割給別國了", w => { foreach (string n in new[] { "大梁", "鄴" }) w.Capture(At(w, n), "chu", null); }); Gone("bride", "向秦國宣戰了", w => w.Declare("yan", "qin"));
            Gone("chase", "和齊國停戰了", w => w.Peace("wei", "qi")); Gone("chase", "和求救的韓國停戰了", w => w.Peace("wei", "han")); Gone("chase", "孫臏走了", w => w.LetGo(w.Who("孫臏"))); Gone("chase", "龐涓死了", w => w.Bury(w.Who("龐涓")));
            Gone("chase", "打下新鄭，進城了", w => { Host h = w.HostOf(w.Who("龐涓")); w.Capture(At(w, "新鄭"), "wei", h); Assert.That(w.TownAt(h)?.Name, Is.EqualTo("新鄭")); });
            Assert.That(Tales.All.Where(t => t.Still != null).Select(t => t.Id), Is.EquivalentTo(new[] { "maling", "chase" }), "只有這兩件，找上門的條件和還要不要答的條件不一樣");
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
            int at = At(Open("wei"), "鄴").People; (say, w) = Do("wei", Deed.Folk(-10), x => At(x, "安邑").People = 610); Assert.That((say, At(w, "鄴").People, At(w, "安邑").People), Is.EqualTo(($"人口 −{Open("wei").TownsOf("wei").Where(t => t.Name != "安邑").Sum(t => t.People / 10) + 10} 戶", at - at / 10, World.Stay)));
            (say, w) = Do("wei", Deed.FolkAt((x, r) => At(x, "鄴"), 400)); Assert.That((say, At(w, "鄴").People), Is.EqualTo(("鄴的人口 +400 戶", at + 400)));
            // 住不下的不能寫成住得下：寫幾戶就是幾戶，電腦也照這個數算
            (say, w) = Do("wei", Deed.FolkAt((x, r) => At(x, "鄴"), 400), x => At(x, "鄴").People = x.MostPeople(At(x, "鄴")) - 50); Assert.That((say, At(w, "鄴").People), Is.EqualTo(("鄴的人口 +50 戶", w.MostPeople(At(w, "鄴")))));
            World full = Open("wei"); foreach (Town t in full.TownsOf("wei")) t.People = full.MostPeople(t); At(full, "鄴").People -= 30; Assert.That(Deed.Folk(5).Say(full, "wei"), Is.EqualTo("人口 +30 戶")); Assert.That(Deed.Folk(5).Worth(full, "wei"), Is.EqualTo(30 * Regent.Hand));
            At(full, "鄴").People += 30; Assert.That((Deed.Folk(5).Say(full, "wei"), Deed.Folk(5).Worth(full, "wei"), Deed.FolkAt((x, r) => At(x, "鄴"), 400).Say(full, "wei")), Is.EqualTo(((string)null, 0.0, (string)null)), "都住滿了就沒有作用");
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
        public void A_truce_needs_the_other_side_to_agree()
        {
            static World Siege(string me)      // 齊國圍著大梁，魏軍只剩四分之一
            {
                World x = Open(me); x.Declare("qi", "wei"); x.Season++; Host h = First(x, "qi"); Town liang = At(x, "大梁"); h.Cell = World.CellOf(liang.Place) + 1; h.Siege = liang.Place;
                foreach (Host v in x.HostsOf("wei")) foreach (Troop t in v.Troops) t.N = Math.Max(1, t.N / 4);
                return x;
            }
            Deed d = Deed.Truce("qi");
            // 齊國是玩家：派人來談，玩家點頭才停
            World w = Siege("qi"); Assert.That(d.Say(w, "wei"), Is.EqualTo("向齊提議停戰")); d.Do(w, "wei"); Assert.That((w.AtWar("qi", "wei"), w.Besieged(At(w, "大梁")), w.Asks.Single().From, w.Asks[0].Has(Good.Truce)), Is.EqualTo((true, true, "wei", true)));
            Assert.That(w.Answer(w.Asks[0], false), Is.Null); Assert.That(w.AtWar("qi", "wei")); d.Do(w, "wei"); Assert.That(w.Answer(w.Asks[0], true), Is.Null); Assert.That((w.AtWar("qi", "wei"), w.Besieged(At(w, "大梁"))), Is.EqualTo((false, false)));
            w = Siege("qi"); Assert.That(w.Propose(new Deal { From = "wei", To = "qi", Both = { new Term { Kind = Good.Truce } }, Give = { new Term { Kind = Good.Gold, N = 300 } } }), Is.Null); d.Do(w, "wei"); Assert.That(w.Asks.Single().Give.Single().N, Is.EqualTo(300), "已經帶著錢來求和，不能換成空手的");
            w = Open("qi"); Assert.That(d.Say(w, "wei"), Is.Null); d.Do(w, "wei"); Assert.That((w.Breaks("qi", "wei"), w.Asks.Count), Is.EqualTo(((string)null, 0)), "沒在打仗，也不能替玩家答應四季不打");
            // 齊國是電腦：照平常談判的秤，佔上風就不肯
            w = Siege("wei"); Assert.That(w.Bars(World.Truce("wei", "qi")), Is.Null); Assert.That(d.Say(w, "wei"), Is.EqualTo("和齊停不了戰：他們不肯")); d.Do(w, "wei"); Assert.That((w.AtWar("qi", "wei"), w.Besieged(At(w, "大梁"))), Is.EqualTo((true, true))); Assert.That(d.Worth(w, "wei"), Is.Zero, "談不成就不值錢");
            w = Open("wei"); w.Declare("qi", "wei"); Assert.That(d.Say(w, "wei"), Does.Contain("還沒開打"));
        }

        [Test]
        public void The_king_of_wei_cannot_end_the_players_siege_by_himself()
        {
            int came = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                World w = World.Open("qi", seed); w.Season = 45; w.Pending.Clear(); w.Declare("qi", "wei"); w.Season++; Host h = First(w, "qi"); Town liang = At(w, "大梁"); h.Cell = World.CellOf(liang.Place) + 1; h.Siege = liang.Place;
                w.Told["mencius"] = 60; w.Of("wei").Told = -99; w.Season = 68; w.Pending.Clear(); liang.Stores = 9; w.EndSeason();
                if (!w.Told.ContainsKey("xuzhou")) continue;
                came++; Assert.That((w.AtWar("qi", "wei"), h.Siege), Is.EqualTo((true, liang.Place)), $"種子 {seed}：打滿十二季的仗，也要玩家點頭才停");
                if (w.Epic.Last().Text == Pick("xuzhou", 0).News) Assert.That(w.Asks.Count(a => a.From == "wei" && a.Has(Good.Truce)), Is.EqualTo(1), $"種子 {seed}：來談停戰");
            }
            Assert.That(came, Is.GreaterThan(3));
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
            Assert.That(up.Length, Is.EqualTo(2)); foreach (Town t in up) { Assert.That(say, Does.Contain(t.Name)); Assert.That(t.Wall, Is.EqualTo(At(o, t.Name).Wall + 1)); Assert.That(t.Stores, Is.EqualTo(w.MostStores(t))); Assert.That(w.Borders("zhao", w.Towns[Atlas.Next[t.Place].First(n => w.Towns[n].Realm != "zhao")].Realm)); }
            (say, w) = Do("zhao", Deed.Walls(2), x => { foreach (Town t in x.TownsOf("zhao")) t.Wall = 3; }); Assert.That(say, Is.Null);
            // 牆已經到頂、正在蓋第三級、被圍住的，都不能硬塞
            (say, w) = Do("zhao", Deed.Walls(9), x => { foreach (Town t in x.TownsOf("zhao")) { if (World.Capital(t)) { t.Wall = 2; t.Building = World.Wall; t.Began = 0; t.Due = 3; t.Paid = 100; } else if (t.Name == "代") { x.Declare("yan", "zhao"); First(x, "yan").Siege = t.Place; } else t.Wall = 3; } }); Assert.That(say, Is.Null);
            int men = o.HostsOf("zhao").SelectMany(h => h.Troops).Sum(t => t.N); (say, w) = Do("zhao", Deed.Troops(-10)); Assert.That(say, Is.EqualTo("軍隊 −10%")); Assert.That(w.HostsOf("zhao").SelectMany(h => h.Troops).Sum(t => t.N), Is.InRange(men * .88, men * .92));
        }

        /* ---- 內容 ---- */

        /// <summary>擺出讓這件事發生的局面：走到那一年，人和條件都在。</summary>
        private static World Stage(Tale t)
        {
            if (t.Base != 350) return Tale286Tests.Stage(t);
            if (t.Id == "maling" || t.Id == "chase") { World m = MalingTests.Siege(t.Realm); m.Of(m.Player).Gold = 5000; if (t.Id == "chase") { m.Ambush(false); m.Affair = null; } return m; }
            World w = Open(t.Realm ?? "wei"); void To(int season) { w.Season = season - 1; w.Pending.Clear(); w.EndSeason(); w.Affair = null; }
            int at = Enumerable.Range(4, 116).First(s => t.Dated(s)); w.Who("鄒忌").Born = 0;
            switch (t.Id)
            {
                case "merit": w.Who("子發").Merit = 50; break;
                case "fengze": w.Capture(At(w, "濮陽"), "wei", null); break;
                case "pact": case "shang": w.Who("商鞅").Born = 0; w.Declare("qin", "wei"); w.Season++; First(w, "wei").Hero = null; Assert.That(w.Appoint(w.Who("公子卬"), First(w, "wei").Id, -1), Is.Null); break;
                case "plough": w.Who("大戊午").Born = 0; break;
                case "flood": w.Declare("wei", "zhao"); break;
                case "refugee": w.Declare("han", "qi"); break;
                case "breach": w.Who("白圭").Born = 0; break;
            }
            if (t.Id == "zhangyi") { To(84); while (w.Season < at) { w.EndSeason(); w.Affair = null; } } else To(at);
            if (t.Id == "flood") First(w, "wei").Cell = World.CellOf(At(w, "邯鄲").Place) + 2;
            w.Told.Clear(); w.Of(w.Player).Gold = 5000; w.Of(w.Player).Grain = 600;
            return w;
        }

        [TestCaseSource(nameof(Ids))]
        public void Every_story_can_happen_and_every_choice_can_be_lived_with(string id)
        {
            Tale t = Tales.Of(id); World first = Stage(t); string me = first.Player;
            Assert.That(first.Ripe(t, me), Is.EqualTo(id != "chase"), "擺出來的局面要讓它發生；減灶要等齊國設了伏才問"); string story = t.Story(first, me); Assert.That(story.Length, Is.InRange(15, 110), story);
            for (int i = 0; i < t.Options.Length; i++)
            {
                World w = Stage(t); Option o = t.Options[i]; w.Affair = id;
                Assert.That(w.Bar(o), Is.Null, o.Text); string[] said = o.Deeds.Select(d => d.Say(w, me)).ToArray();
                if (!(i == 1 && (id == "zhangyi" || id == "far"))) Assert.That(said, Has.None.Null, $"{o.Text}：有一筆沒有作用，名字寫錯了？");      // 張儀、范雎還沒替秦國做事，不用他們也沒有影響
                World twin = SaveFile.Read(SaveFile.Write(w), out _); for (int k = 0; k < said.Length; k++) { Assert.That(o.Deeds[k].Say(twin, me), Is.EqualTo(said[k]), $"{o.Text}：前面幾筆做完，這一筆就和先前寫的不一樣了"); o.Deeds[k].Do(twin, me); }
                Assert.That(w.Answer(i), Is.Null); if (t.Realm != null) Assert.That(w.Epic.Where(e => e.Season == w.Season).Select(e => e.Text), Does.Contain(o.News)); else Assert.That(w.News.Last().Text, Is.EqualTo(o.News));
                string text = SaveFile.Write(w); World back = SaveFile.Read(text, out string why); Assert.That(why, Is.Null, o.Text); Assert.That(SaveFile.Write(back), Is.EqualTo(text));
                w.Player = ""; for (int until = w.Season + 8; w.Season < until;) Regent.Step(w);
            }
        }
        /// <summary>每個年代的史事，加上天災人事。</summary>
        private static readonly Tale[] Everything = Tales.All.Concat(Epoch.All.Skip(1).SelectMany(e => e.Stories)).ToArray();
        private static IEnumerable<string> Ids => Everything.Select(t => t.Id);

        [Test]
        public void There_is_always_a_choice_that_costs_nothing()
        {
            foreach (Tale t in Everything) { World w = Stage(t); w.Of(w.Player).Gold = w.Of(w.Player).Grain = 0; Assert.That(t.Options.Count(o => w.Bar(o) == null), Is.GreaterThan(0), t.Title); Assert.That(Regent.Choose(w, w.Player, t), Is.GreaterThanOrEqualTo(0), t.Title); }
        }

        [Test]
        public void A_chance_that_may_not_last_is_taken_quickly()
        {
            int came = 0; for (ulong seed = 1; seed <= 30; seed++) { World w = MalingTests.Siege("qi"); w.Luck.State = seed * 104729; for (int i = 0; i < 3 && w.Affair != "maling"; i++) { w.Affair = null; w.Of("qi").Told = -99; w.Season--; w.Pending.Clear(); w.EndSeason(); w.Who("龐涓").Born = w.Who("孫臏").Born = 0; } if (w.Affair == "maling") came++; }
            Assert.That(came, Is.GreaterThan(20), "龐涓不會一直圍在那裡：機會一出現，每季都有一半會發生");
        }

        [Test]
        public void Stories_name_their_sources_and_disasters_have_none()
        {
            foreach (Tale t in Everything)
            {
                Assert.That((t.Options.Length, t.Options.Count(o => o.Past)), Is.InRange((2, 0), (3, 1)), t.Title); foreach (Option o in t.Options) { Assert.That(o.Text.Length, Is.InRange(1, 30), o.Text); Assert.That(o.News.Length, Is.InRange(5, 30), o.News); }
                if (t.Realm == null) { Assert.That((t.Source, t.From, t.Options.Any(o => o.Past)), Is.EqualTo(((string)null, 0, false)), t.Title); continue; }
                Assert.That(t.Source, Does.Contain("《").And.Contain("》")); Assert.That((t.From >= t.Until, t.From <= t.Base, t.Until > t.Base - 30), Is.EqualTo((true, true, true)), t.Title); Assert.That(States.Order, Does.Contain(t.Realm));
            }
            Assert.That(Everything.Select(t => t.Id).Distinct().Count(), Is.EqualTo(Everything.Length)); Assert.That(Everything.SelectMany(t => t.Options).Select(o => o.News).Distinct().Count(), Is.EqualTo(Everything.Sum(t => t.Options.Length)), "年表上每一行都不一樣");
            Assert.That(States.Order.Where(r => Epoch.All.Any(e => e.Stories.Count(t => t.Realm == r) < 2)), Is.Empty, "每一國至少兩件");
        }

        [Test]
        public void A_story_needs_the_people_it_is_about()
        {
            World w = Stage(Tales.Of("pact")); w.Heroes.Remove(w.Who("商鞅")); foreach (Host h in w.Hosts) if (h.General == "商鞅") h.Hero = null; Assert.That(w.Ripe(Tales.Of("pact"), "qin"), Is.False); Assert.That(w.Ripe(Tales.Of("shang"), "qin"), Is.False);
            w = Stage(Tales.Of("pact")); Hero ang = w.Who("公子卬"); First(w, "wei").Hero = null; ang.Holder = "han"; ang.Since = w.Season; Assert.That(w.Ripe(Tales.Of("pact"), "qin"), Is.False, "已經被別國關著"); w = Stage(Tales.Of("pact")); w.Peace("qin", "wei"); Assert.That(w.Ripe(Tales.Of("pact"), "qin"), Is.False);
            w = Stage(Tales.Of("zhangyi")); w.Hail("張儀", "chu", 70); Assert.That(w.Ripe(Tales.Of("zhangyi"), "qin"), Is.False, "跟了楚國"); Assert.That(Deed.Come("張儀", 85).Say(w, "qin"), Is.Null);
            w = Stage(Tales.Of("jade")); w.Hail("張儀", "chu", 65); Assert.That(w.Ripe(Tales.Of("jade"), "chu"), Is.False); w.Season = 88; Assert.That(w.Ripe(Tales.Of("zhangyi"), "qin"), Is.False);
        }

        [Test]
        public void The_trap_at_the_treaty_takes_the_general_and_breaks_his_army()
        {
            World w = Stage(Tales.Of("pact")); Host h = w.HostOf(w.Who("公子卬")); int men = h.Troops.Sum(t => t.N), mind = w.Regard("wei", "qin"), trust = w.Of("qin").Trust; w.Affair = "pact";
            Assert.That(Pick("pact", 0).Deeds.Select(d => d.Say(w, "qin")), Is.EqualTo(new[] { "公子卬的軍隊 −40%", "公子卬被俘", "信用 −20", "魏的態度 −20" })); Assert.That(w.Answer(0), Is.Null);
            Assert.That((w.Who("公子卬").Holder, h.Hero, w.Of("qin").Trust, w.Regard("wei", "qin")), Is.EqualTo(("qin", (Hero)null, trust - 20, mind - 20))); Assert.That(h.Troops.Sum(t => t.N), Is.InRange(men * .58, men * .62));
        }

        [Test]
        public void The_flood_drives_out_every_invader_and_hurts_the_town_nearby()
        {
            World w = Stage(Tales.Of("flood")); Host h = First(w, "wei"); int men = h.Troops.Sum(t => t.N), mood = At(w, "邯鄲").Mood, people = At(w, "邯鄲").People; h.Siege = At(w, "邯鄲").Place; w.Affair = "flood";
            Assert.That(w.Matter.Story(w, "zhao"), Does.Contain("魏").And.Contain("邯鄲")); Assert.That(w.Answer(0), Is.Null);
            Assert.That((w.TownAt(h)?.Realm, h.Siege), Is.EqualTo(("wei", -1)), "解圍，退回自己的城"); Assert.That(h.Troops.Sum(t => t.N), Is.InRange(men * .68, men * .72)); Assert.That((At(w, "邯鄲").Mood, At(w, "邯鄲").People), Is.EqualTo((mood - 25, people - people * 12 / 100)));
        }

        [Test]
        public void Disasters_strike_where_they_can()
        {
            World w = Stage(Tales.Of("breach")); Assert.That(w.TownOf(w.Who("白圭")).Name, Is.EqualTo("大梁")); string with = Pick("breach", 0).Deeds[0].Say(w, "wei"); Assert.That(w.Release(w.Who("白圭")), Is.Null); string without = Pick("breach", 0).Deeds[0].Say(w, "wei");
            Assert.That((with, without), Is.EqualTo(($"金 −{-w.Levy("wei", -.15)}", $"金 −{-w.Levy("wei", -.3)}")), "白圭會治水，便宜一半"); Assert.That(w.Ripe(Tales.Of("breach"), "chu"), Is.False, "楚國不靠河水");
            w = Stage(Tales.Of("locust")); int crop = w.TownsOf("wei").Sum(w.CropOf), others = w.TownsOf("han").Sum(w.CropOf), grain = w.Of("wei").Grain; w.Affair = "locust"; Assert.That(Pick("locust", 1).Deeds[0].Say(w, "wei"), Is.EqualTo("這一季的秋收 −30%")); Assert.That(w.Answer(1), Is.Null);
            Assert.That(w.TownsOf("wei").Sum(w.CropOf), Is.InRange(crop * .68, crop * .72)); Assert.That((w.Of("wei").Grain, w.TownsOf("han").Sum(w.CropOf)), Is.EqualTo((grain, others)), "庫存不動，別國也不受影響"); w.Pending.Clear(); w.EndSeason(); Assert.That(w.Of("wei").Yield, Is.Zero, "只有這一年");
            w = Stage(Tales.Of("refugee")); Assert.That(w.Matter ?? Tales.Of("refugee"), Is.Not.Null); string story = Tales.Of("refugee").Story(w, "wei"); Assert.That(story, Does.StartWith("韓").Or.StartWith("齊")); w.Peace("han", "qi"); Assert.That(w.Ripe(Tales.Of("refugee"), "wei"), Is.False, "都不打仗，就沒有流民");
            // 住滿的城收不了人：改去別座，都滿了就不會來
            w = Stage(Tales.Of("refugee")); string Gain() => Pick("refugee", 0).Deeds[1].Say(w, "wei"); Town full = w.Towns.First(t => Gain().StartsWith(t.Name + "的")); full.People = w.MostPeople(full); Assert.That(Gain(), Does.Not.StartWith(full.Name));
            foreach (Town t in w.TownsOf("wei")) t.People = w.MostPeople(t) - 20; Assert.That(w.Ripe(Tales.Of("refugee"), "wei"), Is.False, "只住得下二十戶，不值得問");
            full.People = w.MostPeople(full) - 150; w.Affair = "refugee"; int had = full.People; Assert.That(Gain(), Is.EqualTo($"{full.Name}的人口 +150 戶")); Assert.That(w.Answer(0), Is.Null); Assert.That(full.People, Is.EqualTo(had + 150));
        }

        [Test]
        public void A_player_who_is_tricked_is_told_who_suffered_and_how_much()
        {
            string[] News(string tale, string realm, string me, Action<World> change = null)
            {
                World w = Stage(Tales.Of(tale)); w.Player = me; First(w, "wei").Siege = tale == "flood" ? At(w, "邯鄲").Place : -1; change?.Invoke(w); w.News.Clear(); foreach (Deed d in Pick(tale, 0).Deeds) d.Do(w, realm);
                return w.News.Select(n => n.Text).Where(n => n.Contains("成")).ToArray();
            }
            string led = First(Stage(Tales.Of("flood")), "wei").General; Assert.That(led, Is.Not.Null);
            Assert.That(News("flood", "zhao", "wei").Single(), Does.StartWith(led).And.Contain("水").And.Contain("三成")); Assert.That(News("flood", "zhao", "wei", w => First(w, "wei").Hero = null).Single(), Does.Contain("我們"), "沒有主將也要說是我們的");
            Assert.That(News("pact", "qin", "wei").Single(), Does.StartWith("公子卬的軍隊").And.Contain("四成")); Assert.That(News("flood", "zhao", "zhao"), Is.Empty, "別國的軍隊不用報");
        }

        [Test]
        public void While_an_affair_waits_nobody_is_sent_away_as_a_hostage()
        {
            World w = Stage(Tales.Of("shang")); Hero s = w.Who("商鞅"); if (w.HostOf(s) != null || w.TownOf(s) != null) Assert.That(w.Appoint(s, -1, -1), Is.Null); s.From = -1;
            var d = new Deal { From = "qin", To = "chu", Give = { new Term { Kind = Good.Hostage, Who = "商鞅" } } }; Assert.That(w.Bars(d), Is.Null); w.Affair = "shang"; Assert.That(w.Bars(d), Does.Contain("決定")); Assert.That(w.Propose(d), Is.Not.Null); Assert.That((s.Holder, w.Matter?.Id), Is.EqualTo(((string)null, "shang")));
            Hero other = w.HeroesOf("chu").First(); other.From = -1; foreach (Host h in w.Hosts) if (h.Hero == other) h.Hero = null; foreach (Town t in w.Towns) if (t.Keeper == other) t.Keeper = null; Assert.That(w.NoLodge(other, "qi"), Is.Null, "別國不受影響"); Assert.That(w.Answer(1), Is.Null); Assert.That(w.Bars(d), Is.Null);
        }

        [Test]
        public void Laying_the_trap_says_who_else_will_join_the_war()
        {
            World w = Stage(Tales.Of("maling")); string War() => Pick("maling", 0).Deeds[0].Say(w, "qi"); Assert.That(War(), Is.EqualTo("和魏開戰"));
            Assert.That(w.Sign("wei", "yan", Treaty.Ally), Is.Null); Assert.That(War(), Does.Contain("燕")); Hero h = w.Who("鄒忌"); foreach (Town t in w.Towns) if (t.Keeper == h) t.Keeper = null; h.Holder = "wei"; h.Pledge = true; h.Since = w.Season; Assert.That(War(), Does.Contain("鄒忌").And.Contain("俘虜"));
        }
    }
}
