using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>操練場：測試用的空戰場，把隊伍擺到想要的位置。</summary>
    internal static class Drill
    {
        /// <summary>版本庫的最上層。這支檔案就在裡面，所以編譯到別的資料夾也找得到。</summary>
        public static string Repo([System.Runtime.CompilerServices.CallerFilePath] string me = null)
        {
            string d = System.IO.Path.GetDirectoryName(me);
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(d, "Assets/Resources"))) d = System.IO.Path.GetDirectoryName(d);
            return d;
        }

        public static readonly Dictionary<string, int> Picks = new Dictionary<string, int> { ["ji"] = 2, ["dao"] = 2, ["dun"] = 1, ["nu"] = 1, ["qi"] = 1, ["che"] = 1 };

        /// <summary>雙方都不會自己動的戰場。</summary>
        public static Battle Quiet(int seed = 3, Dictionary<string, int> mine = null, Dictionary<string, int> theirs = null, string a = "wei", string b = "qin", string map = "plain")
        {
            var w = new Battle(Army.Field(a, b, map, 1800, mine ?? Picks, theirs ?? Picks), new Dice(seed).Next);
            foreach (Unit u in w.Units) { u.Cmd = false; u.Fire = false; }
            return w;
        }

        public static Unit Of(Battle w, string type, int side = 0) => w.Units.First(u => u.Side == side && u.Type == type && u.General == null);

        /// <summary>把一隊搬到指定位置，已經站好。</summary>
        public static void Put(Unit u, double x, double z, double a)
        {
            u.X = u.Cx = x; u.Z = u.Cz = z; u.A = a;
            for (int i = 0; i < u.Men.Count; i++)
            {
                Man m = u.Men[i];
                Battle.SlotPos(i, u.Men.Count, x, z, a, u.Files, u.T, out m.X, out m.Z);
                m.Px = m.X; m.Pz = m.Z; m.A = a;
            }
        }

        /// <summary>其他隊伍都搬到兩個角落，不擋路。</summary>
        public static void Clear(Battle w, params Unit[] keep)
        {
            foreach (Unit v in w.Units) if (!keep.Contains(v)) Put(v, v.Side == 0 ? 110 : -110, v.Side == 0 ? 130 : -130, v.A);
        }

        /// <summary>兩隊面對面，隔 gap 公尺（中心到中心），其他人都離場。u 朝北，f 朝南。</summary>
        public static void Face(Battle w, Unit u, Unit f, double gap)
        {
            Clear(w, u, f);
            Put(u, 0, gap / 2, -Math.PI / 2);
            Put(f, 0, -gap / 2, Math.PI / 2);
        }

        public static void Run(Battle w, double seconds, Action each = null)
        {
            for (double end = w.T + seconds; w.T < end;) { w.Step(); w.Events.Clear(); each?.Invoke(); }
        }

        /// <summary>步兵身後三排以內有敵人的比例。陣線完整時接近 0。</summary>
        public static double Mixed(IEnumerable<Unit> units, Battle w)
        {
            int n = 0, bad = 0;
            foreach (Unit u in units)
            {
                double c = M.Cos(u.A), s = M.Sin(u.A);
                foreach (Man m in u.Men)
                {
                    n++;
                    foreach (Man o in w.Men)
                    {
                        double dx = o.X - m.X, dz = o.Z - m.Z, d = M.Hyp(dx, dz);
                        if (o.U.Side == u.Side || o.U.T.Cav || o.U.Rout || d > u.T.Deep * 3 || d < u.T.Deep * .75 || (dx * c + dz * s) / d > -.7) continue;
                        bad++; break;
                    }
                }
            }
            return n == 0 ? 0 : bad / (double)n;
        }
    }
}
