using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core.Campaign
{
    /// <summary>玩家現在看到什麼，由介面告訴新手引導。</summary>
    public sealed class Eyes
    {
        /// <summary>選到的城（Place）和軍隊（編號），沒有是 -1。</summary>
        public int Town = -1, Host = -1;
        /// <summary>引導開始以後鏡頭走了多遠（公里），縮放和旋轉也換算進來。</summary>
        public double Roamed;
        /// <summary>開著的表單叫什麼，沒有是 null。</summary>
        public string Sheet;
    }

    /// <summary>引導的一步：標題、說明、要按的東西在哪裡（介面照 Spot 畫一圈金框）。</summary>
    public sealed class Step
    {
        public readonly string Title, Text, Spot;
        internal Step(string title, string text, string spot) { Title = title; Text = text; Spot = spot; }
    }

    /// <summary>新手引導：十步，做到就自己往下，做過的跳過，做不到的也跳過，不會倒退。只看，不改這一局。</summary>
    public sealed class Guide
    {
        public const int Steps = 10;
        public const string HeroSheet = "武將", CourtSheet = "外交";
        private const double Far = 150;      // 鏡頭走這麼遠，就算看過地圖

        private readonly World w;
        private readonly int began;
        private readonly Dictionary<int, int> stood = new Dictionary<int, int>();      // 自己的軍隊，第一次看到時在哪一格
        private readonly HashSet<string> seen = new HashSet<string>();
        private bool moved;

        /// <summary>教到第幾步，從 0 算；等於 Steps 就是教完了。</summary>
        public int At { get; private set; }
        /// <summary>現在這一步，教完了是 null。</summary>
        public Step Now { get; private set; }

        public Guide(World w, int at = 0)
        {
            this.w = w;
            began = w.Season;
            Watch();
            Go(Math.Max(0, Math.Min(Steps, at)));
        }

        /// <summary>看看做到了沒有。往下走了回傳 true。</summary>
        public bool Look(Eyes e)
        {
            if (e.Sheet != null) seen.Add(e.Sheet);
            Watch();
            int at = At;
            while (at < Steps && Done(at, e)) at++;
            if (at == At) return false;
            Go(at);
            return true;
        }

        /// <summary>跳過這一步。</summary>
        public void Skip() => Go(Math.Min(Steps, At + 1));

        private void Go(int at) { At = at; Now = at < Steps ? Say(at) : null; }

        private void Watch()
        {
            foreach (Host h in Mine)
                if (!stood.TryGetValue(h.Id, out int cell)) stood[h.Id] = h.Cell;
                else if (cell != h.Cell) moved = true;
        }

        private IEnumerable<Host> Mine => w.HostsOf(w.Player);
        private IEnumerable<Town> Towns => w.TownsOf(w.Player);
        private int Gold => w.Of(w.Player).Gold;
        /// <summary>都城，丟了就是剩下的第一座；一座都沒有是 null。金框指的就是它。</summary>
        public Town Home => Towns.Any() ? w.Seat(w.Player) : null;

        /// <summary>做過了，或現在根本做不到。</summary>
        private bool Done(int at, Eyes e)
        {
            switch (at)
            {
                case 0: return e.Roamed >= Far;
                case 1: return !Towns.Any() || e.Town >= 0 && w.Towns[e.Town].Realm == w.Player;
                case 2: return Towns.Any(t => t.Building != 0 || t.Queue.Count > 0) || !Towns.Any(t => Works.All.Any(k => w.Bars(t, k.Kind) == null && w.PriceOf(t, k.Kind).Gold <= Gold));
                case 3: return Towns.Any(t => t.Hired > 0 || t.Coming.Count > 0) || !Towns.Any(t => Army.Roster(w.Player).Any(x => x != null && w.NoHire(t, x) == null));
                case 4: return moved || !Mine.Any() || w.Find(e.Host)?.Realm == w.Player;
                case 5: return moved || !Mine.Any(h => h.Points > 0 && !(w.TownAt(h) is Town t && w.Besieged(t)));
                case 6: return seen.Contains(HeroSheet) && e.Sheet != HeroSheet;      // 看完關掉才算
                case 7: return seen.Contains(CourtSheet) && e.Sheet != CourtSheet;
                case 8: return w.Season > began;
                default: return false;
            }
        }

        private Step Say(int at)
        {
            switch (at)
            {
                case 0: return new Step("看看天下", $"這是前 {w.Year} 年的天下，七國爭雄。按 WASD 移動，滾輪拉近拉遠，Q、E 轉方向，先四處看看。", null);
                case 1: return new Step("點你的都城", $"金框裡的{(Home == null ? "城" : Home.Name)}是你的{(Home == null || Atlas.Places[Home.Place].Kind != PlaceKind.Capital ? "城" : "都城")}。左鍵點它，左邊寫著人口、民心、收入，下面一排是城裡的建設。", "capital");
                case 2: return new Step("蓋一樣東西", "畫面下方一張一張的圖是城裡的建設。點「空地」，上面會列出能蓋什麼、多少錢，再點一張就開工：農田多收糧，市多收錢，官署讓民心變好。", "build");
                case 3: return new Step("招一隊兵", "把下方的面板翻到「招募」，點一張兵牌就招一隊，下一季編進城裡的軍隊。招兵要花錢，也會用掉城裡的人口。", "hire");
                case 4: return new Step("選一支軍隊", "左鍵點地圖上的軍旗，或按 Tab 換下一支。左邊會寫誰帶兵、有哪些兵、這一季還能走多遠。", "host");
                case 5: return new Step("走一步", "金線圍起來的地方，這一季走得到。右鍵點裡面的平地，軍隊就走過去；點得遠，會分幾季走完。沒有開戰，不能進別的大國。", "march");
                case 6: return new Step("看看武將", "按上面的「武將」。誰帶兵、誰守城都在這裡安排；每年春天還有人來求見，可以花錢留下來。看完關掉。", "heroes");
                case 7: return new Step("看看外交", "按上面的「外交」。各國怎麼看你、為什麼，都寫在裡面；簽約、談判、宣戰也在這裡。看完關掉。", "courts");
                case 8: return new Step("結束這一季", "都安排好了，就按右下角的「結束這一季」，或按 Enter。別國接著行動，然後換下一季。一年四季，秋天收糧。", "end");
                default: return new Step("怎麼算贏", $"佔 {w.Crown(w.Player)} 座城，其中有自己和另外兩國的都城，連續四季就稱霸；滅掉其他六國，就是一統天下。這些在「操作說明」都查得到。", null);
            }
        }
    }
}
