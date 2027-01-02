using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>戰場上的軍旗。旗杆在哪裡、旗面往哪邊飄由 Standard 算，樣子在 FlagArt，布上的波浪和花樣由 Flag.shader 畫。</summary>
    internal sealed class FlagView
    {
        private static readonly int Form = Shader.PropertyToID("_Form"), Air = Shader.PropertyToID("_Air");
        private static readonly Dictionary<(string, int, int), Mesh> Staffs = new Dictionary<(string, int, int), Mesh>();
        private static readonly Mesh[] Cloths = new Mesh[2];

        private sealed class Flag
        {
            public Standard S;
            public Transform Staff;
            public MeshRenderer Face;
            public readonly MaterialPropertyBlock Props = new MaterialPropertyBlock();
            /// <summary>每面旗不一樣的數字：波浪錯開、破得不一樣。</summary>
            public float Seed;
        }

        /// <summary>插在城上不動的旗。Drum 是中央旗臺那一面，被佔住就換成攻方的。</summary>
        private sealed class Planted
        {
            public GameObject Box;
            public MeshRenderer Face;
            public readonly MaterialPropertyBlock Props = new MaterialPropertyBlock();
            public float Seed, Beat;
            public bool Drum, Grand;
            public int Side;
            public Fort Fort;
        }

        private readonly Transform root;
        private readonly Material wood = Kit.Load("Lit"), fabric = Kit.Load("Flag");
        private readonly List<Flag> flags = new List<Flag>();
        private readonly List<Planted> planted = new List<Planted>();
        private Battle war;

        public IEnumerable<Standard> Standards { get { foreach (Flag f in flags) yield return f.S; } }

        public FlagView(Transform parent)
        {
            root = new GameObject("Flags").transform;
            root.SetParent(parent, false);
            Kit.Flags();
        }

        private static Mesh Cloth(bool lead)
        {
            int i = lead ? 1 : 0;
            return Cloths[i] != null ? Cloths[i] : Cloths[i] = Kit.Cloth(FlagArt.Cloth(FlagArt.Tails(lead)));
        }

        /// <summary>同一國、一樣長、杆頂一樣的旗杆共用一個模型。主將的杆頂是七根羽毛，所以看羽毛就知道要不要放大。</summary>
        private static Mesh Staff(string state, double length, Emblem mark)
        {
            int plumes = FlagArt.PlumesOf(mark);
            var key = (state, Mathf.RoundToInt((float)length * 100), plumes);
            if (Staffs.TryGetValue(key, out Mesh m) && m != null) return m;
            double big = mark == Emblem.Mask ? FlagArt.Grand : 1;
            return Staffs[key] = Kit.Still(FlagArt.Staff(FlagArt.Of(state), length, FlagArt.Wide * big, FlagArt.High * big, big, plumes));
        }

        public void Muster(Battle w)
        {
            foreach (Flag f in flags) Object.Destroy(f.Staff.gameObject);
            flags.Clear();
            Join(w);
            foreach (Planted p in planted) Object.Destroy(p.Box);
            planted.Clear();
            war = w;
            if (w.Fort != null) Plant(w, w.Fort);
        }

        /// <summary>一張天下：每座城都插旗。換主人或城牆升級就重插。</summary>
        public void Cities(IEnumerable<Fort> all)
        {
            foreach (Planted p in planted) Object.Destroy(p.Box);
            planted.Clear();
            foreach (Fort f in all) Plant(war, f);
        }

        /// <summary>離開的隊伍把旗帶走。</summary>
        public void Part()
        {
            foreach (Flag f in flags) if (!war.Units.Contains(f.S.U)) Object.Destroy(f.Staff.gameObject);
            flags.RemoveAll(f => !war.Units.Contains(f.S.U));
        }

        /// <summary>援軍進場：補上還沒有的旗。</summary>
        public void Join(Battle w)
        {
            foreach (Unit u in w.Units)
            {
                if (flags.Exists(o => o.S.U == u)) continue;
                bool lead = u.General != null;
                Emblem mark = FlagArt.MarkOf(u.Type, lead);
                var f = new Flag { S = new Standard(u) { Land = (x, z) => u.Up ? w.Map.Surface(x, -z) : w.Map.Height(x, -z) }, Seed = flags.Count * 1.7f % 6.28f };
                f.Staff = Kit.Show(root, "Staff", Staff(u.State, f.S.Length, mark), wood, true).transform;
                GameObject cloth = Kit.Show(f.Staff, "Cloth", Cloth(lead), fabric, true);      // 布跟著旗杆走，杆上的橫木才會一直撐在布的上緣
                cloth.transform.localPosition = new Vector3(0, (float)(f.S.Length - FlagArt.Hang), 0);
                cloth.transform.localScale = Vector3.one * (float)(lead ? FlagArt.Grand : 1);
                f.Face = cloth.GetComponent<MeshRenderer>();
                f.Face.shadowCastingMode = ShadowCastingMode.TwoSided;
                Kit.Dress(f.Props, FlagArt.Of(u.State), (u.General ?? w.Sc.Names[u.Side])[0], mark, .84f, .55f);
                f.Props.SetVector(Form, new Vector4((float)FlagArt.Wide, (float)FlagArt.High, (float)FlagArt.Tail, f.Seed));
                flags.Add(f);
            }
        }

        private void Plant(Battle w, Fort fort)
        {
            List<(V3 Foot, bool Grand)> spots = FortArt.Flags(fort);
            for (int i = 0; i < spots.Count; i++)
            {
                var p = new Planted { Seed = i * 2.3f % 6.28f, Drum = i == spots.Count - 1, Grand = spots[i].Grand, Side = -1, Fort = fort };
                p.Box = Kit.Show(root, "Planted", null, wood, true);
                p.Box.transform.localPosition = At(spots[i].Foot);
                GameObject cloth = Kit.Show(p.Box.transform, "Cloth", Cloth(p.Grand), fabric, true);
                cloth.transform.localPosition = new Vector3(0, (float)(Pole - FlagArt.Hang), 0);
                cloth.transform.localScale = Vector3.one * (float)(p.Grand ? FlagArt.Grand : 1);
                p.Face = cloth.GetComponent<MeshRenderer>();
                p.Face.shadowCastingMode = ShadowCastingMode.TwoSided;
                planted.Add(p);
                Raise(p, fort.Holder);
            }
        }

        private const double Pole = 4.85;

        /// <summary>換上這一方的旗。大旗寫主將的姓，小旗寫國名。</summary>
        private void Raise(Planted p, int side)
        {
            if (p.Side == side) return;
            p.Side = side;
            string state = war.Sc.States[side], name = war.Sc.Names[side];
            Emblem mark = FlagArt.MarkOf("dao", p.Grand);
            p.Box.GetComponent<MeshFilter>().sharedMesh = Staff(state, Pole, mark);
            Unit lead = war.Units.Find(u => u.Side == side && u.General != null);
            Kit.Dress(p.Props, FlagArt.Of(state), (p.Grand && lead != null ? lead.General : name)[0], mark, .84f, .55f);
            p.Props.SetVector(Form, new Vector4((float)FlagArt.Wide, (float)FlagArt.High, (float)FlagArt.Tail, p.Seed));
        }

        /// <summary>要在士兵更新之後呼叫，旗杆才會剛好在手上。</summary>
        public void Draw(System.Func<Man, Figure> figure, float dt, float time)
        {
            // 風大致從西往東吹，慢慢偏、一陣一陣的
            float way = Mathf.Sin(time * .11f) * .35f + Mathf.Sin(time * .37f) * .15f, gust = 3.4f + Mathf.Sin(time * .7f) * .8f + Mathf.Sin(time * 1.9f) * .4f;
            foreach (Flag f in flags)
            {
                Standard s = f.S;
                s.Update(figure, dt, time);
                bool on = s.Bearer != null;
                if (f.Staff.gameObject.activeSelf != on) f.Staff.gameObject.SetActive(on);
                if (!on) continue;
                s.Blow(Mathf.Cos(way) * gust, Mathf.Sin(way) * gust, dt);
                Vector3 foot = At(s.Foot), up = At(s.Top) - foot, along = At(s.Out);
                f.Staff.SetPositionAndRotation(foot, Quaternion.LookRotation(Vector3.Cross(along, up), up));      // 模型的 x 是下風處、y 是杆頂
                f.Staff.localScale = Vector3.one * (up.magnitude / (float)s.Length);
                f.Props.SetVector(Air, new Vector4((float)s.Gust, (float)((s.Beat + f.Seed * 2.6) % Standard.Round), (float)s.Fallen, (float)s.Torn));
                f.Face.SetPropertyBlock(f.Props);
            }
            float blow = Mathf.Min(1, gust / 6);
            var lee = Quaternion.LookRotation(Vector3.Cross(new Vector3(Mathf.Cos(way), 0, Mathf.Sin(way)), Vector3.up), Vector3.up);
            foreach (Planted p in planted)
            {
                if (p.Drum) Raise(p, war.Fort == p.Fort && war.Hold > .5 || !war.Open && war.Won == (p.Fort.Holder == 1) ? 1 - p.Fort.Holder : p.Fort.Holder);
                p.Beat = (p.Beat + dt * (2.6f + 4 * blow)) % (float)Standard.Round;
                p.Box.transform.localRotation = lee;
                p.Props.SetVector(Air, new Vector4(blow, (p.Beat + p.Seed * 2.6f) % (float)Standard.Round, 0, 0));
                p.Face.SetPropertyBlock(p.Props);
            }
        }

        private static Vector3 At(V3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
    }
}
