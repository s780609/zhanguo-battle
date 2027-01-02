using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>音樂跟著戰況換；聲音要配得上發生的事，拉近時聽得到每個射手。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class SoundTests
    {
        private static string Folder() => Path.Combine(Repo(), "Assets/Resources/Sound");

        [Test]
        public void Every_song_and_sound_is_there()
        {
            foreach (string s in Conductor.Songs.Values.SelectMany(l => l)) Assert.That(File.Exists(Path.Combine(Folder(), s + ".ogg")), s);
            foreach ((string name, int n) in Clatter.Kinds) for (int i = 1; i <= n; i++) Assert.That(File.Exists(Path.Combine(Folder(), $"{name}{i}.ogg")), name + i);
        }

        /// <summary>整場打下來，佈陣、接戰、激戰各有各的曲子，而且不是每隔幾秒就換。</summary>
        [Test]
        public void The_music_follows_the_battle([Values(1, 2, 3)] int seed)
        {
            var w = new Battle(Army.Field("wei", "qin", "plain", 1500), new Dice(seed).Next);
            w.Appoint(0, new Commander(w, 0, Skill.Hard)); w.Appoint(1, new Commander(w, 1, Skill.Hard));
            var c = new Conductor(new Dice(seed).Next);
            c.Reset();
            var heard = new List<(double T, Mood Mood, string Song)>();
            bool early = false;
            while (w.Won == null && w.T < 600)
            {
                w.Step(); w.Events.Clear();
                c.Fight(w, Pace.Dt);
                if (w.T < 5 && c.Mood == Mood.Eve) early = true;
                if (heard.Count == 0 || heard[heard.Count - 1].Song != c.Song) heard.Add((w.T, c.Mood, c.Song));
            }
            TestContext.WriteLine($"{w.T:F0} 秒結束：" + string.Join("，", heard.Select(h => $"{h.T:F0} {h.Mood} {h.Song}")));
            Assert.That(early, "開打前就要有佈陣的音樂");
            Assert.That(heard.Select(h => h.Mood).Distinct().Count(), Is.GreaterThanOrEqualTo(3));
            for (int i = 1; i < heard.Count; i++) Assert.That(heard[i].T - heard[i - 1].T, Is.GreaterThan((heard[i].Mood == Mood.Fierce && heard[i - 1].Mood == Mood.Battle ? Conductor.Rise : Conductor.Least) - .1), "換太快會很亂");
            c.End(w.Won == true);
            Assert.That(c.Mood, Is.EqualTo(w.Won == true ? Mood.Win : Mood.Lost));
        }

        [Test]
        public void The_same_song_does_not_come_twice_in_a_row()
        {
            var c = new Conductor(new Dice(5).Next);
            Battle w = Quiet();
            c.Reset();
            c.Fight(w, 1);
            string last = c.Song;
            for (int i = 0; i < 12; i++)
            {
                if (i % 3 == 2) { c.Reset(); c.Fight(w, 1); } else c.Next();
                Assert.That(c.Song, Is.Not.EqualTo(last));
                last = c.Song;
            }
        }

        [Test]
        public void Closing_music_plays_once()
        {
            var c = new Conductor(new Dice(5).Next);
            c.End(true);
            Assert.That(c.Song, Is.Not.Null);
            c.Next();
            Assert.That(c.Song, Is.Null);
        }

        [Test]
        public void Losing_badly_changes_the_music()
        {
            Battle w = Quiet();
            var c = new Conductor(new Dice(5).Next);
            Unit u = Of(w, "ji"), f = Of(w, "ji", 1);
            c.Reset();
            c.Fight(w, 1);
            u.Busy = f.Busy = 20;
            c.Fight(w, 60);
            foreach (Unit v in w.Units.Where(v => v.Side == 0).Skip(1)) v.Rout = true;
            c.Fight(w, 60);
            Assert.That(c.Mood, Is.EqualTo(Mood.Peril));
        }

        /// <summary>打起來了就要馬上熱起來，不能等半分鐘。</summary>
        [Test]
        public void It_gets_hot_soon_after_the_lines_meet()
        {
            Battle w = Quiet();
            var c = new Conductor(new Dice(5).Next);
            c.Reset();
            c.Fight(w, 1);
            for (int i = 0; i < 30; i++) c.Fight(w, 1);
            foreach (Unit u in w.Units) u.Busy = u.Men.Count / 2;
            int wait = 0;
            while (c.Mood != Mood.Fierce && wait < 60) { c.Fight(w, 1); wait++; }
            Assert.That(wait, Is.InRange(9, 14));
        }

        /// <summary>拉近看一個弩兵，聽得到他自己的弦聲；拉遠只有一片齊射聲。</summary>
        [Test]
        public void Each_archer_is_heard_only_up_close()
        {
            Assert.That(Hearing.Close(0, 0, 9, 3, 3), Is.GreaterThan(.8));
            Assert.That(Hearing.Close(0, 0, 25, 5, 5), Is.InRange(.2, .8));
            Assert.That(Hearing.Close(0, 0, 90, 0, 0), Is.LessThan(.05));
            Assert.That(Hearing.Close(0, 0, 9, 60, 0), Is.LessThan(.05));
        }

        [Test]
        public void Far_sounds_are_duller() => Assert.That(Hearing.Clear(.9), Is.GreaterThan(Hearing.Clear(.2) * 3));

        /// <summary>砍中人是悶的，不是刀劍互碰；兩邊都拿長兵時碰的是木桿。</summary>
        [Test]
        public void Blows_sound_like_what_they_hit()
        {
            Battle w = Quiet(1, new Dictionary<string, int> { ["ji"] = 1, ["dao"] = 1, ["nu"] = 1 });
            Unit ji = Of(w, "ji"), dao = Of(w, "dao"), foe = Of(w, "ji", 1), blade = Of(w, "dao", 1);
            string Of2(EventKind k, Unit by, Unit u, double roll) => Clatter.Of(new BattleEvent { Kind = k, U = u, By = by }, roll);
            foreach (double r in new[] { 0, .3, .6, .99 })
            {
                Assert.That(Of2(EventKind.Hit, dao, foe, r), Is.EqualTo("strike"));
                Assert.That(Of2(EventKind.Parry, ji, foe, r), Is.EqualTo("pole"));
                Assert.That(Of2(EventKind.Parry, dao, blade, r), Is.EqualTo("clash"));
                Assert.That(Of2(EventKind.Block, dao, foe, r), Is.EqualTo("shield"));
            }
            Assert.That(new[] { .1, .9 }.Select(r => Of2(EventKind.Parry, dao, foe, r)), Is.EquivalentTo(new[] { "clash", "pole" }), "一長一短，兩種都有");
            Assert.That(Clatter.Loose(Of(w, "nu").T), Is.EqualTo("loose"));
            Assert.That(Clatter.Loose(Units.Types["qishe"]), Is.EqualTo("twang"));
        }

        /// <summary>打起來時，砍中和格擋的事件都知道是誰出的手。</summary>
        [Test]
        public void Blows_know_who_struck()
        {
            Battle w = Quiet(3, new Dictionary<string, int> { ["dao"] = 1, ["ji"] = 1 });
            Unit u = Of(w, "dao"), f = Of(w, "ji", 1);
            Face(w, u, f, 6);
            w.OrderAttack(u, f);
            int n = 0;
            for (int i = 0; i < 450; i++)
            {
                w.Step();
                foreach (BattleEvent e in w.Events)
                    if ((e.Kind == EventKind.Hit || e.Kind == EventKind.Parry) && e.Arrow == null) { Assert.That(e.By, Is.Not.Null); Assert.That(e.U, Is.Not.Null); Assert.That(e.By.Side, Is.Not.EqualTo(e.U.Side)); n++; }
                w.Events.Clear();
            }
            Assert.That(n, Is.GreaterThan(5));
        }
    }
}
