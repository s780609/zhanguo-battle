using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>電腦攻城和守城：器械都用上、沒事的人不站在牆下挨射、守軍跟著雲梯調動、門破了圍住、旗臺要保。</summary>
    public class SiegeMindTests
    {
        private static Dictionary<string, int> Of(params (string Type, int N)[] l) => l.ToDictionary(e => e.Type, e => e.N);

        private static readonly Dictionary<string, int> Big = Of(("ji", 2), ("dao", 3), ("dun", 1), ("nu", 2), ("qi", 1)), Small = Of(("ji", 1), ("dao", 1), ("nu", 1));

        /// <summary>魏攻楚守。attack、defend 為 false 的那一邊沒有人指揮，站在原地。</summary>
        private static Battle War(Dictionary<string, int> a, Dictionary<string, int> d, bool attack = true, bool defend = true, int level = 2, int rams = 1, int ladders = 3, int holder = 1, int seed = 7)
        {
            var w = new Battle(Army.Siege("wei", "chu", $"siege:{seed}:{level}:{holder}", 1800, holder == 1 ? a : d, holder == 1 ? d : a, rams, ladders), new Dice(seed).Next);
            foreach (Unit u in w.Units) { u.Cmd = false; u.Fire = false; }
            for (int s = 0; s < 2; s++) if (s == holder ? defend : attack) { w.Appoint(s, w.General(s, Skill.Hard)); foreach (Unit u in w.Units) if (u.Side == s) u.Fire = true; }
            return w;
        }

        private static List<Unit> Side(Battle w, bool holder) => w.Units.Where(u => (u.Side == w.Fort.Holder) == holder).ToList();

        private static void Run(Battle w, double until, Action each = null)
        {
            while (w.Won == null && w.T < until) { w.Step(); w.Events.Clear(); each?.Invoke(); }
        }

        [Test]
        public void A_siege_gives_each_side_its_own_kind_of_general()
        {
            for (int holder = 0; holder < 2; holder++)
            {
                var w = new Battle(Army.Siege("wei", "chu", $"siege:3:1:{holder}", 1500, Small, Small), new Dice(1).Next);
                Assert.That(w.Captains[1].GetType(), Is.EqualTo(holder == 1 ? typeof(Warden) : typeof(Besieger)));
            }
            Assert.That(new Battle(Army.Field("wei", "chu", "plain"), new Dice(1).Next).Captains[1].GetType(), Is.EqualTo(typeof(Commander)));
        }

        [Test]
        public void Every_ladder_and_the_ram_are_brought_to_the_wall()
        {
            Battle w = War(Big, Small, defend: false);
            double first = -1, last = -1, struck = -1;
            Run(w, 190, () =>
            {
                if (first < 0 && w.Ladders.Count > 0) first = w.T;
                if (last < 0 && w.Ladders.Count == 3) last = w.T;
                if (struck < 0 && w.Gate.Hp < w.Gate.Full) struck = w.T;
            });
            TestContext.Progress.WriteLine($"第一架梯子 {first:F0} 秒，第三架 {last:F0} 秒，開始撞門 {struck:F0} 秒");
            Assert.That(first, Is.InRange(40, 150)); Assert.That(last, Is.InRange(first, first + 30), "要一起架，不能一架一架送"); Assert.That(struck, Is.InRange(40, 160));
        }

        [Test]
        public void Waiting_troops_stay_out_of_range()
        {
            Battle w = War(Big, Small, defend: false);
            int idle = 0, all = 0;
            Run(w, 150, () =>
            {
                if (w.Tick % 30 != 0) return;
                foreach (Unit u in Side(w, false))
                {
                    if (!u.Live || u.T.Archer || u.Via != null || u.Engine != null || w.Place(u) != Ward.Out) continue;
                    all++;
                    if (w.Fort.O(u.Cz) < 76 && u.Goal == null && u.Foe == null) idle++;
                }
            });
            Assert.That(all, Is.GreaterThan(200)); Assert.That(idle / (double)all, Is.LessThan(.06), "不能站在牆下發呆");
        }

        [Test]
        public void Archers_shoot_at_the_wall_before_the_ladders_arrive()
        {
            Battle w = War(Big, Small, defend: false);
            while (w.T < 200 && w.Ladders.Count == 0) { w.Step(); w.Events.Clear(); }
            foreach (Unit u in Side(w, false).Where(u => u.Type == "nu"))
            {
                Assert.That(w.Fort.O(u.Cz), Is.InRange(40, 80));
                Assert.That(u.Ammo, Is.LessThan(u.T.Ammo * u.N0 * .97), "要已經在射了");
            }
        }

        [Test]
        public void A_weakly_held_city_falls([Values(1, 3)] int level)
        {
            Battle w = War(Big, Of(("dao", 1), ("nu", 1)), level: level);
            Run(w, 900);
            TestContext.Progress.WriteLine($"{level} 級：{w.T:F0} 秒，攻方剩 {w.Alive[0]}/{w.Total[0]}，守方剩 {w.Alive[1]}/{w.Total[1]}");
            Assert.That(w.Won, Is.True, "守軍只有兩隊，攻得下來"); Assert.That(w.T, Is.InRange(90, 700));
        }

        [Test]
        public void A_strong_garrison_holds([Values(1, 3)] int level)
        {
            Battle w = War(Of(("ji", 2), ("dao", 2), ("nu", 1)), Big, level: level);
            bool early = false;
            Run(w, 900, () => early |= w.Tick % 30 == 0 && !w.Gate.Free && w.Alive[0] > w.Total[0] * .6 && Side(w, true).Any(u => u.Live && w.Place(u) == Ward.Out));
            TestContext.Progress.WriteLine($"{level} 級：{w.T:F0} 秒，攻方剩 {w.Alive[0]}/{w.Total[0]}，守方剩 {w.Alive[1]}/{w.Total[1]}");
            Assert.That(w.Won, Is.False, "守軍比較多，又有牆"); Assert.That(w.Alive[1], Is.GreaterThan(w.Total[1] * .5)); Assert.That(early, Is.False, "門還好好的，攻方也還很多人，不能跑出來送死");
        }

        [Test]
        public void Defenders_meet_every_ladder()
        {
            Battle w = War(Of(("dao", 3)), Of(("dao", 5)), attack: false, rams: 0);
            w.Quiet = true;      // 只看調動，不看箭
            // 三架都架到最左邊，離大部分守軍很遠
            List<Unit> crews = w.Engines.Select(e => e.Crew).ToList();
            for (int i = 0; i < 3; i++) w.OrderMove(crews[i], w.Fort.Hook(-95 + i * 22), w.Fort.Z);
            var met = new Dictionary<Stair, int>();
            Run(w, 260, () =>
            {
                foreach (Stair s in w.Ladders)
                    if (!met.ContainsKey(s) && w.Men.Any(m => m.Up && m.U.Side == 0 && Math.Abs(m.X - s.X) < 3)) met[s] = w.Men.Count(m => m.Up && m.U.Side == 1 && !m.U.T.Archer && Math.Abs(m.X - s.X) < 12);
            });
            Assert.That(met.Count, Is.EqualTo(3)); Assert.That(met.Values.Min(), Is.GreaterThan(20), "第一個人站上牆的時候，那裡要已經有人守：" + string.Join("、", met.Values));
        }

        [Test]
        public void When_the_gate_is_about_to_break_the_reserve_stands_behind_it()
        {
            Battle w = War(Of(("dun", 2), ("ji", 1)), Of(("ji", 3), ("dao", 2)), attack: false, ladders: 0);
            w.Quiet = true;
            w.OrderBreach(w.Engines[0].Crew);
            int ready = -1;
            Run(w, 300, () => { if (ready < 0 && w.Gate.Broken) ready = w.Men.Count(m => m.U.Side == 1 && !m.U.T.Cav && !m.Up && Math.Abs(m.X - w.Fort.Gate) < 26 && w.Fort.O(m.Z) > -34 && w.Fort.O(m.Z) < 0); });
            Assert.That(w.Gate.Broken, Is.True); Assert.That(ready, Is.GreaterThan(90), "門破的時候，門後要有人等著");
        }

        [Test]
        public void Defenders_come_back_when_the_flag_is_in_danger()
        {
            Battle w = War(Of(("dao", 1)), Of(("ji", 2), ("dao", 2), ("nu", 1)), attack: false, rams: 0, ladders: 1);
            Unit a = Side(w, false).First(u => u.Type == "dao");
            Drill.Put(a, w.Fort.FlagX, w.Fort.ZOf(-92), w.Fort.Facing); w.Ground(a);
            w.OrderMove(a, w.Fort.FlagX, w.Fort.FlagZ);
            Run(w, 120);
            Assert.That(w.Won, Is.Not.True); Assert.That(w.Hold, Is.LessThan(.8)); Assert.That(a.Rout || a.Men.Count < 45, Is.True, "旗臺上的敵人要被趕走");
        }

        [Test]
        public void Attackers_without_infantry_give_up()
        {
            Battle w = War(Of(("qi", 2), ("dao", 1)), Small, defend: false, rams: 0, ladders: 0);
            foreach (Unit u in Side(w, false)) if (u.Type == "dao") foreach (Man m in u.Men) m.Hp = 0;
            Run(w, 200);
            Assert.That(w.Won, Is.False, "只剩車騎，門也沒破，要收兵，不能站到時限"); Assert.That(w.T, Is.LessThan(60)); Assert.That(w.Fled(0), Is.True);
        }

        [Test]
        public void Horses_wait_for_the_gate_and_then_ride_in()
        {
            Battle w = War(Big, Small, defend: false, ladders: 1);
            Unit q = Side(w, false).First(u => u.Type == "qi");
            double opened = -1, near = 1e9, inside = -1;
            Run(w, 420, () =>
            {
                if (opened < 0 && w.Gate.Free) opened = w.T;
                if (opened < 0) near = Math.Min(near, w.Fort.O(q.Cz)); else if (inside < 0 && w.Place(q) == Ward.In) inside = w.T;
            });
            Assert.That(opened, Is.GreaterThan(0)); Assert.That(near, Is.GreaterThan(80), "門沒開以前離遠一點"); Assert.That(inside, Is.InRange(opened, opened + 90), "門開了要衝進去");
        }

        /// <summary>爬牆的步兵打光了，剩下的弩兵又射不掉守軍，就收兵，不要在城外站到時限。</summary>
        [Test]
        public void Besiegers_with_no_one_left_to_climb_withdraw()
        {
            var w = new Battle(Army.Siege("wei", "yan", "siege:510:2:0", 1800, Army.AutoPicks("wei", 1000), Army.AutoPicks("yan", 1800)), new Random(510).NextDouble);
            for (int s = 0; s < 2; s++) w.Appoint(s, w.General(s, Skill.Hard));
            while (w.Won == null) { w.Step(); w.Events.Clear(); }
            Assert.That(w.T, Is.LessThan(450));
        }
    }
}
