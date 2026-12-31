using System;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>主選單背後的短片：真的在跑的一場馬陵，只是沒有人下命令、鏡頭照 Film 排好的走，伏兵發動前就重頭來。</summary>
    public sealed partial class ZhanguoGame
    {
        private double reel = -1;      // 放到第幾秒，-1 是沒在放
        private int take;

        internal bool Filming => reel >= 0;

        /// <summary>放短片。已經在放就接著放，不然換成那一場，從頭開始。</summary>
        internal void Roll()
        {
            if (!Filming || coming != null) Rewind();
        }

        /// <summary>試看用：短片直接跳到第幾秒。</summary>
        internal void Skip(double to)
        {
            while (Filming && reel < to) { W.Step(); W.Events.Clear(); reel += Pace.Dt; }
        }

        private void Rewind() => Load(Army.Maling(Film.Head), () => { reel = take = 0; Film.Aim(0, 0, Rig); });

        /// <summary>馬陵之戰：短片裡那一場已經走到一半，換一場新的才開打。</summary>
        internal void Ambush()
        {
            Load(Army.Maling());
            Begin();
        }

        /// <summary>短片的一幀：軍隊往前走，時間到了換鏡頭，放完重頭來。</summary>
        private void Reel(float dt)
        {
            if (reel > Film.Length + 1) return;      // 下一場還沒準備好，先停在這裡，不要讓伏兵真的打起來
            acc = Math.Min(.2, acc + dt);
            while (acc >= Pace.Dt) { W.Step(); acc -= Pace.Dt; }
            W.Events.Clear();
            reel += dt;
            if (coming != null || Starting || hud.Dissolving) return;
            if (reel >= Film.Length) { Rewind(); return; }
            if (Film.At(reel) == take) return;
            if (!snapshot.Taken) { snapshot.Ask(); return; }      // 先拍下現在的畫面，換了鏡頭再讓它慢慢淡掉
            hud.Dissolve(snapshot.Picture, 1.3f);
            snapshot.Forget();
            take = Film.At(reel);
        }
    }
}
