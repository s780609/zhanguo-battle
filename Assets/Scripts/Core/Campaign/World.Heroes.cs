using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>武將：誰在哪、派差事、功勞、忠誠、來投、戰死與被俘。</summary>
    public sealed partial class World
    {
        /// <summary>所有活著而且已經出現的人，包括還沒有人用的和被關著的。</summary>
        public List<Hero> Heroes = new List<Hero>();

        public Hero Who(string name) => Heroes.Find(h => h.Name == name);
        /// <summary>這一國能用的人。被別國關著的不算。</summary>
        public IEnumerable<Hero> HeroesOf(string realm) => Heroes.Where(h => h.Realm == realm && h.Holder == null);
        public Host HostOf(Hero h) => Hosts.Find(x => x.Hero == h);
        public Town TownOf(Hero h) => Towns.Find(t => t.Keeper == h);
        public int AgeOf(Hero h) => (Season - h.Born) / 4;
        /// <summary>玩家的人。全部交給電腦時 Player 是空字串，和沒有人用的人一樣，不能只比名字。</summary>
        private bool Ours(Hero h) => Player != "" && h.Realm == Player;

        private static Hero Make(Roster.Entry e, int season) => new Hero { Name = e.Name, Home = e.Home, Skill = (int[])e.Skill.Clone(), Trait = e.Trait, Born = season - e.Age * 4 };

        /// <summary>開局：名冊裡一開始就在的人各就各位。</summary>
        private void Enroll()
        {
            foreach (Roster.Entry e in Epoch.People)
            {
                if (e.From > 0) continue;
                Hero h = Make(e, 0);
                Heroes.Add(h);
                if (e.Post == Roster.Wild) continue;
                h.Realm = e.At;
                if (e.Post == Roster.Army) HostsOf(e.At).First().Hero = h;
                else if (e.Post == Roster.Border) HostsOf(e.At).Last().Hero = h;
                else if (e.Post != null) Towns[Atlas.Of(e.Post).Id].Keeper = h;
            }
            Welcome();
        }

        /// <summary>第一、二階段的存檔只記主將的名字：還在帶兵的照舊，不在的就是戰死了；其他人照名冊補上，等著派差事。</summary>
        internal void Enlist(Dictionary<Host, string> led)
        {
            foreach (Roster.Entry e in Roster.All)
            {
                if (e.From > Season) continue;
                Host host = Hosts.Find(h => led.TryGetValue(h, out string n) && n == e.Name);
                if (host == null && e.Post == Roster.Army) continue;
                Hero h = Make(e, e.From);
                Heroes.Add(h);
                h.Since = Season;
                if (host != null) { h.Realm = host.Realm; host.Hero = h; }
                else if (e.From == 0 && e.Post != Roster.Wild && !Of(e.At).Dead)
                {
                    h.Realm = e.At;
                    if (Atlas.Places.Any(p => p.Name == e.Post) && Towns[Atlas.Of(e.Post).Id] is Town t && t.Realm == e.At) t.Keeper = h;
                }
            }
            if (Hosts.Count(h => h.Hero != null) != led.Count) throw new FormatException();
        }

        /// <summary>這個人的狀況說得通：最多一份差事，差事是自己國的，被關著和沒人用的都沒有差事，也不在路上。存檔讀進來時檢查。</summary>
        internal bool Fits(Hero h)
        {
            Host[] hosts = Hosts.Where(x => x.Hero == h).ToArray(); Town[] towns = Towns.Where(t => t.Keeper == h).ToArray();
            bool post = h.ToHost >= 0 || h.ToTown >= 0;
            int jobs = hosts.Length + towns.Length + (h.ToHost >= 0 ? 1 : 0) + (h.ToTown >= 0 ? 1 : 0) + (h.Envoy != null ? 1 : 0);
            if (jobs > 1 || post && h.Due < 0 || h.Due >= 0 && !post && h.Envoy == null || h.Pledge && h.Holder == null) return false;
            bool busy = jobs > 0;
            if (h.From >= 0 && (hosts.Length + towns.Length > 0 || h.Envoy != null && h.Due < 0 || h.Realm == "" || h.Holder != null)) return false;
            if (h.Realm == "") return !busy && Sane(h) && h.Holder == null && (h.Visit == null || !Of(h.Visit).Dead);
            if (h.Pledge && (AtWar(h.Realm, h.Holder) || Of(h.Realm).Dead)) return false;
            if (!Sane(h)) return false;
            bool slips = h.Plot != 0 && h.Due >= 0;      // 打仗時只有潛入用計的人，而且還在路上
            if (h.Envoy != null && (h.Envoy == h.Realm || Of(h.Envoy).Dead || AtWar(h.Realm, h.Envoy) && !slips || Heroes.Any(x => x != h && x.Envoy == h.Envoy && x.Realm == h.Realm))) return false;
            if (h.Visit != null || h.Holder != null && (busy || h.Holder == h.Realm || Of(h.Holder).Dead) || h.Holder == null && Of(h.Realm).Dead) return false;
            return hosts.All(x => x.Realm == h.Realm) && towns.All(t => t.Realm == h.Realm) && (h.ToHost < 0 || Find(h.ToHost)?.Realm == h.Realm) && (h.ToTown < 0 || Towns[h.ToTown].Realm == h.Realm);
        }

        /// <summary>親衛滿編幾人：看主將的勇，裨將 32 人。</summary>
        public static int GuardMost(int valor) => 29 + valor / 10;
        public static int GuardMost(Host h) => GuardMost(h.Hero?.Skill[Hero.Valor] ?? Hero.Plain);

        /// <summary>一季能走幾點：主將的智和疾行讓人走得遠，冬天走得慢。</summary>
        public double StepsOf(Host h, int season) =>
            (Marching.Season + Hero.Stride(h.Hero?.Skill[Hero.Wit] ?? Hero.Plain) + (h.Hero?.Trait == Trait.Swift ? 15 : 0) + (Of(h.Realm).Has(Laws.Riders) ? 5 : 0)) * (season % 4 == Winter ? .75 : 1);

        /// <summary>補給剩這麼多時，有多少人上得了場：三成以上沒有影響，見底時少 8%。</summary>
        private static double FitOf(Host h) => h.Supply >= Thin ? 1 : .92 + .08 * h.Supply / Thin;

        /* ---- 忠誠與出走 ---- */

        /// <summary>忠誠會走向多少，一項一項怎麼來的。</summary>
        public List<(string Why, int Points)> Bonds(Hero h)
        {
            var list = new List<(string, int)>();
            void Add(string why, int points) { if (points != 0) list.Add((why, points)); }
            bool busy = h.Due >= 0 || h.Envoy != null || HostOf(h) != null || TownOf(h) != null;
            Add("本來的", 60);
            Add("本國人", h.Home == h.Realm ? 15 : 0);
            Add("有差事", busy ? 10 : 0);
            Add("閒著", !busy && Season - h.Since >= 4 ? -15 : 0);
            Add("官階", 3 * h.Level);
            Add("賞賜", Math.Max(0, 20 - 2 * (Season - h.Gift)));
            Add("欠餉", Of(h.Realm).Broke ? -25 : 0);
            Add("剛歸順", -Math.Max(0, 25 - 2 * (Season - h.Turned)));
            foreach (Law l in Laws.All) if (l.Loyal != 0 && Of(h.Realm).Has(l.Id)) Add(l.Name, l.Loyal);
            Add("國勢衰弱", TownsOf(h.Realm).Skip(2).Any() ? 0 : -15);
            return list;
        }

        public int Faith(Hero h) => (int)M.Clamp(Bonds(h).Sum(b => b.Points), 0, 100);

        /// <summary>忠誠低於這個數，春天就可能出走。</summary>
        public const int Leaves = 30;

        /// <summary>賞賜：當場多 10 點忠誠，之後的目標也高一陣子。</summary>
        public const int Prize = 100;
        public string Reward(Hero h)
        {
            if (h.Realm == "" || h.Holder != null) return "他不在國裡";
            if (h.Gift == Season) return "這一季已經賞過了";
            if (Of(h.Realm).Gold < Prize) return "金不夠";
            Of(h.Realm).Gold -= Prize;
            h.Gift = Season; h.Loyal = Math.Min(100, h.Loyal + 10);
            return null;
        }

        /// <summary>每季往目標走最多 4 點。被關著的人心不變。</summary>
        private void Waver()
        {
            foreach (Hero h in Heroes) if (h.Realm != "" && h.Holder == null) h.Loyal += (int)M.Clamp(Faith(h) - h.Loyal, -4, 4);
        }

        /// <summary>春天，不滿的人有四成會走：外國人回本國，本國人去別的大國。</summary>
        private void Desert()
        {
            foreach (Hero h in Heroes)
            {
                if (h.Realm == "" || h.Holder != null || h.Loyal >= Leaves || Luck.Next() >= .4) continue;
                string[] open = Realms.Where(r => !r.Dead && !r.Minor && r.Id != h.Realm).Select(r => r.Id).ToArray();
                string to = open.Length == 0 ? "" : open.Contains(h.Home) ? h.Home : open[(int)(Luck.Next() * open.Length)];
                Tell($"{h.Name}離開{Lords.Name(h.Realm)}" + (to == "" ? "，不知去向" : $"，投奔{Lords.Name(to)}"));
                Strip(h);
                Join(h, to, 60);
            }
        }

        /// <summary>替這一國做事，先待命。</summary>
        private void Join(Hero h, string realm, int loyal) { Idle(h); h.Realm = realm; h.Loyal = loyal; h.Visit = null; h.Turned = h.Gift = -99; }

        /* ---- 來投 ---- */

        /// <summary>今年在這一國等著被用的人。</summary>
        public IEnumerable<Hero> Guests(string realm) => Heroes.Where(h => h.Visit == realm);

        /// <summary>用一個人要花多少金：越能幹越貴。</summary>
        public static int Fee(Hero h) => 40 + 2 * h.Skill.Sum(n => Math.Max(0, n - 40));

        /// <summary>用一個來求見的人。</summary>
        public string Recruit(string realm, Hero h)
        {
            if (h.Visit != realm) return "他不在這裡";
            if (Of(realm).Gold < Fee(h)) return "金不夠";
            Of(realm).Gold -= Fee(h);
            Join(h, realm, h.Home == realm ? 75 : 60);
            return null;
        }

        /// <summary>名冊裡這一季該出現的人。</summary>
        private void Arrive() { foreach (Roster.Entry e in Epoch.People) if (e.From == Season && Who(e.Name) == null && !Early.Contains(e.Name)) { Hero h = Make(e, Season); h.Since = Season; Heroes.Add(h); } }

        /// <summary>
        /// 每年春天各大國有一兩個人來求見，隔年換人。先是名冊寫明這一年到這一國的，再來是本國人，再來是在別處等了一年還沒有人用的；
        /// 都不夠就有新的人出現。
        /// </summary>
        private void Welcome()
        {
            var last = Heroes.Where(h => h.Visit != null).ToDictionary(h => h, h => h.Visit);
            foreach (Hero h in last.Keys) h.Visit = null;
            string[] open = Realms.Where(r => !r.Dead && !r.Minor).Select(r => r.Id).ToArray();
            int[] want = open.Select((r, i) => 1 + (Season / 4 + i) % 2).ToArray();
            bool Fresh(Hero h) => Epoch.Who(h.Name) is Roster.Entry e && e.From == Season && Season > 0;
            void Take(int i, Func<Hero, bool> fits, int most)
            {
                foreach (Hero h in Heroes.Where(h => h.Realm == "" && h.Visit == null && !(last.TryGetValue(h, out string was) && was == open[i]) && fits(h)).OrderBy(h => h.Since).Take(most).ToList()) { h.Visit = open[i]; want[i]--; }
            }
            for (int i = 0; i < open.Length; i++) Take(i, h => Fresh(h) && Epoch.Who(h.Name).At == open[i], 99);
            for (int i = 0; i < open.Length; i++) Take(i, h => !Fresh(h) && h.Home == open[i], want[i]);
            for (int i = 0; i < open.Length; i++) Take(i, h => Season - h.Since >= 4, want[i]);
            for (int i = 0; i < open.Length; i++) for (; want[i] > 0; want[i]--) Invent(open[i]).Visit = open[i];
            foreach (Hero h in Heroes) if (h.Visit != null) h.Since = Season;
        }

        /// <summary>名冊裡沒有的人：名字照順序配，能力和特性用骰的。</summary>
        internal Hero Invent(string home)
        {
            string name;
            do name = Roster.Name(home, Made++); while (name == null || Who(name) != null);
            double kind = Luck.Next();
            (double _, int best, int next, Trait[] traits) = Roster.Kinds.First(k => kind < k.Upto);
            int Roll(int from, int to) => from + (int)(Luck.Next() * (to - from + 1));
            var h = new Hero { Name = name, Home = home, Since = Season, Born = Season - 4 * Roll(22, 40) };
            for (int i = 0; i < 4; i++) h.Skill[i] = i == best ? Roll(50, 75) : i == next ? Roll(40, 50) : Roll(25, 45);
            if (Luck.Next() < .5) h.Trait = traits[(int)(Luck.Next() * traits.Length)];
            Heroes.Add(h);
            return h;
        }

        /* ---- 派差事 ---- */

        /// <summary>待命的人在哪座城：都城，丟了就是剩下的第一座。</summary>
        internal Town Seat(string realm) => TownsOf(realm).OrderByDescending(t => Capital(t) && Native(t)).First();
        /// <summary>人在哪一格。這一季才上路的，還在原來的地方。</summary>
        public int CellOf(Hero h) => HostOf(h)?.Cell ?? (TownOf(h) is Town t ? CellOf(t.Place) : h.From >= 0 ? h.From : CellOf(Seat(h.Envoy != null && h.Due < 0 ? h.Envoy : h.Realm).Place));
        /// <summary>卸下了別處的差事，正在回都城的路上，下一季到。</summary>
        public bool Homeward(Hero h) => h.Realm != "" && h.Holder == null && h.Due < 0 && h.From >= 0 && h.From != CellOf(Seat(h.Realm).Place);
        /// <summary>這一格是被圍住的城。</summary>
        private bool Sealed(int cell) => Towns.Any(t => CellOf(t.Place) == cell && Besieged(t));
        /// <summary>他在被圍的城裡，出不來。已經上路的不算。</summary>
        private bool Stuck(Hero h) => h.From < 0 && Sealed(CellOf(h));

        /// <summary>
        /// 派差事：去帶一支軍隊（host）或守一座城（town），另一個給 -1；兩個都 -1 是召回。
        /// 人就在那裡就馬上換手，不然下一季到。召回和被換下來的，也是下一季才回到都城待命。
        /// </summary>
        public string Appoint(Hero h, int host, int town)
        {
            if (h.Holder != null) return h.Pledge ? $"他在{Lords.Name(h.Holder)}當質子" : $"他被{Lords.Name(h.Holder)}關著";
            Host a = host < 0 ? null : Find(host); Town t = town < 0 ? null : Towns[town];
            if (h.Realm == "" || a != null && a.Realm != h.Realm || t != null && t.Realm != h.Realm) return "不是自己國裡的人和差事";
            if (a != null ? a.Hero == h : t != null ? t.Keeper == h : HostOf(h) == null && TownOf(h) == null && h.Due < 0 && h.Envoy == null) return a != null || t != null ? "他已經在那裡了" : Homeward(h) ? "他已經在回都城的路上了" : "他本來就在待命";
            int from = CellOf(h), home = CellOf(Seat(h.Realm).Place), to = a?.Cell ?? (t == null ? home : CellOf(t.Place));
            if (from != to && Stuck(h)) return "城被圍著，他出不來";
            if (from != to && Sealed(to)) return "城被圍著，他進不去";
            if (from == to && to != home && (a != null ? a.Hero : t?.Keeper) is Hero old && Sealed(to)) return $"城被圍著，換下來的{old.Name}出不去";
            Strip(h);
            Leave(h, from == home ? -1 : from);
            if (a == null && t == null) return null;
            if (from == to) { Seated(h, a, t); return null; }
            foreach (Hero x in Heroes) if (x != h && (a != null ? x.ToHost == host : x.ToTown == town)) Leave(x, x.From);      // 先派去同一個地方的不用去了
            h.Due = Season + 1; h.ToHost = host; h.ToTown = town;
            return null;
        }

        /// <summary>換主將，親衛最多留到新主將帶得動的人數。</summary>
        private void Give(Host a, Hero h) { a.Hero = h; a.Guard = Math.Min(a.Guard, GuardMost(a)); }

        /// <summary>到任：接下軍隊或城，原來的人回都城。</summary>
        private void Seated(Hero h, Host a, Town t)
        {
            Hero old = a != null ? a.Hero : t.Keeper;
            if (old != null) Leave(old, a?.Cell ?? CellOf(t.Place));
            Idle(h);
            if (a != null) Give(a, h); else t.Keeper = h;
        }

        /// <summary>當場換他去帶這支軍隊，原來的主將回都城。</summary>
        internal void Relay(Hero h, Host a) { Strip(h); Seated(h, a, null); }

        /// <summary>這一季該回到都城、該到任的人都到了，用計的見分曉；要去的地方正被圍著就回來。</summary>
        private void Report()
        {
            foreach (Hero h in Heroes) if (h.Due < 0) h.From = -1;
            foreach (Hero h in Heroes)
            {
                if (h.Plot != 0 && h.Due <= Season) { Carry(h); continue; }
                if (h.Due < 0 || h.Due > Season) continue;
                if (h.Envoy != null) { h.Due = h.From = -1; if (Ours(h)) Tell($"{h.Name}到了{Lords.Name(h.Envoy)}"); continue; }
                Host a = h.ToHost < 0 ? null : Find(h.ToHost); Town t = h.ToTown < 0 ? null : Towns[h.ToTown];
                if (!Sealed(a?.Cell ?? CellOf(t.Place))) { Seated(h, a, t); continue; }
                Idle(h);
                if (Ours(h)) Tell($"城被圍著，{h.Name}進不去，回都城待命");
            }
        }

        /// <summary>一人一季的俸祿；全國一季付多少。被關著的不領。</summary>
        public const int Wage = 14;
        public static int WageOf(Realm r) => (Wage + (r.Has(Laws.Audit) ? 6 : 0)) / (r.Has(Laws.Merit) ? 2 : 1);
        public int Salary(string realm) => WageOf(Of(realm)) * HeroesOf(realm).Count();

        /// <summary>不再用這個人，讓他走。沒有人用他以後，可能去別國求見。</summary>
        public string Release(Hero h)
        {
            if (h.Realm == "" || h.Holder != null) return "他不在國裡";
            if (Stuck(h)) return "城被圍著，他出不來";
            Strip(h);
            Idle(h);
            h.Realm = "";
            return null;
        }

        /* ---- 功勞 ---- */

        private static readonly int[] Needs = { 100, 300, 600, 1000, 1500 };
        /// <summary>從 level 級再升一級，功勞要累計到多少。</summary>
        public static int Need(int level) => Needs[level];

        internal void Credit(Hero h, int merit)
        {
            if (h == null) return;
            h.Merit += merit;
            Shine(h);
            while (h.Level < Hero.Top && h.Merit >= Need(h.Level))
            {
                h.Level++; h.Spare++;
                if (Ours(h)) Tell($"{h.Name}積功升到 {h.Level} 級");
            }
        }

        /// <summary>打仗的功勞，有軍功爵的國家多記一半。</summary>
        private void Laurel(Hero h, int merit) { if (h != null) Credit(h, Of(h.Realm).Has(Laws.Ranks) ? merit * 3 / 2 : merit); }

        /// <summary>升了級的人挑一項能力加 5。</summary>
        public string Train(Hero h, int skill)
        {
            if (h.Spare <= 0) return "功勞還不夠";
            if (h.Skill[skill] >= Hero.Best) return "已經到頂了";
            h.Skill[skill] = Math.Min(Hero.Best, h.Skill[skill] + 5);
            h.Spare--;
            return null;
        }

        /* ---- 被俘 ---- */

        /// <summary>有 odds 的機會被 by 抓走。小國和叛民不關人。</summary>
        internal void Seize(Hero h, string by, double odds)
        {
            if (h == null || Of(by).Minor || Luck.Next() >= odds) return;
            Tell($"{Lords.Name(h.Realm)}的{h.Name}被{Lords.Name(by)}俘虜");
            Strip(h);
            Idle(h);
            h.Holder = by;
        }

        /// <summary>勸他歸順成功的機會：越忠誠越難，關得越久、故國亡了越容易。</summary>
        public double Sway(Hero h) => M.Clamp((70 - h.Loyal * .7 + Math.Min(30, (Season - h.Since) * 5) + (Of(h.Realm).Dead ? 30 : 0)) / 100, .03, .9);

        /// <summary>勸關著的人歸順，一人一季一次。</summary>
        public string Persuade(Hero h)
        {
            if (h.Holder == null || h.Pledge) return h.Pledge ? "他是來當質子的，不是俘虜" : "他沒有被關著";
            if (h.Asked == Season) return "這一季已經勸過了";
            h.Asked = Season;
            if (Luck.Next() >= Sway(h)) return $"{h.Name}不肯歸順";
            Tell($"{Lords.Name(h.Realm)}的{h.Name}歸順{Lords.Name(h.Holder)}");
            h.Realm = h.Holder; h.Holder = null; h.Loyal = 45; h.Turned = Season;
            Idle(h);
            return null;
        }

        /// <summary>贖回來要多少金：越能幹越貴。</summary>
        public static int Price(Hero h) => Price(h.Skill);
        internal static int Price(int[] skill) => 100 + 4 * skill.Sum(n => Math.Max(0, n - 40));

        /// <summary>故國付錢把人贖回去。電腦國家要留 200 金才肯付。</summary>
        public string Ransom(Hero h)
        {
            if (h.Holder == null || h.Pledge) return h.Pledge ? "他是來當質子的，不是俘虜" : "他沒有被關著";
            Realm home = Of(h.Realm), by = Of(h.Holder);
            int price = Price(h);
            if (home.Dead) return "他的國家亡了，沒有人付贖金";
            if (Season - h.Since < 2) return $"再等 {2 - Season + h.Since} 季才談得了贖金";
            if (home.Gold < price + (home.Id == Player ? 0 : 200)) return home.Id == Player ? "金不夠" : $"{Lords.Name(home.Id)}的金不夠";
            home.Gold -= price; by.Gold += price;
            Tell($"{Lords.Name(home.Id)}付 {price} 金，向{Lords.Name(by.Id)}贖回{h.Name}");
            Free(h);
            return null;
        }

        /// <summary>處死關著的人。替這一國做事的同鄉會寒心。</summary>
        public string Execute(Hero h)
        {
            if (h.Holder == null || h.Pledge) return h.Pledge ? "他是來當質子的，不是俘虜" : "他沒有被關著";
            Tell($"{Lords.Name(h.Holder)}處死了{Lords.Name(h.Realm)}的{h.Name}");
            foreach (Hero x in HeroesOf(h.Holder)) if (x.Home == h.Home) x.Loyal = Math.Max(0, x.Loyal - 15);
            Bury(h);
            return null;
        }

        /// <summary>每年春天，滿 60 歲的人有幾個會過世。</summary>
        private void Wither()
        {
            foreach (Hero h in Heroes.ToArray())
            {
                int age = AgeOf(h);
                if (age < 60 || Luck.Next() >= (age - 58) * .015) continue;
                if (Ours(h) || HostOf(h) != null) Tell($"{Lords.Name(h.Realm)}的{h.Name}過世，享年 {age}");
                Bury(h);
            }
        }

        /* ---- 人的去處 ---- */

        /// <summary>手上沒有差事，在都城待命。</summary>
        private void Idle(Hero h) { Abort(h); h.Due = h.ToHost = h.ToTown = h.From = -1; h.Envoy = null; h.Since = Season; }
        /// <summary>手上沒有差事，從 from 這一格動身回都城，下一季到。</summary>
        private void Leave(Hero h, int from) { Idle(h); h.From = from; }

        /// <summary>放出來：故國還在就回去，不在了就沒有人用他。</summary>
        private void Free(Hero h) { h.Holder = null; h.Pledge = false; Idle(h); if (Of(h.Realm).Dead) h.Realm = ""; }

        /// <summary>這支軍隊沒有了：主將回都城，正要來上任的也不用來了。</summary>
        private void Drop(Host h)
        {
            Lift(h);
            Hosts.Remove(h);
            if (h.Hero != null) Leave(h.Hero, h.Cell);
            h.Hero = null;
            foreach (Hero x in Heroes) if (x.ToHost == h.Id) Leave(x, x.From);
        }

        /// <summary>城換了主人：原來的郡守和正要來上任的都回都城。</summary>
        private void Vacate(Town t)
        {
            if (t.Keeper != null) Leave(t.Keeper, CellOf(t.Place));
            t.Keeper = null;
            foreach (Hero x in Heroes) if (x.ToTown == t.Place) Leave(x, x.From);
        }

        /// <summary>亡國：替它做事的人各奔東西，被它關著的人放回去，去求見的人也不等了。</summary>
        private void Fall(string realm)
        {
            if (realm == Player) Affair = null;
            foreach (Hero h in Heroes)
            {
                if (h.Visit == realm) h.Visit = null;
                if (h.Envoy == realm) Idle(h);
                if (h.Holder == realm || h.Pledge && h.Realm == realm) Free(h);
                if (h.Realm == realm && h.Holder == null) { Idle(h); h.Realm = ""; }
            }
        }

        /// <summary>這個人從世上消失：戰死、處死、老死。</summary>
        internal void Bury(Hero h) { Strip(h); Abort(h); Heroes.Remove(h); }

        /// <summary>交出手上的軍隊和城。</summary>
        private void Strip(Hero h)
        {
            foreach (Host x in Hosts) if (x.Hero == h) Give(x, null);
            foreach (Town t in Towns) if (t.Keeper == h) t.Keeper = null;
        }
    }
}
