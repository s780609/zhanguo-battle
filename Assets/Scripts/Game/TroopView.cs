using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;
using Object = UnityEngine.Object;

namespace Zhanguo.Game
{
    /// <summary>畫出所有士兵。同一種模型的人一批一批交給顯示卡（GPU instancing），動作在著色器裡算。</summary>
    internal sealed class TroopView
    {
        private static readonly Dictionary<string, Batch[][]> Models = new Dictionary<string, Batch[][]>();

        private readonly Material material = Kit.Load("Soldier");
        private readonly List<(Figure F, Batch[][] Model, Batch[][] Drawn)> men = new List<(Figure, Batch[][], Batch[][])>();
        private readonly Dictionary<Man, Figure> figures = new Dictionary<Man, Figure>();
        /// <summary>正在扛旗的人換成旗手的模型。</summary>
        private readonly Dictionary<Man, Batch[][]> bearers = new Dictionary<Man, Batch[][]>();
        private readonly Plane[] sides = new Plane[6];
        private Lookout lookout;
        private int frame;

        /// <summary>正在背景做的模型；做完等著上傳。</summary>
        private sealed class Making { public Task<JointVtx[][][]> Work; public Batch[][] Done; public int Level, Face; }

        private readonly Dictionary<string, Making> making = new Dictionary<string, Making>();
        private readonly Queue<(string Key, string Type, string State, bool Lead)> wanted = new Queue<(string, string, string, bool)>();
        private static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();

        /// <summary>這場要用到的模型，還沒有的在背景做。</summary>
        public void Want(Battle w) => Want(w.Everyone);

        public void Want(IEnumerable<Unit> all)
        {
            List<Unit> units = all.ToList();
            wanted.Clear();
            var seen = new HashSet<string>();
            foreach (Man m in units.SelectMany(u => u.Men))
            {
                string key = Key(ModelFile.Dress(m.U), m.U.State, m.Lead);
                if (seen.Add(key) && !Models.ContainsKey(key)) wanted.Enqueue((key, ModelFile.Dress(m.U), m.U.State, m.Lead));
            }
            foreach (Unit u in units)
            {
                string type = Standard.ModelOf(u), key = Key(type, u.State, false);
                if (type != null && seen.Add(key) && !Models.ContainsKey(key)) wanted.Enqueue((key, type, u.State, false));
                string blade = Blade(u);
                if (blade != null && seen.Add(Key(blade, u.State, false)) && !Models.ContainsKey(Key(blade, u.State, false))) wanted.Enqueue((Key(blade, u.State, false), blade, u.State, false));
            }
        }

        /// <summary>準備好多少，0 到 1。</summary>
        public double Share
        {
            get
            {
                int n = 0;
                foreach (var o in wanted) if (Models.ContainsKey(o.Key)) n++;
                return wanted.Count == 0 ? 1 : n / (double)wanted.Count;
            }
        }

        /// <summary>模型都好了嗎。還沒好就做到 late() 為止，下一幀再來。</summary>
        public bool Ready(Func<bool> late)
        {
            int most = Mathf.Max(1, SystemInfo.processorCount - 2);
            foreach (var o in wanted)
            {
                if (making.ContainsKey(o.Key) || Models.ContainsKey(o.Key)) continue;
                if (late() || Busy() >= most) break;
                byte[] file = ModelFile.Find(o.Type, o.State, o.Lead, Bytes);      // 讀檔只能在主執行緒
                making[o.Key] = new Making { Work = Task.Run(() => ModelFile.Make(file, o.Type, o.State, o.Lead).ConvertAll(l => l.ConvertAll(Packing.Moving).ToArray()).ToArray()) };
            }
            foreach (string key in new List<string>(making.Keys))
            {
                Making m = making[key];
                if (!m.Work.IsCompleted) continue;
                JointVtx[][][] v = m.Work.GetAwaiter().GetResult();
                m.Done ??= new Batch[v.Length][];
                while (m.Level < v.Length)
                {
                    if (late()) return false;
                    m.Done[m.Level] ??= new Batch[v[m.Level].Length];
                    m.Done[m.Level][m.Face] = new Batch(Kit.Moving(v[m.Level][m.Face]));
                    if (++m.Face == v[m.Level].Length) { m.Level++; m.Face = 0; }
                }
                Models[key] = m.Done;
                making.Remove(key);
            }
            foreach (var o in wanted) if (!Models.ContainsKey(o.Key)) return false;
            return true;
        }

        private int Busy()
        {
            int n = 0;
            foreach (Making m in making.Values) if (!m.Work.IsCompleted) n++;
            return n;
        }

