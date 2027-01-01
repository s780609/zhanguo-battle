using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>兩個開局：誰佔哪座城、有哪些舊怨、年份怎麼算。前 350 年的一個數字都不能變。</summary>
    public class EpochTests
    {
        internal static World Later(string player = "", ulong seed = 7) => World.Open(player, seed, 286);
        private static int Why(World w, string a, string b, string why) => w.Motives(a, b).Where(m => m.Why == why).Sum(m => m.Points);

        [Test]
        public void Each_opening_hands_out_every_town_once()
        {
            Assert.That(Epoch.All.Select(e => e.Year), Is.EqualTo(new[] { 350, 286 })); Assert.That(Epoch.Of(300), Is.Null);
            string[] towns = Atlas.Places.Where(p => p.Town).Select(p => p.Name).ToArray();
            foreach (Epoch e in Epoch.All)
            {
                Assert.That(e.Towns.Keys, Is.EqualTo(Atlas.Start350.Keys), $"{e.Year}：國家和順序一樣，存檔才對得起來");
                Assert.That(e.Towns.Values.SelectMany(v => v), Is.EquivalentTo(towns), $"{e.Year}");
                foreach (string id in States.Order) { Assert.That(e.Towns[id][0], Is.EqualTo(Atlas.Start350[id][0]), $"{e.Year} {id}：都城都沒有搬"); Assert.That(e.Plights[id].Text, Is.Not.Empty); Assert.That(e.Plights[id].Hard, Is.InRange(1, 5)); }
                foreach ((string realm, string town, string types) in e.Outposts) { Assert.That(e.Towns[realm], Does.Contain(town), $"{e.Year} {realm} 的邊軍"); foreach (string t in types.Split(' ')) Assert.That(Army.Roster(realm), Does.Contain(t), $"{realm} {t}"); }
                foreach (string n in e.Ramparts.Keys.Concat(e.Homes.Keys)) Assert.That(towns, Does.Contain(n), $"{e.Year}");
                foreach (KeyValuePair<string, int> h in e.Homes) Assert.That(h.Value, Is.InRange(World.Stay, Atlas.Of(h.Key).Kind == PlaceKind.Capital ? 5000 : 2400), $"{e.Year} {h.Key}：不能一開局就住不下");
                Assert.That((e.Title.Length, e.Brief.Length > 10), Is.EqualTo((4, true)));
            }
        }

        [Test]
        public void The_first_opening_has_not_changed()
        {
            World w = Open();
            Assert.That((w.Began, w.Year, w.Date, w.Epoch.Title), Is.EqualTo((350, 350, "前 350 年 春", "商鞅變法")));
            foreach (string id in Atlas.Start350.Keys) Assert.That(w.TownsOf(id).Select(t => t.Name), Is.EquivalentTo(Atlas.Start350[id]), id);
            Assert.That(w.Towns.Where(t => t.Wall > 0).Select(t => (t.Name, t.Wall)), Is.EquivalentTo(new[] { ("少梁", 2), ("雕陰", 2), ("安邑", 2), ("大梁", 2), ("鄴", 1), ("晉陽", 2), ("邯鄲", 2), ("代", 1), ("新鄭", 2) }));
            Assert.That(States.Order.Select(id => w.Of(id).Done), Is.EqualTo(States.Order.Select(Laws.Start))); Assert.That(w.Pacts.All(p => p.Mind[0] == 0 && p.Mind[1] == 0), "還沒有什麼恩怨");
            Assert.That(States.Order.Select(w.Crown), Is.All.EqualTo(16));
        }

        [Test]
        public void The_second_opening_is_the_spring_of_286_BC()
        {
            World w = Later();
            Assert.That((w.Began, w.Year, w.Date, w.Epoch.Title), Is.EqualTo((286, 286, "前 286 年 春", "五國伐齊"))); Assert.That(w.DateOf(119), Is.EqualTo("前 257 年 冬"));
            Assert.That(w.Realms.Where(r => r.Dead).Select(r => r.Id), Is.EquivalentTo(new[] { "song", "zhongshan", "yue", "shu", "ba", Lords.Rebels }));
            foreach (Realm r in w.Realms.Where(r => r.Dead)) Assert.That((w.TownsOf(r.Id).Count(), w.HostsOf(r.Id).Count(), r.Gold, r.Grain), Is.EqualTo((0, 0, 0, 0)), r.Id);
            Assert.That(States.Order.Select(id => w.TownsOf(id).Count()), Is.EqualTo(States.Order.Select(id => id == "qin" ? 10 : id == "chu" ? 6 : id == "zhao" || id == "qi" ? 5 : 3)));
            Assert.That((At(w, "睢陽").Realm, At(w, "靈壽").Realm, At(w, "吳").Realm, At(w, "成都").Realm, At(w, "宜陽").Realm, At(w, "安邑").Realm), Is.EqualTo(("qi", "zhao", "chu", "qin", "qin", "wei")));
            foreach ((string realm, string town, string types) in w.Epoch.Outposts) Assert.That(w.HostsOf(realm).Any(h => h.Cell == World.CellOf(Atlas.Of(town).Id) && string.Join(" ", h.Troops.Select(t => t.Type)) == types), town);
            foreach (KeyValuePair<string, int> h in w.Epoch.Homes) Assert.That(At(w, h.Key).People, Is.EqualTo(h.Value), h.Key);
            Assert.That((w.Of("qin").Has(Laws.Ranks), w.Of("zhao").Has(Laws.Riders), w.Of("yan").Has(Laws.Merit), w.Scorned("qin")), Is.EqualTo((true, true, true, false)), "秦早就變過法，趙已經胡服騎射");
            Assert.That(w.Towns.Where(t => !World.Native(t) && w.Raw(t)).Select(t => t.Name), Is.EqualTo(new[] { "睢陽" }), "只有宋國是剛打下來的"); Assert.That(w.Causes(At(w, "成都")).Select(c => c.Why), Has.No.Member("剛歸附"));
        }

        [Test]
        public void Old_grudges_are_there_from_the_first_day_and_wear_out()
        {
            World w = Later();
            Assert.That((Why(w, "yan", "qi", "齊軍攻破過薊城"), Why(w, "qi", "yan", "齊軍攻破過薊城"), Why(w, "zhao", "qi", "齊國滅了宋國"), Why(w, "chu", "qin", "懷王死在秦國")), Is.EqualTo((-45, 0, -20, -25)));
            foreach (string a in States.Order) foreach (string b in States.Order.Where(b => b != a)) Assert.That(w.Regard(a, b), Is.EqualTo(w.Leaning(a, b)), $"{a} 看 {b}：不是今天才開始的");
            w.Season = (286 - 276) * 4 + 3; Assert.That(Why(w, "yan", "qi", "齊軍攻破過薊城"), Is.EqualTo(-45), "前 276 年還記著"); w.Season++; Assert.That((Why(w, "yan", "qi", "齊軍攻破過薊城"), Why(w, "chu", "qin", "懷王死在秦國")), Is.EqualTo((0, -25)));
            w = Later(); w.Of("song").Dead = false; Assert.That((Why(w, "zhao", "qi", "齊國滅了宋國"), Why(w, "yan", "qi", "齊軍攻破過薊城")), Is.EqualTo((0, -45)), "宋國又回來了，這筆帳就算了");
            Assert.That(Open().Motives("yan", "qi").Select(m => m.Why), Is.EqualTo(new[] { "接壤" }), "前 350 年沒有這些");
        }

        [Test]
        public void A_state_that_starts_big_has_to_go_further()
        {
            World w = Later("qin");
            Assert.That(States.Order.Select(w.Crown), Is.EqualTo(States.Order.Select(id => id == "qin" ? 18 : 16)));
            Assert.That(Why(w, "wei", "qin", "伊闕一戰死了二十四萬人"), Is.EqualTo(-20));
            foreach (string n in new[] { "新鄭", "大梁", "平陽", "上黨", "安邑", "鄴", "洛陽" }) At(w, n).Realm = "qin";
            w.EndSeason(); Assert.That((w.TownsOf("qin").Count(), w.Streak), Is.EqualTo((17, 0)), "三座都城，十七城還不夠"); At(w, "濮陽").Realm = "qin"; w.EndSeason(); Assert.That(w.Streak, Is.EqualTo(1));
            w = Later(); Assert.That(w.Giant(7), Is.Null, "開局就這麼大，不算坐大"); At(w, "義渠").Realm = "qin"; Assert.That(w.Giant(7), Is.EqualTo("qin"));
        }

        [Test]
        public void The_second_opening_plays_on()
        {
            for (ulong seed = 1; seed <= 2; seed++)
            {
                World w = Later("", seed); while (w.Season < 24) Regent.Step(w);
                Assert.That(w.Towns.Count(t => w.Realms.Any(r => r.Id == t.Realm && !r.Dead)), Is.EqualTo(40)); string text = SaveFile.Write(w); World r2 = SaveFile.Read(text, out string why); Assert.That(why, Is.Null); Assert.That(SaveFile.Write(r2), Is.EqualTo(text)); Assert.That((r2.Began, r2.Date), Is.EqualTo((286, w.Date)));
            }
        }
    }
}
