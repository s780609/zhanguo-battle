using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>弩兵舉弩：前排平端，後排抬高才不會穿過前面的人；近戰時不再端著瞄準。負的 Ready 是瞄準，-1 平端、-2 抬到最高。</summary>
    public class ShootingPoseTests
    {
        private static (Battle W, Unit Bows, Unit Foe) Field(string bow, double gap)
        {
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { [bow] = 2 }, a: bow == "jinnu" ? "han" : "wei");
            Unit u = Drill.Of(w, bow), f = Drill.Of(w, "ji", 1);
            Drill.Face(w, u, f, gap);
            w.Captains[0] = w.Captains[1] = null;
            u.Fire = true;
            return (w, u, f);
        }

        private static Dictionary<Man, Figure> Watch(Battle w, Unit u, double time, Func<bool> until = null)
        {
            var all = u.Men.ToDictionary(m => m, m => new Figure(m));
            Drill.Run(w, time, () => { foreach (Figure f in all.Values) f.Update(1, Pace.Dt, w.T); });
            return all;
        }

        [Test]
        public void Rear_ranks_raise_their_crossbows_over_the_men_in_front([Values("nu", "jinnu")] string bow)
        {
            var (w, u, _) = Field(bow, 60);
            var all = Watch(w, u, 2);
            for (int i = 0; i < u.Men.Count; i++)
            {
                float ready = all[u.Men[i]].Ready;
                if (i < u.Files) Assert.That(ready, Is.InRange(-1.01f, -.9f), "前排平端");
                else Assert.That(ready, Is.LessThan(-1.9f), "後排抬高");
            }
        }

        [Test]
        public void In_melee_they_stop_aiming()
        {
            var (w, u, f) = Field("nu", 12);
            w.OrderAttack(f, u, true);
            var all = Watch(w, u, 8);
            var busy = u.Men.Where(m => m.Foe != null && m.Down <= 0).ToList();
            Assert.That(busy.Count, Is.GreaterThan(3));
            Assert.That(busy.Average(m => all[m].Ready), Is.GreaterThan(.6f));
        }
    }
}
