using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 存檔：純文字，一行一筆，最後一行是 END，少了就知道檔案不完整。
    /// 只管轉成文字和讀回來，放哪個檔案由畫面那邊決定。
    /// </summary>
    public static class SaveFile
    {
        private const string Head = "ZHANGUO ";
        private const int Version = 7;

        private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
        private static string S(string s) => string.IsNullOrEmpty(s) ? "-" : s;
        private static int B(bool b) => b ? 1 : 0;

        public static string Write(World w)
        {
            var s = new StringBuilder();
            void Line(params object[] a) => s.Append(string.Join(" ", a)).Append('\n');
            void Troops(string kind, List<Troop> list) { foreach (Troop t in list) Line(kind, t.Id, t.Type, t.N); }
            Line(Head + Version);
            Line("game", w.Season, w.NextId, w.Turn, w.Streak, S(w.Player), B(w.Onward), (int)w.Skill, w.Stage, w.Made, S(w.Son), w.SonAt, S(w.Feared), w.Won, w.Lost, w.Took, w.Gave, S(w.Star), w.StarMerit, S(w.Affair), w.Chase, w.Began);
            Line("luck", w.Luck.State);
            foreach (Realm r in w.Realms) Line("realm", r.Id, r.Gold, r.Grain, r.Tax, B(r.Minor), B(r.Dead), B(r.Broke), B(r.Hungry), r.Trust, r.Away, r.Done, r.Law, r.LawDue, S(r.Prey), r.Told, r.Yield, r.Wary);
            foreach (Hero h in w.Heroes)
                Line("hero", h.Name, h.Home, S(h.Realm), string.Join(" ", h.Skill), (int)h.Trait, h.Born, h.Merit, h.Level, h.Spare, h.Loyal, h.Due, h.ToHost, h.ToTown, S(h.Holder), h.Since, h.Turned, h.Gift, h.Asked, S(h.Visit), h.From, S(h.Envoy), B(h.Pledge), h.Plot, S(h.Aim), h.Purse);
            foreach (Town t in w.Towns)
            {
                Line("town", t.Place, t.Realm, t.People, t.Mood, t.Building, t.Began, t.Due, t.Paid, t.Stores, t.Taken, t.Hired, S(t.Keeper?.Name), t.Rumor);
                Line("works", string.Join(" ", t.Level.Skip(1)));
                if (t.Queue.Count > 0) Line("queue", string.Join(" ", t.Queue));
                Troops("watch", t.Watch); Troops("coming", t.Coming);
            }
            foreach (Host h in w.Hosts)
            {
                Line("host", h.Id, h.Realm, S(h.General), h.Cell, h.Guard, h.Siege, h.Leave, N(h.Points), B(h.Withdrew), h.Aim, h.Hold, h.Was, h.Before, h.Sway, h.Supply);
                if (h.Meet >= 0) Line("meet", h.Meet);
                if (h.Route.Count > 0) Line("route", string.Join(" ", h.Route));
                Troops("troop", h.Troops);
            }
            foreach (Pact p in w.Pacts) Line("pact", p.A, p.B, p.War, p.TruceUntil, p.Since, p.Mind[0], p.Mind[1], string.Join(" ", p.Signed.Select(B)), p.Made, S(p.Vassal), p.Gifts[0], p.Gifts[1]);
            foreach (Call c in w.Calls) Line("call", c.Who, c.Foe, c.For, c.Until);
            if (w.Union != null) Line("union", w.Union.Target, w.Union.Since, w.Union.Calm, string.Join(" ", w.Union.Members));
            foreach (Deal d in w.Asks)
            {
                Line("deal", d.From, d.To);
                void Terms(int column, List<Term> terms) { foreach (Term t in terms) Line("term", column, (int)t.Kind, t.N, S(t.Who)); }
                Terms(0, d.Both); Terms(1, d.Give); Terms(2, d.Take);
            }
            foreach (Clash c in w.Pending) Line("clash", (int)c.Kind, c.Host, c.Foe, c.Town, c.Cell);
            foreach ((int season, string text) in w.News) Line("news", season, text);
            foreach (Year y in w.Years) Line("year", y.Season, string.Join(" ", y.Towns));
            foreach ((int season, string text) in w.Epic) Line("epic", season, text);
            foreach (KeyValuePair<string, int> t in w.Told) Line("told", t.Key, t.Value);
            foreach (string name in w.Early) Line("early", name);
            Line("END");
            return s.ToString();
        }

        /// <summary>讀不了就回傳 null，why 是給玩家看的原因；讀得了 why 是 null。</summary>
        public static World Read(string text, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Head, StringComparison.Ordinal)) { why = "這不是戰國會戰的存檔"; return null; }
            string[] lines = text.Split('\n');
            if (!int.TryParse(lines[0].Substring(Head.Length), out int version) || version < 1 || version > Version) { why = "這是別的版本的存檔，這一版讀不了"; return null; }
            if (lines.Length < 2 || lines[lines.Length - 1] != "" || lines[lines.Length - 2] != "END") { why = "存檔不完整"; return null; }
            try { return Parse(lines, version); }
            catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is OverflowException || e is ArgumentException || e is NullReferenceException || e is KeyNotFoundException) { why = "存檔壞了，讀不了"; return null; }
        }

        private static World Parse(string[] lines, int version)
        {
            var w = new World();
            Terrain map = Terrain.Shared;
            Town town = null; Host host = null; Deal deal = null;
            var led = new Dictionary<Host, string>();      // 舊檔只有主將的名字
            foreach (string line in lines.Skip(1).Take(lines.Length - 3))
            {
                string[] f = line.Split(' ');
                int I(int i, int low = int.MinValue, int high = int.MaxValue) { int v = int.Parse(f[i], CultureInfo.InvariantCulture); Must(v >= low && v <= high); return v; }
                bool Yes(int i) => I(i, 0, 1) == 1;
                int Ground(int i) { int c = I(i, 0, map.Lands.Length - 1); Must(!double.IsInfinity(map.Cost(c))); return c; }
                string Lord(int i) { Must(Atlas.Start350.ContainsKey(f[i]) || f[i] == Lords.Rebels); return f[i]; }
                string Great(int i) { if (f[i] == "-") return null; Must(!Lords.IsMinor(Lord(i))); return f[i]; }
                Hero Man(int i) { if (f[i] == "-") return null; Hero h = w.Who(f[i]); Must(h != null); return h; }
                Troop Soldiers() { Must(Units.Cost.ContainsKey(f[2])); return new Troop { Id = I(1, 0), Type = f[2], N = I(3, 0, Army.UnitSize(f[2])) }; }
                switch (f[0])
                {
                    case "game":
                        w.Season = I(1, 0, 100000); w.NextId = I(2, 1); w.Turn = I(3, 0, Atlas.Start350.Count + 2);      // 各國加叛民；再多一是輪完最後一國、還沒換季
                        w.Streak = I(4, 0); w.Player = f[5] == "-" ? "" : Lord(5); w.Onward = Yes(6); w.Skill = (Skill)I(7, 0, 2); w.Stage = I(8, 0); w.Made = version > 2 ? I(9, 0) : w.Season * 7 + w.NextId % 97;
                        if (version > 3) { w.Son = Great(10); w.SonAt = I(11, 0, 200000); w.Feared = Great(12); }
                        if (version > 4) { w.Won = I(13, 0); w.Lost = I(14, 0); w.Took = I(15, 0); w.Gave = I(16, 0); w.Star = f[17] == "-" ? null : f[17]; w.StarMerit = I(18, 0, 1000000); w.Affair = f[19] == "-" ? null : f[19]; w.Chase = I(20, -1); }
                        if (version > 6) { w.Began = I(21); Must(w.Epoch != null); }
                        break;
                    case "offer": w.Asks.Add(new Deal { From = Lord(1), To = w.Player, Both = { new Term { Kind = Good.Truce } } }); break;      // 第三階段以前只有提議停戰
                    case "union": Must(w.Union == null); w.Union = new League { Target = Great(1), Since = I(2, 0, 200000), Calm = I(3, 0, World.Calmed) }; for (int i = 4; i < f.Length; i++) w.Union.Members.Add(Great(i)); break;
                    case "deal": w.Asks.Add(deal = new Deal { From = Lord(1), To = Lord(2) }); Must(f[1] != f[2] && f[2] == w.Player); break;
                    case "term": (I(1, 0, 2) == 0 ? deal.Both : f[1] == "1" ? deal.Give : deal.Take).Add(new Term { Kind = (Good)I(2, 0, (int)Good.Join), N = I(3), Who = f[4] == "-" ? null : f[4] }); break;
                    case "luck": w.Luck = new Dice(ulong.Parse(f[1], CultureInfo.InvariantCulture)); break;
                    case "realm" when version == 1: w.Realms.Add(new Realm { Id = Lord(1), Gold = I(2, 0, 100000000), Grain = Lords.IsMinor(f[1]) ? 0 : 300, Minor = Yes(3), Dead = Yes(4), Broke = Yes(5), Done = Yes(4) ? 0 : Laws.Start(f[1]) }); break;
                    case "realm": w.Realms.Add(new Realm { Id = Lord(1), Gold = I(2, 0, 100000000), Grain = I(3, 0, 1000000), Tax = I(4, 0, World.Taxes.Length - 1), Minor = Yes(5), Dead = Yes(6), Broke = Yes(7), Hungry = Yes(8), Trust = version > 3 ? I(9, 0, 100) : World.Fair, Away = version > 3 ? I(10, 0, 200000) : 0, Done = version > 3 ? I(11, 0) : Yes(6) ? 0 : Laws.Start(f[1]), Law = version > 3 ? I(12, 0, Laws.All.Length) : 0, LawDue = version > 3 ? I(13, 0, 200000) : 0, Prey = version > 3 ? Great(14) : null, Told = version > 4 ? I(15, -99, w.Season) : -99, Yield = version > 4 ? I(16, -90, 100) : 0, Wary = version > 5 ? I(17, 0, 200000) : 0 }); break;
                    case "town" when version == 1:      // 第一階段的存檔：只有三種建設，沒有排隊
                        w.Towns.Add(town = new Town { Place = I(1, w.Towns.Count, w.Towns.Count), Realm = Lord(2), Farm = I(3, 0, 3), Camp = I(4, 0, 3), Wall = I(5, 0, 3), Building = I(6, 0, 3), Due = I(7, 0, 200000), Stores = I(8, 0, 6), Taken = I(9, -99, 200000), Hired = I(10, 0, 4) });
                        town.People = (World.Capital(town) ? 4000 : 1920) + 300 * town.Farm;
                        if (town.Building != 0) town.Paid = World.CostOf(town.Building, town.Level[town.Building]).Gold;
                        break;
                    case "hero":
                        Must(f.Length == (version > 5 ? 29 : version > 3 ? 26 : 24) && f[1] != "" && w.Who(f[1]) == null && Atlas.Start350.ContainsKey(f[2]));
                        w.Heroes.Add(new Hero
                        {
                            Name = f[1], Home = f[2], Realm = Great(3) ?? "", Skill = new[] { I(4, 0, 100), I(5, 0, 100), I(6, 0, 100), I(7, 0, 100) }, Trait = (Trait)I(8, 0, (int)Trait.Heart), Born = I(9, -400, 200000),
                            Merit = I(10, 0, 1000000), Level = I(11, 0, Hero.Top), Spare = I(12, 0, Hero.Top), Loyal = I(13, 0, 100), Due = I(14, -1, 200000), ToHost = I(15, -1), ToTown = I(16, -1, 39),
                            Holder = Great(17), Since = I(18, 0, 200000), Turned = I(19, -99, 200000), Gift = I(20, -99, 200000), Asked = I(21, -99, 200000), Visit = Great(22), From = I(23, -1, map.Lands.Length - 1), Envoy = version > 3 ? Great(24) : null, Pledge = version > 3 && Yes(25),
                            Plot = version > 5 ? I(26, 0, Plots.Discord) : 0, Aim = version > 5 && f[27] != "-" ? f[27] : null, Purse = version > 5 ? I(28, 0, 100000) : 0,
                        });
                        break;
                    case "town":
                        w.Towns.Add(town = new Town { Place = I(1, w.Towns.Count, w.Towns.Count), Realm = Lord(2), People = I(3, 0, 1000000), Mood = I(4, 0, 100), Building = I(5, 0, World.Kinds - 1), Began = I(6, -1, 200000), Due = I(7, 0, 200000), Paid = I(8, 0, 100000), Stores = I(9, 0, 8), Taken = I(10, -99, 200000), Hired = I(11, 0, 4), Keeper = version > 2 ? Man(12) : null, Rumor = version > 5 ? I(13, -99, 200000) : -99 });
                        break;
                    case "works":
                        Must(f.Length == World.Kinds);
                        foreach (Work k in Works.All) town.Level[k.Kind] = I(k.Kind, 0, k.Most);
                        break;
                    case "queue":
                        for (int i = 1; i < f.Length; i++) town.Queue.Add(I(i, 1, World.Kinds - 1));
                        Must(town.Queue.Count <= World.MostQueue);
                        break;
                    case "watch": town.Watch.Add(Soldiers()); break;
                    case "coming": town.Coming.Add(Soldiers()); break;
                    case "host":
                        w.Hosts.Add(host = new Host { Id = I(1, 0), Realm = Lord(2), Hero = version > 2 ? Man(3) : null, Supply = version > 2 ? I(15, 0, 100) : 100, Cell = Ground(4), Guard = I(5, 0, World.GuardMost(Hero.Best)), Siege = I(6, -1, 39), Leave = I(7, -1, 200000), Points = double.Parse(f[8], NumberStyles.Float, CultureInfo.InvariantCulture), Withdrew = Yes(9), Aim = I(10, -1, 39), Hold = I(11, 0, 200000), Was = I(12, -1, map.Lands.Length - 1), Before = I(13, -1, map.Lands.Length - 1), Sway = I(14, 0, 9) });
                        Must(host.Points > -1e-6 && host.Points <= 200);
                        host.Points = Math.Max(0, host.Points);
                        if (version < 3 && f[3] != "-") led[host] = f[3];
                        break;
                    case "meet": host.Meet = I(1, 0); break;
                    case "route":
                        for (int i = 1; i < f.Length; i++)
                        {
                            int c = Ground(i), last = i == 1 ? host.Cell : host.Route[i - 2];
                            Must(Math.Abs(c % map.W - last % map.W) <= 1 && Math.Abs(c / map.W - last / map.W) <= 1);
                            host.Route.Add(c);
                        }
                        break;
                    case "troop": host.Troops.Add(Soldiers()); break;
                    case "pact":
                        Must(f[1] != f[2] && w.Between(Lord(1), Lord(2)) == null);
                        var pact = new Pact { A = f[1], B = f[2], War = I(3, -1, 200000), TruceUntil = I(4, 0, 200000), Since = I(5, 0, 200000) };
                        w.Pacts.Add(pact);
                        if (version < 4) break;
                        for (int i = 0; i < 2; i++) pact.Mind[i] = I(6 + i, -100, 100);
                        for (int i = 0; i < pact.Signed.Length; i++) pact.Signed[i] = Yes(8 + i);
                        pact.Made = I(11, -99, 200000); pact.Vassal = Great(12);
                        for (int i = 0; i < 2; i++) pact.Gifts[i] = I(13 + i, 0, World.Warmest);
                        break;
                    case "call": w.Calls.Add(new Call { Who = Great(1), Foe = Great(2), For = Great(3), Until = I(4, 0, 200000) }); break;
                    case "clash": w.Pending.Add(new Clash { Kind = (ClashKind)I(1, 0, 3), Host = I(2), Foe = I(3), Town = I(4, -1, 39), Cell = Ground(5) }); break;
                    case "news": w.News.Add((I(1, 0), line.Substring(6 + f[1].Length))); break;
                    case "epic": w.Epic.Add((I(1, 0, w.Season), line.Substring(6 + f[1].Length))); break;
                    case "told": Must(w.Epoch.Stories.Any(t => t.Id == f[1])); w.Told.Add(f[1], I(2, 0, w.Season)); break;
                    case "early": Must(w.Epoch.Who(f[1])?.From > 0 && !w.Early.Contains(f[1])); w.Early.Add(f[1]); break;
                    case "year":
                        Must(f.Length == States.Order.Length + 3);
                        w.Years.Add(new Year { Season = I(1, w.Years.Count == 0 ? 0 : w.Years[w.Years.Count - 1].Season + 1, w.Season), Towns = Enumerable.Range(2, f.Length - 2).Select(i => I(i, 0)).ToArray() });
                        Must(w.Years[w.Years.Count - 1].Towns.Sum() == Atlas.Places.Count(p => p.Town));
                        break;
                    default: throw new FormatException();
                }
            }
            if (version == 1)
            {
                w.Realms.Add(new Realm { Id = Lords.Rebels, Minor = true, Dead = true });
                foreach (Town t in w.Towns) t.Mood = (int)M.Clamp(w.Goal(t), 35, 60);      // 舊檔沒有民心，不要一讀進來就叛變
            }
            if (version < 3) w.Enlist(led);
            if (version < 5) w.Reopen();
            // 每一塊都要在，而且互相對得起來
            Must(w.Luck != null && w.Realms.Count == Atlas.Start350.Count + 1 && w.Realms.Select(r => r.Id).Distinct().Count() == w.Realms.Count && w.Towns.Count == Atlas.Places.Count(p => p.Town));
            foreach (Town t in w.Towns)
            {
                foreach (Work k in Works.All) Must(World.Planned(t, k.Kind) <= k.Most);
                Must(w.Filled(t) <= World.Slots(t) && (World.SiteOf(t) != Yield.None || World.Planned(t, World.Site) == 0));
            }
            foreach (Realm r in w.Realms) Must(World.Fits(r) && r.Prey != r.Id && r.Dead != w.Towns.Any(t => t.Realm == r.Id) && r.Minor == Lords.IsMinor(r.Id));
            Must(w.Player == "" || !w.Of(w.Player).Minor && !w.Of(w.Player).Dead);
            Must(w.Hosts.Select(h => h.Id).Distinct().Count() == w.Hosts.Count && w.Hosts.All(h => h.Troops.Count <= Army.MaxUnits && !w.Of(h.Realm).Dead && (h.Siege < 0 || w.Towns[h.Siege].Realm != h.Realm)));
            List<int> ids = w.Hosts.SelectMany(h => h.Troops).Concat(w.Towns.SelectMany(t => t.Watch.Concat(t.Coming))).Select(t => t.Id).Concat(w.Hosts.Select(h => h.Id)).ToList();
            Must(ids.Distinct().Count() == ids.Count && ids.All(i => i < w.NextId));
            Must(w.Hosts.All(h => h.Guard <= World.GuardMost(h)));
            foreach (Hero h in w.Heroes) Must(w.Fits(h));
            foreach (Pact p in w.Pacts) Must(w.Fits(p));
            Must(w.Union == null || w.Union.Target != null && w.Union.Members.All(m => m != null) && w.Fits(w.Union));
            Must(w.Feared == null || !w.Of(w.Feared).Dead);
            Must(w.Years.Count > 0 && w.Years.Count <= World.MostYears && w.Epic.Count <= World.MostEpics && w.Star == null == (w.StarMerit == 0));
            Must(w.Affair == null || w.Player != "" && (Tales.Mishaps.Any(t => t.Id == w.Affair) || w.Epoch.Stories.Any(t => t.Id == w.Affair && t.Realm == w.Player)));
            foreach (Call c in w.Calls) Must(c.Who != null && c.Foe != null && c.For != null && c.Who != c.Foe && c.Foe != c.For && c.For != c.Who);
            return w;
        }

        private static void Must(bool ok) { if (!ok) throw new FormatException(); }
    }
}
