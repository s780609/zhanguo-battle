using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Zhanguo.Art;

namespace Zhanguo.Game
{
    /// <summary>
    /// 鏡頭腳下的密草（Art/Carpet.cs）。附近缺哪一塊就在背景算哪一塊，一幀最多上傳一塊；走遠的丟掉。
    /// </summary>
    internal sealed class CarpetView
    {
        private const int Busy = 3;      // 同時算幾塊

        private sealed class Tile { public Task<Vtx[]> Work; public Mesh Mesh; public GameObject Object; }

        private readonly Material[] mats = { Kit.Load("Carpet0"), Kit.Load("Carpet1") };
        private readonly Dictionary<(int X, int Z, int Layer), Tile> tiles = new Dictionary<(int X, int Z, int Layer), Tile>();
        private readonly List<(int X, int Z, int Layer)> gone = new List<(int X, int Z, int Layer)>();
        private readonly Transform root;
        private readonly FieldArt art;

        public CarpetView(Transform parent, FieldArt art)
        {
            this.art = art;
            root = new GameObject("Carpet").transform;
            root.SetParent(parent, false);
        }

        /// <summary>換地圖時整張丟掉。物件跟著上層一起消失，這裡只清模型。</summary>
        public void Drop()
        {
            foreach (Tile t in tiles.Values) if (t.Mesh != null) Object.Destroy(t.Mesh);
            tiles.Clear();
        }

        /// <summary>鏡頭離這一塊最近的地方多遠。</summary>
        private static float Away(Vector3 eye, float high, int x, int z)
        {
            const float half = Carpet.Size / 2f;
            float dx = Mathf.Max(0, Mathf.Abs(eye.x - (x * Carpet.Size + half)) - half), dz = Mathf.Max(0, Mathf.Abs(-eye.z - (z * Carpet.Size + half)) - half);
            return Mathf.Sqrt(dx * dx + dz * dz + high * high);
        }

        public void Follow(Vector3 eye, bool on)
        {
            float high = Mathf.Max(0, eye.y - (float)art.Rise(eye.x, -eye.z) - 2);
            int busy = 0;
            bool sent = false;
            gone.Clear();
            foreach (KeyValuePair<(int X, int Z, int Layer), Tile> pair in tiles)
            {
                var (x, z, layer) = pair.Key;
                Tile t = pair.Value;
                if (t.Work != null && !t.Work.IsCompleted) { busy++; continue; }
                if (!on || Away(eye, high, x, z) > (float)Carpet.Range[layer].To + Carpet.Size) { gone.Add(pair.Key); continue; }
                if (t.Work == null || sent) continue;
                Vtx[] v = t.Work.GetAwaiter().GetResult();
                t.Work = null;
                if (v.Length == 0) continue;      // 路上、水裡，一根都沒有
                t.Mesh = Kit.Still(new Block(v));
                t.Object = Kit.Show(root, "Carpet", t.Mesh, mats[layer]);
                sent = true;
            }
            foreach (var key in gone)
            {
                Tile t = tiles[key];
                if (t.Object != null) Object.Destroy(t.Object);
                if (t.Mesh != null) Object.Destroy(t.Mesh);
                tiles.Remove(key);
            }
            for (; on && busy < Busy; busy++) if (!Start(eye, high)) return;
        }

        /// <summary>挑最近、還沒有的一塊開始算。都有了就回傳 false。</summary>
        private bool Start(Vector3 eye, float high)
        {
            (int X, int Z, int Layer) want = default;
            float best = float.MaxValue;
            for (int layer = 0; layer < mats.Length; layer++)
            {
                float far = (float)Carpet.Range[layer].To;
                if (high > far) continue;
                int cx = Mathf.FloorToInt(eye.x / Carpet.Size), cz = Mathf.FloorToInt(-eye.z / Carpet.Size), n = Mathf.CeilToInt(far / Carpet.Size);
                for (int x = cx - n; x <= cx + n; x++)
                    for (int z = cz - n; z <= cz + n; z++)
                    {
                        float d = Away(eye, high, x, z);
                        if (d > far || d >= best || tiles.ContainsKey((x, z, layer))) continue;
                        best = d; want = (x, z, layer);
                    }
            }
            if (best == float.MaxValue) return false;
            tiles[want] = new Tile { Work = Task.Run(() => Carpet.Tile(art, want.X, want.Z, want.Layer)) };
            return true;
        }
    }
}
