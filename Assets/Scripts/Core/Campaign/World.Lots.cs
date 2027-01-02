using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>一塊地現在的樣子：空地、蓋好了、正在蓋、排著等、還沒蓋（不佔格的那三樣）。</summary>
    public enum LotState { Empty, Built, Rising, Waiting, Bare }

    /// <summary>一級建設的樣子：蓋好了、正在蓋、排著等、下一個可以蓋、要先蓋前面的。</summary>
    public enum StepState { Done, Rising, Waiting, Next, Later }

    /// <summary>城的一張圖卡上要寫的事。</summary>
    public sealed class Lot
    {
        /// <summary>建設的編號，空地是 0。</summary>
        public int Kind;
        public LotState State;
        /// <summary>蓋好的級數。</summary>
        public int Level;
        /// <summary>正在蓋的：還要幾季、時間過了幾成。</summary>
        public int Left;
        public double Share;
        /// <summary>再蓋一級的價錢和季數；到頂了是 0。</summary>
        public int Gold, Seasons;
        /// <summary>現在開工還差多少金。前面有在蓋的，輪到才付錢，就不差。</summary>
        public int Short;
        /// <summary>為什麼不能再蓋，和錢無關；能蓋是 null。</summary>
        public string Why;
        /// <summary>已經是最高級，連在蓋和排隊的都算。</summary>
        public bool Full;
        /// <summary>資源地停產了。</summary>
        public bool Halted;
        public bool Ready => Kind != 0 && Why == null && Short == 0;
    }

    /// <summary>城的面板要的資料：每一塊地、每一級。只看，不改。</summary>
    public sealed partial class World
    {
        /// <summary>這一種建設現在能不能再下一道命令，不能的話為什麼；錢不算。</summary>
        public string Stops(Town t, int kind) => Working(t) ?? Bars(t, kind) ?? (t.Queue.Count >= MostQueue ? $"最多排 {MostQueue} 樣" : null);

        public Lot LotOf(Town t, int kind)
        {
            int level = t.Level[kind], planned = Planned(t, kind);
            bool now = t.Building == kind, full = planned >= Works.Of(kind).Most;
            var l = new Lot { Kind = kind, Level = level, Full = full, Why = Stops(t, kind), State = now ? LotState.Rising : t.Queue.Contains(kind) ? LotState.Waiting : level > 0 ? LotState.Built : LotState.Bare };
            if (now)
            {
                l.Left = Math.Max(1, t.Due - Season);
                l.Share = Math.Max(0, Math.Min(1, (Season - t.Began) / (double)Math.Max(1, t.Due - t.Began)));
            }
            if (!full)
            {
                (l.Gold, l.Seasons) = PriceOf(t, kind);
                if (t.Building == 0 && t.Queue.Count == 0) l.Short = Math.Max(0, l.Gold - Of(t.Realm).Gold);
            }
            l.Halted = kind == Site && level > 0 && Halted(t);
            return l;
        }

        /// <summary>這座城的每一塊地：城裡佔格的、空地，再來是城牆、糧倉、資源地。</summary>
        public IEnumerable<Lot> Lots(Town t)
        {
            foreach (Work k in Works.All) if (k.Slot && Planned(t, k.Kind) > 0) yield return LotOf(t, k.Kind);
            for (int i = Filled(t); i < Slots(t); i++) yield return new Lot();
            foreach (int k in new[] { Wall, Granary, Site }) if (k != Site || SiteOf(t) != Yield.None) yield return LotOf(t, k);
        }

        /// <summary>這一種建設的每一級：現在怎樣、多少錢、幾季。</summary>
        public (StepState State, int Gold, int Seasons)[] Steps(Town t, int kind)
        {
            int level = t.Level[kind], planned = Planned(t, kind);
            return Enumerable.Range(1, Works.Of(kind).Most).Select(n =>
            {
                (int gold, int seasons) = Price(t, kind, n - 1);
                return (n <= level ? StepState.Done : n == level + 1 && t.Building == kind ? StepState.Rising : n <= planned ? StepState.Waiting : n == planned + 1 ? StepState.Next : StepState.Later, gold, seasons);
            }).ToArray();
        }
    }
}
