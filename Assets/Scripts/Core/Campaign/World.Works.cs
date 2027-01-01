using System;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>城裡的建設：格子、排隊、開工、取消、拆除。</summary>
    public sealed partial class World
    {
        /// <summary>建設的編號。存檔用的是這些數字，不能換。</summary>
        public const int Farm = 1, Camp = 2, Wall = 3, Smith = 4, Market = 5, Stable = 6, Office = 7, Granary = 8, Site = 9, Kinds = 10;
        /// <summary>正在蓋的以外，最多再排幾樣。</summary>
        public const int MostQueue = 4;

        /// <summary>從 level 級蓋到下一級的花費和季數，沒算林場的折扣。</summary>
        public static (int Gold, int Seasons) CostOf(int kind, int level) => Works.Of(kind).Steps[level];

        /// <summary>城裡有幾格。城牆、糧倉、資源地不佔格。</summary>
        public static int Slots(Town t) => Capital(t) ? 5 : 3;
        /// <summary>蓋好的級數，加上正在蓋和排隊的。</summary>
        public static int Planned(Town t, int kind) => t.Level[kind] + (t.Building == kind ? 1 : 0) + t.Queue.Count(k => k == kind);
        /// <summary>用掉幾格，正在蓋和排隊的也算。</summary>
        public int Filled(Town t) => Works.All.Count(k => k.Slot && Planned(t, k.Kind) > 0);

        /// <summary>城外的資源地是哪一種。</summary>
        public static Yield SiteOf(Town t) => Atlas.Sites.TryGetValue(t.Place, out var s) ? s.Kind : Yield.None;
        /// <summary>這種資源地開發到幾級；不是這一種就是 0。</summary>
        private static int Worked(Town t, Yield kind) => SiteOf(t) == kind ? t.Level[Site] : 0;
        /// <summary>資源地停產了沒有：城被圍，或有敵軍站在旁邊。</summary>
        public bool Halted(Town t) => Besieged(t) || Hosts.Any(h => Harries(h, t));
        /// <summary>這支敵軍站在 t 的資源地旁邊，害它停產。</summary>
        public bool Harries(Host h, Town t) => Atlas.Sites.TryGetValue(t.Place, out var s) && T.At(s.X, s.Z) is int at && Apart(h.Cell, at) <= Marching.Zone && Hostile(h.Realm, t.Realm) && Close(at, h.Cell);
        /// <summary>這種資源地現在算幾級，停產就是 0。</summary>
        private int Running(Town t, Yield kind) => Worked(t, kind) is int n && n > 0 && !Halted(t) ? n : 0;
        /// <summary>林場讓全國的建設便宜百分之幾。</summary>
        public int Timber(string realm) => Math.Min(20, 5 * TownsOf(realm).Sum(t => Running(t, Yield.Wood)));

        /// <summary>圍城撐得住幾季。</summary>
        public int MostStores(Town t) => Food[t.Wall] + t.Level[Granary];

        /// <summary>這一種還能不能再往上蓋一級，算上已經在排的；null 是可以。不看錢，也不看城有沒有被圍。</summary>
        public string Bars(Town t, int kind) => Bars(t, kind, Planned(t, kind), Filled(t));

        private string Bars(Town t, int kind, int level, int filled)
        {
            Work k = Works.Of(kind);
            if (kind == Site && SiteOf(t) == Yield.None) return "這座城沒有資源地";
            if (level >= k.Most) return "已經是最高級";
            if (level == 0 && k.Slot && filled >= Slots(t)) return "格子滿了，要先拆掉一種";
            if (kind == Stable && !TownsOf(t.Realm).Any(x => Worked(x, Yield.Horse) > 0)) return "國內要先有開發過的馬場";
            if (kind == Smith && level == 2 && Worked(t, Yield.Iron) == 0) return "三級要這座城有開發過的鐵山";
            return null;
        }

        /// <summary>再往上一級的價錢和季數，算上已經在排的級數、林場和會營造的郡守。</summary>
        public (int Gold, int Seasons) PriceOf(Town t, int kind) => Price(t, kind, Math.Min(Planned(t, kind), Works.Of(kind).Most - 1));
        private (int Gold, int Seasons) Price(Town t, int kind, int level)
        {
            (int gold, int seasons) = CostOf(kind, level);
            Realm r = Of(t.Realm);
            gold = gold * (100 - Timber(t.Realm)) / 100 * (t.Keeper?.Trait == Trait.Build ? 4 : 5) / 5;
            if (r.Has(Laws.Merit)) gold = gold * 9 / 10;
            if (r.Has(Laws.Plough) && kind == Farm) gold = gold * 3 / 4;
            return (gold, seasons);
        }

        /// <summary>開工，或排在正在蓋的後面。排隊的等開工時才付錢。</summary>
        public string Build(int town, int kind)
        {
            Town t = Towns[town];
            string no = Working(t) ?? Bars(t, kind);
            if (no != null) return no;
            if (t.Building == 0 && t.Queue.Count == 0 && Of(t.Realm).Gold < PriceOf(t, kind).Gold) return "金不夠";
            if (t.Queue.Count >= MostQueue) return $"最多排 {MostQueue} 樣";
            t.Queue.Add(kind);
            Begin(t, Season);
            return null;
        }

        /// <summary>手上沒有在蓋的，就從排第一的開始，now 是開工的那一季。錢不夠就等著；已經蓋不了的跳過，不要卡住後面的。</summary>
        private void Begin(Town t, int now)
        {
            if (t.Building != 0 || Working(t) != null) return;
            Realm r = Of(t.Realm);
            while (t.Queue.Count > 0)
            {
                int kind = t.Queue[0], level = t.Level[kind];
                if (Bars(t, kind, level, Works.All.Count(k => k.Slot && t.Level[k.Kind] > 0)) != null)
                {
                    t.Queue.RemoveAt(0);
                    if (t.Realm == Player) Tell($"{t.Name}的{(kind == Site ? Works.Sites[SiteOf(t)].Name : Works.Of(kind).Name)}現在蓋不了，不排了");
                    continue;
                }
                (int gold, int seasons) = Price(t, kind, level);
                if (r.Gold < gold) return;
                t.Queue.RemoveAt(0);
                r.Gold -= gold;
                t.Building = kind; t.Began = now; t.Due = now + seasons; t.Paid = gold;
                return;
            }
        }

        /// <summary>取消排在最後的那一級；沒有在排的話取消正在蓋的，這一季才開工全額退，之前開工的退一半。</summary>
        public string Cancel(int town, int kind)
        {
            Town t = Towns[town];
            if (Besieged(t)) return "城被圍著";
            int last = t.Queue.LastIndexOf(kind);
            if (last >= 0) t.Queue.RemoveAt(last);
            else if (t.Building != kind) return "沒有在蓋這個";
            else
            {
                Of(t.Realm).Gold += t.Began == Season ? t.Paid : t.Paid / 2;
                t.Building = 0;
            }
            Begin(t, Season);
            return null;
        }

        /// <summary>拆掉一種建設，把格子空出來。不退錢。</summary>
        public string Raze(int town, int kind)
        {
            Town t = Towns[town];
            if (Besieged(t)) return "城被圍著";
            if (!Works.Of(kind).Slot) return "這一種不佔格子，不用拆";
            if (t.Level[kind] == 0) return "還沒有這個建設";
            if (t.Building == kind) return "正在往上蓋，要先取消";
            t.Level[kind] = 0;
            t.Queue.RemoveAll(k => k == kind);
            Begin(t, Season);
            return null;
        }
    }
}
