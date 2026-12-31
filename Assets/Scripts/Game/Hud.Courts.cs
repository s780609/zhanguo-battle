using System.Linq;
using UnityEngine.UIElements;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Game
{
    /// <summary>和別國的往來：別國的提議、外交、談判。</summary>
    internal sealed partial class Hud
    {
        /// <summary>先看上一季出了什麼事，再決定要不要答應；答完再問下一國。</summary>
        private void AskDeal(string[] news)
        {
            if (Era.Asks.Count == 0) { CloseSheet(); return; }
            Deal d = Era.Asks[0];
            void Say(bool yes) { string no = Era.Answer(d, yes); CloseSheet(); game.Did(no); AskDeal(new string[0]); }
            VisualElement b = Form($"{Lords.Name(d.From)}提議停戰", 460, ("答應", () => Say(true)), ("拒絕", () => Say(false)));
            foreach (string n in news) Para(b, n, 15, 3);
            Para(b, "停戰後八季之內互不宣戰，在對方地界的軍隊要在三季內走回來。", 16, 0).style.marginTop = news.Length > 0 ? 10 : 0;
        }
    }
}