        /// <summary>換上這場的人。模型要先準備好（Ready）。</summary>
        public void Muster(Battle w) => Muster(w, w.Everyone);

        /// <summary>all 是這一局會用到的每一種兵。</summary>
        public void Muster(Battle w, IEnumerable<Unit> all)
        {
            List<Unit> units = all.ToList();
            men.Clear();
            // 一種模型七到十一 MB，這場用不到的先丟掉，換國家打很多場才不會一直累積
            var now = new HashSet<string>();
            foreach (Man m in units.SelectMany(u => u.Men)) now.Add(Key(ModelFile.Dress(m.U), m.U.State, m.Lead));      // 援軍的也先準備好，進場時才不會卡
            foreach (Unit u in units) foreach (string type in new[] { Standard.ModelOf(u), Blade(u) }) if (type != null) now.Add(Key(type, u.State, false));
            foreach (string old in new List<string>(Models.Keys))
            {
                if (now.Contains(old)) continue;
                foreach (Batch[] faces in Models[old]) foreach (Batch b in faces) b.Drop();
                Models.Remove(old);
            }
            figures.Clear();
            bearers.Clear();
            lookout = new Lookout(w);
            Join(w);
        }

        /// <summary>援軍進場：補上還沒有的人。</summary>
        public void Join(Battle w)
        {
            foreach (Man m in w.Men)
            {
                if (figures.ContainsKey(m)) continue;
                var f = new Figure(m, w.Map);
                figures[m] = f;
                string blade = Blade(m.U);
                men.Add((f, Models[Key(ModelFile.Dress(m.U), m.U.State, m.Lead)], blade == null ? null : Models[Key(blade, m.U.State, false)]));
            }
        }

        /// <summary>離開戰場的隊伍不用再畫；倒在地上的留著。</summary>
        public void Part() => men.RemoveAll(o => { if (!o.F.M.Gone || o.F.M.Dead > 0) return false; figures.Remove(o.F.M); return true; });

        /// <summary>這支部隊近身拔劍後的模型，不換的是 null。</summary>
        private static string Blade(Unit u) => ModelFile.Drawn(ModelFile.Dress(u));

        private static string Key(string type, string state, bool lead) => $"{type}-{state}-{lead}";

        internal static byte[] Bytes(string name)
        {
            if (Files.TryGetValue(name, out byte[] b)) return b;
            var file = Resources.Load<TextAsset>("Art/" + name);
            return Files[name] = file == null ? null : file.bytes;
        }

        public Figure Of(Man m) => figures[m];

        /// <summary>這一幀由誰扛旗。</summary>
        public void Bear(IEnumerable<Standard> all)
        {
            foreach (Man m in new List<Man>(bearers.Keys)) if (m.Dead <= 0) bearers.Remove(m);      // 倒下的旗手維持原樣
            foreach (Standard s in all) if (s.Model != null) bearers[s.Bearer] = Models[Key(s.Model, s.U.State, false)];
        }

        public IEnumerable<Figure> Figures { get { foreach ((Figure f, _, _) in men) yield return f; } }

        /// <summary>reach 是多遠以外的人小到看不見，不用畫。</summary>
        public void Draw(Camera cam, bool high, float al, float dt, double now, float reach = 1e6f)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, sides);
            Vector3 eye = cam.transform.position;
            lookout.Update();
            frame++;
            foreach ((Figure f, Batch[][] own, Batch[][] drawn) in men)
            {
                f.Calm = lookout.Calm(f.M.U);
                f.Update(al, dt, now);
                if (f.Hidden) continue;
                var p = new Vector3(f.Px, f.Py + 1, f.Pz);
                bool seen = true;
                for (int i = 0; i < 4 && seen; i++) seen = sides[i].GetDistanceToPoint(p) > -8;      // 留八公尺，畫面外的人影子才不會突然消失
                if (!seen) continue;
                bool bearer = f.Idle.Bearer = bearers.TryGetValue(f.M, out Batch[][] model);
                if (!bearer) model = f.Drawn && drawn != null ? drawn : own;
                float far = (p - eye).magnitude;
                if (far > reach) continue;
                if ((frame + f.M.Id) % (far < 45 ? 1 : far < 120 ? 4 : 16) == 0) f.Act(now);      // 越遠看得越粗，隔幾幀算一次就夠
                Batch[] faces = model[Mathf.Min(model.Length - 1, Figure.Detail(far, high))];
                faces[f.M.Id % faces.Length].Add(f);
            }
            foreach (Batch[][] model in Models.Values) foreach (Batch[] faces in model) foreach (Batch b in faces) b.Draw(material, high);
        }
    }
}
