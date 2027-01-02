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
        /// <summary>每個人的參數，名稱和 Soldier.shader 的一樣：動作、腿和倒地，接著五個是手腳（Idle），最後是結陣的姿勢（Stance）。</summary>
        private static readonly int[] Ids = System.Array.ConvertAll(new[] { "_Anim", "_Lie", "_Left", "_Right", "_Blade", "_Body", "_Feet", "_Form" }, Shader.PropertyToID);

        private sealed class Page
        {
            public readonly Matrix4x4[] At = new Matrix4x4[Most];
            public readonly Vector4[][] V = System.Array.ConvertAll(Ids, _ => new Vector4[Most]);
            public readonly MaterialPropertyBlock Props = new MaterialPropertyBlock();
        }

        private readonly Mesh mesh;
        private readonly List<Page> pages = new List<Page>();
        private int n;
        private Vector3 low, high;      // 這批人的範圍，太大的話影子會不準

        public Batch(Mesh mesh) { this.mesh = mesh; }

        public void Drop() => Object.Destroy(mesh);

        public void Add(Figure f)
        {
            Page p = Next(new Matrix4x4(new Vector4(f.Xx, f.Xy, f.Xz, 0), new Vector4(f.Yx, f.Yy, f.Yz, 0), new Vector4(f.Zx, f.Zy, f.Zz, 0), new Vector4(f.Px, f.Py, f.Pz, 1)), out int i);
            Idle d = f.Idle;
            p.V[0][i] = new Vector4(f.Step, f.Gait, f.Swing, f.Ready);
            p.V[1][i] = f.Limp == 0 ? new Vector4(f.Way, f.Load, f.Deep, 0) : new Vector4(f.Ux, f.Uy, f.Uz, f.Limp);
            p.V[2][i] = Of(d.LeftHand, d.LeftTurn);
            p.V[3][i] = Of(d.RightHand, d.Swing + (d.Seated ? 2 : 0));
            p.V[4][i] = new Vector4((float)d.Weapon.X, (float)d.Weapon.Y, (float)d.Weapon.Z, (float)d.Weapon.W);
            p.V[5][i] = new Vector4((float)d.Weight, (float)d.Look, (float)d.Nod, f.Tint);
            p.V[6][i] = new Vector4((float)d.FootL, (float)d.FootR, (float)d.Lift, (float)(d.Raise != 0 ? d.Raise : d.Clip));
            p.V[7][i] = new Vector4((float)f.Stance.Bend, (float)f.Stance.Hold, (float)f.Duel.Twist, (float)f.Duel.On);
        }

        private static Vector4 Of(V3 v, double w) => new Vector4((float)v.X, (float)v.Y, (float)v.Z, (float)w);

        /// <summary>插在地上或飛著的箭，沒有動作。</summary>
        public void Add(Matrix4x4 at) => Next(at, out _);

        private Page Next(Matrix4x4 at, out int i)
        {
            int page = n / Most;
            i = n % Most;
            if (page == pages.Count) pages.Add(new Page());
            pages[page].At[i] = at;
            Vector3 p = at.GetColumn(3);
            low = n == 0 ? p : Vector3.Min(low, p);
            high = n == 0 ? p : Vector3.Max(high, p);
            n++;
            return pages[page];
        }

        public void Draw(Material material, bool shadows)
        {
            var bounds = new Bounds((low + high) / 2, high - low + Vector3.one * 12);
            for (int page = 0; page * Most < n; page++)
            {
                Page p = pages[page];
                for (int k = 0; k < Ids.Length; k++) p.Props.SetVectorArray(Ids[k], p.V[k]);
                var how = new RenderParams(material) { matProps = p.Props, worldBounds = bounds, shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true };
                Graphics.RenderMeshInstanced(how, mesh, 0, p.At, Mathf.Min(Most, n - page * Most));
            }
            n = 0;
        }
    }
}
