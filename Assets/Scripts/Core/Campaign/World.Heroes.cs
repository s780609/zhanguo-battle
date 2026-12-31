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

        /// <summary>開局：名冊裡前 350 年就在的人各就各位。</summary>
        private void Enroll()
        {
            foreach (Roster.Entry e in Roster.All)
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

        /// <summary>這個人的狀況說得通：最多一份差事，差事是自己國的，被關著和沒人用的都沒有差事。存檔讀進來時檢查。</summary>
        internal bool Fits(Hero h)
        {
            Host[] hosts = Hosts.Where(x => x.Hero == h).ToArray(); Town[] towns = Towns.Where(t => t.Keeper == h).ToArray();
            bool trip = h.Due >= 0;
            if (hosts.Length + towns.Length + (trip ? 1 : 0) > 1 || trip != (h.ToHost >= 0 || h.ToTown >= 0) || h.ToHost >= 0 && h.ToTown >= 0) return false;
            bool busy = hosts.Length + towns.Length > 0 || trip;
            if (h.Realm == "") return !busy && h.Holder == null && (h.Visit == null || !Of(h.Visit).Dead);
            if (h.Visit != null || h.Holder != null && (busy || h.Holder == h.Realm || Of(h.Holder).Dead) || h.Holder == null && Of(h.Realm).Dead) return false;
            return hosts.All(x => x.Realm == h.Realm) && towns.All(t => t.Realm == h.Realm) && (h.ToHost < 0 || Find(h.ToHost)?.Realm == h.Realm) && (h.ToTown < 0 || Towns[h.ToTown].Realm == h.Realm);
        }

        /// <summary>親衛滿編幾人：看主將的勇，裨將 32 人。</summary>
        public static int GuardMost(int valor) => 28 + valor / 7;
        public static int GuardMost(Host h) => GuardMost(h.Hero?.Skill[Hero.Valor] ?? Hero.Plain);

        /// <summary>一季能走幾點：主將的智和疾行讓人走得遠，冬天走得慢。</summary>
        public double StepsOf(Host h, int season) =>
            (Marching.Season + ((h.Hero?.Skill[Hero.Wit] ?? Hero.Plain) - Hero.Plain) / 5.0 + (h.Hero?.Trait == Trait.Swift ? 15 : 0)) * (season % 4 == Winter ? .75 : 1);

        /// <summary>補給剩這麼多時，有多少人上得了場：三成以上沒有影響，見底時少 8%。</summary>
        private static double FitOf(Host h) => h.Supply >= 30 ? 1 : .92 + .08 * h.Supply / 30;

        /// <summary>名冊裡這一季該出現的人。</summary>
        private void Arrive() { foreach (Roster.Entry e in Roster.All) if (e.From == Season && Who(e.Name) == null) Heroes.Add(Make(e, Season)); }

        /* ---- 派差事 ---- */

        /// <summary>待命的人在哪座城：都城，丟了就是剩下的第一座。</summary>
        private Town Seat(string realm) => TownsOf(realm).OrderByDescending(t => Capital(t) && Native(t)).First();
        /// <summary>人在哪一格。正要去上任的算還在都城。</summary>
        public int CellOf(Hero h) => HostOf(h)?.Cell ?? CellOf((TownOf(h) ?? Seat(h.Realm)).Place);
        /// <summary>這一格是被圍住的城。</summary>
        private bool Sealed(int cell) => Towns.Any(t => CellOf(t.Place) == cell && Besieged(t));

        /// <summary>
        /// 派差事：去帶一支軍隊（host）或守一座城（town），另一個給 -1；兩個都 -1 是召回。
        /// 人就在那裡就馬上換手，不然下一季到。原來的主將、郡守回都城待命。
        /// </summary>
        public string Appoint(Hero h, int host, int town)
        {
            if (h.Holder != null) return $"他被{Lords.Name(h.Holder)}關著";
            Host a = host < 0 ? null : Find(host); Town t = town < 0 ? null : Towns[town];
            if (h.Realm == "" || a != null && a.Realm != h.Realm || t != null && t.Realm != h.Realm) return "不是自己國裡的人和差事";
            if (a != null ? a.Hero == h : t != null ? t.Keeper == h : HostOf(h) == null && TownOf(h) == null && h.Due < 0) return a == null && t == null ? "他本來就在待命" : "他已經在那裡了";
            int from = CellOf(h), to = a?.Cell ?? CellOf((t ?? Seat(h.Realm)).Place);
            if (from != to && Sealed(from)) return "城被圍著，他出不來";
            if (from != to && Sealed(to)) return "城被圍著，他進不去";
            Strip(h);
            Idle(h);
            if (a == null && t == null) return null;
            if (from == to) { Seated(h, a, t); return null; }
            foreach (Hero x in Heroes) if (a != null ? x.ToHost == host : x.ToTown == town) Idle(x);      // 先派去同一個地方的不用去了
            h.Due = Season + 1; h.ToHost = host; h.ToTown = town;
            return null;
        }

        /// <summary>換主將，親衛最多留到新主將帶得動的人數。</summary>
        private void Give(Host a, Hero h) { a.Hero = h; a.Guard = Math.Min(a.Guard, GuardMost(a)); }

        /// <summary>到任：接下軍隊或城，原來的人回去待命。</summary>
        private void Seated(Hero h, Host a, Town t)
        {
            Hero old = a != null ? a.Hero : t.Keeper;
            if (old != null) Idle(old);
            Idle(h);
            if (a != null) Give(a, h); else t.Keeper = h;
        }

        /// <summary>這一季該到任的人到了；要去的地方正被圍著就回來。</summary>
        private void Report()
        {
            foreach (Hero h in Heroes)
            {
                if (h.Due < 0 || h.Due > Season) continue;
                Host a = h.ToHost < 0 ? null : Find(h.ToHost); Town t = h.ToTown < 0 ? null : Towns[h.ToTown];
                if (!Sealed(a?.Cell ?? CellOf(t.Place))) { Seated(h, a, t); continue; }
                Idle(h);
                if (Ours(h)) Tell($"城被圍著，{h.Name}進不去，回都城待命");
            }
        }

        /// <summary>一人一季的俸祿；全國一季付多少。被關著的不領。</summary>
        public const int Wage = 8;
        public int Salary(string realm) => Wage * HeroesOf(realm).Count();

        /* ---- 功勞 ---- */

        private static readonly int[] Needs = { 100, 300, 600, 1000, 1500 };
        /// <summary>從 level 級再升一級，功勞要累計到多少。</summary>
        public static int Need(int level) => Needs[level];

        private void Credit(Hero h, int merit)
        {
            if (h == null) return;
            h.Merit += merit;
            while (h.Level < Hero.Top && h.Merit >= Need(h.Level))
            {
                h.Level++; h.Spare++;
                if (Ours(h)) Tell($"{h.Name}積功升到 {h.Level} 級");
            }
        }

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
        private void Seize(Hero h, string by, double odds)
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
            if (h.Holder == null) return "他沒有被關著";
            if (h.Asked == Season) return "這一季已經勸過了";
            h.Asked = Season;
            if (Luck.Next() >= Sway(h)) return $"{h.Name}不肯歸順";
            Tell($"{h.Name}歸順{Lords.Name(h.Holder)}");
            h.Realm = h.Holder; h.Holder = null; h.Loyal = 45; h.Turned = Season;
            Idle(h);
            return null;
        }

        /// <summary>贖回來要多少金：越能幹越貴。</summary>
        public static int Price(Hero h) => 100 + 4 * h.Skill.Sum(n => Math.Max(0, n - 40));

        /// <summary>故國付錢把人贖回去。電腦國家要留 200 金才肯付。</summary>
        public string Ransom(Hero h)
        {
            if (h.Holder == null) return "他沒有被關著";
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
            if (h.Holder == null) return "他沒有被關著";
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

        /// <summary>手上沒有差事，回都城待命。</summary>
        private void Idle(Hero h) { h.Due = h.ToHost = h.ToTown = -1; h.Since = Season; }

        /// <summary>放出來：故國還在就回去，不在了就沒有人用他。</summary>
        private void Free(Hero h) { h.Holder = null; Idle(h); if (Of(h.Realm).Dead) h.Realm = ""; }

        /// <summary>這支軍隊沒有了：主將回去待命，正要來上任的也不用來了。</summary>
        private void Drop(Host h)
        {
            Lift(h);
            Hosts.Remove(h);
            if (h.Hero != null) Idle(h.Hero);
            h.Hero = null;
            foreach (Hero x in Heroes) if (x.ToHost == h.Id) Idle(x);
        }

        /// <summary>城換了主人：原來的郡守和正要來上任的都回去待命。</summary>
        private void Vacate(Town t)
        {
            if (t.Keeper != null) Idle(t.Keeper);
            t.Keeper = null;
            foreach (Hero x in Heroes) if (x.ToTown == t.Place) Idle(x);
        }

        /// <summary>亡國：替它做事的人各奔東西，被它關著的人放回去，去求見的人也不等了。</summary>
        private void Fall(string realm)
        {
            foreach (Hero h in Heroes)
            {
                if (h.Visit == realm) h.Visit = null;
                if (h.Holder == realm) Free(h);
                if (h.Realm == realm && h.Holder == null) { Idle(h); h.Realm = ""; }
            }
        }

        /// <summary>這個人從世上消失：戰死、處死、老死。</summary>
        private void Bury(Hero h) { Strip(h); Heroes.Remove(h); }

        /// <summary>交出手上的軍隊和城。</summary>
        private void Strip(Hero h)
        {
            foreach (Host x in Hosts) if (x.Hero == h) Give(x, null);
            foreach (Town t in Towns) if (t.Keeper == h) t.Keeper = null;
        }
    }
}
