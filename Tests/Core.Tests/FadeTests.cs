using NUnit.Framework;
using Zhanguo.Art;

namespace Zhanguo.Tests
{
    [TestFixture]
    public class FadeTests
    {
        private const double Dt = 1 / 60.0;

        private static void Run(Fade f, double seconds) { for (double t = 0; t < seconds; t += Dt) f.Step(Dt); }

        /// <summary>選著部隊時，介面每 0.1 秒就喊一次「技能按鈕要看得見」。按鈕淡入以後就要一直亮著，不能每次都從透明再來一遍。</summary>
        [Test]
        public void Asking_again_for_something_already_shown_does_not_make_it_blink()
        {
            var f = new Fade(false);
            f.Turn(true, .16);
            Run(f, .3);
            Assert.That(f.Share, Is.EqualTo(1), "淡入完要完全看得見");
            for (int i = 0; i < 30; i++)
            {
                f.Turn(true, .16);
                Assert.That(f.Share, Is.EqualTo(1), $"第 {i + 1} 次重算時又變透明了");
                Run(f, .1);
            }
        }

        [Test]
        public void It_comes_in_from_nothing_and_goes_out_to_nothing()
        {
            var f = new Fade(false);
            f.Turn(true, .2);
            Assert.That(f.Share, Is.Zero);
            Run(f, .1);
            Assert.That(f.Share, Is.InRange(.3, .7));
            Assert.That(f.Done, Is.False);
            Run(f, .15);
            Assert.That(f.Done);
            f.Turn(false, .2);
            Assert.That(f.Share, Is.EqualTo(1), "從現在的樣子開始淡掉");
            Run(f, .25);
            Assert.That((f.Share, f.Done), Is.EqualTo((0.0, true)));
        }

        /// <summary>淡到一半改變主意：從一半往回走，不跳。</summary>
        [Test]
        public void Changing_direction_half_way_carries_on_from_there()
        {
            var f = new Fade(false);
            f.Turn(true, .2);
            Run(f, .1);
            double half = f.Share;
            f.Turn(false, .2);
            Assert.That(f.Share, Is.EqualTo(half));
            f.Step(Dt);
            Assert.That(f.Share, Is.LessThan(half));
        }

        [Test]
        public void Hiding_something_hidden_does_nothing()
        {
            var f = new Fade(false);
            f.Turn(false, .2);
            Assert.That((f.Share, f.Done), Is.EqualTo((0.0, true)));
        }
    }
}
