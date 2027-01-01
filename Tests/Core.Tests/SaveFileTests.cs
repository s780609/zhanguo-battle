using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    public class SaveFileTests
    {
        /// <summary>玩過幾季、什麼都有一點的局面。</summary>
        private static World Busy()
        {
            World w = Open(); Terrain t = Terrain.Shared;
            w.Skill = Skill.Hard;
            w.Hire(At(w, "咸陽").Place, "ruishi"); w.Hire(At(w, "雍").Place, "ji"); w.Build(At(w, "雍").Place, World.Farm); w.Build(At(w, "商").Place, World.Wall); w.Build(At(w, "商").Place, World.Site); w.Build(At(w, "商").Place, World.Wall); w.Build(At(w, "商").Place, World.Wall);
            w.Declare("qin", "han"); w.Declare("wei", "wey"); w.EndSeason();
            Host q = First(w, "qin"); q.Cell = t.Around(World.CellOf(Atlas.Of("宜陽").Id)).First(c => t.Lands[c] == Land.Trail);
            w.Besiege(q.Id, Atlas.Of("宜陽").Id);
            w.March(First(w, "wei").Id, World.CellOf(Atlas.Of("鄴").Id));
            First(w, "chu").Hero = null; First(w, "chu").Guard = World.GuardFull;
            w.Luck.Next(); w.SetTax("qin", 2); w.SetTax("chu", 0); At(w, "陳").Mood = 41; Of(w, "yan").Hungry = true; Of(w, "yan").Grain = 7; Of(w, "yan").Prey = "zhao";
            Assert.That(w.Storm(q.Id), Is.Null);
            // 武將：正要上任的、被關著的、領過賞的、歸順過來的、在別國等著被用的
            Hero trip = w.Who("公子虔"), held = w.Who("公子卬"), paid = w.Who("孫臏"), wild = w.Who("甘龍");
            trip.Due = w.Season + 1; trip.ToTown = At(w, "雍").Place; held.Holder = "qin"; held.Since = 1; held.Asked = 1; paid.Gift = 1; paid.Merit = 130; paid.Level = 1; paid.Spare = 1; paid.Skill[Hero.Rule] = 45; paid.Loyal = 33; wild.Visit = "han";
            // 邦交：互市、同盟、稱臣、信用掉過、態度跳過
            w.Sign("qin", "wei", Treaty.Trade); w.Sign("qi", "yan", Treaty.Ally); w.Submit("zhao", "wei"); w.Nudge("wei", "qin", -33); w.Of("chu").Trust = 28;
            // 使者在路上、質子、求援、周天子
            Assert.That(w.Dispatch(w.Who("田盼"), "chu"), Is.Null); Assert.That(w.Lodge(w.Who("許息"), "chu"), Is.Null); w.Declare("chu", "yan"); w.Son = "chu"; w.SonAt = 1;
            // 別國提議還沒答、這一季收過禮
            w.Seal(DealTests.D("qi", "han", null, new[] { DealTests.T(Good.Gold, 100) }));
            w.Asks.Add(DealTests.D("chu", w.Player, new[] { DealTests.T(Good.Trade), DealTests.T(Good.Pass) }, new[] { DealTests.T(Good.Gold, 120), DealTests.T(Good.Hostage, 0, "江乙") }, new[] { DealTests.T(Good.War, 0, "yan") }));
            // 一國獨大和合縱
            w.Feared = "wei"; w.Union = new League { Target = "wei", Since = 1, Calm = 2, Members = { "han", "qi" } }; w.Of("yan").Away = 9;
            w.Who("江乙").Turned = 0; First(w, "qi").Supply = 41; q.Guard = World.GuardMost(q);
            // 戰績、年表、逐年的紀錄
            w.Won = 3; w.Lost = 1; w.Took = 2; w.Gave = 1; w.Star = "商鞅"; w.StarMerit = 180; w.Epic.Add((1, "秦攻下魏的都城 大梁")); w.Years.Add(new Year { Season = 1, Towns = w.Census().Towns });
            // 說客在路上、剛傳過流言的城、剛抓過說客的國
            Assert.That(w.Scheme(w.Who("公孫壯"), "zhao", Plots.Rumor, At(w, "離石").Place.ToString()), Is.Null); At(w, "陳").Rumor = 1; w.Of("qi").Wary = 5;
            // 等玩家決定的事、發生過的史事、提早來的人
            w.Affair = "drought"; w.Of("qin").Told = 1; w.Told["mirror"] = 1; w.Early.Add("張儀");
            return w;
        }

        [Test]
        public void A_saved_game_reads_back_exactly()
        {
            World w = Busy();
            string text = SaveFile.Write(w);
            World r = SaveFile.Read(text, out string why);
            Assert.That(why, Is.Null);
            Assert.That(SaveFile.Write(r), Is.EqualTo(text));
            Assert.That(text, Does.StartWith("ZHANGUO 7\n"));
            Assert.That(At(r, "商").Queue, Is.EqualTo(new[] { World.Wall, World.Wall })); Assert.That((At(r, "商").Building, At(r, "商").Paid), Is.EqualTo((World.Site, 150)));
            Assert.That(r.Pending.Single().Kind, Is.EqualTo(ClashKind.Storm));
            Assert.That(r.Next().Sides[1].Troops.Count, Is.EqualTo(2));
            Hero trip = r.Who("公子虔"), held = r.Who("公子卬"), paid = r.Who("孫臏");
            Assert.That((trip.Due, trip.ToTown, trip.ToHost), Is.EqualTo((2, At(w, "雍").Place, -1))); Assert.That((held.Realm, held.Holder, held.Since, held.Asked), Is.EqualTo(("wei", "qin", 1, 1)));
            Assert.That((paid.Merit, paid.Level, paid.Spare, paid.Skill[Hero.Rule], paid.Loyal, paid.Gift, paid.Trait), Is.EqualTo((130, 1, 1, 45, 33, 1, Trait.Ruse)));
            Assert.That((r.Who("甘龍").Visit, r.Who("江乙").Turned, First(r, "qi").Supply, At(r, "咸陽").Keeper.Name), Is.EqualTo(("han", 0, 41, "景監")));
            Assert.That((r.Bound("wei", "qin", Treaty.Trade), r.Bound("wei", "qin", Treaty.Pass), r.Kin("yan", "qi"), r.LordOf("zhao")), Is.EqualTo((true, false, true, "wei")));
            Assert.That((r.Regard("wei", "qin"), r.Regard("qin", "wei"), r.Of("chu").Trust, r.Between("qi", "yan").Made), Is.EqualTo((w.Regard("wei", "qin"), w.Regard("qin", "wei"), 28, 1)));
            Assert.That((r.Who("田盼").Envoy, r.Who("田盼").Due, r.Who("許息").Holder, r.Who("許息").Pledge, r.Son, r.SonAt), Is.EqualTo(("chu", 2, "chu", true, "chu", 1)));
            Assert.That(r.Calls.Select(c => (c.Who, c.Foe, c.For, c.Until)), Is.EqualTo(new[] { ("qi", "chu", "yan", 3) }));
            Assert.That((r.Asks.Single().From, r.Asks.Single().To, string.Join("；", new[] { r.Asks[0].Both, r.Asks[0].Give, r.Asks[0].Take }.Select(l => string.Join("、", l.Select(t => $"{t.Kind} {t.N} {t.Who}"))))), Is.EqualTo(("chu", "qin", "Trade 0 、Pass 0 ；Gold 120 、Hostage 0 江乙；War 0 yan")));
            Assert.That(r.Between("qi", "han").Gifts.Sum(), Is.EqualTo(5));
            Assert.That((r.Feared, r.Union.Target, r.Union.Since, r.Union.Calm, string.Join(" ", r.Union.Members), r.Of("yan").Away), Is.EqualTo(("wei", "wei", 1, 2, "han qi", 9))); Assert.That((r.Of("yan").Prey, r.Of("chu").Prey), Is.EqualTo(("zhao", (string)null)));
            Assert.That((r.Won, r.Lost, r.Took, r.Gave, r.Star, r.StarMerit), Is.EqualTo((3, 1, 2, 1, "商鞅", 180))); Assert.That(r.Epic, Is.EqualTo(w.Epic)); Assert.That(r.Years.Select(y => (y.Season, string.Join(" ", y.Towns))), Is.EqualTo(w.Years.Select(y => (y.Season, string.Join(" ", y.Towns)))));
            Hero spy = r.Who("公孫壯"); Assert.That((spy.Envoy, spy.Due, spy.Plot, At(r, "離石").Place.ToString(), spy.Purse), Is.EqualTo(("zhao", 2, Plots.Rumor, spy.Aim, 150))); Assert.That((At(r, "陳").Rumor, At(r, "離石").Rumor, r.Of("qi").Wary, r.Of("zhao").Wary), Is.EqualTo((1, -99, 5, 0)));
            Assert.That(First(r, "chu").General, Is.Null); Assert.That(First(r, "wei").Route, Is.EqualTo(First(w, "wei").Route)); Assert.That(r.Skill, Is.EqualTo(Skill.Hard));
        }

        [Test]
        public void A_loaded_game_goes_on_the_same_way()
        {
            World a = Busy(); a.Pending.Clear();
            World b = SaveFile.Read(SaveFile.Write(a), out _);
            for (int i = 0; i < 10; i++) { a.EndSeason(); b.EndSeason(); a.Continue("wei"); b.Continue("wei"); }
            Assert.That(SaveFile.Write(b), Is.EqualTo(SaveFile.Write(a)));
        }

        [Test]
        public void A_game_can_be_saved_at_any_moment()
        {
            // 各國行動到一半也能開選單存檔。輪完最後一國、還沒換季的那一刻，以前存了讀不回來
            World w = Open(); w.Declare("qin", "wei");
            for (int season = 0; season < 6; season++)
            {
                if (w.Next() is Clash c) w.Settle(c, Odds.Roll(c, w.Luck));
                Assert.That(w.EndTurn(), Is.Null);
                for (bool more = true; more;)
                {
                    more = Regent.Step(w);
                    string text = SaveFile.Write(w);
                    World back = SaveFile.Read(text, out string why);
                    Assert.That(back, Is.Not.Null, $"第 {w.Season} 季輪到 {w.Turn}：{why}");
                    Assert.That(SaveFile.Write(back), Is.EqualTo(text));
                    if (!more && w.Next() is Clash mine) { w.Settle(mine, Odds.Roll(mine, w.Luck)); more = true; }
                }
            }
            Assert.That(w.Season, Is.EqualTo(6));
        }

        [Test]
        public void A_march_that_uses_every_point_can_still_be_saved()
        {
            // 一季剛好走完七格平地：扣到最後會剩 -1e-14，以前這樣的檔讀不回來
            Terrain t = Terrain.Shared;
            int from = Enumerable.Range(0, t.Lands.Length).First(c => c % t.W < t.W - 8 && Enumerable.Range(c, 8).All(k => t.Lands[k] == Land.Plain && !t.Wood[k]));
            Marching.Advance(t, from, Enumerable.Range(from + 1, 7).ToList(), Marching.Season, _ => Entry.Free, out double left);
            Assert.That(left, Is.GreaterThanOrEqualTo(0));
            World w = Open();
            First(w, "qin").Points = -1.07e-14;
            World back = SaveFile.Read(SaveFile.Write(w), out string _);
            Assert.That(back, Is.Not.Null, "已經存壞的檔也要救得回來");
            Assert.That(First(back, "qin").Points, Is.EqualTo(0));
        }

        /// <summary>v2.0.31 玩了 34 季存下來的檔：12 座城換過主人、周亡了、有一座城正被圍。</summary>
        internal static string First => System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "save-v1.txt"));

        [Test]
        public void Saves_from_the_first_release_still_load_and_play_on()
        {
            string old = First;
            World w = SaveFile.Read(old, out string why);
            Assert.That(w, Is.Not.Null, why);
            Assert.That((w.Season, w.Player, w.Towns.Count(t => t.Taken >= 0), w.Hosts.Count(h => h.Siege >= 0)), Is.EqualTo((34, "wei", 12, 1)));
            Assert.That((At(w, "大梁").Farm, At(w, "大梁").Camp, At(w, "安邑").Farm, At(w, "安邑").Wall), Is.EqualTo((2, 2, 2, 3)));
            Town busy = w.Towns.First(t => t.Building != 0);
            Assert.That(busy.Paid, Is.EqualTo(World.CostOf(busy.Building, busy.Level[busy.Building]).Gold));
            foreach (Town t in w.Towns)
            {
                Assert.That(w.Filled(t), Is.LessThanOrEqualTo(World.Slots(t)), t.Name);
                Assert.That(t.People, Is.InRange(1920, w.MostPeople(t)), t.Name); Assert.That(t.Mood, Is.InRange(35, 60), t.Name + "：一讀進來不能馬上叛變");
            }
            Assert.That(w.Realms.Last().Id, Is.EqualTo(Lords.Rebels)); Assert.That(w.Realms.Where(r => !r.Minor).Select(r => (r.Grain, r.Tax)), Is.All.EqualTo((300, 1)));
            string text = SaveFile.Write(w);
            Assert.That(text, Does.StartWith("ZHANGUO 7\n"));
            Assert.That(SaveFile.Write(SaveFile.Read(text, out _)), Is.EqualTo(text));
            Lawful(w); PlaysOn(w);
        }

        /// <summary>有變法以前的存檔：七國都補上開局就推行過的法令。</summary>
        private static void Lawful(World w) => Assert.That(w.Realms.Where(r => !r.Minor && !r.Dead).Select(r => (r.Id, r.Done)), Is.EqualTo(w.Realms.Where(r => !r.Minor && !r.Dead).Select(r => (r.Id, Laws.Start(r.Id)))), "本來就推行過的法令");

        /// <summary>舊存檔讀進來還能接著玩：玩家自己先玩兩年，再全部交給電腦玩十年。</summary>
        private static void PlaysOn(World w)
        {
            for (int until = w.Season + 8; w.Season < until && w.End == Ending.None;)
            {
                while (w.Next() is Clash mine) w.Settle(mine, Odds.Roll(mine, w.Luck));      // 玩家的仗也自動結算
                if (w.PlayerTurn) w.EndTurn();
                while (Regent.Step(w)) { }
            }
            w.Player = "";
            for (int until = w.Season + 40; w.Season < until && w.End == Ending.None;) Regent.Step(w);
        }

        /// <summary>第二階段的規則玩了 44 季存下來的檔：景舍和孔夜已經戰死，其他五位還在帶兵，兩座城正被圍。</summary>
        internal static string Second => System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "save-v2.txt"));

        [Test]
        public void Saves_from_the_second_release_keep_their_generals_and_the_dead_stay_dead()
        {
            World w = SaveFile.Read(Second, out string why);
            Assert.That(w, Is.Not.Null, why);
            Assert.That((w.Season, w.Player, w.Hosts.Count(h => h.Siege >= 0), w.Towns.Count(t => t.Queue.Count > 0)), Is.EqualTo((44, "wei", 2, 2)));
            Assert.That(w.Hosts.Where(h => h.Hero != null).Select(h => (h.Realm, h.General)), Is.EquivalentTo(new[] { ("qin", "商鞅"), ("wei", "龐涓"), ("zhao", "趙澹"), ("qi", "田忌"), ("yan", "燕固") }));
            foreach (string dead in new[] { "景舍", "孔夜" }) Assert.That(w.Who(dead), Is.Null, dead);
            Assert.That(w.HeroesOf("chu").Select(h => h.Name), Is.EquivalentTo(new[] { "子發", "昭奚恤", "江乙" })); Assert.That(At(w, "臨淄").Keeper?.Name, Is.EqualTo("鄒忌")); Assert.That(At(w, "郢").Keeper, Is.Null, "郢已經被韓國攻下");
            Assert.That(w.Who("太子申").Realm, Is.Empty, "該出現的都出現了，等人用"); Assert.That(w.Who("公孫衍"), Is.Null, "還沒到他的年代");
            Assert.That(w.AgeOf(w.Who("龐涓")), Is.EqualTo(51)); Assert.That(w.Hosts.Select(h => h.Supply), Is.All.EqualTo(100));
            string text = SaveFile.Write(w);
            Assert.That(text, Does.StartWith("ZHANGUO 7\n")); Assert.That(SaveFile.Write(SaveFile.Read(text, out _)), Is.EqualTo(text));
            Lawful(w); PlaysOn(w);
        }

        /// <summary>第三階段的規則玩了 39 季存下來的檔：韓國派人來求和，兩支趙軍正在圍城，白圭被韓國關著。</summary>
        internal static string Third => System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "save-v3.txt"));

        [Test]
        public void Saves_from_the_third_release_open_with_no_treaties_and_a_fair_name()
        {
            World w = SaveFile.Read(Third, out string why);
            Assert.That(w, Is.Not.Null, why);
            Assert.That((w.Season, w.Player, w.Hosts.Count(h => h.Siege >= 0), w.Who("白圭").Holder), Is.EqualTo((39, "qin", 2, "han")));
            Assert.That(w.Realms.Select(r => r.Trust), Is.All.EqualTo(World.Fair));
            Assert.That(w.Pacts.Count(p => p.Signed.Any(x => x) || p.Vassal != null || p.Mind.Any(m => m != 0)), Is.Zero);
            Assert.That((w.AtWar("qin", "han"), w.AtWar("wei", "qin"), w.Breaks("zhao", "yan")), Is.EqualTo((true, false, "停戰（還有 3 季）")));
            Deal offer = w.Asks.Single(); Assert.That((offer.From, offer.To, offer.Both.Single().Kind), Is.EqualTo(("han", "qin", Good.Truce))); Assert.That(w.Bars(offer), Is.Null);
            string text = SaveFile.Write(w);
            Assert.That(text, Does.StartWith("ZHANGUO 7\n")); Assert.That(SaveFile.Write(SaveFile.Read(text, out _)), Is.EqualTo(text));
            Lawful(w); PlaysOn(w);
        }

        /// <summary>第四階段的規則玩了 75 季存下來的檔：魏已經亡國，秦燕楚合縱對付齊，韓趙稱臣，兩國的求援還沒答。</summary>
        internal static string Fourth => System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "save-v4.txt"));

        [Test]
        public void Saves_from_the_fourth_release_keep_their_treaties_and_start_their_annals_now()
        {
            World w = SaveFile.Read(Fourth, out string why);
            Assert.That(w, Is.Not.Null, why);
            Assert.That((w.Season, w.Player, w.Feared, w.Of("wei").Dead, w.Calls.Count), Is.EqualTo((75, "zhao", "qi", true, 2)));
            Assert.That((w.Union.Target, string.Join(" ", w.Union.Members), w.Pacts.Count(p => p.Vassal != null)), Is.EqualTo(("qi", "qin yan chu", 2)));
            Assert.That(w.Years.Select(y => (y.Season, y.Towns.Sum())), Is.EqualTo(new[] { (75, 40) }), "從讀進來的這一季記起"); Assert.That(w.Epic, Is.Empty);
            Hero best = w.HeroesOf("zhao").OrderByDescending(h => h.Merit).First(); Assert.That(best.Merit, Is.GreaterThan(0)); Assert.That((w.Star, w.StarMerit, w.Won, w.Took), Is.EqualTo((best.Name, best.Merit, 0, 0)));
            string text = SaveFile.Write(w);
            Assert.That(text, Does.StartWith("ZHANGUO 7\n")); Assert.That(SaveFile.Write(SaveFile.Read(text, out _)), Is.EqualTo(text));
            PlaysOn(w);
        }

        /// <summary>第六階段第一小版（v2.0.38）的規則玩了 75 季存下來的檔：秦燕魏合縱對付齊，韓楚稱臣，四位使者在外，玩家還有一件大疫沒決定。</summary>
        internal static string Fifth => System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "save-v5.txt"));

        [Test]
        public void Saves_from_the_fifth_release_have_nobody_plotting_yet()
        {
            World w = SaveFile.Read(Fifth, out string why);
            Assert.That(w, Is.Not.Null, why);
            Assert.That((w.Season, w.Player, w.Feared, w.Affair, w.Calls.Count, w.Heroes.Count(h => h.Envoy != null), w.Pacts.Count(p => p.Vassal != null)), Is.EqualTo((75, "wei", "qi", "plague", 1, 4, 2)));
            Assert.That((w.Union.Target, string.Join(" ", w.Union.Members), w.Told.Count, w.Years.Count, w.Epic.Count), Is.EqualTo(("qi", "yan qin wei", 16, 19, 32)));
            Assert.That(w.Heroes.All(h => h.Plot == 0 && h.Aim == null && h.Purse == 0) && w.Towns.All(t => t.Rumor == -99) && w.Realms.All(r => r.Wary == 0));
            string text = SaveFile.Write(w);
            Assert.That(text, Does.StartWith("ZHANGUO 7\n")); Assert.That(SaveFile.Write(SaveFile.Read(text, out _)), Is.EqualTo(text));
            PlaysOn(w);
        }

        /// <summary>第六階段第二小版的規則玩了 52 季存下來的檔：秦魏齊燕合縱對付楚，韓稱臣，玩家派了江乙去秦國傳流言，還有一件大疫沒決定。</summary>
        internal static string Sixth => System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "save-v6.txt"));

        [Test]
        public void Saves_from_before_there_was_a_second_opening_belong_to_the_first()
        {
            World w = SaveFile.Read(Sixth, out string why);
            Assert.That(w, Is.Not.Null, why);
            Assert.That((w.Began, w.Date, w.Player, w.Feared, w.Affair, w.Calls.Count, w.Of("han").Wary), Is.EqualTo((350, "前 337 年 春", "chu", "chu", "plague", 1, 32)));
            Hero spy = w.Who("江乙"); Assert.That((spy.Envoy, spy.Plot, w.Towns.Count(t => t.Rumor >= 0), string.Join(" ", w.Union.Members)), Is.EqualTo(("qin", Plots.Rumor, 4, "qin wei qi yan")));
            string text = SaveFile.Write(w);
            Assert.That(text, Does.StartWith("ZHANGUO 7\n")); Assert.That(SaveFile.Write(SaveFile.Read(text, out _)), Is.EqualTo(text));
            foreach (string old in new[] { First, Second, Third, Fourth, Fifth }) Assert.That(SaveFile.Read(old, out _).Began, Is.EqualTo(350));
            PlaysOn(w);
        }

        [Test]
        public void A_saved_game_remembers_which_opening_it_came_from()
        {
            World w = EpochTests.Later("yan", 3); w.Season = 9; string text = SaveFile.Write(w); World r = SaveFile.Read(text, out string why);
            Assert.That(why, Is.Null); Assert.That((r.Began, r.Date, SaveFile.Write(r) == text), Is.EqualTo((286, "前 284 年 夏", true)));
            string Bad(string line) { World b = SaveFile.Read(text.Replace("\nEND\n", $"\n{line}\nEND\n"), out string no); Assert.That(b == null, Is.EqualTo(no != null)); return no; }
            Assert.That(Bad("told mirror 1"), Is.Not.Null, "鄒忌早就不在了"); Assert.That(Bad("early 張儀"), Is.Not.Null, "張儀也是");
        }

        /// <summary>手改出來的：陳沒有資源地卻在蓋、在排，或格子塞了四種。打開那座城的面板會出錯，所以不能讀進來。</summary>
        private static string Overbuilt(int building, int queued)
        {
            World w = Open(); Town t = At(w, "陳");
            Assert.That(World.SiteOf(t), Is.EqualTo(Yield.None)); Assert.That(World.Slots(t), Is.EqualTo(3));
            if (building == World.Farm) t.Level[World.Smith] = t.Level[World.Market] = 1;
            t.Building = building; if (building != 0) t.Due = 2; if (queued != 0) t.Queue.Add(queued);
            return SaveFile.Write(w);
        }

        [Test]
        public void Broken_files_are_refused_with_a_reason()
        {
            string good = SaveFile.Write(Busy());
            string Swap(string from, string to) { string t = System.Text.RegularExpressions.Regex.Replace(good, from, to, System.Text.RegularExpressions.RegexOptions.Multiline); Assert.That(t, Is.Not.EqualTo(good), from); return t; }
            var bad = new List<string> { null, "", "隨便寫的東西", good.Replace("ZHANGUO 7", "ZHANGUO 99"), good.Replace(" ji ", " xx "), good.Replace("realm qin", "realm qqq"), good.Replace("\nluck ", "\nluck x"),
                good.Replace("\nqueue ", "\nqueue 3 3 3 3 3 "), good.Replace("\nqueue ", "\nqueue 12 "), good.Replace("\nworks 0", "\nworks 4"), good.Replace("\nworks 0", "\nworks"),
                Swap(@"^town 0 qin \d+", "town 0 qin -5"), Swap(@"^(town 0 qin \d+) \d+", "$1 101"), Swap("^hero 公子虔 qin qin", "hero 商鞅 qin qin"), Swap("^hero 景監 qin qin", "hero 景監 qin wei"), Swap("^hero 甘龍 qin -", "hero 甘龍 qin qqq"), Swap("^hero 孫臏 qi qi 60", "hero 孫臏 qi qi 160"),
                Swap("^(host [0-9]+ qin) 商鞅", "$1 景監"), Swap("^(host [0-9]+ qin) 商鞅", "$1 沒有這人"), Swap("^(hero 公子虔 .* )2 -1 1 ", "${1}2 -1 39 "), Swap("^(host [0-9]+ qi 田忌 .* )41$", "${1}101"), Swap("^realm rebel 0 0 1 1 1", "realm rebel 0 0 1 1 0"), Swap("^realm rebel", "realm qin"), Swap("^(realm qin [0-9]+ [0-9]+) 2", "$1 3"),
                Swap("^(realm chu .*) 28 0 1024 0 0 - -99 0 0$", "$1 101 0 1024 0 0 - -99 0 0"), Swap("^(realm chu .*) 1024 0 0 - -99 0 0$", "$1 8192 0 0 - -99 0 0"), Swap("^(realm chu .*) 1024 0 0 - -99 0 0$", "$1 1024 10 4 - -99 0 0"), Swap("^(realm lu .*) 0 0 0 - -99 0 0$", "$1 2 0 0 - -99 0 0"), Swap("^(realm yan .*) zhao -99 0 0$", "$1 yan -99 0 0"), Swap("^(realm yan .*) zhao -99 0 0$", "$1 lu -99 0 0"), Swap("^pact qi yan", "pact qi qi"), Swap("^pact qi yan", "pact yan qqq"), Swap("^(pact .*) zhao 0 0$", "$1 han 0 0"), Swap("^(pact wei zhao .*)$", "$1\n$1"), Swap(@"^(pact qi yan -1 0 0) \S+ \S+", "$1 0 101"), Swap("^(pact qi yan .*) - 0 0$", "$1 yan 0 0"), Swap("^(pact qi yan .*) 0$", "$1 16"), Swap(@"^pact (han qin \S+ \S+ \S+ \S+ \S+) 0", "pact $1 1"),
                Swap("^(hero 許息 .*) chu (.*) 1 0 - 0$", "$1 - $2 1 0 - 0"), Swap("^(hero 許息 .*) chu (.*) 1 0 - 0$", "$1 han $2 1 0 - 0"), Swap("^(hero 田盼 .*) chu 0 0 - 0$", "$1 qi 0 0 - 0"), Swap("^(hero 許息 .*) - 1 0 - 0$", "$1 qi 1 0 - 0"), Swap("^call qi chu yan", "call qi qi yan"), Swap("^call qi chu yan", "call qi - yan"),
                Swap("^union wei 1 2 han qi$", "union wei 1 2 han"), Swap("^union wei 1 2 han qi$", "union wei 1 2 han han"), Swap("^union wei 1 2 han qi$", "union wei 1 2 han wei"), Swap("^union wei 1 2 han qi$", "union wei 1 2 han song"), Swap("^union wei 1 2 han qi$", "union wei 1 2 han zhao"), Swap("^(union .*)$", "$1\n$1"),
                Swap("^deal chu qin$", "deal chu chu"), Swap("^deal chu qin$", "deal qin qin"), Swap("^term 0 4 ", "term 3 4 "), Swap("^term 0 4 ", "term 0 12 "),
                Swap("^year 1 ", "year 0 "), Swap("^year 1 ", "year 7 "), Swap(@"^(year 0 \d+) \d+", "$1 39"), Swap(@"^(year 0 .*) \d+$", "$1"), Swap("^year .*\n", ""), Swap("^(game .*) 商鞅 180 drought -1 350$", "$1 商鞅 0 drought -1 350"), Swap("^(game .*) 商鞅 180 drought -1 350$", "$1 - 180 drought -1 350"), Swap("^epic 1 ", "epic x "),
                Swap("^(game .*) qin ", "$1 rebel "), Swap("^(game .*) qin ", "$1 song "), Overbuilt(World.Site, 0), Overbuilt(0, World.Site), Overbuilt(World.Farm, World.Camp),
                Swap("^(game .*) drought -1 350$", "$1 nosuch -1 350"), Swap("^(game .*) drought -1 350$", "$1 mirror -1 350"), Swap("^(game .*) drought -1 350$", "$1 drought -2 350"), Swap("^(game .*) drought -1 350$", "$1 drought"), Swap("^(game .*) 350$", "$1 300"), Swap("^(game .*) 350$", "$1"), Swap("^(game .*) 350$", "$1 286"), Swap("^told mirror 1$", "told nosuch 1"), Swap("^told mirror 1$", "told drought 1"), Swap("^told mirror 1$", "told mirror 2"), Swap("^(told mirror 1)$", "$1\n$1"),
                Swap("^early 張儀$", "early 沒有這人"), Swap("^early 張儀$", "early 商鞅"), Swap("^(early 張儀)$", "$1\n$1"), Swap("^(realm qin .*) 1 0 0$", "$1 2 0 0"), Swap("^(realm qin .*) 1 0 0$", "$1 1 101 0"),
                Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 5 $2 150"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 3 99 150"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 3 - 150"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 3 $2 -1"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 0 $2 150"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 0 - 150"),
                Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 - 0 3 $2 150"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0 4 nowhere 150"), Swap(@"^(hero 公孫壯 .*) zhao 0 3 (\d+) 150$", "$1 zhao 0"), Swap("^(hero 田盼 .*) chu 0 0 - 0$", "$1 chu 0 0 - 7"), Swap("^(realm qi .*) 5$", "$1 -5"), Swap("^(realm qi .*) 5$", "$1"), Swap("^(town 2[0-9] chu .*) 1$", "$1 -100") };
            for (int i = 1; i < 20; i++) bad.Add(good.Substring(0, good.Length * i / 20));
            var r = new Random(4);
            foreach (string text in bad)
            {
                World w = SaveFile.Read(text, out string why);
                Assert.That(w, Is.Null, text == null ? "" : string.Join("\n", text.Split('\n').Except(good.Split('\n')).Take(3)));
                Assert.That(why, Is.Not.Empty);
            }
            for (int i = 0; i < 300; i++)      // 亂改一個字：讀得進來就要能玩，讀不進來就要有理由，都不能當掉
            {
                char[] c = good.ToCharArray(); c[r.Next(c.Length)] = "0123456789- x"[r.Next(13)];
                World w = SaveFile.Read(new string(c), out string why);
                if (w == null) Assert.That(why, Is.Not.Empty); else { w.Next(); w.Pending.Clear(); w.EndSeason(); }
            }
        }
    }
}
