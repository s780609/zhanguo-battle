using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>說客的四種計。編號寫進存檔，不能換。</summary>
    public static class Plots
    {
        public const int Divide = 1, Court = 2, Rumor = 3, Discord = 4;

        /// <summary>Basis：本來有幾成機會。</summary>
        private static readonly (string Name, int Basis, string Note)[] All =
        {
            ("", 0, ""),
            ("離間", 50, "送金給他國君身邊的人，讓國君疑心他。燕國換掉樂毅、趙國換掉廉頗，都是中了這一計。《史記．田單列傳》《白起王翦列傳》"),
            ("招攬", 40, "不得志的人，用重金請他過來。「諸侯名士可下以財者，厚遺結之。」《史記．李斯列傳》"),
            ("流言", 60, "派人在街頭巷尾說話，讓一座城的百姓不安。"),
            ("挑撥", 45, "讓兩國互相猜疑。張儀就說動楚懷王和齊國絕交。《史記．張儀列傳》"),
        };
        public static string Name(int plot) => All[plot].Name;
        public static string Note(int plot) => All[plot].Note;
        internal static int Basis(int plot) => All[plot].Basis;

        /// <summary>成了，忠誠、民心或兩國的態度少多少。招攬的是人過來，不算這個。</summary>
        public static int Bite(int plot, int wit) => plot == Rumor ? 12 + wit / 12 : plot == Court ? 0 : 20 + wit / 5;
    }

    /// <summary>用計：派人到別國離間、招攬、傳流言、挑撥。用計的人就是使者，計掛在他身上，下一季和到任的人一起見分曉。</summary>
    public sealed partial class World
    {
        /// <summary>忠誠多少以下才招攬得動；抓到說客以後查得緊幾季；同一座城隔幾季才能再傳一次流言。</summary>
        public const int Restless = 50, Watchful = 4, Stale = 4;

        /// <summary>機會最低、最高幾成。</summary>
        private const int Slim = 5, Sure = 90;

        /* ---- 誰去、對誰 ---- */

        /// <summary>這個人為什麼不能去 at 用計；null 是可以。一國在一個地方只有一個人：已經有使者，就由他去辦。</summary>
        public string NoSpy(Hero h, string at)
        {
            if (h.Realm == "" || h.Holder != null) return "他不在國裡";
            if (at == h.Realm || Of(at).Dead) return "沒有可以用計的國家";
            if (Of(at).Minor) return "小國不用派說客";
            if (Kin(h.Realm, at)) return $"{Lords.Name(at)}是自己人";
            if (h.Envoy == at) return h.Plot == 0 ? null : "他已經在用計了，要換一件先取消";
            if (Heroes.Find(x => x.Envoy == at && x.Realm == h.Realm) is Hero there) return $"{there.Name}已經在那裡，由他去辦";
            if (HostOf(h) != null || TownOf(h) != null || h.Due >= 0 || h.Envoy != null) return "他身上有差事";
            if (Homeward(h)) return "他還沒回到都城";
            return Stuck(h) ? "城被圍著，他出不來" : null;
        }

        /// <summary>by 到 at 用這一種計，可以對誰：人名、城的編號，或國。</summary>
        public IEnumerable<string> Aims(string by, string at, int plot)
        {
            switch (plot)
            {
                case Plots.Divide: return HeroesOf(at).Select(h => h.Name);
                case Plots.Court: return HeroesOf(at).Where(h => h.Loyal <= Restless).Select(h => h.Name);
                case Plots.Rumor: return TownsOf(at).Select(t => t.Place.ToString(CultureInfo.InvariantCulture));
                case Plots.Discord: return Great.Where(r => r != by && r != at);
                default: return Enumerable.Empty<string>();
            }
        }

        /// <summary>流言的對象是哪一座城；認不得是 null。</summary>
        private Town Street(string aim) => int.TryParse(aim, NumberStyles.None, CultureInfo.InvariantCulture, out int place) && place < Towns.Count ? Towns[place] : null;
        /// <summary>這個對象怎麼稱呼。</summary>
        public string AimName(int plot, string aim) => plot == Plots.Rumor ? Street(aim)?.Name ?? "" : plot == Plots.Discord ? Lords.Name(aim) : aim;
        /// <summary>這一件事一句話怎麼說，例如「離間魏的龐涓」。</summary>
        public string Deed(string at, int plot, string aim) => plot == Plots.Rumor ? $"在{AimName(plot, aim)}傳流言" : plot == Plots.Discord ? $"挑撥{Lords.Name(at)}和{AimName(plot, aim)}" : $"{Plots.Name(plot)}{Lords.Name(at)}的{aim}";

        /// <summary>為什麼不能對他用這一計；null 是可以。moved：人已經上路了，這時候他回心轉意，只是比較難，不算白跑。</summary>
        internal string NoAim(string by, string at, int plot, string aim, bool moved)
        {
            switch (plot)
            {
                case Plots.Divide: case Plots.Court:
                    Hero who = aim == null ? null : Who(aim);
                    if (who == null || who.Realm != at || who.Holder != null) return $"{Lords.Name(at)}沒有這個人";
                    if (Stuck(who)) return $"{who.Name}在被圍的城裡，進不去";
                    return plot == Plots.Court && !moved && who.Loyal > Restless ? $"忠誠 {Restless} 以下的人才招攬得動" : null;
                case Plots.Rumor:
                    Town t = Street(aim);
                    if (t == null || t.Realm != at) return $"{Lords.Name(at)}沒有這座城";
                    return Besieged(t) ? $"{t.Name}被圍著，進不去" : Season - t.Rumor < Stale ? $"{t.Name}一年內已經傳過流言" : null;
                case Plots.Discord:
                    if (aim == by || aim == at || !Great.Contains(aim)) return "沒有可以挑撥的國家";
                    return AtWar(at, aim) ? "他們已經在打了" : null;
                default: return "沒有這種計";
            }
        }

        /* ---- 要多少金、幾成機會 ---- */

        /// <summary>這一計要帶多少金去。</summary>
        public int PriceOf(string at, int plot, string aim) => plot == Plots.Court ? 2 * Fee(Who(aim)) : plot == Plots.Rumor ? 100 + Street(aim).People / 40 : 200;

        /// <summary>at 的都城裡最有智的人，有人搗鬼他看得出來。被算計的那個人看不住自己。</summary>
        private Hero Eyes(string at, string aim)
        {
            int seat = CellOf(Seat(at).Place);
            return HeroesOf(at).Where(h => h.Name != aim && CellOf(h) == seat).OrderByDescending(h => h.Skill[Hero.Wit]).ThenBy(h => h.Name, StringComparer.Ordinal).FirstOrDefault();
        }

        /// <summary>h 去 at 用這一計，機會一項一項怎麼來的，單位是百分點。</summary>
        public List<(string Why, int Points)> Chances(Hero h, string at, int plot, string aim)
        {
            var list = new List<(string, int)>();
            void Add(string why, int points) { if (points != 0) list.Add((why, points)); }
            Add("本來的機會", Plots.Basis(plot));
            Add($"{h.Name}的智", (h.Skill[Hero.Wit] - 50) / 2);
            Add("善謀", h.Trait == Trait.Ruse ? 5 : 0);
            Add("在那裡待熟了", h.Envoy == at && h.Due < 0 ? 10 : 0);
            switch (plot)
            {
                case Plots.Divide: Add($"{aim}的忠誠", (50 - Who(aim).Loyal) / 2); break;
                case Plots.Court:
                    Hero who = Who(aim);
                    Add($"{aim}的忠誠", 30 - who.Loyal);
                    Add($"他是{Lords.Name(who.Home)}人", who.Home == h.Realm ? 15 : who.Home == at ? -15 : 0);
                    break;
                case Plots.Rumor:
                    Hero keeper = Street(aim).Keeper;
                    Add(keeper == null ? "沒有郡守" : $"郡守{keeper.Name}的智", keeper == null ? 10 : Math.Min(10, (50 - keeper.Skill[Hero.Wit]) / 2));
                    break;
                case Plots.Discord: Add("兩國的交情", -(Regard(at, aim) + Regard(aim, at)) / 8); break;
            }
            if (plot != Plots.Rumor && Eyes(at, aim) is Hero eyes) Add($"{eyes.Name}在{Seat(at).Name}看著", -Math.Max(0, eyes.Skill[Hero.Wit] - 50) / 3);
            Add("連坐", Of(at).Has(Laws.Bail) ? -15 : 0);
            Add("剛抓過說客", Season < Of(at).Wary ? -20 : 0);
            return list;
        }

        /// <summary>機會是百分之幾。</summary>
        public int Likely(Hero h, string at, int plot, string aim) => (int)M.Clamp(Chances(h, at, plot, aim).Sum(c => c.Points), Slim, Sure);

        /* ---- 下令、取消 ---- */

        /// <summary>為什麼不能派他去用這一計；null 是可以。</summary>
        public string NoPlot(Hero h, string at, int plot, string aim) => NoSpy(h, at) ?? NoAim(h.Realm, at, plot, aim, false) ?? (Of(h.Realm).Gold < PriceOf(at, plot, aim) ? "金不夠" : null);

        /// <summary>派他去用計，金馬上帶走，下一季見分曉。打仗時也潛得進去，辦完就回來；和平時辦完留在那裡當使者。</summary>
        public string Scheme(Hero h, string at, int plot, string aim)
        {
            string no = NoPlot(h, at, plot, aim);
            if (no != null) return no;
            int price = PriceOf(at, plot, aim);
            if (h.Envoy != at) Depart(h, at);
            Of(h.Realm).Gold -= price;
            h.Plot = plot; h.Aim = aim; h.Purse = price;
            return null;
        }

        /// <summary>計不做了，金拿回來。和平時他照樣去當使者，打仗時只好回來。</summary>
        public string CallOff(Hero h)
        {
            if (h.Plot == 0) return "他沒有在用計";
            if (AtWar(h.Realm, h.Envoy)) return Appoint(h, -1, -1);
            Abort(h);
            return null;
        }

        /* ---- 見分曉 ---- */

        /// <summary>誰、在哪一國、哪一種計、成了沒有（白跑一趟是 null），量平衡的工具在聽。</summary>
        internal Action<Hero, string, int, bool?> Tried { get; set; }

        /// <summary>失手：那一國的態度、我們的信用各少多少，說客有幾成被關起來。成了記多少功勞，挖走人家的人態度少多少。</summary>
        public const int Offence = 15, Disgrace = 5, Poached = 10;
        private const double Jailed = .5;
        private const int Cunning = 20;

        /// <summary>
        /// 用計的人到了。對象已經不在、或那一國成了自己人，就把金帶回來。辦完以後，和平時留在那裡當使者，打仗時下一季回到都城；
        /// 失手的不是被關起來，就是被趕回來。
        /// </summary>
        private void Carry(Hero h)
        {
            string by = h.Realm, at = h.Envoy, aim = h.Aim, deed = Deed(at, h.Plot, aim); int plot = h.Plot, cell = CellOf(Seat(at).Place);
            void Settle() { if (AtWar(by, at)) Leave(h, cell); else h.Due = h.From = -1; }
            string lost = Kin(by, at) ? $"{Lords.Name(at)}成了自己人" : NoAim(by, at, plot, aim, true);
            if (lost != null)
            {
                Tried?.Invoke(h, at, plot, null);
                Abort(h); Settle();
                if (Ours(h)) Tell($"{h.Name}要{deed}，白跑一趟：{lost}。金帶回來了");
                return;
            }
            int odds = Likely(h, at, plot, aim);      // 還沒到任的時候算，才不會把「待熟了」算進去
            h.Plot = h.Purse = 0; h.Aim = null;
            bool done = Luck.Next() * 100 < odds;
            Tried?.Invoke(h, at, plot, done);
            if (done) { Settle(); Credit(h, Cunning); Work(h, at, plot, aim); return; }
            Nudge(at, by, -Offence); Shame(by, Disgrace); Of(at).Wary = Season + Watchful;
            Tell($"{Lords.Name(by)}派{h.Name}{deed}，被識破了");
            Seize(h, at, Jailed);
            if (h.Holder == null) Leave(h, cell);
        }

        /// <summary>計成了。被算計的一方只知道出了事，不知道是誰做的。</summary>
        private void Work(Hero h, string at, int plot, string aim)
        {
            int bite = Plots.Bite(plot, h.Skill[Hero.Wit]);
            switch (plot)
            {
                case Plots.Divide:
                    Hero who = Who(aim);
                    who.Loyal = Math.Max(0, who.Loyal - bite);
                    string left = $"他的忠誠少 {bite}，剩 {who.Loyal}";
                    if (Ours(h)) Tell($"{h.Name}離間了{Lords.Name(at)}的{who.Name}，{left}"); else if (Ours(who)) Tell($"有人在{who.Name}和國君之間搬弄是非，{left}");
                    break;
                case Plots.Court:
                    Hero man = Who(aim); int cell = CellOf(man);
                    Strip(man);
                    Join(man, h.Realm, 60);
                    if (cell != CellOf(Seat(h.Realm).Place)) man.From = cell;      // 還在原來的地方，下一季才到
                    Nudge(at, h.Realm, -Poached);
                    string news = $"{Lords.Name(at)}的{man.Name}被{h.Name}說動，投奔{Lords.Name(h.Realm)}";
                    if (Roster.Fictional(man.Name)) Tell(news); else Mark(news);
                    break;
                case Plots.Rumor:
                    Town t = Street(aim);
                    t.Mood = Math.Max(0, t.Mood - bite); t.Rumor = Season;
                    if (Ours(h)) Tell($"{h.Name}在{t.Name}傳的流言傳開了，民心少 {bite}，剩 {t.Mood}"); else if (at == Player) Tell($"有人在{t.Name}散布流言，民心少 {bite}，剩 {t.Mood}");
                    break;
                case Plots.Discord:
                    Nudge(at, aim, -bite); Nudge(aim, at, -bite);
                    string both = $"兩國的態度各少 {bite}";
                    if (Ours(h)) Tell($"{h.Name}挑撥了{Lords.Name(at)}和{Lords.Name(aim)}，{both}"); else if (Player != "" && (at == Player || aim == Player)) Tell($"有人挑撥我們和{Lords.Name(at == Player ? aim : at)}，{both}");
                    break;
            }
        }

        /// <summary>身上的計不算數了，帶著的金回國庫。</summary>
        private void Abort(Hero h)
        {
            if (h.Purse > 0) Of(h.Realm).Gold += h.Purse;
            h.Plot = h.Purse = 0; h.Aim = null;
        }

        /// <summary>身上的計說得通：人在別國或在路上，帶著金，對象認得出來。對象可能在他上路以後死了，所以人名不查。</summary>
        private bool Sane(Hero h)
        {
            if (h.Plot == 0) return h.Aim == null && h.Purse == 0;
            if (h.Envoy == null || h.Plot < 0 || h.Plot > Plots.Discord || string.IsNullOrEmpty(h.Aim) || h.Purse < 0) return false;
            return h.Plot == Plots.Rumor ? Street(h.Aim) != null : h.Plot != Plots.Discord || Realms.Any(r => r.Id == h.Aim && !r.Minor);
        }
    }
}
