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
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { [bow] = 2 }, a: bow == "jinnu" ? "han" : "wei", land: Drill.Open);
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

        /// <summary>射完要彎腰上弦、裝箭，動作做完了才射下一發，不會裝到一半就射，也不會裝好了還愣著。</summary>
        [Test]
        public void After_a_shot_they_reload_before_the_next([Values("nu", "jinnu")] string bow)
        {
            var (w, u, _) = Field(bow, 60);
            Man m = u.Men[0];
            var f = new Figure(m);
            f.Update(1, Pace.Dt, w.T);
            Assert.That(f.Load, Is.EqualTo(1), "一開始就裝好了");
            Assert.That(f.Deep, Is.EqualTo(1), "踩著弩上弦，腰彎到底");
            int shots = 0;
            float last = 1;
            Drill.Run(w, 24, () =>
            {
                f.Update(1, Pace.Dt, w.T);
                if (f.Load < last) { Assert.That(last, Is.GreaterThan(.99f), "沒裝完就射了"); Assert.That(f.Load, Is.LessThan(.01f)); shots++; }
                else if (f.Load < 1) { Assert.That(f.Load - last, Is.LessThan(.01f), "動作要連續"); Assert.That(Figure.Loading(m)); }
                last = f.Load;
            });
            Assert.That(shots, Is.InRange(2, 4));
        }

        private static double Pace1(Man m) => M.Hyp(m.X - m.Px, m.Z - m.Pz) / Pace.Dt;

        /// <summary>步弩兵不能邊走邊射，也不能邊走邊上弦：隊伍停了，還在走回站位的人要等站定。</summary>
        [TestCase("nu")] [TestCase("jinnu")] [TestCase("wuzu")]
        public void On_foot_they_stand_still_to_load_and_shoot(string bow)
        {
            var (w, u, f) = Field(bow, 40);
            int shots = 0;
            var before = new Dictionary<Man, (double Load, double V)>();      // 前一刻
            void Go(double seconds) => Drill.Run(w, seconds, () =>
            {
                foreach (Man m in u.Men)
                {
                    if (m.Reload > 0 && m.Cd == m.Reload && m.Swing == 1) { shots++; Assert.That(Pace1(m), Is.LessThan(Pace.Still), "走著就射了"); }
                    if (m.Foe == null && m.Load < 1 && before.TryGetValue(m, out var was) && was.V > 1 && m.V > 1) { Assert.That(m.Load, Is.LessThanOrEqualTo(was.Load + 1e-9), "走著還在上弦"); Assert.That(m.Aim, Is.False, "走著還端著瞄準"); }
                    before[m] = (m.Load, m.V);
                }
            });
            Go(5);
            for (int i = 0; i < 3; i++)      // 一直換位置，每次停下來都有人還在走
            {
                w.OrderMove(u, u.X + (i % 2 == 0 ? 9 : -9), u.Z, u.A);
                Go(9);
            }
            Assert.That(shots, Is.GreaterThan(bow == "wuzu" ? 30 : 60), "停下來還是要射得出去");
        }

        /// <summary>奉命進攻、還在往前走的隊伍不射箭，路過射程內的敵人也不能走走停停，拖慢整隊。</summary>
        [TestCase("nu")] [TestCase("wuzu")]
        public void Marching_to_attack_they_neither_shoot_nor_dawdle(string bow)
        {
            double March(bool fire)
            {
                var (w, u, f) = Field(bow, 190);
                Unit near = Drill.Of(w, "dao", 1);
                Drill.Put(near, -34, 60, 0);      // 路邊的敵人，一路都在射程裡
                u.Fire = fire;
                w.OrderAttack(u, f);
                while (u.Dist(f) > 120 && w.T < 90)
                {
                    int before = w.Shots;
                    Drill.Run(w, Pace.Dt);
                    if (fire) { Assert.That(w.Shots, Is.EqualTo(before), "走著就射了"); Assert.That(u.Men.Count(m => m.Aim), Is.Zero, "走著還端著瞄準"); }
                }
                return w.T;
            }
            Assert.That(March(true), Is.EqualTo(March(false)).Within(5).Percent, "走走停停");
        }

        /// <summary>隊伍停下來，差不多到位的人就地站定，兩秒內大半的人要射得出去，不能先慢慢對齊。</summary>
        [TestCase("nu")] [TestCase("wuzu")]
        public void They_plant_their_feet_as_soon_as_the_unit_halts(string bow)
        {
            var (w, u, f) = Field(bow, bow == "nu" ? 80 : 58);
            if (bow == "nu") { w.OrderMove(u, u.X, u.Z - 14, u.A); Drill.Run(w, 1); while (u.Goal != null) Drill.Run(w, Pace.Dt); }
            else { w.OrderAttack(u, f); while (u.Dist(f) > u.T.Range * .92) Drill.Run(w, Pace.Dt); }
            int before = w.Shots;
            Drill.Run(w, 2);
            Assert.That((w.Shots - before) / (double)u.Men.Count, Is.GreaterThan(.6), "停下兩秒了還沒射");
        }

        [Test]
        public void Horse_archers_still_shoot_on_the_move()
        {
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { ["qishe"] = 2 }, a: "zhao");
            Unit u = Drill.Of(w, "qishe"), f = Drill.Of(w, "ji", 1);
            Drill.Face(w, u, f, 40);
            u.Fire = true;
            w.OrderMove(u, u.X + 40, u.Z);
            int riding = 0;
            Drill.Run(w, 6, () => riding += u.Men.Count(m => m.Reload > 0 && m.Cd == m.Reload && m.Swing == 1 && Pace1(m) > 2));
            Assert.That(riding, Is.GreaterThan(5));
        }

        [Test]
        public void Without_bolts_the_crossbow_stays_empty()
        {
            var (w, u, _) = Field("nu", 60);
            u.Ammo = 1;
            var all = Watch(w, u, 14);
            Assert.That(u.Ammo, Is.LessThanOrEqualTo(0));
            Assert.That(u.Men.Where(m => m.Reload > 0).All(m => all[m].Load == 0 && !Figure.Loading(m)));
        }

        [TestCase("dao", 0)] [TestCase("qishe", 0)] [TestCase("wuzu", .35f)]
        public void Only_crossbowmen_on_foot_stoop_to_reload(string type, float deep)
        {
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { [type] = 1 }, a: type == "qishe" ? "zhao" : "wei");
            var f = new Figure(Drill.Of(w, type).Men[0]);
            f.Update(1, Pace.Dt, 0);
            Assert.That(f.Deep, Is.EqualTo(deep));
        }

        /// <summary>上弦的聲音照 Figure.Latched 對時間，著色器裡弦也要在同一刻扣上。</summary>
        [Test]
        public void The_string_catches_when_the_sound_says_so()
        {
            string shader = System.IO.File.ReadAllText(System.IO.Path.Combine(Drill.Repo(), "Assets/Shaders/Zhanguo.cginc"));
            Assert.That(shader, Does.Contain("#define ZG_LATCHED " + Figure.Latched.ToString(".##")));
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

        /// <summary>弩兵被近身就把弩背到身後、拔出短劍；敵人走了，再舉弩時才收劍。</summary>
        [TestCase("nu")] [TestCase("jinnu")]
        public void In_melee_they_draw_their_swords(string type)
        {
            var (w, u, f) = Field(type, 12);
            var all = u.Men.ToDictionary(m => m, m => new Figure(m));
            void Run(double sec) { for (double t = w.T + sec; w.T < t;) { w.Step(); foreach (Figure g in all.Values) g.Update(1, Pace.Dt, w.T); } }
            Run(1);
            Assert.That(all.Values.Any(g => g.Drawn), Is.False, "還沒接戰");
            w.OrderAttack(f, u, true);
            Run(8);
            var busy = u.Men.Where(m => m.Foe != null && m.Down <= 0 && m.Dead <= 0).ToList();
            Assert.That(busy.Count, Is.GreaterThan(3));
            Assert.That(busy.Count(m => all[m].Drawn), Is.GreaterThan(busy.Count * .8));
            foreach (Man m in u.Men) if (m.Aim && m.Foe == null) Assert.That(all[m].Drawn && all[m].Ready < -.5, Is.False, "舉著弩的人手上不會是劍");
            foreach (Man m in f.Men) { m.X += 60; m.Px = m.X; }
            Run(5);
            Assert.That(u.Men.Where(m => m.Dead <= 0 && m.Foe == null).Count(m => all[m].Drawn), Is.Zero, "敵人走了就收劍");
        }

        [TestCase("wuzu", "wei")] [TestCase("dao", "wei")]
        public void Only_crossbowmen_change_weapons(string type, string state)
        {
            Battle w = Drill.Quiet(mine: new Dictionary<string, int> { [type] = 1 }, a: state);
            Man m = Drill.Of(w, type).Men[0];
            var g = new Figure(m);
            m.Foe = w.Units.First(q => q.Side == 1).Men[0];
            for (int i = 0; i < 60; i++) g.Update(1, Pace.Dt, i * Pace.Dt);
            Assert.That(g.Drawn, Is.False);
        }
    }
}
