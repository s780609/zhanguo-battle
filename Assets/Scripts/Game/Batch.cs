using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;

namespace Zhanguo.Game
{
    /// <summary>一種模型在這一幀要畫的人或箭，一批一批交給顯示卡（GPU instancing）。</summary>
    internal sealed class Batch
    {
        private const int Most = 125;      // 一批的數量，要裝得進顯示卡的常數緩衝
        private static readonly int AnimId = Shader.PropertyToID("_Anim"), LieId = Shader.PropertyToID("_Lie");

        private readonly Mesh mesh;
        private readonly List<(Matrix4x4[] At, Vector4[] Anim, Vector4[] Lie, MaterialPropertyBlock Props)> pages = new List<(Matrix4x4[], Vector4[], Vector4[], MaterialPropertyBlock)>();
        private int n;
        private Vector3 low, high;      // 這批人的範圍，太大的話影子會不準

        public Batch(Mesh mesh) { this.mesh = mesh; }

        public void Drop() => Object.Destroy(mesh);

        public void Add(Figure f) => Add(new Matrix4x4(new Vector4(f.Xx, f.Xy, f.Xz, 0), new Vector4(f.Yx, f.Yy, f.Yz, 0), new Vector4(f.Zx, f.Zy, f.Zz, 0), new Vector4(f.Px, f.Py, f.Pz, 1)),
            new Vector4(f.Step, f.Gait, f.Swing, f.Ready), f.Limp == 0 ? new Vector4(f.Way, f.Load, f.Deep, 0) : new Vector4(f.Ux, f.Uy, f.Uz, f.Limp));

        public void Add(Matrix4x4 at, Vector4 anim, Vector4 lie)
        {
            int page = n / Most, i = n % Most;
            if (page == pages.Count) pages.Add((new Matrix4x4[Most], new Vector4[Most], new Vector4[Most], new MaterialPropertyBlock()));
            pages[page].At[i] = at;
            pages[page].Anim[i] = anim;
            pages[page].Lie[i] = lie;
            Vector3 p = at.GetColumn(3);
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
}
