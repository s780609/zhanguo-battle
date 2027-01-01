using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>
    /// 一件找上門的事：什麼時候、哪一國、要什麼條件、經過、出處、怎麼選。
    /// 史書上有的，Realm 寫遇到的那一國，一局最多一次；天災人事的 Realm 是 null，七國都可能，會再來。
    /// </summary>
    public sealed class Tale
    {
        public string Id, Title, Realm, Source;
        /// <summary>前幾年到前幾年（含）會發生；0 是整局都可能。</summary>
        public int From, Until;
        /// <summary>這件事是哪一個開局的。</summary>
        public int Base = 350;
        /// <summary>只在哪幾季發生，0 春到 3 冬；null 是都可以。</summary>
        public int[] Seasons;
        /// <summary>還要什麼條件，null 是沒有。</summary>
        public Func<World, string, bool> When;
        /// <summary>條件隨時會消失：一成立就很快發生，不慢慢分散到剩下的年份。</summary>
        public bool Fleeting;
        /// <summary>找上門以後，什麼情況還要回答。null 是和 When 一樣：條件一沒了就不用答。</summary>
        internal Func<World, string, bool> Still;
        /// <summary>經過，二到四句。只在條件還在的時候說。</summary>
        public Func<World, string, string> Story;
        public Option[] Options;

        /// <summary>第幾季會不會發生，只看年份和季節。</summary>
        internal bool Dated(int season) => (From == 0 || season >= (Base - From) * 4 && season <= Last) && (Seasons == null || Seasons.Contains(season % 4));
        /// <summary>最晚第幾季。</summary>
        internal int Last => (Base - Until) * 4 + 3;
    }

    /// <summary>一種做法。Text 是怎麼做，News 是消息和大事年表上寫的那一行，Past 是史書上就這樣做，Deeds 是結果，空的就是沒有影響。</summary>
    public sealed class Option
    {
        public string Text, News;
        public bool Past;
        public Deed[] Deeds = new Deed[0];
        /// <summary>有一部分這次做不到（人死了、要看玩家答不答應）的時候，改寫哪一行；回傳 null 就照 News。</summary>
        internal Func<World, string, string> Instead;
        /// <summary>這次要寫的那一行。做之前問，做了以後局面就變了。</summary>
        public string Words(World w, string realm) => Instead?.Invoke(w, realm) ?? News;
    }

    /// <summary>
    /// 一筆結果。給玩家看的字、實際怎麼變、電腦覺得值多少金，都由同一筆說，三邊才不會不一樣。
    /// </summary>
    public sealed class Deed
    {
        private readonly Func<World, string, string> say, bar;
        private readonly Func<World, string, double> worth;
        private readonly Action<World, string> act;

        /// <summary>say 回傳 null 是這一筆現在沒有作用：人不在了，或沒有合適的城。</summary>
        internal Deed(Func<World, string, string> say, Action<World, string> act, Func<World, string, double> worth, Func<World, string, string> bar = null) { this.say = say; this.act = act; this.worth = worth; this.bar = bar; }

        /// <summary>給玩家看的一句話；null 是現在沒有作用。</summary>
        public string Say(World w, string realm) => say(w, realm);
        /// <summary>為什麼現在做不到（付不起），null 是可以。</summary>
        public string Bar(World w, string realm) => bar?.Invoke(w, realm);
        /// <summary>電腦覺得值多少金。</summary>
        internal double Worth(World w, string realm) => say(w, realm) == null ? 0 : worth(w, realm);
        internal void Do(World w, string realm) { if (say(w, realm) != null) act(w, realm); }

        private static string Signed(int n) => (n < 0 ? "−" : "+") + Math.Abs(n);
        private static string Names(IEnumerable<string> realms) => string.Join("、", realms.Select(Lords.Name));
        private static int Within(int n) => (int)M.Clamp(n, 0, 100);

        /* ---- 錢糧 ---- */

        /// <summary>k 賦的金（World.Levy），負的是花掉。</summary>
        public static Deed Gold(double k) => Gold((w, r) => k);
        internal static Deed Gold(Func<World, string, double> k) => new Deed(
            (w, r) => $"金 {Signed(w.Levy(r, k(w, r)))}", (w, r) => w.Of(r).Gold += w.Levy(r, k(w, r)),
            (w, r) => { int n = w.Levy(r, k(w, r)); return n > 0 ? n : n - Math.Max(0, -n - w.Of(r).Gold / 2); },
            (w, r) => w.Of(r).Gold < -w.Levy(r, k(w, r)) ? "金不夠" : null);

        /// <summary>k 收的糧（World.Harvest），負的是花掉。</summary>
        public static Deed Grain(double k) => new Deed(
            (w, r) => $"糧 {Signed(w.Harvest(r, k))}", (w, r) => w.Of(r).Grain += w.Harvest(r, k), (w, r) => Regent.Eats(w, r, w.Harvest(r, k)), (w, r) => w.Of(r).Grain < -w.Harvest(r, k) ? "糧不夠" : null);

        /// <summary>今年的秋收多或少百分之幾。</summary>
        public static Deed Reap(int percent) => new Deed((w, r) => $"這一季的秋收 {Signed(percent)}%", (w, r) => w.Of(r).Yield += percent, (w, r) => Regent.Reaps(w, r, percent));

        /* ---- 城 ---- */

        /// <summary>全國每座城的民心。</summary>
        public static Deed Mood(int n) => new Deed((w, r) => $"民心 {Signed(n)}", (w, r) => { foreach (Town t in w.TownsOf(r)) t.Mood = Within(t.Mood + n); }, (w, r) => w.TownsOf(r).Sum(t => Regent.Heart(w, t, n)));
        /// <summary>一座城的民心。at 找不到城就沒有作用。</summary>
        public static Deed MoodAt(Func<World, string, Town> at, int n) => new Deed((w, r) => at(w, r) is Town t ? $"{t.Name}的民心 {Signed(n)}" : null, (w, r) => { Town t = at(w, r); t.Mood = Within(t.Mood + n); }, (w, r) => Regent.Heart(w, at(w, r), n));

        /// <summary>全國每座城的人口多或少百分之 percent。</summary>
        public static Deed Folk(int percent) => Move("", (w, r) => w.TownsOf(r), t => t.People * percent / 100);
        /// <summary>一座城多或少幾戶。</summary>
        public static Deed FolkAt(Func<World, string, Town> at, int homes) => Move(null, (w, r) => One(at(w, r)), t => homes);
        /// <summary>一座城多或少百分之幾。</summary>
        internal static Deed ShareAt(Func<World, string, Town> at, int percent) => Move(null, (w, r) => One(at(w, r)), t => t.People * percent / 100);
        private static Town[] One(Town t) => t == null ? new Town[0] : new[] { t };

        /// <summary>這些城的人口各多或少幾戶。寫的是實際會動幾戶：少到剩 World.Stay 為止，多到住滿為止；一戶都不動就沒有作用。whole 是 null 就寫城名。</summary>
        private static Deed Move(string whole, Func<World, string, IEnumerable<Town>> at, Func<Town, int> homes)
        {
            int By(World w, Town t) => homes(t) is int n && n < 0 ? Math.Min(0, Math.Max(n, World.Stay - t.People)) : Math.Max(0, Math.Min(n, w.MostPeople(t) - t.People));
            int All(World w, string r) => at(w, r).Sum(t => By(w, t));
            return new Deed((w, r) => All(w, r) is int n && n != 0 ? $"{whole ?? at(w, r).First().Name + "的"}人口 {Signed(n)} 戶" : null, (w, r) => { foreach (Town t in at(w, r)) t.People += By(w, t); }, (w, r) => All(w, r) * Regent.Hand);
        }

        /// <summary>n 座邊城的城牆各多一級。</summary>
        public static Deed Walls(int n) => new Deed(
            (w, r) => w.Frontier(r, n) is List<Town> l && l.Count > 0 ? $"{string.Join("、", l.Select(t => t.Name))}的城牆 +1 級" : null,
            (w, r) => { foreach (Town t in w.Frontier(r, n)) { t.Wall++; t.Stores = w.MostStores(t); } }, (w, r) => w.Frontier(r, n).Sum(t => World.CostOf(World.Wall, t.Wall).Gold * .7));

        /* ---- 人 ---- */

        /// <summary>一個人的忠誠。不在我們這裡，或被別國關著，就沒有作用。</summary>
        public static Deed Faith(string who, int n) => Faith((w, r) => w.Aide(r, who), n);
        internal static Deed Faith(Func<World, string, Hero> who, int n) => new Deed((w, r) => who(w, r) is Hero h ? $"{h.Name}的忠誠 {Signed(n)}" : null, (w, r) => { Hero h = who(w, r); h.Loyal = Within(h.Loyal + n); }, (w, r) => World.Price(who(w, r)) * n / 100.0);
        /// <summary>除了這幾個以外，每個人的忠誠。</summary>
        public static Deed Others(int n, params string[] but) => Many(but.Length == 0 ? "所有人" : "其他人", n, (w, h) => !but.Contains(h.Name));
        /// <summary>本國出身的人的忠誠。</summary>
        public static Deed Natives(int n) => Many("本國人", n, (w, h) => h.Home == h.Realm);
        private static Deed Many(string who, int n, Func<World, Hero, bool> fits)
        {
            Hero[] All(World w, string r) => w.HeroesOf(r).Where(h => fits(w, h)).ToArray();
            return new Deed((w, r) => All(w, r).Length > 0 ? $"{who}的忠誠 {Signed(n)}" : null, (w, r) => { foreach (Hero h in All(w, r)) h.Loyal = Within(h.Loyal + n); }, (w, r) => All(w, r).Sum(World.Price) * n / 200.0);
        }

        /// <summary>這個人死了。how 是怎麼死的，接在名字後面。</summary>
        public static Deed Slain(string who, string how) => new Deed((w, r) => w.Aide(r, who) == null ? null : who + how, (w, r) => w.Bury(w.Aide(r, who)), (w, r) => -World.Price(w.Aide(r, who)));
        /// <summary>這個人走了，別國可以用他。</summary>
        public static Deed Gone(string who) => new Deed((w, r) => w.Aide(r, who) == null ? null : $"{who}離開", (w, r) => w.LetGo(w.Aide(r, who)), (w, r) => -World.Price(w.Aide(r, who)) * .9);
        /// <summary>這個人來替我們做事，忠誠 loyal。名冊上還沒到的，提早來；已經在我們這裡的，忠誠至少到這個數；別國在用、已經死了，就沒有作用。</summary>
        public static Deed Come(string who, int loyal) => new Deed(
            (w, r) => w.Aide(r, who) is Hero h ? h.Loyal < loyal ? $"{who}的忠誠升到 {loyal}" : null : w.Unserved(who) ? $"{who}替我們做事" : null,
            (w, r) => w.Hail(who, r, loyal), (w, r) => w.Aide(r, who) is Hero h ? World.Price(h) * (loyal - h.Loyal) / 100.0 : World.Price(w.Epoch.Who(who).Skill) * .8);
        /// <summary>n 位能人來求見，隔年春天才走。</summary>
        public static Deed Lure(int n) => new Deed((w, r) => $"{"零一兩三四五"[n]}位能人來求見", (w, r) => { for (int i = 0; i < n; i++) w.Lure(r); }, (w, r) => 120 * n);

        /* ---- 天下 ---- */

        /// <summary>這幾國對我們的態度。</summary>
        public static Deed Mind(int n, params string[] realms)
        {
            string[] All(World w, string r) => realms.Where(o => o != r && !w.Of(o).Dead).ToArray();
            return new Deed((w, r) => All(w, r) is var l && l.Length > 0 ? $"{Names(l)}的態度 {Signed(n)}" : null, (w, r) => { foreach (string o in All(w, r)) w.Nudge(o, r, n); }, (w, r) => All(w, r).Length * n * 3);
        }
        /// <summary>和這幾國彼此的態度。</summary>
        public static Deed Both(int n, params string[] realms)
        {
            string[] All(World w, string r) => realms.Where(o => o != r && !w.Of(o).Dead).ToArray();
            return new Deed((w, r) => All(w, r) is var l && l.Length > 0 ? $"和{Names(l)}的交情 {Signed(n)}" : null, (w, r) => { foreach (string o in All(w, r)) { w.Nudge(o, r, n); w.Nudge(r, o, n); } }, (w, r) => All(w, r).Length * n * 4);
        }
        /// <summary>別國之間：a 怎麼看 b。</summary>
        internal static Deed Between(string a, string b, int n) => new Deed((w, r) => w.Of(a).Dead || w.Of(b).Dead ? null : $"{Lords.Name(a)}對{Lords.Name(b)}的態度 {Signed(n)}", (w, r) => w.Nudge(a, b, n), (w, r) => -n);
        /// <summary>我們的信用。</summary>
        public static Deed Trust(int n) => new Deed((w, r) => $"信用 {Signed(n)}", (w, r) => w.Of(r).Trust = Within(w.Of(r).Trust + n), (w, r) => n * 12);
        /// <summary>和那一國停戰，照平常的談判，要他也肯：玩家就去問他，電腦看它的秤。沒在打的話四季內互不宣戰，這個不能替玩家答應。</summary>
        public static Deed Truce(string other)
        {
            string No(World w, string r) => World.Truce(r, other) is var d && w.Bars(d) is string no ? no : other != w.Player && Regent.Balance(w, d, other) < 0 ? "他們不肯" : null;
            string name = Lords.Name(other);
            return new Deed(
                (w, r) => other == r || w.Of(other).Dead ? null
                    : !w.AtWar(r, other) ? other == w.Player ? null : $"和{name}四季內互不宣戰"
                    : No(w, r) is string no ? $"和{name}停不了戰：{no}" : other == w.Player ? $"向{name}提議停戰" : $"和{name}停戰",
                (w, r) => w.Calm(r, other),
                (w, r) => !w.AtWar(r, other) ? 30 : No(w, r) != null ? 0 : (Regent.WantsPeace(w, r, other) ? 400 : -200) * (other == w.Player ? .5 : 1));      // 玩家不一定答應，算一半
        }
        /// <summary>全國軍隊的人數多或少百分之幾。</summary>
        public static Deed Troops(int percent) => new Deed(
            (w, r) => w.HostsOf(r).Any(h => h.Troops.Count > 0) ? $"軍隊 {Signed(percent)}%" : null,
            (w, r) => { foreach (Host h in w.HostsOf(r)) World.Cull(h, -percent); }, (w, r) => w.HostsOf(r).Sum(h => World.Worth(h.Troops)) * percent / 100 * .8);
    }
}
