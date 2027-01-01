using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>地圖上的一隊兵。Id 全局不重複，打完仗靠它認回來。</summary>
    public sealed class Troop
    {
        public int Id, N;
        public string Type;
        public int Full => Army.UnitSize(Type);
    }

    /// <summary>一支軍隊。Hero 是 null 就由無名的裨將帶。</summary>
    public sealed class Host
    {
        /// <summary>Siege：正在圍哪座城，-1 是沒有。Leave：站在別國地界，到哪一季還沒走就送回去，-1 是沒有這回事。</summary>
        public int Id, Cell, Guard = World.GuardFull, Siege = -1, Leave = -1;
        /// <summary>電腦打算攻哪座城，-1 是還沒想好。留著才不會每季改變主意。</summary>
        public int Aim = -1;
        /// <summary>電腦剛退回來，守到這一季才再出門。</summary>
        public int Hold;
        /// <summary>電腦上一季、上上季站在哪，和連續來回走了幾趟。</summary>
        public int Was = -1, Before = -1, Sway;
        public string Realm;
        /// <summary>主將。</summary>
        public Hero Hero;
        /// <summary>主將的名字，裨將是 null。</summary>
        public string General => Hero?.Name;
        /// <summary>補給，0 到 100。</summary>
        public int Supply = 100;
        public double Points = Marching.Season;
        /// <summary>這一季已經在開戰前退過一次。</summary>
        public bool Withdrew;
        public List<Troop> Troops = new List<Troop>();
        /// <summary>還沒走完的路。</summary>
        public List<int> Route = new List<int>();
    }

    public sealed class Town
    {
        /// <summary>每種建設幾級，用 World.Farm 這些編號查。</summary>
        public readonly int[] Level = new int[World.Kinds];
        /// <summary>Building：正在蓋哪一種，0 是沒有；Began、Due 是哪一季開工、哪一季蓋好，Paid 是付了多少金。</summary>
        public int Place, Building, Began = -1, Due, Paid;
        /// <summary>Stores：圍城還撐得住幾季。Taken：哪一季被攻下。Rumor：哪一季被人傳過流言。Hired：這一季招了幾隊，就是 Coming 的最後幾隊。</summary>
        public int Stores, Taken = -99, Rumor = -99, Hired;
        /// <summary>人口（戶）和民心（0 到 100）。</summary>
        public int People, Mood = 60;
        public string Realm;
        /// <summary>郡守，沒有就是 null。</summary>
        public Hero Keeper;
        /// <summary>排在後面要蓋的，開工時才付錢。</summary>
        public List<int> Queue = new List<int>();
        /// <summary>Watch 是不花錢的守軍；Coming 是招好了、還沒有軍隊帶的兵。</summary>
        public List<Troop> Watch = new List<Troop>(), Coming = new List<Troop>();
        public string Name => Atlas.Places[Place].Name;
        public int Farm { get => Level[World.Farm]; set => Level[World.Farm] = value; }
        public int Camp { get => Level[World.Camp]; set => Level[World.Camp] = value; }
        public int Wall { get => Level[World.Wall]; set => Level[World.Wall] = value; }
    }

    public sealed class Realm
    {
        public string Id;
        public int Gold, Grain;
        /// <summary>稅率：0 輕、1 中、2 重。</summary>
        public int Tax = 1;
        /// <summary>信用，0 到 100。背約就掉，慢慢才回得來。</summary>
        public int Trust = World.Fair;
        /// <summary>退出過合縱：到這一季才能再加入。</summary>
        public int Away;
        /// <summary>抓到過別國的說客：到這一季以前都查得緊。</summary>
        public int Wary;
        /// <summary>上一次遇到史事或天災是哪一季。</summary>
        public int Told = -99;
        /// <summary>這一年的秋收多或少百分之幾：蝗災、豐年。收成以後歸零。</summary>
        public int Yield;
        /// <summary>電腦打算動手的那一國：先解除了約，等期限過了就打。沒有是 null。</summary>
        public string Prey;
        /// <summary>推行過的法令，一條一個位元，用 Has 查。Law 是正在推行的（0 是沒有），LawDue 是哪一季生效。</summary>
        public int Done, Law, LawDue;
        public bool Has(int law) => (Done >> law & 1) == 1;
        /// <summary>Broke：上一季付不出維護費。Hungry：上一季糧吃完了，也買不起。</summary>
        public bool Minor, Dead, Broke, Hungry;
    }

    /// <summary>兩國的關係。War 是哪一季起可以開打，-1 是和平；TruceUntil 之前不能再宣戰。</summary>
    public sealed class Pact
    {
        public string A, B;
        public int War = -1, TruceUntil;
        /// <summary>上一次有進展（宣戰或有城易手）是哪一季。</summary>
        public int Since;
        /// <summary>態度，−100 到 100：[0] 是 A 怎麼看 B，[1] 是 B 怎麼看 A。</summary>
        public readonly int[] Mind = new int[2];
        /// <summary>簽了哪些約，用 Treaty 查。Made 是上一次簽約的那一季。</summary>
        public readonly bool[] Signed = new bool[3];
        public int Made = -99;
        /// <summary>兩國裡向對方稱臣的是哪一國，沒有是 null。</summary>
        public string Vassal;
        /// <summary>這一季因為收禮，態度已經多了多少，順序和 Mind 一樣。</summary>
        public readonly int[] Gifts = new int[2];
    }

    /// <summary>各國的名字。</summary>
    public static class Lords
    {
        /// <summary>造反自立的城都算這一國。平時一座城也沒有，算亡國；排在各國的最後。</summary>
        public const string Rebels = "rebel";
        private static readonly Dictionary<string, string> Minor = new Dictionary<string, string>
        {
            ["zhou"] = "周", ["song"] = "宋", ["wey"] = "衛", ["lu"] = "魯", ["zhongshan"] = "中山", ["yue"] = "越", ["yiqu"] = "義渠", ["shu"] = "蜀", ["ba"] = "巴", [Rebels] = "叛民",
        };
        public static string Name(string id) => Minor.TryGetValue(id, out string n) ? n : States.All[id].Name;
        public static bool IsMinor(string id) => Minor.ContainsKey(id);
        /// <summary>小國在戰場上借用哪一國的外觀。foe 是對手，不能和對手穿一樣。</summary>
        public static string Look(string id, string foe)
        {
            if (!IsMinor(id)) return id;
            string near = id == "yue" || id == "ba" ? "chu" : id == "zhongshan" || id == "yiqu" ? "zhao" : id == "shu" ? "qin" : id == "wey" ? "wei" : id == "zhou" ? "han" : "qi";
            return near != foe ? near : foe == "han" ? "qi" : "han";
        }
        public static string Elite(string id) => IsMinor(id) ? null : States.All[id].Elite;
    }

    /// <summary>
    /// 大地圖的全部狀態與查詢。玩家和電腦都透過同樣的命令改它（World.Orders.cs），一季的結算在 World.Season.cs。
    /// 欄位都公開，存檔直接讀寫。
    /// </summary>
    public sealed partial class World
    {
        public const int GuardFull = 32, GuardLeast = 8;
        /// <summary>城牆 0 到 3 級各撐得住幾季。</summary>
        public static readonly int[] Food = { 2, 3, 4, 6 };
        /// <summary>強攻時城牆讓守方的戰力變成幾倍。</summary>
        public static readonly double[] Rampart = { 1.3, 1.5, 1.8, 2.2 };
        /// <summary>
        /// 強攻時百姓幫著守，讓守方的戰力變成幾倍。牆本身在戰場上值多少是固定的（量到一級 1.26、二級 1.38、三級 1.48 倍），百姓補到和 Rampart 一樣，親自打才不會比自動結算容易。
        /// 照 tools/campaign storm 量的結果調。
        /// </summary>
        public static readonly double[] Folk = { 1.3, 1.19, 1.3, 1.49 };

        /// <summary>Turn：輪到第幾國，0 是玩家，1 起照 Realms 的順序。Streak：玩家連續幾季握有霸業。</summary>
        public int Season, NextId = 1, Turn, Streak;
        /// <summary>輪到的電腦國家做到哪：0 是還沒理國政，之後是下一支要動的軍隊的 Id 下限。</summary>
        public int Stage;
        /// <summary>玩家的國；空字串是全部交給電腦。</summary>
        public string Player = "";
        /// <summary>稱霸之後選擇繼續打。</summary>
        public bool Onward;
        public Skill Skill = Skill.Normal;
        public Dice Luck;
        /// <summary>第一個攻下洛陽的大國，和那是哪一季。還沒有就是 null。</summary>
        public string Son;
        public int SonAt;
        /// <summary>下一個虛構的人用第幾個名字。開局隨機起頭，每一局的人才不一樣。</summary>
        public int Made;
        public List<Realm> Realms = new List<Realm>();
        public List<Host> Hosts = new List<Host>();
        /// <summary>位置和 Atlas.Places 裡的城相同，用 Place.Id 就能查。</summary>
        public List<Town> Towns = new List<Town>();
        public List<Pact> Pacts = new List<Pact>();
        /// <summary>等著打的仗，依序處理完才能繼續。</summary>
        public List<Clash> Pending = new List<Clash>();
        /// <summary>還沒回應的求援。</summary>
        public List<Call> Calls = new List<Call>();
        /// <summary>最近發生的大事。</summary>
        public List<(int Season, string Text)> News = new List<(int, string)>();

        private static Terrain T => Terrain.Shared;

        public string Date => DateOf(Season);
        public string DateOf(int season) => $"前 {Began - season / 4} 年 {"春夏秋冬"[season % 4]}";
        /// <summary>現在是前幾年。</summary>
        public int Year => Began - Season / 4;

        /// <summary>前幾年開局的，要是 Epoch.All 裡有的。</summary>
        public int Began = 350;
        /// <summary>這一局是哪一個開局：有哪些人、哪些史事、哪些舊怨。</summary>
        public Epoch Epoch => Epoch.Of(Began);

        public static World Open(string player, ulong seed, int began = 350)
        {
            Epoch epoch = Epoch.Of(began);
            var w = new World { Began = began, Player = player, Luck = new Dice(seed), Made = (int)(new Dice(seed ^ 0x5A5A).Next() * 690) };
            foreach (Place p in Atlas.Places) if (p.Town) w.Towns.Add(new Town { Place = p.Id, Stores = Food[0], People = p.Kind == PlaceKind.Capital ? 4000 : 1920 });
            foreach (KeyValuePair<string, string[]> s in epoch.Towns)
            {
                bool minor = Lords.IsMinor(s.Key);
                if (s.Value.Length == 0) { w.Realms.Add(new Realm { Id = s.Key, Minor = minor, Dead = true }); continue; }
                w.Realms.Add(new Realm { Id = s.Key, Minor = minor, Gold = minor ? 300 : 1000, Grain = minor ? 0 : 300, Done = epoch.Reforms.TryGetValue(s.Key, out int laws) ? laws : 0 });
                for (int i = 0; i < s.Value.Length; i++)
                {
                    Town t = w.Towns[Atlas.Of(s.Value[i]).Id];
                    t.Realm = s.Key;
                    if (i == 0 && !minor) t.Camp = 2;
                    if (epoch.Ramparts.TryGetValue(s.Value[i], out int wall)) { t.Wall = wall; t.Stores = Food[wall]; }
                    if (epoch.Homes.TryGetValue(s.Value[i], out int homes)) t.People = homes;
                    if (epoch.Fresh.TryGetValue(s.Value[i], out int ago)) t.Taken = -ago;
                    for (int k = i == 0 ? 4 : 2; k > 0; k--) t.Watch.Add(w.Fresh(k % 2 == 0 ? "ji" : "nu"));
                }
                var h = new Host { Id = w.NextId++, Realm = s.Key, Cell = CellOf(Atlas.Of(s.Value[0]).Id) };
                IEnumerable<string> types = minor ? new[] { "ji", "ji", "dao", "dun", "nu", "nu" } : Army.AutoPicks(s.Key, 1000).SelectMany(e => Enumerable.Repeat(e.Key, e.Value));
                foreach (string type in types) h.Troops.Add(w.Fresh(type));
                w.Hosts.Add(h);
            }
            w.Realms.Add(new Realm { Id = Lords.Rebels, Minor = true, Dead = true });
            foreach ((string realm, string town, string types) in epoch.Outposts)
            {
                var h = new Host { Id = w.NextId++, Realm = realm, Cell = CellOf(Atlas.Of(town).Id) };
                foreach (string type in types.Split(' ')) h.Troops.Add(w.Fresh(type));
                w.Hosts.Add(h);
            }
            w.Enroll();
            foreach (Host h in w.Hosts) h.Points = w.StepsOf(h, 0);
            if (epoch.Feuds.Length > 0)      // 不是今天才認識的：一開局就是那個態度，不用慢慢走過去
                foreach (string x in States.Order) foreach (string y in States.Order)
                    if (string.CompareOrdinal(x, y) < 0) { Pact p = w.Tie(x, y); p.Mind[0] = w.Leaning(p.A, p.B); p.Mind[1] = w.Leaning(p.B, p.A); }
            w.Chronicle();
            return w;
        }

        private Troop Fresh(string type) => new Troop { Id = NextId++, Type = type, N = Army.UnitSize(type) };

        /* ---- 查詢 ---- */

        public Realm Of(string realm) => Realms.Find(r => r.Id == realm);
        public Host Find(int host) => Hosts.Find(h => h.Id == host);
        public static int CellOf(int place) => T.At(Atlas.Places[place].X, Atlas.Places[place].Z);
        public IEnumerable<Town> TownsOf(string realm) => Towns.Where(t => t.Realm == realm);
        public IEnumerable<Host> HostsOf(string realm) => Hosts.Where(h => h.Realm == realm);
        /// <summary>軍隊站在自己的哪座城裡，不在城裡是 null。</summary>
        public Town TownAt(Host h) => Towns.Find(t => t.Realm == h.Realm && CellOf(t.Place) == h.Cell);
        public IEnumerable<Host> Inside(Town t) => Hosts.Where(h => h.Realm == t.Realm && h.Cell == CellOf(t.Place));
        /// <summary>城裡有兵守著。只剩主將和親衛的空軍隊不算。</summary>
        public bool Held(Town t) => Inside(t).Any(h => h.Troops.Count > 0);
        public bool Besieged(Town t) => Hosts.Any(h => h.Siege == t.Place);
        /// <summary>這一格歸哪一國，荒野是 null。</summary>
        public string Lord(int cell) => T.Region[cell] < 0 ? null : Towns[T.Region[cell]].Realm;
        /// <summary>最多幾支軍隊：兩支，過了第一座城每三座多一支；選練過材官的再多一支。</summary>
        public int MostHosts(string realm) => 2 + Math.Max(0, TownsOf(realm).Count() - 1) / 3 + (Of(realm).Has(Laws.Picked) ? 1 : 0);

        public Pact Between(string a, string b) => Pacts.Find(p => p.A == a && p.B == b || p.A == b && p.B == a);
        public bool AtWar(string a, string b) => Between(a, b)?.War >= 0;
        /// <summary>已經可以動手了。宣戰的那一季還不行。</summary>
        public bool Hostile(string a, string b) { Pact p = Between(a, b); return p != null && p.War >= 0 && Season >= p.War; }

        /// <summary>一批兵值多少金，照現有人數算。</summary>
        public static double Worth(IEnumerable<Troop> troops, int guard = 0) => troops.Sum(t => Army.CostOf(t.Type) * t.N / (double)t.Full) + guard * 5.5;

        /// <summary>都城四隊守軍，其他城兩隊。</summary>
        private int WatchSize(Town t) => Capital(t) || Of(t.Realm).Minor && t.Watch.Count > 2 ? 4 : 2;

        internal void Tell(string text) { News.Add((Season, text)); if (News.Count > 60) News.RemoveAt(0); }

        /* ---- 控制範圍 ---- */

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, HashSet<int>> Zones = new System.Collections.Concurrent.ConcurrentDictionary<int, HashSet<int>>();
        /// <summary>控制範圍：25 公里內而且真的走得過去的格子。隔著大山大河不算。</summary>
        public static HashSet<int> ZoneOf(int cell) => Zones.GetOrAdd(cell, c =>
        {
            int r = (int)(Marching.Zone / Terrain.Cell);
            bool In(int n) => Apart(c, n) <= Marching.Zone && Math.Abs(n / T.W - c / T.W) <= r;
            return new HashSet<int>(Marching.Reach(T, c, 90, n => In(n) ? Entry.Free : Entry.Shut).Keys);
        });
        public static double Apart(int a, int b) => M.Hyp(a % T.W - b % T.W, a / T.W - b / T.W) * Terrain.Cell;
        /// <summary>近到打得到。</summary>
        public static bool Close(int target, int from) => ZoneOf(target).Contains(from);

        /// <summary>這支軍隊眼裡每一格進不進得去。先把敵人的控制範圍攤開，找路時才不用每格重算。</summary>
        public Func<int, Entry> RuleFor(Host h) => RuleFor(h, true);
        /// <summary>armies：敵軍擋不擋路。糧道只看地形、地界和敵城，敵軍是另外算有沒有截斷。</summary>
        private Func<int, Entry> RuleFor(Host h, bool armies)
        {
            var shut = new HashSet<int>(); var stop = new HashSet<int>();
            var centers = new List<int>();
            foreach (Town t in Towns)
            {
                if (Hostile(h.Realm, t.Realm)) { centers.Add(CellOf(t.Place)); shut.Add(CellOf(t.Place)); }
                else if (t.Realm == h.Realm && Besieged(t)) shut.Add(CellOf(t.Place));
            }
            if (armies) foreach (Host e in Hosts) if (Hostile(h.Realm, e.Realm)) { centers.Add(e.Cell); shut.Add(e.Cell); }
            foreach (int c in centers)
            {
                HashSet<int> zone = ZoneOf(c);
                if (!zone.Contains(h.Cell)) { stop.UnionWith(zone); continue; }
                foreach (int n in zone) if (Apart(c, n) <= Apart(c, h.Cell)) shut.Add(n);      // 已經碰上了，只能往外退
            }
            Func<int, bool> open = Open(h.Realm, Lord(h.Cell));      // 人已經在別國地界裡（停戰、換了主人），那一國放他走
            return cell => shut.Contains(cell) || !open(cell) ? Entry.Shut : stop.Contains(cell) ? Entry.Stop : Entry.Free;
        }
        /// <summary>哪些格子這一國進得去。先把每座城的地界看過一遍，找路時才不用每格重查；but 是另外放行的一國。</summary>
        internal Func<int, bool> Open(string realm, string but = null)
        {
            var open = new bool[Towns.Count];
            foreach (Town t in Towns) open[t.Place] = t.Realm == but || Passable(realm, t.Realm);
            return cell => T.Region[cell] < 0 || open[T.Region[cell]];
        }
        /// <summary>地界進不進得去。小國擋不住大國借道；大國之間要開戰了，或有約可以借道，才進得去。</summary>
        public bool Passable(string realm, string lord) => lord == null || lord == realm || Of(lord).Minor && !Of(realm).Minor || Hostile(realm, lord) || Bound(realm, lord, Treaty.Pass);
        public Entry Rule(Host h, int cell) => RuleFor(h)(cell);

        /// <summary>這一季還走得到的地方。</summary>
        public Dictionary<int, double> Reach(int host)
        {
            Host h = Find(host);
            return Stuck(h) != null ? new Dictionary<int, double> { [h.Cell] = 0 } : Marching.Reach(T, h.Cell, h.Points, RuleFor(h));
        }
    }
}
