using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>電腦國家怎麼用人：錄用、派差事、升級、賞賜、勸降和贖人；還有出兵前先算補給。</summary>
    public static partial class Regent
    {
        /* ---- 一個人值多少 ---- */

        /// <summary>特性對帶兵的好處，折成多幾成戰力。</summary>
        private static double Fights(Trait t)
        {
            switch (t)
            {
                case Trait.Ruse: case Trait.Rush: return .015;
                case Trait.Care: return .012;
                case Trait.Breach: case Trait.Swift: case Trait.Thrift: return .01;
                case Trait.Hold: return .008;
                default: return 0;
            }
        }

        /// <summary>帶一支這麼多軍費的兵，比裨將好多少，折成一季值幾金。比裨將差就是負的；好的話多算一點，軍隊總要有個主將。</summary>
        private static double Leads(int[] skill, Trait t, double worth)
        {
            double more = .3 * (worth * (Hero.Might(skill[Hero.Lead]) + (skill[Hero.Wit] - Hero.Plain) * .00015 + Fights(t)) + (World.GuardMost(skill[Hero.Valor]) - World.GuardFull) * Odds.GuardMight);
            return more > 0 ? more + 12 : more;
        }

        /// <summary>守這座城，一季多收幾金；民心快守不住的城，多一點民心就很值錢。</summary>
        private static double Governs(World w, int[] skill, Trait t, Town town)
        {
            Realm r = w.Of(town.Realm); int by = World.Weight(r);
            double income = town.People / 16.0, mood = Hero.Favor(skill[Hero.Rule]) * by + (t == Trait.Heart ? 8 : 0);
            int goal = w.Goal(town) - (town.Keeper == null ? 0 : Hero.Favor(town.Keeper.Skill[Hero.Rule]) * by + (town.Keeper.Trait == Trait.Heart ? 8 : 0));      // 沒有郡守時
            return income * (Hero.Yields(skill[Hero.Rule]) * by + (r.Has(Laws.Counties) ? .06 : 0)) + (t == Trait.Trade ? income * .1 : t == Trait.Till ? town.People / 500.0 : t == Trait.Build ? 3 : 0)
                + mood * (goal < World.Breaking(r) ? 2 : goal < World.Unrest ? 1 : .15);
        }

        /* ---- 朝會 ---- */

        private static void Council(World w, Realm r)
        {
            foreach (Hero h in w.Heroes.Where(h => h.Holder == r.Id).ToArray()) w.Persuade(h);
            foreach (Hero h in w.Heroes.Where(h => h.Realm == r.Id && h.Holder != null && h.Holder != w.Player).ToArray()) w.Ransom(h);      // 玩家關著的人，放不放由玩家決定
            Assign(w, r);
            foreach (Hero h in w.HeroesOf(r.Id).ToArray())
            {
                while (h.Spare > 0 && Learns(w, h) is int skill && w.Train(h, skill) == null) { }
                if (Stays(w, h) < World.Leaves + 5 && r.Gold >= World.Prize + 200) w.Reward(h);
            }
        }

        /// <summary>到明年春天，他的忠誠大概是多少。</summary>
        private static double Stays(World w, Hero h) => h.Loyal + M.Clamp(w.Faith(h) - h.Loyal, -4 * (4 - w.Season % 4), 4 * (4 - w.Season % 4));

        /// <summary>
        /// 所有人配所有差事，從最值錢的開始排。本來就在那裡的算多一點，才不會換來換去；
        /// 來求見的人要扣掉俸祿和費用還划算、手上又留得住 200 金才用。去別國用計也是一件差事，一次只派一個；帶兵的走不開。
        /// </summary>
        private static void Assign(World w, Realm r)
        {
            Host[] hosts = w.HostsOf(r.Id).Where(h => h.Troops.Count > 0).ToArray();
            Town[] towns = w.TownsOf(r.Id).ToArray();
            var jobs = new List<(Hero Hero, int Host, int Town, double Value)>(); var ploys = new Dictionary<Hero, (string At, int Plot, string Aim, double Worth)>();
            foreach (Hero h in w.Heroes)
            {
                bool guest = h.Visit == r.Id;
                if (!guest && (h.Realm != r.Id || h.Holder != null)) continue;
                double cost = guest ? World.WageOf(r) + World.Fee(h) / 30.0 : 0;
                void Add(int host, int town, bool here, double value) { value = here ? value * 1.25 + 4 : value - cost; if (value > 0) jobs.Add((h, host, town, value)); }
                foreach (Host a in hosts) Add(a.Id, -1, a.Hero == h || h.ToHost == a.Id, Leads(h.Skill, h.Trait, World.Worth(a.Troops)));
                foreach (Town t in towns) Add(-1, t.Place, t.Keeper == h || h.ToTown == t.Place, Governs(w, h.Skill, h.Trait, t));
                if (guest || w.HostOf(h) != null || h.ToHost >= 0) continue;
                ploys[h] = Ploy(w, r, h);
                if (ploys[h].Worth > 0) Add(-1, -1, w.TownOf(h) == null && h.ToTown < 0, ploys[h].Worth / Absent);
            }
            var busy = new HashSet<Hero>(); var full = new HashSet<(int, int)>();
            foreach ((Hero h, int host, int town, double _) in jobs.OrderByDescending(j => j.Value).ThenBy(j => j.Hero.Name, StringComparer.Ordinal).ThenBy(j => j.Host).ThenBy(j => j.Town))
            {
                if (busy.Contains(h) || full.Contains((host, town))) continue;
                if (host < 0 && town < 0) { if (Plot(w, h, ploys[h].At, ploys[h].Plot, ploys[h].Aim)) { busy.Add(h); full.Add((host, town)); } continue; }
                bool here = host >= 0 ? w.Find(host).Hero == h || h.ToHost == host : w.Towns[town].Keeper == h || h.ToTown == town;
                if (h.Visit == r.Id && (r.Gold < World.Fee(h) + 200 || w.Recruit(r.Id, h) != null)) { busy.Add(h); continue; }
                if (!here && w.Appoint(h, host, town) != null) continue;      // 城被圍著，進不去也出不來
                busy.Add(h); full.Add((host, town));
            }
        }

        /// <summary>升級時加哪一項：現在的差事最用得到的。都到頂了是 null。</summary>
        private static int? Learns(World w, Hero h)
        {
            Host a = w.HostOf(h) ?? (h.ToHost < 0 ? null : w.Find(h.ToHost));
            Town t = w.TownOf(h) ?? (h.ToTown < 0 ? null : w.Towns[h.ToTown]);
            double Value(int[] s) => a != null ? Leads(s, h.Trait, World.Worth(a.Troops)) : t != null ? Governs(w, s, h.Trait, t) : Math.Max(Leads(s, h.Trait, 1500), s[Hero.Rule] * .3);
            int? best = null; double high = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                if (h.Skill[i] >= Hero.Best) continue;
                var s = (int[])h.Skill.Clone(); s[i] += 5;
                double value = Value(s);
                if (value > high) { high = value; best = i; }
            }
            return best;
        }

        /* ---- 糧道 ---- */

        /// <summary>照 path 走過去，再圍 wait 季，補給最低會剩多少；比零小就是會斷糧。</summary>
        internal static double Lasts(World w, Host h, List<int> path, int wait)
        {
            int goal = path.Count == 0 ? h.Cell : path[path.Count - 1], season = w.Season;
            bool open = w.Fed(h, goal);
            double left = h.Supply, low = left;
            void Eat(int cell)
            {
                left = w.Lord(cell) == h.Realm ? Math.Min(100, left + 50) : left + w.Ration(h, cell, season, open);
                low = Math.Min(low, left); season++;
            }
            List<int> pace = w.Pace(h, path, _ => Entry.Free);
            for (int n = 0, last = pace.Count == 0 ? 0 : pace[pace.Count - 1]; n < last; n++) { int i = pace.LastIndexOf(n); Eat(i < 0 ? h.Cell : path[i]); }
            for (; wait > 0; wait--) { if (season % 4 == World.Autumn) wait++; Eat(goal); }      // 秋天城裡多撐一季
            return low;
        }
    }
}
