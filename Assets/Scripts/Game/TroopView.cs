using System;
using System.Collections.Generic;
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
        private const int Most = 125;      // 一批的人數，要裝得進顯示卡的常數緩衝

        /// <summary>一種模型在這一幀要畫的人。</summary>
        private sealed class Batch
        {
            private readonly Mesh mesh;
            private readonly List<(Matrix4x4[] At, Vector4[] Anim, Vector4[] Lie, MaterialPropertyBlock Props)> pages = new List<(Matrix4x4[], Vector4[], Vector4[], MaterialPropertyBlock)>();
            private int n;
            private Vector3 low, high;      // 這批人的範圍，太大的話影子會不準

            public Batch(Mesh mesh) { this.mesh = mesh; }

            public void Drop() => Object.Destroy(mesh);

            public void Add(Figure f)
            {
                int page = n / Most, i = n % Most;
                if (page == pages.Count) pages.Add((new Matrix4x4[Most], new Vector4[Most], new Vector4[Most], new MaterialPropertyBlock()));
                pages[page].At[i] = new Matrix4x4(new Vector4(f.Xx, f.Xy, f.Xz, 0), new Vector4(f.Yx, f.Yy, f.Yz, 0), new Vector4(f.Zx, f.Zy, f.Zz, 0), new Vector4(f.Px, f.Py, f.Pz, 1));
                pages[page].Anim[i] = new Vector4(f.Step, f.Move, f.Swing, f.Ready);
                pages[page].Lie[i] = f.Limp == 0 ? new Vector4(f.Way, 0, 0, 0) : new Vector4(f.Ux, f.Uy, f.Uz, f.Limp);
                var p = new Vector3(f.Px, f.Py, f.Pz);
                low = n == 0 ? p : Vector3.Min(low, p);
                high = n == 0 ? p : Vector3.Max(high, p);
                n++;
            }

            public void Draw(Material material, bool shadows)
            {
                var bounds = new Bounds((low + high) / 2, high - low + Vector3.one * 12);
                for (int page = 0; page * Most < n; page++)
                {
                    (Matrix4x4[] at, Vector4[] anim, Vector4[] lie, MaterialPropertyBlock props) = pages[page];
                    props.SetVectorArray(AnimId, anim);
                    props.SetVectorArray(LieId, lie);
                    var how = new RenderParams(material) { matProps = props, worldBounds = bounds, shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true };
                    Graphics.RenderMeshInstanced(how, mesh, 0, at, Mathf.Min(Most, n - page * Most));
                }
                n = 0;
            }
        }

        private static readonly int AnimId = Shader.PropertyToID("_Anim"), LieId = Shader.PropertyToID("_Lie");
        private static readonly Dictionary<string, Batch[][]> Models = new Dictionary<string, Batch[][]>();

        private readonly Material material = Kit.Load("Soldier");
        private readonly List<(Figure F, Batch[][] Model)> men = new List<(Figure, Batch[][])>();
        private readonly Dictionary<Man, Figure> figures = new Dictionary<Man, Figure>();
        /// <summary>正在扛旗的人換成旗手的模型。</summary>
        private readonly Dictionary<Man, Batch[][]> bearers = new Dictionary<Man, Batch[][]>();
        private readonly Plane[] sides = new Plane[6];

        /// <summary>正在背景做的模型；做完等著上傳。</summary>
        private sealed class Making { public Task<JointVtx[][][]> Work; public Batch[][] Done; public int Level, Face; }

        private readonly Dictionary<string, Making> making = new Dictionary<string, Making>();
        private readonly Queue<(string Key, string Type, string State, bool Lead)> wanted = new Queue<(string, string, string, bool)>();
        private static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();

        /// <summary>這場要用到的模型，還沒有的在背景做。</summary>
        public void Want(Battle w)
        {
            wanted.Clear();
            var seen = new HashSet<string>();
            foreach (Man m in w.Men)
            {
                string key = Key(m.U.Type, m.U.State, m.Lead);
                if (seen.Add(key) && !Models.ContainsKey(key)) wanted.Enqueue((key, m.U.Type, m.U.State, m.Lead));
            }
            foreach (Unit u in w.Units)
            {
                string type = Standard.ModelOf(u), key = Key(type, u.State, false);
                if (type != null && seen.Add(key) && !Models.ContainsKey(key)) wanted.Enqueue((key, type, u.State, false));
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
        public void Muster(Battle w)
        {
            men.Clear();
            // 一種模型七到十一 MB，這場用不到的先丟掉，換國家打很多場才不會一直累積
            var now = new HashSet<string>();
            foreach (Man m in w.Men) now.Add(Key(m.U.Type, m.U.State, m.Lead));
            foreach (Unit u in w.Units) if (Standard.ModelOf(u) != null) now.Add(Key(Standard.ModelOf(u), u.State, false));
            foreach (string old in new List<string>(Models.Keys))
            {
                if (now.Contains(old)) continue;
                foreach (Batch[] faces in Models[old]) foreach (Batch b in faces) b.Drop();
                Models.Remove(old);
            }
            figures.Clear();
            bearers.Clear();
            foreach (Man m in w.Men)
            {
                var f = new Figure(m, w.Map);
                figures[m] = f;
                men.Add((f, Models[Key(m.U.Type, m.U.State, m.Lead)]));
            }
        }

        private static string Key(string type, string state, bool lead) => $"{type}-{state}-{lead}";

        private static byte[] Bytes(string name)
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

        public IEnumerable<Figure> Figures { get { foreach ((Figure f, _) in men) yield return f; } }

        public void Draw(Camera cam, bool high, float al, float dt, double now)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, sides);
            Vector3 eye = cam.transform.position;
            foreach ((Figure f, Batch[][] own) in men)
            {
                f.Update(al, dt, now);
                if (f.Hidden) continue;
                var p = new Vector3(f.Px, f.Py + 1, f.Pz);
                bool seen = true;
                for (int i = 0; i < 4 && seen; i++) seen = sides[i].GetDistanceToPoint(p) > -8;      // 留八公尺，畫面外的人影子才不會突然消失
                if (!seen) continue;
                if (!bearers.TryGetValue(f.M, out Batch[][] model)) model = own;
                Batch[] faces = model[Mathf.Min(model.Length - 1, Figure.Detail((p - eye).magnitude, high))];
                faces[f.M.Id % faces.Length].Add(f);
            }
            foreach (Batch[][] model in Models.Values) foreach (Batch[] faces in model) foreach (Batch b in faces) b.Draw(material, high);
        }
    }
}
