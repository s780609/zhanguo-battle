using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;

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
            private readonly List<(Matrix4x4[] At, Vector4[] Anim, MaterialPropertyBlock Props)> pages = new List<(Matrix4x4[], Vector4[], MaterialPropertyBlock)>();
            private int n;
            private Vector3 low, high;      // 這批人的範圍，太大的話影子會不準

            public Batch(Mesh mesh) { this.mesh = mesh; }

            public void Drop() => Object.Destroy(mesh);

            public void Add(Figure f)
            {
                int page = n / Most, i = n % Most;
                if (page == pages.Count) pages.Add((new Matrix4x4[Most], new Vector4[Most], new MaterialPropertyBlock()));
                pages[page].At[i] = new Matrix4x4(new Vector4(f.Xx, f.Xy, f.Xz, 0), new Vector4(f.Yx, f.Yy, f.Yz, 0), new Vector4(f.Zx, 0, f.Zz, 0), new Vector4(f.Px, f.Py, f.Pz, 1));
                pages[page].Anim[i] = new Vector4(f.Step, f.Move, f.Swing, f.Ready);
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
                    (Matrix4x4[] at, Vector4[] anim, MaterialPropertyBlock props) = pages[page];
                    props.SetVectorArray(AnimId, anim);
                    var how = new RenderParams(material) { matProps = props, worldBounds = bounds, shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true };
                    Graphics.RenderMeshInstanced(how, mesh, 0, at, Mathf.Min(Most, n - page * Most));
                }
                n = 0;
            }
        }

        private static readonly int AnimId = Shader.PropertyToID("_Anim");
        private static readonly Dictionary<string, Batch[][]> Models = new Dictionary<string, Batch[][]>();

        private readonly Material material = Kit.Load("Soldier");
        private readonly List<(Figure F, Batch[][] Model)> men = new List<(Figure, Batch[][])>();
        private readonly Plane[] sides = new Plane[6];

        public void Muster(Battle w)
        {
            men.Clear();
            // 一種模型七到十一 MB，這場用不到的先丟掉，換國家打很多場才不會一直累積
            var now = new HashSet<string>();
            foreach (Man m in w.Men) now.Add(Key(m.U.Type, m.U.State, m.Lead));
            foreach (string old in new List<string>(Models.Keys))
            {
                if (now.Contains(old)) continue;
                foreach (Batch[] faces in Models[old]) foreach (Batch b in faces) b.Drop();
                Models.Remove(old);
            }
            foreach (Man m in w.Men) men.Add((new Figure(m), Model(m.U.Type, m.U.State, m.Lead)));
        }

        private static string Key(string type, string state, bool lead) => $"{type}-{state}-{lead}";

        private static byte[] Bytes(string name)
        {
            var file = Resources.Load<TextAsset>("Art/" + name);
            return file == null ? null : file.bytes;
        }

        /// <summary>[精細度][臉]：由近到遠三級、最多三張臉。</summary>
        private static Batch[][] Model(string type, string state, bool lead)
        {
            string key = Key(type, state, lead);
            if (Models.TryGetValue(key, out Batch[][] b)) return b;
            return Models[key] = ModelFile.Load(type, state, lead, Bytes).ConvertAll(l => l.ConvertAll(m => new Batch(Kit.Moving(m))).ToArray()).ToArray();
        }

        public IEnumerable<Figure> Figures { get { foreach ((Figure f, _) in men) yield return f; } }

        public void Draw(Camera cam, bool high, float al, float dt, double now)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, sides);
            Vector3 eye = cam.transform.position;
            foreach ((Figure f, Batch[][] model) in men)
            {
                f.Update(al, dt, now);
                if (f.Hidden) continue;
                var p = new Vector3(f.Px, f.Py + 1, f.Pz);
                bool seen = true;
                for (int i = 0; i < 4 && seen; i++) seen = sides[i].GetDistanceToPoint(p) > -8;      // 留八公尺，畫面外的人影子才不會突然消失
                if (!seen) continue;
                Batch[] faces = model[Mathf.Min(model.Length - 1, Figure.Detail((p - eye).magnitude, high))];
                faces[f.M.Id % faces.Length].Add(f);
            }
            foreach (Batch[][] model in Models.Values) foreach (Batch[] faces in model) foreach (Batch b in faces) b.Draw(material, high);
        }
    }
}
