using System.Collections.Generic;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>飛著的和插在地上的箭。和士兵用同一個著色器、同一種批次畫法。</summary>
    internal sealed class ArrowView
    {
        private const int Most = 500;      // 地上最多留幾支，超過就從最舊的開始收

        private readonly Material material = Kit.Load("Soldier");
        private readonly Dictionary<string, Batch[]> models = new Dictionary<string, Batch[]>();
        private readonly Queue<(Shaft S, string Model)> landed = new Queue<(Shaft, string)>();

        public ArrowView()
        {
            foreach (string name in new[] { "arrow", "bolt" })
                models[name] = Shaft.Load(name, TroopView.Bytes).ConvertAll(l => new Batch(Kit.Moving(Packing.Moving(l[0])))).ToArray();
        }

        public void Clear() => landed.Clear();

        public void Stick(Arrow r)
        {
            landed.Enqueue((Shaft.Stuck(r), Shaft.ModelOf(r.From)));
            if (landed.Count > Most) landed.Dequeue();
        }

        public void Draw(Camera cam, Battle w, float al, bool high)
        {
            Vector3 eye = cam.transform.position;
            double view = 2 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) / Mathf.Max(1, cam.pixelHeight);
            void Add(in Shaft s, string model, double want)
            {
                double far = (new Vector3((float)s.At.X, (float)s.At.Y, (float)s.At.Z) - eye).magnitude;
                s.Frame(far, view, want, out V3 x, out V3 y, out V3 z);
                models[model][Shaft.Detail(far)].Add(new Matrix4x4(Row(x, 0), Row(y, 0), Row(z, 0), Row(s.At, 1)), default, default);
            }
            foreach ((Shaft s, string model) in landed) Add(s, model, 1);
            foreach (Arrow r in w.Arrows) Add(Shaft.Fly(r, M.Clamp((r.T + al * Pace.Dt) / r.Life, 0, 1)), Shaft.ModelOf(r.From), 1.5);      // 飛著的要看得清楚一點
            foreach (Batch[] levels in models.Values) foreach (Batch b in levels) b.Draw(material, high);
        }

        private static Vector4 Row(V3 v, float w) => new Vector4((float)v.X, (float)v.Y, (float)v.Z, w);
    }
}
