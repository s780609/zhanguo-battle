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

        /// <summary>完全平的空地：不是在測地形的時候用，才不會受高低影響。</summary>
        public static readonly Func<double, double, double> Open = (x, z) => 0;

        public static Map Flat => Ground(Open);

        /// <summary>照指定高低做的空地，沒有樹、石頭和路。</summary>
        private static Map Ground(Func<double, double, double> land) => new Map { Id = "plain", Name = "空地", Key = "空地", Woods = new Grove[0], Track = _ => 1e4, Height = land };

        /// <summary>雙方都不會自己動的戰場。</summary>
        public static Battle Quiet(int seed = 3, Dictionary<string, int> mine = null, Dictionary<string, int> theirs = null, string a = "wei", string b = "qin", string map = "plain", Func<double, double, double> land = null)
        {
            Scenario sc = Army.Field(a, b, map, 1800, mine ?? Picks, theirs ?? Picks);
            if (land != null) sc.Map = Ground(land);
            var w = new Battle(sc, new Dice(seed).Next);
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

        /// <summary>站在自己人別隊隊伍裡的人的比例：每隊的範圍取中間八成的人。各隊分明時是 0。</summary>
        public static double Tangled(List<Unit> us)
        {
            int n = 0, bad = 0;
            var box = us.Where(u => u.Live).Select(u =>
            {
                double c = M.Cos(u.A), s = M.Sin(u.A);
                double[] f = u.Men.Select(m => (m.X - u.Cx) * c + (m.Z - u.Cz) * s).OrderBy(v => v).ToArray(), r = u.Men.Select(m => -(m.X - u.Cx) * s + (m.Z - u.Cz) * c).OrderBy(v => v).ToArray();
                int a = f.Length / 10, b = f.Length * 9 / 10;
                return (U: u, C: c, S: s, F0: f[a], F1: f[b], R0: r[a], R1: r[b]);
            }).ToList();
            foreach (Unit u in us)
                foreach (Man m in u.Men)
                {
                    n++;
                    foreach (var b in box)
                    {
                        if (b.U == u) continue;
                        double dx = m.X - b.U.Cx, dz = m.Z - b.U.Cz, f = dx * b.C + dz * b.S, r = -dx * b.S + dz * b.C;
                        if (f > b.F0 && f < b.F1 && r > b.R0 && r < b.R1) { bad++; break; }
                    }
                }
            return n == 0 ? 0 : bad / (double)n;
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
