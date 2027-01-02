using System;
using System.Collections.Generic;
using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    [TestFixture]
    public class CurtainTests
    {
        private const double Dt = 1 / 60.0;

        private static double Until(Curtain c, Func<bool> done, double share = 1)
        {
            double t = 0;
            while (!done()) { c.Update(Dt, share); t += Dt; Assert.That(t, Is.LessThan(10), "一直沒有等到"); }
            return t;
        }

        [Test]
        public void It_starts_out_covering_the_screen_and_lifts()
        {
            var c = new Curtain();
            Assert.That(c.Cover, Is.EqualTo(1));
            c.Lift();
            Assert.That(Until(c, () => !c.Busy), Is.InRange(.3, 1));
            Assert.That(c.Cover, Is.Zero);
        }

        private static Curtain Open()
        {
            var c = new Curtain();
            c.Lift();
            Until(c, () => !c.Busy);
            return c;
        }

        /// <summary>換場要等全黑了才做，玩家才不會看到畫面跳掉。</summary>
        [Test]
        public void It_closes_smoothly_before_anything_may_change()
        {
            Curtain c = Open();
            Assert.That(c.Drop(), Is.True);
            double last = 0, step = 0;
            while (!c.Shut) { c.Update(Dt, 1); step = Math.Max(step, c.Cover - last); Assert.That(c.Cover, Is.GreaterThanOrEqualTo(last)); last = c.Cover; }
            Assert.That(step, Is.LessThan(.12), "一次變太多會像閃一下");
            Assert.That(c.Cover, Is.EqualTo(1));
        }

        /// <summary>早就準備好的時候也要停一下，不然只是閃黑。</summary>
        [Test]
        public void It_stays_long_enough_to_read()
        {
            Curtain c = Open();
            c.Drop();
            Assert.That(Until(c, () => c.MayLift), Is.InRange(.9, 1.6));
        }

        [Test]
        public void It_waits_for_the_field_however_long_that_takes()
        {
            Curtain c = Open();
            c.Drop();
            for (int i = 0; i < 600; i++) { c.Update(Dt, .7); Assert.That(c.MayLift, Is.False); }
            Assert.That(c.Bar, Is.InRange(.65, .97));
            Assert.That(Until(c, () => c.MayLift), Is.LessThan(.6));
            Assert.That(c.Bar, Is.EqualTo(1));
        }

        /// <summary>換地圖要從頭算起，回報的進度可能突然變小；進度條不能倒退，也不能停著不動。</summary>
        [Test]
        public void The_bar_only_moves_forward()
        {
            Curtain c = Open();
            c.Drop();
            double last = 0;
            for (int i = 0; i < 240; i++)
            {
                c.Update(Dt, i < 60 ? .5 : i < 120 ? .1 : .6);
                Assert.That(c.Bar, Is.GreaterThan(last));
                last = c.Bar;
            }
            Assert.That(last, Is.LessThan(1));
        }

        /// <summary>連點兩下開戰，只算一次。</summary>
        [Test]
        public void A_second_drop_is_ignored()
        {
            Curtain c = Open();
            Assert.That(c.Drop(), Is.True);
            c.Update(.2, 0);
            Assert.That(c.Drop(), Is.False);
            Assert.That(c.Cover, Is.GreaterThan(0));
        }

        [Test]
        public void The_hand_shows_on_everything_a_click_works_on()
        {
            Assert.That(Pointing.Of(button: true, side: null, picked: false, dragging: false), Is.EqualTo(Cue.Hand), "按鈕、選項");
            Assert.That(Pointing.Of(false, 0, false, false), Is.EqualTo(Cue.Hand), "自己的部隊和旗");
            Assert.That(Pointing.Of(false, 1, true, false), Is.EqualTo(Cue.Sword), "選了部隊再指敵人是進攻");
            Assert.That(Pointing.Of(false, null, false, false, mate: true), Is.EqualTo(Cue.Join), "大地圖上指著可以合軍的自己人"); Assert.That(Pointing.Of(true, null, false, false, mate: true), Is.EqualTo(Cue.Hand));
            Assert.That(Pointing.Of(false, 1, false, false), Is.EqualTo(Cue.Arrow), "還沒選部隊，點敵人沒有作用");
            Assert.That(Pointing.Of(false, null, true, false), Is.EqualTo(Cue.Arrow), "空地");
            Assert.That(Pointing.Of(true, 0, true, true), Is.EqualTo(Cue.Arrow), "拖曳中");
        }
    }
}
