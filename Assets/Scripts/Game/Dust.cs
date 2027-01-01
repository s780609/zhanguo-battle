using System.Collections.Generic;
using UnityEngine;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>揚塵：車馬奔馳、步兵跑步、衝鋒撞上時揚起來的土；在河裡是水花。</summary>
    internal sealed class Dust
    {
        private const int Most = 420;

        private struct Puff { public Vector3 P, V; public float Age, Life, Size; public bool Wet; }

        private readonly List<Puff> puffs = new List<Puff>();
        private readonly Quads quads;
        private readonly System.Random random = new System.Random();

        public Dust(Transform root) { quads = new Quads(root, "Dust", Kit.Load("Dust"), Most); }

        public void Clear() => puffs.Clear();

        private float Any(float a, float b) => a + (float)random.NextDouble() * (b - a);

        private void Add(Map map, double x, double z, float size, float life, float rise)
        {
            if (puffs.Count >= Most) return;
            bool wet = map.Deep(x, z) > .15;
            puffs.Add(new Puff { P = new Vector3((float)x + Any(-.5f, .5f), (float)map.Surface(x, z) + .25f, -(float)z + Any(-.5f, .5f)), V = new Vector3(Any(-.6f, .6f), wet ? rise * 2.2f : rise, Any(-.6f, .6f)), Life = wet ? life * .4f : life * Any(.7f, 1.2f), Size = wet ? size * .5f : size * Any(.7f, 1.3f), Wet = wet });
        }

        /// <summary>撞上的那一下。</summary>
        public void Burst(Map map, double x, double z)
        {
            for (int i = 0; i < 4; i++) Add(map, x, z, 1.3f, 1.3f, 1.1f);
        }

        /// <summary>dt 是模擬走過的秒數，暫停時是 0。</summary>
        public void Draw(Battle w, Camera cam, Color32 color, float dt)
        {
            Vector3 eye = cam.transform.position;
            if (dt > 0)
                foreach (Man m in w.Men)
                {
                    UnitType t = m.U.T;
                    float rate = t.Cav ? m.V > 3.6 ? t.Big ? 5 : 1.7f : 0 : m.V > 2.3 ? .22f : 0;
                    if (rate == 0 || random.NextDouble() > rate * dt) continue;
                    if ((new Vector3((float)m.X, (float)m.H, -(float)m.Z) - eye).sqrMagnitude > 170 * 170) continue;
                    double back = t.Big ? 2 : t.Cav ? 1 : .2;
                    Add(w.Map, m.X - M.Cos(m.A) * back, m.Z - M.Sin(m.A) * back, t.Big ? 1.5f : t.Cav ? 1.05f : .55f, t.Cav ? 1.9f : 1.1f, t.Cav ? .7f : .35f);
                }
            quads.Clear();
            Vector3 right = cam.transform.right, up = cam.transform.up;
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                Puff p = puffs[i];
                p.Age += dt;
                if (p.Age >= p.Life) { puffs[i] = puffs[puffs.Count - 1]; puffs.RemoveAt(puffs.Count - 1); continue; }
                p.P += p.V * dt;
                p.V = p.Wet ? p.V + Vector3.down * 7 * dt : p.V * (1 - dt * 1.4f);
                puffs[i] = p;
                float k = p.Age / p.Life, size = p.Size * (.45f + k * 1.1f), a = Mathf.Min(1, k * 7) * (1 - k) * (p.Wet ? .75f : .42f);
                Color32 c = p.Wet ? new Color32(235, 242, 245, 255) : color;
                c.a = (byte)(a * 255);
                quads.Add(p.P, right * size, up * size * .8f, c);
            }
            quads.Flush();
        }
    }
}
