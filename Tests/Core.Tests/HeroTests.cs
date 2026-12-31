using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>武將：名冊、差事、能力、功勞、忠誠、戰死與被俘。</summary>
    public class HeroTests
    {
        private static Hero Who(World w, string name) => w.Who(name) ?? throw new AssertionException($"沒有{name}");

        [Test]
        public void The_roster_is_complete_and_every_name_is_unique()
        {
            Assert.That(Roster.All.Select(e => e.Name).Distinct().Count(), Is.EqualTo(Roster.All.Length));
            foreach (Roster.Entry e in Roster.All)
            {
                Assert.That(e.Name.Length, Is.InRange(2, 4), e.Name); Assert.That(e.Name, Does.Not.Contain(" ")); Assert.That(e.Name, Is.Not.EqualTo(Clash.Nameless));
                Assert.That(States.Order, Does.Contain(e.At), e.Name); Assert.That(Atlas.Start350.ContainsKey(e.Home), e.Name);
                Assert.That(e.Skill.Length, Is.EqualTo(4), e.Name); Assert.That(e.Skill, Is.All.InRange(1, 100), e.Name);
                Assert.That(e.Year, Is.InRange(320, 350), e.Name); Assert.That(e.Age, Is.InRange(15, 65), e.Name);
                Assert.That(e.Note, Does.StartWith("虛構").Or.Contain("《"), e.Name + "：史書人物要寫出處，不然就寫虛構");
                Assert.That(Roster.Fictional(e.Name), Is.EqualTo(e.Note.StartsWith("虛構")), e.Name);
                if (e.Post != null) Assert.That(e.Year, Is.EqualTo(350), e.Name);
                if (e.Post != null && e.Post != Roster.Army && e.Post != Roster.Border && e.Post != Roster.Wild) Assert.That(Atlas.Start350[e.At], Does.Contain(e.Post), e.Name);
            }
            Assert.That(Roster.Fictional("龐涓"), Is.False); Assert.That(Roster.Fictional("趙澹")); Assert.That(Roster.Fictional("沒聽過的人"), "名冊裡沒有的都是虛構的");
        }

        [Test]
        public void Every_great_state_opens_with_three_or_four_people_and_the_same_generals_as_before()
        {
            World w = Open();
            foreach ((string realm, string general, string keeper) in new[] { ("qin", "商鞅", "景監"), ("chu", "景舍", "昭奚恤"), ("qi", "田忌", "鄒忌"), ("yan", "燕固", "召和"), ("zhao", "趙澹", "大戊午"), ("wei", "龐涓", "白圭"), ("han", "孔夜", "申不害") })
            {
                Assert.That(First(w, realm).General, Is.EqualTo(general)); Assert.That(Roster.Chief(realm), Is.EqualTo(general));
                Assert.That(At(w, Atlas.Start350[realm][0]).Keeper?.Name, Is.EqualTo(keeper), realm);
                Assert.That(w.HeroesOf(realm).Count(), Is.InRange(3, 4), realm);
            }
            foreach ((string town, string who) in new[] { ("安邑", "龍賈"), ("代", "趙疵"), ("陳", "子發") }) Assert.That(w.Inside(At(w, town)).Single().General, Is.EqualTo(who));
            foreach (Host h in w.Hosts.Where(h => Lords.IsMinor(h.Realm))) Assert.That(h.Hero, Is.Null, "小國沒有武將");
            Assert.That(w.Heroes.Select(h => h.Name).Distinct().Count(), Is.EqualTo(w.Heroes.Count));
            Hero p = Who(w, "龐涓"), s = Who(w, "孫臏");
            Assert.That((w.HostOf(p), w.TownOf(p), p.Realm, w.AgeOf(p)), Is.EqualTo((First(w, "wei"), (Town)null, "wei", 40)));
            Assert.That((w.HostOf(s), w.TownOf(s)), Is.EqualTo(((Host)null, (Town)null)));
            w.Season = 41; Assert.That(w.AgeOf(p), Is.EqualTo(50));
        }

        [Test]
        public void People_turn_up_in_the_year_history_gives_them_and_only_once()
        {
            World w = Open();
            Assert.That(w.Who("公孫衍"), Is.Null); Assert.That(w.Who("檀子").Realm, Is.Empty, "一開始就在，但還沒有人用他");
            foreach (Host h in w.Hosts) h.Troops.Clear();
            while (w.Date != "前 333 年 春") w.EndSeason();
            Hero y = Who(w, "公孫衍");
            Assert.That((y.Realm, y.Home, w.AgeOf(y)), Is.EqualTo(("", "wei", Roster.Of("公孫衍").Age)));
            w.Heroes.Remove(y);
            Peaceful(w, 8);
            Assert.That(w.Who("公孫衍"), Is.Null, "死了就不會再來"); Assert.That(w.Heroes.Select(h => h.Name).Distinct().Count(), Is.EqualTo(w.Heroes.Count));
        }
    }
}
