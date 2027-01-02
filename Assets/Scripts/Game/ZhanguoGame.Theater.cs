using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Theater;

namespace Zhanguo.Game
{
    /// <summary>一張天下的試玩：整塊地就是一個戰場。載入、時間快慢、隊伍進出、鏡頭從高空推到城門，都在這裡。</summary>
    public sealed partial class ZhanguoGame
    {
        /// <summary>鏡頭拉到多遠，單位的名牌就換成大軍旗；多遠以外的人小到看不見。</summary>
        internal const double Afar = 420;
        private const float Specks = 900;
        internal static readonly double[] Paces = { 1, 5, 20 };

        /// <summary>現在玩的是一張天下時才有。</summary>
        internal War War;
        private TheaterView world;
        /// <summary>分過勝負，玩家選了繼續玩。</summary>
        private bool settled;
        private bool met;      // 正在接戰
        private double metAt;
        private readonly List<Unit> roster = new List<Unit>();
        private readonly List<Fort> planted = new List<Fort>();
        private int newest;

        private Look Scene => War != null ? world.Look : field.Look;

        /// <summary>主選單選了一張天下：直接開始。</summary>
        internal void Venture()
        {
            Phase = Phase.Title;
            Paused = false;
            world.Want();
            coming = new Coming { World = true };
            Begin();
        }

        private War Found() => new War(world.Land, new System.Random().NextDouble, Skill.Normal);

        /// <summary>準備一張天下，最多做到 late() 為止。</summary>
        private bool Scout(Coming c, Func<bool> late)
        {
            if (!world.Surveyed) return false;
            if (c.War == null)
            {
                c.War = Found();
                c.W = c.War.Field;
                c.Sc = c.W.Sc;
                troops.Want(c.War.Samples().Concat(c.W.Units));
            }
            return world.Ready(c.War, late) & troops.Ready(late);
        }

        /// <summary>換上一張天下。</summary>
        private void Settle(War war)
        {
            field.Visible(false);
            world.Muster(war);
            world.Show(true);
            field.Light(world.Look, false);
            Rig.ReachX = Core.Theater.Ground.WideX - 30; Rig.ReachZ1 = Core.Theater.Ground.WideZ - 30; Rig.ReachZ0 = -Rig.ReachZ1; Rig.ReachD = 3000;
            settled = met = false;
            metAt = -99;
            Rate = 1;
            planted.Clear();
        }

        private void Depart()
        {
            world.Show(false);
            field.Visible(true);
            cam.nearClipPlane = .3f;
            cam.farClipPlane = 1800;
            Rate = 1;
        }

        /// <summary>從高空落到咸陽城門前。</summary>
        private void Descend()
        {
            City c = War.Cities[0];
            Look(c.Fort.Mid + 900, c.Fort.Z - 700, 2600, 0);
            FlyTo(c.Fort.Mid, c.Fort.ZOf(10), 330, 0, 0, 4.5f);
            Sounds.Horn(0); Sounds.Drums(2);
            hud.Brief();
        }

        /// <summary>一幀的時間。加速時一幀要算很多步，算不完就少走一點，畫面不能卡。</summary>
        private void March(float dt)
        {
            acc += dt * (Phase == Phase.Play ? Rate : 1);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (acc >= Pace.Dt)
            {
                War.Step();
                acc -= Pace.Dt;
                if (clock.ElapsedMilliseconds < 14) continue;
                acc = Math.Min(acc, Pace.Dt * .99);
                break;
            }
            Rules += (float)clock.Elapsed.TotalMilliseconds;
            Abreast();
            Events();
            foreach (News n in War.News)
            {
                hud.Chronicle(n);
                Tell(n.Text, n.Urgent ? 7 : 4);
                if (!n.Urgent) continue;
                Slow();
                Sounds.Horn(1);
            }
            War.News.Clear();
            Meet();
            if (War.Won != null && !settled && Phase == Phase.Play && (endTime += dt) > 2.5f) Finish();
        }

        private void Slow()
        {
            if (Rate > 1) Rate = 1;
        }

