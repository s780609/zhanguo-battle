using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core.Campaign;
using static Zhanguo.Core.Campaign.Deeds;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>前 286 年開局的史事。每件都能發生、每個選項都行得通，由 TaleTests 的通用檢查一起跑；這裡查只有這一局才有的結果。</summary>
    public class Tale286Tests
    {
        private static World Later(string me) => EpochTests.Later(me);
        private static Option Pick(string id, int i) => Tales.Of(id).Options[i];
        private static void Serve(World w, string realm, params string[] who) { foreach (string n in who) { if (w.Who(n) is Hero h && h.Realm != realm) w.LetGo(h); if (w.Who(n)?.Realm != realm) w.Hail(n, realm, 70); w.Who(n).Born = w.Season / 4 - 30; } }
        private static void Near(Host h, World w, string town) => h.Cell = World.CellOf(At(w, town).Place) + 1;
        private static void Leads(World w, string who, Host h) { foreach (Host x in w.Hosts) if (x.General == who) x.Hero = null; foreach (Town t in w.Towns) if (t.Keeper?.Name == who) t.Keeper = null; h.Hero = null; Assert.That(w.Appoint(w.Who(who), h.Id, -1), Is.Null, who); }

        /// <summary>擺出讓這件事發生的局面：走到那一年，人和條件都在。</summary>
        internal static World Stage(Tale t, string player = null)
        {
            World w = Later(player ?? t.Realm);
            void War(string a, string b) => w.Declare(a, b);
            switch (t.Id)
            {
                case "qijie": case "ox": War("yan", "qi"); break;
                case "raid": War("qin", "yan"); break;
                case "teeth": case "duyou": case "seal": case "eyu": case "mianchi": case "dowager": case "paper": case "awl": War("qin", "zhao"); break;
                case "anyi": case "fuel": case "kaifeng": War("qin", "wei"); break;
                case "fold": War("qin", "chu"); break;
                case "errand": War("zhao", "han"); break;
                case "fengting": case "gift": War("qin", "han"); break;
            }
            w.Season = Enumerable.Range(4, 116).First(t.Dated) - 1; w.Pending.Clear(); foreach (Hero h in w.Heroes) h.Born = w.Season / 4 - 30;
            w.EndSeason(); foreach (Roster.Entry e in w.Epoch.People) if (e.From < w.Season && e.From > 0 && w.Who(e.Name) == null) w.Hail(e.Name, e.At, 70);      // 路上該來的人都來了
            w.Affair = null; w.Told.Clear(); w.Asks.Clear(); w.Of(w.Player).Gold = 5000; w.Of(w.Player).Grain = 600;
            void Camp(string realm, string town) { Host h = First(w, realm); h.Siege = -1; Near(h, w, town); }
            switch (t.Id)
            {
                case "qijie": w.Capture(At(w, "平陰"), "yan", null); Serve(w, "yan", "樂毅", "騎劫"); Leads(w, "樂毅", First(w, "yan")); break;
                case "ox": w.Capture(At(w, "臨淄"), "yan", null); Serve(w, "yan", "騎劫"); Leads(w, "騎劫", First(w, "yan")); Camp("yan", "即墨"); break;
                case "diaobo": Serve(w, "qi", "田單", "貂勃"); break;
                case "minions": Serve(w, "chu", "莊辛"); break;
                case "fold": w.Capture(At(w, "郢"), "qin", null); foreach (Host h in w.HostsOf("chu")) World.Cull(h, 30); break;
                case "prince": Serve(w, "chu", "黃歇"); break;
                case "fanju": Serve(w, "wei", "須賈", "魏齊"); break;
                case "seal": Serve(w, "wei", "信陵君", "晉鄙"); Camp("qin", "邯鄲"); break;
                case "mianchi": case "thorns": Serve(w, "zhao", "廉頗", "藺相如"); break;
                case "eyu": Serve(w, "zhao", "趙奢"); Camp("qin", "邯鄲"); break;
                case "fengting": case "gift": Serve(w, "han", "馮亭"); w.Capture(w.Towns[Atlas.Next[At(w, "上黨").Place].First(n => w.Towns[n].Realm != "zhao" && !World.Capital(w.Towns[n]))], "qin", null); break;
                case "paper": Serve(w, "zhao", "廉頗", "趙括"); Leads(w, "廉頗", First(w, "zhao")); break;
                case "four": Serve(w, "qin", "范雎", "魏冉", "羋戎", "公子市", "公子悝"); break;
                case "duyou": Serve(w, "qin", "白起", "范雎"); break;
                case "five": foreach (Host h in w.HostsOf("yan")) World.Cull(h, 30); break;
            }
            return w;
        }

        private static (string[] Said, World After) Do(string id, int pick, Action<World> change = null, string me = null)
        {
            Tale t = Tales.Of(id); World w = Stage(t, me ?? t.Realm); change?.Invoke(w);
            string[] said = Pick(id, pick).Deeds.Select(d => d.Say(w, t.Realm)).ToArray(); w.Resolve(t, t.Realm, pick);
            Assert.That(SaveFile.Read(SaveFile.Write(w), out string why), Is.Not.Null, why);
            return (said, w);
        }

        [Test]
        public void Thirty_six_stories_belong_to_the_second_opening_only()
        {
            Assert.That(Tales286.All.Length, Is.EqualTo(36)); Assert.That(Tales286.All.Select(t => t.Base).Distinct(), Is.EqualTo(new[] { 286 }));
            Assert.That(Later("qin").Epoch.Stories, Is.SameAs(Tales286.All)); Assert.That(Tales.Of("ox").Title, Is.EqualTo("火牛陣")); Assert.That(Tales.Of("maling").Base, Is.EqualTo(350));
            // 提到的人都在這一局的名冊裡
            foreach (Tale t in Tales286.All) { World w = Stage(t); foreach (Option o in t.Options) foreach (Deed d in o.Deeds) Assert.That(() => d.Say(w, t.Realm), Throws.Nothing, t.Title); }
        }

        [Test]
        public void Stories_of_the_other_age_never_come_up()
        {
            World w = Later(""); for (int i = 0; i < 119; i++) { w.Affair = null; w.EndSeason(); }
            Assert.That(w.Told.Count, Is.GreaterThan(3)); Assert.That(w.Told.Keys.Where(k => Tales.Of(k).Base != 286), Is.Empty);
        }

        [Test]
        public void Five_kings_march_on_qi_if_they_bear_a_grudge()
        {
            (string[] said, World w) = Do("five", 0); Assert.That(said, Does.Contain("秦、趙、魏、韓、楚也向齊開戰"));
            Assert.That(new[] { "yan", "qin", "zhao", "wei", "han", "chu" }.Where(r => !w.AtWar(r, "qi")), Is.Empty);
            // 沒有過節的、有約的不來
            (said, w) = Do("five", 0, x => x.Nudge("chu", "qi", 100));
            Assert.That(w.AtWar("chu", "qi"), Is.False); Assert.That(w.AtWar("zhao", "qi"));
            // 玩家不會被拉下水：派人來約，帶著 200 金，要不要去自己決定
            (said, w) = Do("five", 0, x => x.Of("yan").Gold = 3000, "zhao"); Assert.That(said.Single(s => s.Contains("開戰；")), Does.Contain("約趙一起打齊"));
            Assert.That(w.AtWar("zhao", "qi"), Is.False); Deal ask = w.Asks.Single(a => a.From == "yan"); Assert.That((ask.Give.Single().N, ask.Take.Single().Who), Is.EqualTo((200, "qi"))); Assert.That(w.Answer(ask, true), Is.Null); Assert.That(w.AtWar("zhao", "qi"));
        }

        [Test]
        public void The_burning_oxen_break_the_army_and_the_lost_towns_stir()
        {
            World was = Stage(Tales.Of("ox")); Host camp = First(was, "yan"); int men = camp.Troops.Sum(t => t.N);
            (string[] said, World w) = Do("ox", 0); Host h = w.Hosts.FirstOrDefault(x => x.Id == camp.Id);
            Assert.That(w.Who("騎劫"), Is.Null, "騎劫戰死"); Assert.That(w.Who("田單").Realm, Is.EqualTo("qi")); Assert.That(At(w, "臨淄").Mood, Is.EqualTo(Math.Max(0, At(was, "臨淄").Mood - 35)));
            Assert.That(h, Is.Not.Null); Assert.That(h.Troops.Sum(t => t.N), Is.EqualTo(men / 2).Within(h.Troops.Count)); Assert.That(w.TownAt(h)?.Realm, Is.EqualTo("yan")); Assert.That(h.Siege, Is.EqualTo(-1));
        }

        [Test]
        public void A_lost_town_or_a_siege_is_enough_for_the_oxen()
        {
            Tale ox = Tales.Of("ox"); World w = Stage(ox); w.Capture(At(w, "臨淄"), "qi", null); First(w, "yan").Siege = -1; Assert.That(w.Ripe(ox, "qi"), Is.False, "一座都沒丟，也沒有被圍");
            First(w, "yan").Siege = At(w, "即墨").Place; Assert.That(w.Ripe(ox, "qi")); Assert.That(ox.Story(w, "qi"), Does.StartWith("即墨被圍住了")); First(w, "yan").Siege = -1;
            w.Capture(At(w, "平陰"), "yan", null); First(w, "yan").Cell = World.CellOf(At(w, "即墨").Place) + 1; Assert.That(w.Ripe(ox, "qi")); Assert.That(ox.Story(w, "qi"), Does.StartWith("平陰丟了"));
        }

        /// <summary>只留這座城，其他都給別人。</summary>
        private static void Only(World w, string realm, string town, string to) { foreach (Town t in w.TownsOf(realm).Where(t => t.Name != town).ToArray()) t.Realm = to; }

        [Test]
        public void Nobody_gives_away_the_last_town()
        {
            World w = Stage(Tales.Of("gift")); Assert.That(w.Ripe(Tales.Of("gift"), "zhao")); Only(w, "han", "上黨", "qin");
            Assert.That(w.Ripe(Tales.Of("gift"), "zhao"), Is.False, "韓國只剩上黨"); Assert.That(Given("上黨").Say(w, "zhao"), Is.Null); Assert.That(w.NoCede("han", "zhao", At(w, "上黨").Place), Does.Contain("最後一座城"));
            w = Stage(Tales.Of("huxuan")); Only(w, "qi", "睢陽", "zhao"); Assert.That(w.Bar(Pick("huxuan", 2), "qi"), Does.Contain("最後一座城"));
        }

        [TestCase("anyi", "qin", "想把安邑")] [TestCase("fuel", "qin", "想割地")] [TestCase("errand", "qin", "求救")] [TestCase("dowager", "qi", "請齊國出兵")] [TestCase("awl", "chu", "求救")]
        public void What_waits_for_the_player_is_not_told_as_done(string id, string me, string words)
        {
            (_, World w) = Do(id, 0, null, me); Assert.That(w.Asks, Is.Not.Empty); Assert.That(w.Epic.Last(e => e.Text.Contains(words)).Text, Is.Not.EqualTo(Pick(id, 0).News));
            string who = Tales.Of(id).Realm; if (me != "qin" || id == "errand") (_, w) = Do(id, 0, null, who); Assert.That(Pick(id, 0).News, Does.Not.Contain(words));
        }

        [Test]
        public void The_dead_do_not_give_advice()
        {
            foreach ((string id, string who) in new[] { ("clam", "蘇代"), ("fuel", "蘇代"), ("seal", "平原君"), ("gift", "平原君"), ("awl", "平原君"), ("eyu", "廉頗"), ("mianchi", "廉頗"), ("dowager", "觸龍"), ("gift", "馮亭") })
            {
                Tale t = Tales.Of(id); World w = Stage(t, "yan"); if (w.Who(who) == null) w.Hail(who, t.Realm, 70); Assert.That(w.Ripe(t, t.Realm), $"{id} {who}");
                w.Bury(w.Who(who)); Assert.That(w.Ripe(t, t.Realm), Is.False, $"{id}：{who}死了");
            }
        }

        [Test]
        public void Stories_say_only_what_happened()
        {
            // 莊辛回不來的時候，不說請回了他
            (_, World w) = Do("fold", 0, x => Serve(x, "zhao", "莊辛"), "zhao"); Assert.That(w.Epic.Last().Text, Is.EqualTo("楚王在東邊收兵十幾萬，重新站穩")); (_, w) = Do("fold", 0, x => Serve(x, "zhao", "莊辛")); Assert.That(w.Epic.Last().Text, Does.StartWith("楚王請回莊辛"));
            // 秦國沒在打燕國，就沒有人邀韓國；玩家當秦王，也不替他邀
            Tale raid = Tales.Of("raid"); w = Stage(raid); Assert.That(w.Ripe(raid, "han")); w.Between("qin", "yan").War = -1; Assert.That(w.Ripe(raid, "han"), Is.False); Assert.That(Stage(raid, "qin").Ripe(raid, "han"), Is.False);
            // 秦、趙沒在打，白起不用去打邯鄲
            Tale sword = Tales.Of("duyou"); w = Stage(sword); Assert.That(w.Ripe(sword, "qin")); w.Between("qin", "zhao").War = -1; Assert.That(w.Ripe(sword, "qin"), Is.False);
            // 沒有火牛陣這回事，就不說是田單把國家拿回來的
            Tale nine = Tales.Of("diaobo"); w = Stage(nine); Assert.That(nine.Story(w, "qi"), Does.Not.Contain("逃到山裡")); w.Told["ox"] = 1; Assert.That(nine.Story(w, "qi"), Does.Contain("逃到山裡"));
        }

        [Test]
        public void The_player_hears_what_others_do_to_him()
        {
            (_, World w) = Do("ox", 0, null, "yan"); Assert.That(w.News.Select(n => n.Text), Has.Some.Contains("騎劫戰死")); Assert.That(w.News.Select(n => n.Text), Has.Some.Contains("齊國人看到火牛"));
            (_, w) = Do("qijie", 0, null, "zhao"); Assert.That(w.News.Select(n => n.Text), Has.Some.EqualTo("樂毅投奔我們"));
        }

        [Test]
        public void The_old_man_who_was_right_is_called_back_from_zhao()
        {
            (string[] said, World w) = Do("minions", 0); Assert.That(w.Who("莊辛").Realm, Is.EqualTo("zhao"));
            (said, w) = Do("fold", 0, x => Serve(x, "zhao", "莊辛")); Assert.That((w.Who("莊辛").Realm, w.Who("莊辛").Loyal), Is.EqualTo(("chu", 85)));
            (said, w) = Do("fold", 0, x => Serve(x, "zhao", "莊辛"), "zhao"); Assert.That((said[1], w.Who("莊辛").Realm), Is.EqualTo(((string)null, "zhao")), "替玩家做事的人，不會就這樣被叫走");
        }

        [Test]
        public void Song_can_be_given_back()
        {
            (string[] said, World w) = Do("huxuan", 2); Town t = At(w, "睢陽");
            Assert.That((t.Realm, w.Of("song").Dead, t.Mood), Is.EqualTo(("song", false, 60))); Assert.That(w.HostsOf("song").Count(), Is.EqualTo(1)); Assert.That(w.AtWar("qi", "song"), Is.False); Assert.That(w.Breaks("qi", "song"), Does.Contain("停戰"));
            World no = Stage(Tales.Of("huxuan")); no.Capture(At(no, "睢陽"), "wei", null); Assert.That(no.Bar(Pick("huxuan", 2)), Does.Contain("不在我們手上"));
        }

        [Test]
        public void Yiqu_is_swallowed_whole()
        {
            World was = Stage(Tales.Of("ganquan")); string[] towns = was.TownsOf("yiqu").Select(t => t.Name).ToArray(); (string[] said, World w) = Do("ganquan", 0);
            Assert.That(towns, Is.Not.Empty); foreach (string n in towns) { Assert.That(At(w, n).Realm, Is.EqualTo("qin")); Assert.That(said.Last(), Does.Contain(n)); }
            Assert.That((w.Of("yiqu").Dead, w.HostsOf("yiqu").Count()), Is.EqualTo((true, 0)));
        }

        [Test]
        public void Shangdang_changes_hands_and_the_war_comes_with_it()
        {
            (string[] said, World w) = Do("gift", 0); Assert.That((At(w, "上黨").Realm, w.AtWar("zhao", "qin"), w.Who("馮亭").Realm), Is.EqualTo(("zhao", true, "zhao")));
            (said, w) = Do("fengting", 0); Assert.That((At(w, "上黨").Realm, w.AtWar("zhao", "qin"), w.AtWar("han", "qin")), Is.EqualTo(("zhao", true, true)));
            (said, w) = Do("fengting", 1); Assert.That((At(w, "上黨").Realm, w.AtWar("han", "qin")), Is.EqualTo(("qin", false)));
            // 韓國是玩家，趙國那一件就不會來：城是玩家的，要自己決定
            World han = Stage(Tales.Of("fengting")); Assert.That(han.Ripe(Tales.Of("gift"), "zhao"), Is.False); World zhao = Stage(Tales.Of("gift")); Assert.That(zhao.Ripe(Tales.Of("fengting"), "han"), Is.False);
        }

        [Test]
        public void The_road_to_shangdang_has_to_be_cut_first()
        {
            World w = Stage(Tales.Of("gift")); Assert.That(w.Ripe(Tales.Of("gift"), "zhao")); foreach (int n in Atlas.Next[At(w, "上黨").Place]) if (w.Towns[n].Realm == "qin") w.Capture(w.Towns[n], "han", null);
            foreach (Host h in w.HostsOf("qin")) h.Cell = World.CellOf(At(w, "咸陽").Place); Assert.That(w.Ripe(Tales.Of("gift"), "zhao"), Is.False);
        }

        [Test]
        public void A_town_offered_to_the_player_waits_for_the_player()
        {
            (string[] said, World w) = Do("anyi", 0, me: "qin"); Assert.That(said.Last(), Does.StartWith("提議把安邑給秦"));
            Assert.That((At(w, "安邑").Realm, w.AtWar("wei", "qin")), Is.EqualTo(("wei", true))); Deal d = w.Asks.Single(a => a.From == "wei"); Assert.That(w.Answer(d, true), Is.Null); Assert.That((At(w, "安邑").Realm, w.AtWar("wei", "qin")), Is.EqualTo(("qin", false)));
        }

        [Test]
        public void Generals_are_swapped_in_the_field()
        {
            World was = Stage(Tales.Of("paper")); int id = was.HostOf(was.Who("廉頗")).Id; (_, World w) = Do("paper", 0);
            Assert.That(w.Hosts.Single(h => h.Id == id).General, Is.EqualTo("趙括")); Assert.That(w.HostOf(w.Who("廉頗")), Is.Null); Assert.That(w.Who("廉頗").Realm, Is.EqualTo("zhao"));
            was = Stage(Tales.Of("qijie")); id = was.HostOf(was.Who("樂毅")).Id; (_, w) = Do("qijie", 0); Assert.That(w.Hosts.Single(h => h.Id == id).General, Is.EqualTo("騎劫")); Assert.That(w.Who("樂毅").Realm, Is.EqualTo("zhao"));
        }

        [Test]
        public void Raiders_are_thrown_back_and_the_deed_is_remembered()
        {
            World was = Stage(Tales.Of("eyu")); Host raid = First(was, "qin"); int men = raid.Troops.Sum(t => t.N), merit = was.Who("趙奢").Merit;
            (_, World w) = Do("eyu", 0); Host h = w.Hosts.Single(x => x.Id == raid.Id); Assert.That(h.Troops.Sum(t => t.N), Is.EqualTo(men * .6).Within(h.Troops.Count + 1)); Assert.That(w.TownAt(h).Realm, Is.EqualTo("qin")); Assert.That(w.Who("趙奢").Merit, Is.GreaterThanOrEqualTo(merit + 40));
            (_, w) = Do("seal", 0); Assert.That((w.Who("信陵君").Realm, w.Who("晉鄙"), w.AtWar("wei", "qin")), Is.EqualTo(("zhao", (Hero)null, true)));
        }

        [Test]
        public void Grain_is_lent_and_fields_are_watered()
        {
            World was = Stage(Tales.Of("teeth")); int lent = was.Harvest("qi", .5); (_, World w) = Do("teeth", 1); Assert.That((w.Of("zhao").Grain - was.Of("zhao").Grain, was.Of("qi").Grain - w.Of("qi").Grain), Is.EqualTo((lent, lent)));
            was = Stage(Tales.Of("libing")); (_, w) = Do("libing", 0); Assert.That(At(w, "成都").Farm, Is.EqualTo(At(was, "成都").Farm + 2)); Assert.That(w.Who("李冰").Realm, Is.EqualTo("qin"));
        }
    }
}
