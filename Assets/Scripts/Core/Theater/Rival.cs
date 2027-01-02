using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Theater
{
    /// <summary>
    /// 電腦君主：花錢蓋東西、招兵，留人守城，湊夠了兵就出去打，自己的城被圍就派人去救。
    /// 行軍中遇到敵人交給 Marshal，攻城交給 Besieger，守城交給 Warden。
    /// </summary>
    public sealed class Rival : ICommander
    {
        private enum Errand { None, March, Siege, Home }

        private readonly War war;
        private readonly Battle w;
        private readonly int side;
        private readonly Skill skill;
        private readonly Marshal marshal;
        /// <summary>出征的隊伍，其他的都在守城。</summary>
        private readonly List<Unit> host = new List<Unit>();
        private Errand errand;
        private City target;
        private double gx, gz, since, start, rest, home = First;
        private Warden warden;
        private Besieger besieger;
        private Fort wall;
        private int spent;

        public Rival(War war, int side, Skill skill)
        {
            this.war = war; w = war.Field; this.side = side; this.skill = skill;
            marshal = new Marshal(w, side, skill);
            rest = First;
        }

        /// <summary>開頭先讓玩家熟悉一下，過這麼久才第一次出兵；打完一次要歇多久。</summary>
        public const double First = 1500, Rest = 900;

        /// <summary>現在在做什麼，測試和偵錯用。</summary>
        public string State => $"{errand} {target?.Name} {host.Count}";

        private IEnumerable<City> Mine => war.Cities.Where(c => c.Side == side);

        public void Step()
        {
            host.RemoveAll(u => u.Men.Count == 0 || u.Rout || !w.Units.Contains(u));
            if (w.Tick % 150 == 0) Spend();
            if (w.Fort != wall) { warden = null; besieger = null; wall = w.Fort; }
            City hot = war.Cities.FirstOrDefault(c => c.Fort == w.Fort);
            if (hot != null && hot.Side == side && hot.Threat)
            {
                warden ??= new Warden(w, side, skill) { Among = u => u.Side == side ? !host.Contains(u) && (war.Inside(u) == hot || hot.Fort.Off(u.Cx, u.Cz) < 130) : hot.Fort.Off(u.Cx, u.Cz) < 420 };
                warden.Step();
            }
            Strays(hot);
            switch (errand)
            {
                case Errand.None: Plan(hot); break;
                case Errand.March: March(hot); break;
                case Errand.Siege: Siege(hot); break;
                case Errand.Home: Home(); break;
            }
        }

        /* ---- 花錢 ---- */

        private static readonly Work[] Wishes = { Work.Market, Work.Camp, Work.Farm, Work.Wall };

        private void Spend()
        {
            List<City> safe = Mine.Where(c => !c.Threat).ToList();
            if (safe.Count == 0) return;
            bool full = war.Count(side) >= War.Most;
            // 三次招兵、一次建設；隊數滿了就只蓋東西
            if (full || spent % 4 == 3)
            {
                foreach (City c in safe.OrderBy(c => c.Built.Sum() + c.Fort.Level))
                    foreach (Work k in Wishes.OrderBy(k => c.Level(k)))
                        if (war.Build(c, k)) { spent++; return; }
                if (!full && war.Gold[side] > 700) spent++;      // 都在蓋了，先去招兵
                return;
            }
            string elite = States.All[war.States[side]].Elite;
            string[] order = { elite, "nu", "ji", "dun", elite, "nu", "qi", "dao" };
            var have = w.Units.Where(u => u.Side == side && u.General == null).GroupBy(u => u.Type).ToDictionary(g => g.Key, g => g.Count());
            foreach (City c in Mine) foreach (Job j in c.Hiring) have[j.Type] = (have.TryGetValue(j.Type, out int n) ? n : 0) + 1;
            foreach (string t in order.Distinct().OrderBy(t => (have.TryGetValue(t, out int n) ? n : 0) / (double)order.Count(o => o == t)))
                foreach (City c in safe.OrderBy(c => c.Hiring.Count))
                    if (c.Hiring.Count == 0 && war.Hire(c, t)) { spent++; return; }
        }

        /* ---- 守 ---- */

        /// <summary>城外落單的自己回城；旁邊有敵人就先打。</summary>
        private void Strays(City hot)
        {
            var near = new List<Unit>();
            foreach (Unit u in w.Units)
            {
                if (u.Side != side || !u.Live || host.Contains(u) || war.Inside(u) != null || hot != null && hot.Side == side && hot.Fort.Off(u.Cx, u.Cz) < 130) continue;
                Unit f = w.NearestFoe(u);
                if (f != null && u.Dist(f) < 200) { near.Add(u); continue; }
                if (u.Goal != null && u.Foe == null) continue;
                City c = Mine.OrderBy(o => (o.Threat ? 5000 : 0) + M.Hyp(o.X - u.Cx, o.Z - u.Cz)).FirstOrDefault();
                if (c != null) war.Station(new List<Unit> { u }, c);
            }
            if (near.Count > 0) marshal.Step(near);
        }

        /// <summary>一座城至少留幾隊。</summary>
        private int Keep(City c) => c.Id == (side == 0 ? 0 : 2) ? 5 : 4;

        private List<Unit> Spare(City but)
        {
            var o = new List<Unit>();
            foreach (City c in Mine)
            {
                if (c == but || c.Threat) continue;
                List<Unit> here = w.Units.Where(u => u.Side == side && u.Live && war.Inside(u) == c && u.Goal == null && u.Men.Count > u.N0 * .6).OrderByDescending(u => u.General != null ? 1 : 0).ThenByDescending(War.Worth).ToList();
                int all = w.Units.Count(u => u.Side == side && u.Live && war.Inside(u) == c);
                o.AddRange(here.Take(Math.Max(0, all - Keep(c))));
            }
            return o;
        }

        private double Guard(City c) => w.Units.Where(u => u.Side != side && c.Fort.Off(u.Cx, u.Cz) < 420).Sum(War.Worth);

        /* ---- 出兵 ---- */

        private void Plan(City hot)
        {
            // 自己的城被圍：別的城能派的都派去
            City need = Mine.FirstOrDefault(c => c.Threat);
            if (need != null && w.Tick % 300 < 30)
            {
                List<Unit> aid = Spare(need);
                double foe = Guard(need), own = w.Units.Where(u => u.Side == side && war.Inside(u) == need).Sum(War.Worth);
                if (aid.Count >= 2 && aid.Sum(War.Worth) + own * .7 > foe * .7) { Set(aid, need, need.Fort.Gate, need.Fort.ZOf(300)); return; }
            }
            if (need != null || w.T < rest || hot != null) return;
            List<Unit> go = Spare(null);
            double might = go.Sum(War.Worth);
            City best = null;
            double most = 0;
            foreach (City c in war.Cities)
            {
                if (c.Side == side) continue;
                double s = might / Math.Max(150, Guard(c) * 1.5) - (go.Count > 0 ? M.Hyp(c.X - go[0].Cx, c.Z - go[0].Cz) / 12000 : 0);
                if (s > most) { most = s; best = c; }
            }
            // 兵強馬壯卻一直等不到好機會，就越來越敢打，不會兩邊乾瞪眼
            double bold = M.Clamp((w.T - home) / 2400, 0, 1) * (war.Count(side) >= War.Most ? .5 : .25);
            if (best == null || go.Count < 5 || most < (skill == Skill.Hard ? .8 : 1) - bold) { rest = w.T + 60; return; }
            Set(go, best, best.Fort.Gate, best.Fort.ZOf(190));
        }

        private void Set(List<Unit> us, City c, double x, double z)
        {
            host.Clear(); host.AddRange(us);
            target = c; gx = x; gz = z; errand = Errand.March; since = w.T; start = us.Sum(War.Worth);
            Head();
        }

        /// <summary>全軍往目的地走，保持隊形。</summary>
        private void Head()
        {
            double wide = Math.Min(200, host.Sum(u => u.Files * u.T.Gap + 4) / 2);
            List<LineSlot> plan = Orders.Line(host, gx - wide / 2, gz, gx + wide / 2, gz);
            if (plan == null) return;
            foreach (LineSlot o in plan) { Orders.Free(o.U); w.OrderMove(o.U, o.X, o.Z, o.A); }
            Battle.Join(host);
        }

        private bool Broken => host.Count < 2 || host.Sum(War.Worth) < start * .4;

        private void March(City hot)
        {
            if (Broken) { Withdraw(); return; }
            if (marshal.Step(host)) { since = w.T; return; }
            bool idle = host.All(u => u.Goal == null && u.Foe == null), there = host.Average(u => M.Hyp(u.Cx - gx, u.Cz - gz)) < 130;
            if (target.Side == side)
            {
                // 來解圍的：敵人退了就回家，還在城下就壓過去
                if (!target.Threat) { Withdraw(); return; }
                if (there) { gx = target.Fort.Gate; gz = target.Fort.ZOf(150); Head(); return; }
            }
            else if (there) { errand = Errand.Siege; since = w.T; return; }
            if (idle) Head();
        }

        private void Siege(City hot)
        {
            if (Broken || target.Side == side) { Withdraw(); return; }
            if (hot != target) { if (!marshal.Step(host) && w.T - since > 400) Withdraw(); return; }      // 別的城還在打，先等
            List<Unit> sally = w.Units.Where(v => v.Side != side && v.Live && !v.Inside && w.Place(v) == Ward.Out && host.Any(u => u.Dist(v) < 170)).ToList();
            bool ready = w.Gate.Free || w.Ladders.Count > 0 || w.Engines.Any(e => e.Stair == null && e.Crew != null);
            if (besieger == null)
            {
                if (sally.Count > 0) { marshal.Step(host); return; }
                if (!ready) { if (w.T - since > 400) Withdraw(); return; }
                besieger = new Besieger(w, side, skill) { Among = u => u.Side == side ? host.Contains(u) : hot.Fort.Off(u.Cx, u.Cz) < 420 };
            }
            besieger.Step();
            if (besieger.Quit) Withdraw();
        }

        private void Withdraw()
        {
            errand = Errand.Home; besieger = null; rest = w.T + Rest; home = w.T;
            foreach (Unit u in host) { Orders.Free(u); u.Breach = false; }
            City c = Mine.OrderBy(o => (o.Threat ? 4000 : 0) + (host.Count > 0 ? M.Hyp(o.X - host[0].Cx, o.Z - host[0].Cz) : 0) + w.Units.Count(u => war.Inside(u) == o) * 60).FirstOrDefault();
            if (c != null) war.Station(host, c);
            target = c;
        }

        private void Home()
        {
            if (host.Count == 0 || target == null || target.Side != side) { host.Clear(); errand = Errand.None; return; }
            if (host.Any(u => u.Foe != null || u.Busy > 2) && marshal.Step(host)) return;
            foreach (Unit u in host) if (war.Inside(u) == null && u.Goal == null && u.Foe == null) war.Station(new List<Unit> { u }, target);
            host.RemoveAll(u => war.Inside(u) != null && u.Goal == null);
        }
    }
}
