using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>民心：往目標慢慢走；太低就鬧盜賊，低到底又沒有軍隊看著就叛變。</summary>
    public sealed partial class World
    {
        /// <summary>民心低於這個數就叛變；有連坐法的國家低於 Cowed 才會。</summary>
        public const int Revolt = 20, Cowed = 12;
        public static int Breaking(Realm r) => r.Has(Laws.Bail) ? Cowed : Revolt;
        /// <summary>攻下來的城，要這麼多季才不再記恨。</summary>
        private const int Grudge = 15;

        private static readonly int Luoyang = Atlas.Of("洛陽").Id;
        /// <summary>開局就是這一國的城。</summary>
        public static bool Native(Town t) => Atlas.Natives[t.Place] == t.Realm;

        /// <summary>民心會走向多少。</summary>
        public int Goal(Town t) => (int)M.Clamp(Causes(t).Sum(c => c.Points), 0, 100);

        /// <summary>民心的目標一項一項怎麼來的。</summary>
        public List<(string Why, int Points)> Causes(Town t)
        {
            var list = new List<(string, int)>();
            void Add(string why, int points) { if (points != 0) list.Add((why, points)); }
            Realm r = Of(t.Realm);
            Add("百姓本來的", 60);
            if (r.Minor) return list;
            Add("都城", Capital(t) && Native(t) ? 5 : 0);
            Add(Taxes[r.Tax], r.Tax == 0 ? 12 : r.Tax == 2 ? -24 : 0);
            Add("官署", 6 * t.Level[Office]);
            Add("駐軍", Held(t) ? 10 : 0);
            Add("天子在手", Towns[Luoyang].Realm == t.Realm ? 5 : 0);
            Add("郡守", Hero.Favor(t.Keeper?.Skill[Hero.Rule] ?? 0) * Weight(r));
            Add("得民", t.Keeper?.Trait == Trait.Heart ? 8 : 0);
            foreach (Law l in Laws.All) if (l.Mood != 0 && r.Has(l.Id)) Add(l.Name, l.Mood);
            Add("正在變法", r.Law != 0 ? -Upheaval : 0);
            int since = Season - t.Taken;
            if (!Native(t) && since < Grudge)
            {
                Add("剛歸附", since * 2 - 2 * Grudge);
                Add("亡國之恨", Of(Atlas.Natives[t.Place]).Dead ? -10 : 0);
                Add("連年用兵", -10 * TownsOf(t.Realm).Count(o => o != t && !Native(o) && Season - o.Taken < 8));
            }
            Add("人口太多", -(int)M.Clamp((t.People / (double)MostPeople(t) - 1) * 100 + .5, 0, 20));
            Add("被圍", Besieged(t) ? -10 : 0);
            Add("欠餉", r.Broke ? -10 : 0);
            Add("缺糧", r.Hungry ? -20 : 0);
            return list;
        }

        private static int Next(int mood, int goal) => goal == mood ? mood : mood + Math.Sign(goal - mood) * Math.Max(1, Math.Min(6, Math.Abs(goal - mood) / 4));
        /// <summary>這座城的民心現在少 by 點，下一季會不會就叛變。</summary>
        internal bool Topples(Town t, int by) => Loose(t) && Next(Math.Max(0, t.Mood - by), Goal(t)) < Breaking(Of(t.Realm));

        /// <summary>每季往目標走四分之一，至少 1、最多 6；全部走完再看哪座城叛變。</summary>
        private void Stir()
        {
            int[] goals = Towns.Select(Goal).ToArray();
            foreach (Town t in Towns)
            {
                int was = t.Mood;
                if (Of(t.Realm).Minor) continue;
                t.Mood = Next(was, goals[t.Place]);
                if (t.Realm == Player && was >= Unrest && t.Mood < Unrest) Tell($"{t.Name}鬧盜賊");
            }
            foreach (Town t in Towns)
                if (t.Mood < Breaking(Of(t.Realm)) && Loose(t)) Rise(t);
        }

        /// <summary>民心掉到底就會叛變，沒有東西攔著：不是都城，沒有軍隊守著，也沒被圍；最後一座城不會叛。</summary>
        private bool Loose(Town t) => !Of(t.Realm).Minor && !(Capital(t) && Native(t)) && !Besieged(t) && !Held(t) && TownsOf(t.Realm).Skip(1).Any();
        /// <summary>這一季結束就會叛變。剛中了流言的城，民心就算在往上走也來不及。</summary>
        public bool Rises(Town t) => Topples(t, 0);
        /// <summary>這一季結束就會叛變，或照現在這樣下去，再過幾季就會。</summary>
        public bool Shaky(Town t) => Rises(t) || Breaking(Of(t.Realm)) is int low && t.Mood < low + 20 && Loose(t) && Goal(t) < low;

        /// <summary>
        /// 叛變：別國的故土回到原來的主人，那一國亡了就復國；自己的城就變成「叛民」。
        /// 起事的人有一支小軍隊和滿編的守軍。原主還在的話，要不要為這座城開戰由雙方自己決定。
        /// </summary>
        private void Rise(Town t)
        {
            string old = t.Realm, to = Native(t) ? Lords.Rebels : Atlas.Natives[t.Place];
            Realm r = Of(to);
            bool back = r.Dead;
            if (back) Revive(r);
            if ((back || to == Lords.Rebels) && !AtWar(old, to)) { Pact p = Tie(to, old); p.War = p.Since = Season + 1; }
            Host[] inside = Inside(t).ToArray();      // 沒有兵的主將，只有親衛跟著，待不住
            Pass(t, to);
            foreach (Host h in inside) Flee(h, to);
            Band(t);
            if (back && !r.Minor)      // 復國：還沒有人用的本國人回來兩個，最會帶兵的領軍
            {
                foreach (Hero x in Heroes.Where(x => x.Realm == "" && x.Home == to).OrderByDescending(x => x.Skill[Hero.Lead]).Take(2).ToList()) Join(x, to, 75);
                Hero lead = HeroesOf(to).OrderByDescending(x => x.Skill[Hero.Lead]).FirstOrDefault();
                if (lead != null) Seated(lead, HostsOf(to).First(), null);
            }
            string news = $"{Lords.Name(old)}的{t.Name}叛變，" + (to == Lords.Rebels ? "百姓自立" : back ? $"{Lords.Name(to)}復國" : $"重新歸{Lords.Name(to)}");
            if (back && to != Lords.Rebels) Mark(news); else Tell(news);
        }

        /// <summary>亡了的國家又有了城：從頭來過。</summary>
        private static void Revive(Realm r) { r.Dead = r.Broke = r.Hungry = false; r.Gold = 300; r.Grain = r.Minor ? 0 : 300; r.Tax = 1; r.Done = 0; }

        /// <summary>起事的城：民心齊，守軍滿編，還拉起一支小軍隊。</summary>
        private void Band(Town t)
        {
            t.Mood = 60;
            foreach (Troop x in t.Watch) x.N = x.Full;
            if (HostsOf(t.Realm).Count() >= MostHosts(t.Realm)) return;
            var h = new Host { Id = NextId++, Realm = t.Realm, Cell = CellOf(t.Place), Guard = GuardLeast };
            foreach (string type in new[] { "ji", "ji", "nu" }) { h.Troops.Add(Fresh(type)); t.People = Math.Min(t.People, Math.Max(Stay, t.People - Army.UnitSize(type))); }
            Hosts.Add(h);
        }

        /// <summary>把城還給亡了的小國，那一國復國。好好商量的，不開戰，停戰八季。</summary>
        internal void Restore(Town t, string to)
        {
            Revive(Of(to));
            Cede(t, to);
            Band(t);
        }

        /// <summary>小國併進來：軍隊散了，城都換主人，這一國就亡了。</summary>
        internal void Absorb(string minor, string to)
        {
            foreach (Host h in HostsOf(minor).ToArray()) Drop(h);
            foreach (Town t in TownsOf(minor).ToArray()) { foreach (Host h in Hosts) if (h.Siege == t.Place) { h.Siege = -1; h.Route.Clear(); } Pass(t, to); t.Mood = Math.Min(t.Mood, 40); }
            Of(minor).Dead = true;
            Fall(minor); Sever(minor);
        }

        /// <summary>城換主人時一定要做的：停工、新兵散掉、換守軍。</summary>
        private void Pass(Town t, string realm)
        {
            Vacate(t);
            if (realm == Player) Took++; else if (t.Realm == Player) Gave++;
            t.Realm = realm; t.Taken = Season; t.Building = 0; t.Queue.Clear(); t.Hired = 0; t.Coming.Clear();
            t.Stores = MostStores(t);
            t.Watch.Clear();
            for (int k = WatchSize(t); k > 0; k--) t.Watch.Add(Fresh(k % 2 == 0 ? "ji" : "nu"));
        }
    }
}
