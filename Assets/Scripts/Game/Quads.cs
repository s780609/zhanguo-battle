using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zhanguo.Game
{
    /// <summary>每幀重建的一堆四邊形：腳下圓斑、選取圈、火光。全部合成一個模型，一次畫完。</summary>
    internal sealed class Quads
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 P;
            public Color32 C;
            public Vector3 Uv;
        }

        private readonly Corner[] v;
        private readonly Mesh mesh;
        private int n;

        public Quads(Transform parent, string name, Material material, int most)
        {
            v = new Corner[most * 4];
            mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(v.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3));
            mesh.SetIndexBufferParams(most * 6, IndexFormat.UInt32);
            var ix = new uint[most * 6];
            for (uint i = 0; i < most; i++)
            {
                uint o = i * 6, q = i * 4;
                ix[o] = q; ix[o + 1] = q + 1; ix[o + 2] = q + 2; ix[o + 3] = q; ix[o + 4] = q + 2; ix[o + 5] = q + 3;
            }
            mesh.SetIndexBufferData(ix, 0, 0, ix.Length);
            mesh.subMeshCount = 1;
            Kit.Show(parent, name, mesh, material);
            Flush();
        }

        public void Clear() => n = 0;

        /// <summary>中心 p，兩個半軸 a、b。inner 是環的內徑比例，0 是實心。</summary>
        public void Add(Vector3 p, Vector3 a, Vector3 b, Color32 c, float inner = 0)
        {
            if (n + 4 > v.Length) return;
            v[n++] = new Corner { P = p - a - b, C = c, Uv = new Vector3(-1, -1, inner) };
            v[n++] = new Corner { P = p - a + b, C = c, Uv = new Vector3(-1, 1, inner) };
            v[n++] = new Corner { P = p + a + b, C = c, Uv = new Vector3(1, 1, inner) };
            v[n++] = new Corner { P = p + a - b, C = c, Uv = new Vector3(1, -1, inner) };
        }

        /// <summary>一段帶子：a 是一端的內外兩點，b 是另一端。只有兩側的邊淡出，一段接一段看不出接縫。</summary>
        public void Strip(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Color32 c)
        {
            if (n + 4 > v.Length) return;
            v[n++] = new Corner { P = a0, C = c, Uv = new Vector3(0, -1, 0) };
            v[n++] = new Corner { P = a1, C = c, Uv = new Vector3(0, 1, 0) };
            v[n++] = new Corner { P = b1, C = c, Uv = new Vector3(0, 1, 0) };
            v[n++] = new Corner { P = b0, C = c, Uv = new Vector3(0, -1, 0) };
        }

        public void Flush()
        {
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            if (n > 0) mesh.SetVertexBufferData(v, 0, 0, n, 0, quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, n / 4 * 6) { vertexCount = n, bounds = Everywhere }, quiet);
            mesh.bounds = Everywhere;
        }

        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 8000);
    }
}
