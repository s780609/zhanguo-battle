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

        private readonly Transform root;
        private readonly Material wood = Kit.Load("Lit"), fabric = Kit.Load("Flag");
        private readonly List<Flag> flags = new List<Flag>();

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
            foreach (Unit u in w.Units)
            {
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
        }

        private static Vector3 At(V3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
    }
}
