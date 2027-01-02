using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>攻城戰裡會動的東西：城門、雲梯、衝車。擺在哪裡由 FortArt 算；不會動的城牆和房子在 FieldView。</summary>
    internal sealed class FortView
    {
        /// <summary>多近換成精細的模型、多近用中等的。</summary>
        public const float Fine = 55, Plain = 170;

        private sealed class Piece { public GameObject Box; public MeshFilter Mesh; public string Part; public bool Flip; public int Level = -1; }

        private static readonly Dictionary<(string, bool), Mesh[]> Meshes = new Dictionary<(string, bool), Mesh[]>();

        private readonly Transform root;
        private readonly Material lit = Kit.Load("Lit");
        private readonly List<Piece> pieces = new List<Piece>();
        private readonly Dictionary<Engine, (double X, double Z, double A, double Swing)> was = new Dictionary<Engine, (double, double, double, double)>();
        private Battle w;
        private int tick;
        /// <summary>一張天下裡所有的城；沒有在攻防的，城門都開著。</summary>
        private List<Fort> cities;
        private static readonly Gate Ajar = new Gate(1) { Seized = true, Open = 1 };

        public FortView(Transform parent)
        {
            root = new GameObject("Fort").transform;
            root.SetParent(parent, false);
        }

        /// <summary>換一場。零件先做好網格，第一次用到時才不會卡一下。</summary>
        /// <summary>現在畫的是不是這座正在攻防的城。</summary>
        public bool Shows(Fort f) => active == f;
        private Fort active;

        public void Muster(Battle battle, List<Fort> all = null)
        {
            w = battle;
            cities = all;
            active = battle.Fort;
            was.Clear();
            tick = -1;
            root.gameObject.SetActive(w.Fort != null || all != null);
            if (all != null)
            {
                foreach (string part in new[] { "siege-leaf", "siege-leafworn", "siege-gatewreck", "siege-ram", "siege-ramlog", "siege-ramrope", "siege-laddercart", "siege-ladder1", "siege-ladder2", "siege-ladder3" }) Of(part, false);
                Of("siege-leaf", true); Of("siege-leafworn", true);
            }
            if (w.Fort == null) return;
            foreach (string part in new[] { "siege-leaf", "siege-leafworn", "siege-gatewreck" }.Concat(w.Engines.Select(e => e.Ram).Distinct().SelectMany(ram =>
                ram ? new[] { "siege-ram", "siege-ramlog", "siege-ramrope" } : new[] { "siege-laddercart", "siege-ladder" + w.Fort.Level })))
            {
                Of(part, false);
                if (part.StartsWith("siege-leaf")) Of(part, true);
            }
        }

        private static Mesh[] Of(string part, bool flip)
        {
            if (!Meshes.TryGetValue((part, flip), out Mesh[] m)) Meshes[(part, flip)] = m = FortArt.Load(part, flip, Kit.Bytes).Select(l => Kit.Still(l)).ToArray();
            return m;
        }

        /// <summary>al 是兩步模擬之間的位置。</summary>
        public void Draw(double al, Vector3 eye, bool high)
        {
            if (w == null || w.Fort == null && cities == null) return;
            int n = 0;
            if (cities != null) foreach (Fort f in cities) if (f != w.Fort) foreach (FortArt.Moved m in FortArt.Doors(f, Ajar, 0)) Put(n++, m, eye, high);
            if (w.Fort == null) { Rest(n); return; }
            double since = w.T - w.Gate.Struck;
            double shake = since < .5 ? Math.Sin(since * 42) * .03 * (1 - since / .5) : 0;
            foreach (FortArt.Moved m in FortArt.Doors(w.Fort, w.Gate, shake)) Put(n++, m, eye, high);
            bool next = tick != w.Tick;
            foreach (Engine e in w.Engines)
            {
                if (!was.TryGetValue(e, out var p) || next) was[e] = p = last.TryGetValue(e, out var q) ? q : (e.X, e.Z, e.A, e.Swing);
                if (next) last[e] = (e.X, e.Z, e.A, e.Swing);
                double x = M.Mix(p.X, e.X, al), z = M.Mix(p.Z, e.Z, al), a = p.A + M.AngDiff(e.A - p.A) * al;
                double was0 = e.Swing;
                e.Swing = M.Mix(p.Swing, was0, al);
                foreach (FortArt.Moved m in FortArt.Machine(e, w.Fort.Level, x, z, a, w.Map.Height(x, z))) Put(n++, m, eye, high);
                e.Swing = was0;
            }
            tick = w.Tick;
            Rest(n);
        }

        private void Rest(int n) { for (int i = n; i < pieces.Count; i++) if (pieces[i].Box.activeSelf) pieces[i].Box.SetActive(false); }

        private readonly Dictionary<Engine, (double X, double Z, double A, double Swing)> last = new Dictionary<Engine, (double, double, double, double)>();

        private void Put(int i, FortArt.Moved m, Vector3 eye, bool high)
        {
            if (i == pieces.Count)
            {
                GameObject o = Kit.Show(root, "Piece", null, lit, true);
                pieces.Add(new Piece { Box = o, Mesh = o.GetComponent<MeshFilter>() });
            }
            Piece p = pieces[i];
            var at = new Vector3((float)m.X, (float)m.Y, (float)m.Z);
            float d = (eye - at).magnitude * (high ? 1 : 2);
            int level = d < Fine ? 0 : d < Plain ? 1 : 2;
            if (p.Part != m.Part || p.Flip != m.Flip || p.Level != level)
            {
                Mesh[] all = Of(m.Part, m.Flip);
                p.Mesh.sharedMesh = all[Math.Min(level, all.Length - 1)];
                p.Part = m.Part; p.Flip = m.Flip; p.Level = level;
            }
            p.Box.transform.SetPositionAndRotation(at, Quaternion.Euler(0, (float)m.Yaw * Mathf.Rad2Deg, 0) * Quaternion.Euler(0, 0, (float)m.Roll * Mathf.Rad2Deg));
            if (!p.Box.activeSelf) p.Box.SetActive(true);
        }
    }
}
