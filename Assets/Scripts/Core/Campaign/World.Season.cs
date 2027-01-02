using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    public enum Ending { None, Hegemon, Unified, Fallen, TimeUp }

    /// <summary>一季的結算：圍城減糧 → 收入與維護 → 補員 → 發糧 → 建設與招募完工、春天長人口 → 民心與叛變 → 忠誠、各國的態度 → 換季 → 史事和天災。</summary>
    public sealed partial class World
    {
        public void EndSeason()
        {
            Sieges();
            foreach (Realm r in Realms) if (!r.Dead) Pay(r);
            if (Season % 4 == Autumn) foreach (Realm r in Realms) r.Yield = 0;
            foreach (Realm r in Realms) if (!r.Dead && !r.Broke && !r.Hungry) Refill(r);
            Provision();
            foreach (Town t in Towns) { Finish(t); Grow(t); Credit(t.Keeper, 5); }
            foreach (Hero h in Heroes) if (h.Envoy != null && h.Due < 0) Credit(h, 5);
            Stir();
            Waver();
            Drift();
            Season++;
            Report();
            Reform();
            Relieve();
            Judge();
            Muster();
            if (Season % 4 == 0) { Wither(); Desert(); Arrive(); Welcome(); }
            foreach (Host h in Hosts.ToArray()) Rest(h);
            Reign();
            Happen();
            Asks.RemoveAll(d => Bars(d) != null);      // 提了以後情況變了，已經說不通的就不必再問玩家
            if (Season % 4 == 0) Chronicle();
        }

        internal void Sieges()
        {
            foreach (Town t in Towns)
            {
                Host by = Hosts.Where(h => h.Siege == t.Place).OrderByDescending(h => Worth(h.Troops, h.Guard)).FirstOrDefault();
                if (by == null || Season % 4 == Autumn || --t.Stores > 0) continue;      // 秋天城外的莊稼搶收進來，多撐一季
                t.Stores = 0;
                Side[] two = Try(by, t, ClashKind.Last).Sides;
                double All(Side x) => x.Worth + (x.Aid?.Worth ?? 0);
                if (All(two[0]) * 3 < All(two[1])) { Capture(t, by.Realm, by); continue; }      // 連城外的援軍算進去還是差太多，開城投降
                Pending.Add(new Clash { Kind = ClashKind.Last, Host = by.Id, Town = t.Place, Cell = CellOf(t.Place) });
            }
        }

        /// <summary>收錢收糧、付維護費、吃糧。付不出或沒得吃，士兵逃掉一成；兩樣一起也只逃一次。</summary>
        private void Pay(Realm r)
        {
            if (r.Id == Player && Season % 4 == Autumn) Tell($"秋收入倉 {TownsOf(r.Id).Sum(CropOf)} 糧");
            (r.Gold, r.Grain, r.Broke, r.Hungry) = Reckon(r, null);
            if (!r.Broke && !r.Hungry) return;
            Tell(Lords.Name(r.Id) + (r.Broke ? "付不出維護費，士兵逃亡" : "的糧吃完了，士兵逃亡"));
            foreach (Host h in HostsOf(r.Id).ToArray()) Thinned(h);
        }

        private void Refill(Realm r)
        {
            foreach (Host h in HostsOf(r.Id))
            {
                Town home = TownAt(h);
                double part = home != null ? Besieged(home) ? 0 : .2 : Lord(h.Cell) == r.Id && h.Siege < 0 ? .1 : 0;
                if (part == 0) continue;
                if (r.Has(Laws.Rolls)) part *= 1.5;
                Town land = Towns[T.Region[h.Cell]];      // 補的人從這座城徵
                h.Guard = Math.Min(GuardMost(h), h.Guard + (int)Math.Ceiling(GuardFull * part));      // 親衛不用錢
                foreach (Troop t in h.Troops)
                {
                    int add = Math.Min(Math.Min(t.Full - t.N, (int)Math.Ceiling(t.Full * part)), land.People - Stay), price = (int)Math.Ceiling(HireCost(r.Id, t.Type) * add / (double)t.Full);
                    if (add <= 0 || price > r.Gold) continue;
                    t.N += add; land.People -= add; r.Gold -= price;
                }
            }
            foreach (Town t in TownsOf(r.Id)) if (!Besieged(t)) foreach (Troop x in t.Watch) x.N = Math.Min(x.Full, x.N + (int)Math.Ceiling(x.Full * .2));
        }

        private void Finish(Town t)
        {
            t.Hired = 0;
            if (Besieged(t)) { if (t.Building != 0) t.Due++; return; }      // 圍城期間停工，新兵也進不了軍隊
            if (t.Building != 0 && Season + 1 >= t.Due) { t.Level[t.Building]++; t.Building = 0; t.Stores = MostStores(t); }
            Begin(t, Season + 1);
            foreach (Host h in Inside(t))
                while (t.Coming.Count > 0 && h.Troops.Count < Army.MaxUnits) { h.Troops.Add(t.Coming[0]); t.Coming.RemoveAt(0); }
        }

        /// <summary>新的一季：體力補滿，路上剩的零頭留著；在別國地界待太久、或四面都不能借道的，三季後送回去。</summary>
        private void Rest(Host h)
        {
            h.Points = StepsOf(h, Season) + (h.Route.Count > 0 ? Math.Min(h.Points, 50) : 0);
            h.Withdrew = false;
            string lord = Lord(h.Cell);
            bool intrudes = !Passable(h.Realm, lord) && !AtWar(h.Realm, lord);
            if (!intrudes && (lord == h.Realm || AtWar(h.Realm, lord) || Exit(h))) { h.Leave = -1; return; }
            if (h.Leave < 0) h.Leave = Season + 2;
            else if (Season > h.Leave)
            {
                h.Leave = -1;
                string who = $"{h.General ?? Clash.Nameless}的軍隊";
                if (h.Realm == Player) Tell(intrudes ? $"沒有和{Lords.Name(lord)}開戰，{who}從{Lords.Name(lord)}的地界退回自己的城" : $"四面都是沒有開戰的國家，{who}借道回國");
                Flee(h, null);
                h.Points = StepsOf(h, Season);
            }
        }

        /// <summary>照現在能走的地界，走不走得到自己的城或敵國的城。停戰以後可能四面都不通。</summary>
        private bool Exit(Host h)
        {
            Func<int, bool> open = Open(h.Realm);
            Dictionary<int, double> reach = Marching.Reach(T, h.Cell, 1e9, c => open(c) ? Entry.Free : Entry.Shut);
            return Towns.Any(t => (t.Realm == h.Realm || AtWar(h.Realm, t.Realm)) && reach.ContainsKey(CellOf(t.Place)));
        }

        /* ---- 輪流 ---- */

        public bool PlayerTurn => Turn == 0 && Player != "";

        /// <summary>玩家結束這一季，換電腦各國行動。之後一直呼叫 Regent.Step，直到它回傳 false。</summary>
        public string EndTurn()
        {
            if (!PlayerTurn) return "還沒輪到你";
            if (Next() != null) return "還有仗沒打完";
            if (Matter is Tale t) Answer(Regent.Choose(this, Player, t));      // 沒有回答，就由朝臣決定
            Affair = null;
            Continue(Player);
            Asks.Clear();
            Turn = 1; Stage = 0;
            return null;
        }

        /* ---- 勝負 ---- */

        public Ending End
        {
            get
            {
                if (Player != "" && Of(Player).Dead) return Ending.Fallen;
                if (Realms.Count(r => !r.Minor && !r.Dead) <= 1) return Ending.Unified;
                return Onward ? Ending.None : Streak >= 4 ? Ending.Hegemon : Season >= Long ? Ending.TimeUp : Ending.None;
            }
        }

        private const int Reigning = 16, Long = 120;
        /// <summary>稱霸要幾座城：16 座，開局就很大的要比開局多 8 座。</summary>
        public int Crown(string realm) => Math.Max(Reigning, Epoch.Towns[realm].Length + 8);

        /// <summary>稱霸的條件：城夠多，含自己和另外兩國的都城。都城在臣服的國家手上也算。</summary>
        private bool Rules(string realm) => TownsOf(realm).Count() >= Crown(realm) && Atlas.Start350.Count(s => !Lords.IsMinor(s.Key) && Towns[Atlas.Of(s.Value[0]).Id].Realm is string holds && (holds == realm || LordOf(holds) == realm)) >= 3
            && Towns[Atlas.Of(Atlas.Start350[realm][0]).Id].Realm == realm;

        private void Reign() => Streak = Player != "" && !Of(Player).Dead && Rules(Player) ? Streak + 1 : 0;

        /// <summary>照城數和國力排名。</summary>
        public List<string> Ranking() => Realms.Where(r => !r.Dead && !r.Minor).OrderByDescending(r => TownsOf(r.Id).Count()).ThenByDescending(r => Power(r.Id)).Select(r => r.Id).ToList();
        /// <summary>坐大了的那一國：城最多，比開局時多，而且至少 least 座。還沒有就是 null。</summary>
        public string Giant(int least)
        {
            string top = Ranking().FirstOrDefault();
            return top != null && TownsOf(top).Count() >= Math.Max(least, Epoch.Towns[top].Length + 1) ? top : null;
        }
        /// <summary>國力：收入加兵力。</summary>
        public double Power(string realm) => Income(realm) + HostsOf(realm).Sum(h => Worth(h.Troops, h.Guard)) * .5;
    }
}