        /// <summary>我軍在野外碰上敵軍：時間放慢，說在哪裡。攻城的時候守軍就在眼前，不用一直說。打完一陣子再碰上才算下一次。</summary>
        private void Meet()
        {
            Unit u = Besieged != null ? null : Mine.FirstOrDefault(v => v.Live && !v.Inside && !v.Calm && War.Field.NearestFoe(v) is { } f && !f.Inside && v.Dist(f) < 190);
            if (u != null)
            {
                if (!met && W.T - metAt > 20)
                {
                    Slow();
                    string text = $"{u.Name}遇上敵軍了！";
                    Tell(text, 6);
                    hud.Chronicle(new News { Text = text, X = u.Cx, Z = u.Cz, Urgent = true });
                    Sounds.Drums(2);
                }
                met = true;
                metAt = W.T;
            }
            else if (W.T - metAt > 20) met = false;
        }

        /// <summary>有人進來、離開、補人，或城換了主人，畫面和介面跟著換。</summary>
        private void Abreast()
        {
            bool units = roster.Count != W.Units.Count;
            for (int i = 0; i < roster.Count && !units; i++) units = roster[i] != W.Units[i];
            int last = W.Men.Count == 0 ? 0 : W.Men[W.Men.Count - 1].Id;
            if (units || last != newest)
            {
                newest = last;
                troops.Part();
                troops.Join(W);
            }
            if (units)
            {
                roster.Clear();
                roster.AddRange(W.Units);
                flags.Part();
                flags.Join(W);
                Selected.RemoveAll(u => !roster.Contains(u));
                hud.Muster();
            }
            bool same = planted.Count == War.Cities.Length;
            for (int i = 0; i < planted.Count && same; i++) same = planted[i] == War.Cities[i].Fort;
            if (same && fort.Shows(W.Fort)) return;
            planted.Clear();
            planted.AddRange(War.Cities.Select(c => c.Fort));
            flags.Cities(planted);
            fort.Muster(W, W.Blocks);
        }

        /// <summary>鏡頭拉得越高，看得越遠、霧越淡。</summary>
        private void Soar()
        {
            float d = (float)Rig.D;
            cam.nearClipPlane = Mathf.Clamp(d * .006f, .3f, 12);
            cam.farClipPlane = 18000;
            double began = Time.realtimeSinceStartupAsDouble;
            world.Follow(cam.transform.position, d, now);
            LandCost += (float)(Time.realtimeSinceStartupAsDouble - began) * 1000;
            TheaterView.Haze(d);
        }

        internal void GoTo(City c) => FlyTo(c.Fort.Mid, c.Fort.ZOf(20), 300, Rig.Yaw, 0, .9f);
        internal void GoTo(double x, double z) => FlyTo(x, z, Math.Min(Rig.D, 160), Rig.Yaw, 0, .9f);

        /// <summary>點在地上：是城或城外的建設，就打開那座城的面板。</summary>
        internal void PickGround(Vector2 p)
        {
            if (War == null || !Ground(p, out double x, out double z)) return;
            hud.OpenCity(War.Cities.FirstOrDefault(c => c.On(x, z) != null) ?? War.At(x, z));
        }

        /// <summary>我軍正在攻的城，沒有是 null。</summary>
        internal City Besieged => War == null || W.Fort == null || W.Fort.Holder == 0 ? null : War.Cities.First(c => c.Fort == W.Fort);

        internal bool MayCharge => War != null && (Besieged != null ? Mine.Any(u => u.Live && W.Besets(u)) : Mine.Any(u => u.Live && !u.Inside && !u.Calm && u.General == null));

        private void FinishWar()
        {
            bool win = War.Won == true;
            int s = (int)Math.Round(W.T);
            hud.WarResult(win, new List<(string, string)>
            {
                ("秦軍陣亡", $"{W.Kills[1]} 人"), ("魏軍陣亡", $"{W.Kills[0]} 人"), ("用時", $"{War.Season + 1} 季，{s / 60} 分 {s % 60} 秒"),
            });
            Sounds.End(win);
            if (win) Sounds.Horn(2);
            Sounds.Drums(win ? 3 : 1);
        }

        /// <summary>分了勝負還想繼續玩。</summary>
        internal void CarryOn()
        {
            settled = true;
            Phase = Phase.Play;
            hud.Fight();
        }
    }
}
