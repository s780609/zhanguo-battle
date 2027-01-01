using System;
using System.Collections.Generic;
using System.Linq;
using static Zhanguo.Art.Piece;

namespace Zhanguo.Art
{
    /// <summary>七國配色。Ui 是名牌底色。</summary>
    public struct Palette
    {
        public int Cloth, Dark, Plate, Trim, Ui;

        public static readonly Dictionary<string, Palette> Of = new Dictionary<string, Palette>
        {
            ["qin"] = new Palette { Cloth = 0x3b3b4a, Dark = 0x1e1e28, Plate = 0x5a4a3c, Trim = 0xc8452e, Ui = 0x30303c },
            ["chu"] = new Palette { Cloth = 0x2f9a62, Dark = 0x1a5236, Plate = 0x4a3f2c, Trim = 0xe8c25a, Ui = 0x1f7a4a },
            ["qi"] = new Palette { Cloth = 0x6a63dd, Dark = 0x3a3590, Plate = 0x4a3a34, Trim = 0xf0d08a, Ui = 0x5a56c9 },
            ["yan"] = new Palette { Cloth = 0x2f86cc, Dark = 0x1a4a78, Plate = 0x46403c, Trim = 0xf2ead8, Ui = 0x1f6aa8 },
            ["zhao"] = new Palette { Cloth = 0xdd9f1e, Dark = 0x8a5a10, Plate = 0x4a3a2c, Trim = 0x7c2014, Ui = 0x956506 },
            ["wei"] = new Palette { Cloth = 0xd2422a, Dark = 0x7c2014, Plate = 0x3c2a26, Trim = 0xe0a850, Ui = 0xb32d1c },
            ["han"] = new Palette { Cloth = 0xd9d0bb, Dark = 0x8d8066, Plate = 0x5a4632, Trim = 0x2f7f86, Ui = 0x756a52 },
        };
    }

    /// <summary>零件編號：頂點著色器（Resources/Shaders/Soldier.shader）依它決定怎麼動。LegA、LegB 是馬的對角兩組腿。</summary>
    public static class Part
    {
        public const int Body = 0, LegL = 1, LegR = 2, ArmThrust = 3, LegA = 4, LegB = 5, Wheel = 6, ArmChop = 7, ArmSweep = 8, ArmShoot = 9, ArmOff = 10,
            ShinL = 11, ShinR = 12, Neck = 13, Shield = 14, ShinA = 15, ShinB = 16, TassetL = 17, TassetR = 18, Crossbow = 19,
            Rider = 20, ThighL = 21, ThighR = 22, CalfL = 23, CalfR = 24,      // 騎手的身體和腿，平常跟著馬，倒下時和馬分開
            NuStock = 25, NuString = 26, NuBolt = 27, NuUpper = 28, NuFore = 29,      // 弩兵的弩身、弦、弩矢、上臂、前臂：裝填時各自動，其他時候當作 ArmShoot
            Sleeve = 30;      // 持盾的上臂：結盾牆時跟著舉起來，其他時候當作 Body
    }

    /// <summary>士兵、馬和戰車：全部用方塊和圓柱拼成，正面朝 +x，單位公尺。武卒另外用 Blender 模型，見 ModelFile。</summary>
    public static class Soldiers
    {
        private const double Hip = .9, Knee = .48, Shoulder = 1.42;      // 關節高度（公尺，放大前）
        private const int Skin = 0xd3a074, Hair = 0x1c1514, Wood = 0x6e4a2c, Bronze = 0xc9a24e, Blade = 0xddd3aa, Hemp = 0xa89878, Shoe = 0x1e1a18, Fur = 0xcfc4ae, Leather = 0x5a3a24;

        private enum Plate { None, Light, Heavy, Hide }
        private enum Weapon { Ji, Jian, Long, Nu, BigNu, Bow, Reins }
        private enum Guard { None, Round, Tall, Big }

        /// <summary>各兵種的裝備。Arm 決定出手的動作。</summary>
        private sealed class Kit
        {
            public Plate Plate;
            public Weapon Weapon;
            public Guard Shield;
            public int Arm;
            public bool Quiver, Bare, Fur, Cloak;
        }

        private static readonly Dictionary<string, Kit> Kits = new Dictionary<string, Kit>
        {
            ["ji"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Ji, Arm = Part.ArmThrust },
            ["nu"] = new Kit { Plate = Plate.None, Weapon = Weapon.Nu, Arm = Part.ArmShoot, Quiver = true },
            ["jiji"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Jian, Arm = Part.ArmChop, Shield = Guard.Round },
            ["dao"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Jian, Arm = Part.ArmChop },
            ["dun"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Jian, Arm = Part.ArmChop, Shield = Guard.Tall },
            ["ruishi"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Long, Arm = Part.ArmSweep, Bare = true },
            ["xijia"] = new Kit { Plate = Plate.Hide, Weapon = Weapon.Jian, Arm = Part.ArmChop, Shield = Guard.Big },
            ["jinnu"] = new Kit { Plate = Plate.Light, Weapon = Weapon.BigNu, Arm = Part.ArmShoot, Quiver = true },
            ["qi"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Ji, Arm = Part.ArmThrust },
            ["beidi"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Ji, Arm = Part.ArmThrust, Fur = true },
            ["qishe"] = new Kit { Plate = Plate.None, Weapon = Weapon.Bow, Arm = Part.ArmShoot, Quiver = true },
            ["lead"] = new Kit { Plate = Plate.Heavy, Weapon = Weapon.Jian, Arm = Part.ArmChop, Cloak = true },
            ["driver"] = new Kit { Plate = Plate.Light, Weapon = Weapon.Reins },
        };

        public static MeshData Build(string type, string state, bool lead)
        {
            Palette pal = Palette.Of[state];
            if (type == "che") return Chariot(pal, state);
            if (type != "qi" && type != "beidi" && type != "qishe") return MeshData.Merge(Man(type, pal, state));
            return MeshData.Merge(Horse(pal, Coat(state, lead), true).Concat(Man(type, pal, state, .65, true, lead)));
        }

        /// <summary>馬毛的顏色，主將騎白馬。</summary>
        public static int Coat(string state, bool lead) => lead ? 0xe9e0d0 : state == "yan" ? 0xb9a68c : state == "zhao" ? 0x8a5a30 : state == "wei" ? 0x5b3420 : state == "qin" ? 0x3a2a22 : 0x74492b;

        private static V3 V(double x, double y, double z) => new V3(x, y, z);

        /// <summary>戟：長桿、矛頭、橫出的戈刃、紅纓。</summary>
        private static IEnumerable<Piece> Halberd(double x, double z, double y0, double y1, int part) => new[]
        {
            Rod(V(x, y1, z), V(x, y0, z), .028, .028, Wood, part), Cyl(0, .05, .36, x, y1 + .18, z, Blade, part, 4), Box(.34, .08, .04, x + .2, y1 - .1, z, Blade, part, .15), Box(.07, .22, .04, x + .05, y1 - .22, z, Blade, part),
            Box(.12, .06, .04, x - .08, y1 - .1, z, Blade, part), Cyl(.055, 0, .24, x, y1 - .44, z, 0xb02a1c, part, 5), Cyl(.03, 0, .1, x, y0 + .05, z, Bronze, part, 4),
        };

        /// <summary>劍：從手的位置 h 朝前上方 ang 弧度伸出去。</summary>
        private static IEnumerable<Piece> Sword(V3 h, double ang, double len, int part)
        {
            double dx = Math.Sin(ang), dy = Math.Cos(ang);
            Piece At(double w, double hh, double d, double t, int color) => Box(w, hh, d, h.X + dx * t, h.Y + dy * t, h.Z, color, part, -ang);
            return new[] { At(.05, .2, .05, 0, 0x3a241c), At(.05, .04, .17, .11, Bronze), At(.035, len, .075, .13 + len / 2, Blade) };
        }

        /// <summary>弩：平端在胸前；大弩的弓臂較寬，前端有腳踏環。</summary>
        private static IEnumerable<Piece> Crossbow(int part, bool big, double y)
        {
            double w = big ? .72 : .5;
            var l = new List<Piece> { Box(.8, .07, .07, .54, 1.37, .02, Wood, part), Box(.02, .02, w * 1.7, .74, 1.39, .02, 0xe8e0c8, part) };
            foreach (int s in Sides) l.Add(Box(.07, .05, w, .88, 1.39, .02 + s * w * .47, big ? 0x2f2420 : 0x4a3020, part, 0, s * .32));
            if (big) l.Add(Box(.03, .16, .13, .96, 1.37, .02, Bronze, part));
            foreach (Piece p in l) p.Shape.Move(0, y, 0);
            return l;
        }

        private static readonly int[] Sides = { -1, 1 };

        private static IEnumerable<Piece> Headgear(string state, double y, bool lead)
        {
            int trim = Palette.Of[state].Trim;
            Piece back = Box(.09, .13, .22, -.09, 1.69 + y, 0, Hair), top = Box(.2, .08, .23, -.03, 1.81 + y, 0, Hair);
            if (lead) return new[] { top, back, Box(.11, .15, .12, -.02, 1.91 + y, 0, Bronze), Box(.03, .03, .3, -.02, 1.9 + y, 0, 0xf2ead8), Box(.03, .16, .1, .045, 1.93 + y, 0, trim) };
            switch (state)
            {
                case "qin":      // 偏右的髮髻
                    return new[] { top, back, Ball(.07, -.03, 1.9 + y, .07, Hair), Cyl(.072, .072, .025, -.03, 1.86 + y, .07, trim) };
                case "chu":      // 皮冑、高羽
                    return new[] { Cyl(.09, .15, .13, 0, 1.81 + y, 0, Leather, 0, 7), Cyl(.155, .16, .035, 0, 1.745 + y, 0, trim, 0, 7, 0, 0, 1, true), back, Cyl(0, .04, .46, -.09, 2.08 + y, 0, 0xf2ead8, 0, 4, -.3) };
                case "qi":       // 圓頂冑、護頸
                    return new[] { Ball(.155, 0, 1.77 + y, 0, 0xa88a48, 0, .82), Box(.06, .17, .27, -.13, 1.66 + y, 0, Palette.Of[state].Plate), Cyl(.02, .03, .06, 0, 1.92 + y, 0, trim, 0, 5) };
                case "yan":      // 毛皮帽
                    return new[] { Cyl(.13, .17, .15, 0, 1.81 + y, 0, Fur, 0, 7), Box(.1, .15, .05, -.02, 1.69 + y, .135, Fur), Box(.1, .15, .05, -.02, 1.69 + y, -.135, Fur), back };
                case "zhao":     // 胡服尖帽
                    return new[] { Cyl(0, .15, .3, -.02, 1.92 + y, 0, 0x4a2f1c, 0, 6, .12), Cyl(.155, .16, .05, 0, 1.76 + y, 0, trim), back };
                case "wei":      // 銅冑、馬鬃纓
                    return new[] { Cyl(.075, .14, .12, 0, 1.81 + y, 0, Bronze, 0, 7), Cyl(.145, .15, .035, 0, 1.745 + y, 0, trim, 0, 7, 0, 0, 1, true), Box(.06, .16, .25, -.12, 1.67 + y, 0, Bronze), Cyl(0, .05, .28, -.09, 1.98 + y, 0, 0xb02a1c, 0, 5, -.9) };
                default:         // 韓：平頂皮弁
                    return new[] { Cyl(.14, .125, .13, 0, 1.82 + y, 0, Leather, 0, 7), Cyl(.13, .13, .035, 0, 1.76 + y, 0, trim, 0, 7, 0, 0, 1, true), back };
            }
        }

        /// <summary>人形，持械手在 +z。y 是整個人抬高多少（騎馬、站車上）；seated 是跨坐，腿不動；still 是另一隻手不擺。</summary>
        private static List<Piece> Man(string kind, Palette pal, string state, double y = 0, bool seated = false, bool lead = false, bool still = false)
        {
            Kit k = Kits[lead ? "lead" : kind];
            var l = new List<Piece>();
            bool none = k.Plate == Plate.None, hide = k.Plate == Plate.Hide, heavy = k.Plate == Plate.Heavy;
            int plate = hide ? 0x77714a : pal.Plate, torso = none ? pal.Cloth : plate;
            foreach (int s in Sides)      // 腿：大腿、小腿、鞋
            {
                int th = s < 0 ? Part.LegL : Part.LegR, sh = s < 0 ? Part.ShinL : Part.ShinR;
                if (seated)
                {
                    V3 kn = V(.3, .64 + y, s * .31), ft = V(.26, .2 + y, s * .34);
                    l.Add(Rod(V(0, Hip + y, s * .15), kn, .095, .075, pal.Dark)); l.Add(Rod(kn, ft, .068, .052, Hemp)); l.Add(Box(.24, .08, .11, ft.X + .06, ft.Y, ft.Z, Shoe));
                }
                else
                {
                    double z = s * .105;
                    l.Add(Rod(V(0, Hip + y, z), V(0, Knee + y, z), .095, .074, pal.Dark, th)); l.Add(Rod(V(0, Knee + y, z), V(0, .07 + y, z), .07, .052, Hemp, sh)); l.Add(Box(.25, .08, .11, .05, .04 + y, z, Shoe, sh));
                }
            }
            if (!seated)      // 深衣下襬
            {
                l.Add(Cyl(.2, .285, .44, 0, .82 + y, 0, pal.Cloth, 0, 7, 0, 0, .8));
                l.Add(Cyl(.285, .29, .035, 0, .615 + y, 0, pal.Dark, 0, 7, 0, 0, .8, true).Lit(1.2));
            }
            else l.Add(Cyl(.2, .25, .2, 0, .95 + y, 0, pal.Cloth, 0, 7, 0, 0, .8));
            if (heavy)
            {
                l.Add(Cyl(.215, .265, .15, 0, .96 + y, 0, plate, 0, 7, 0, 0, .82, true));
                l.Add(Cyl(.245, .3, .15, 0, .83 + y, 0, plate, 0, 7, 0, 0, .82, true).Lit(1.35));
                l.Add(Cyl(.3, .305, .03, 0, .752 + y, 0, pal.Trim, 0, 7, 0, 0, .82, true));
            }
            else if (!none) l.Add(Cyl(.21, .26, .17, 0, .95 + y, 0, plate, 0, 7, 0, 0, .82, true).Lit(1.3));
            l.Add(Cyl(.215, .185, .2, 0, 1.36 + y, 0, torso, 0, 7, 0, 0, .74));      // 胸：三段深淺色帶
            l.Add(Cyl(.19, .178, .13, 0, 1.2 + y, 0, torso, 0, 7, 0, 0, .74, true).Lit(none ? .86 : 1.35));
            l.Add(Cyl(.178, .175, .1, 0, 1.09 + y, 0, torso, 0, 7, 0, 0, .74, true));
            l.Add(Cyl(.185, .185, .055, 0, 1.035 + y, 0, pal.Trim, 0, 7, 0, 0, .76, true)); l.Add(Box(.05, .06, .07, .15, 1.035 + y, 0, Bronze));      // 腰帶、帶鉤
            l.Add(Cyl(.09, .2, .07, 0, 1.49 + y, 0, k.Bare ? Skin : pal.Cloth, 0, 6, 0, 0, .74, true)); l.Add(Cyl(.062, .07, .1, 0, 1.56 + y, 0, Skin, 0, 5, 0, 0, 1, true));
            l.Add(Ball(.125, .01, 1.7 + y, 0, Skin, 0, 1.12, .95)); l.Add(Box(.03, .05, .07, .1, 1.6 + y, 0, 0x33241c)); l.AddRange(Headgear(state, y, lead));      // 鬍鬚只用一小塊色塊暗示
            if (k.Fur) { l.Add(Box(.1, .2, .5, -.13, 1.4 + y, 0, Fur)); l.Add(Box(.3, .07, .2, 0, 1.47 + y, .22, Fur)); l.Add(Box(.3, .07, .2, 0, 1.47 + y, -.22, Fur)); }      // 毛皮披肩
            if (k.Cloak)
            {
                l.Add(seated ? Box(.05, .66, .56, -.33, 1.2 + y, 0, pal.Cloth, 0, -.5) : Box(.05, .95, .56, -.2, 1 + y, 0, pal.Cloth, 0, -.13));
                l.Add(seated ? Box(.055, .06, .58, -.485, .92 + y, 0, pal.Trim, 0, -.5) : Box(.055, .06, .58, -.265, .54 + y, 0, pal.Trim, 0, -.13));
            }
            void Arm(int s, V3 elbow, V3 hand, int part, bool bare = false)
            {
                V3 up = V(0, y, 0), e = elbow + up, h = hand + up;
                l.Add(Rod(V(0, Shoulder + y, s * .27), e, .066, .054, bare ? Skin : pal.Cloth, part));
                l.Add(Rod(e, h, .052, .044, bare ? Skin : none ? pal.Cloth : Leather, part));
                l.Add(Box(.085, .085, .085, h.X + .02, h.Y, h.Z, Skin, part));
            }
            foreach (int s in Sides)      // 披膊
            {
                if (none || (k.Bare && s > 0)) continue;
                l.Add(Box(hide ? .26 : .2, .09, .17, 0, 1.455 + y, s * .255, plate, 0, 0, 0, s * .35).Lit(1.3));
                if (heavy) { l.Add(Box(.19, .13, .05, 0, 1.36 + y, s * .33, plate, 0, 0, 0, s * .12)); l.Add(Box(.2, .03, .055, 0, 1.29 + y, s * .34, pal.Trim, 0, 0, 0, s * .12)); }
            }
            int a = k.Arm;
            bool two = a == Part.ArmSweep || a == Part.ArmShoot;
            switch (k.Weapon)
            {
                case Weapon.Ji:
                    Arm(1, V(.06, 1.15, .3), V(.27, 1.08, .32), a);
                    l.AddRange(Halberd(.3, .34, seated ? .25 + y : 0, (seated ? 2.75 : kind == "ji" ? 3.2 : 2.95) + y, a));
                    break;
                case Weapon.Jian:
                    Arm(1, V(.02, 1.14, .31), V(.26, 1.06, .33), a);
                    l.AddRange(Sword(V(.29, 1.08 + y, .33), .5, lead ? .9 : .78, a));
                    break;
                case Weapon.Long:
                    Arm(1, V(.1, 1.2, .3), V(.3, 1.14, .07), a, true); Arm(-1, V(.1, 1.2, -.3), V(.29, 1.1, -.05), a);
                    l.AddRange(Sword(V(.31, 1.12 + y, .01), .44, 1.2, a));
                    break;
                case Weapon.Nu:
                case Weapon.BigNu:
                    Arm(1, V(.05, 1.2, .3), V(.3, 1.31, .1), a); Arm(-1, V(.2, 1.17, -.28), V(.56, 1.29, -.05), a);
                    l.AddRange(Crossbow(a, k.Weapon == Weapon.BigNu, y));
                    break;
                case Weapon.Bow:
                    Arm(-1, V(.3, 1.36, -.26), V(.58, 1.42, -.12), a); Arm(1, V(.02, 1.3, .3), V(.24, 1.42, .08), a);
                    foreach (int s in Sides) l.Add(Box(.04, .56, .05, .57, 1.42 + y + s * .26, -.12, 0x5a2f18, a, s * .28));
                    l.Add(Box(.015, 1.04, .015, .5, 1.42 + y, -.12, 0xe8e0c8, a));
                    break;
                default:      // 御者：雙手握韁
                    Arm(1, V(.1, 1.2, .28), V(.36, 1.2, .12), 0); Arm(-1, V(.1, 1.2, -.28), V(.36, 1.2, -.12), 0);
                    break;
            }
            if (!two && k.Weapon != Weapon.Reins)      // 另一隻手：持盾、握韁，或空著
            {
                if (k.Shield != Guard.None) { Arm(-1, V(.02, 1.15, -.3), V(.24, 1.1, -.3), Part.Shield); AddShield(l, k.Shield, pal, y); }
                else if (seated) Arm(-1, V(.05, 1.15, -.28), V(.3, 1.12, -.12), 0);
                else Arm(-1, V(-.02, 1.14, -.3), V(.13, .93, -.31), still ? 0 : Part.ArmOff);
            }
            if (k.Quiver) { l.Add(Box(.1, .42, .13, -.17, 1.02 + y, .2, Leather, 0, -.25)); l.Add(Box(.07, .1, .1, -.22, 1.27 + y, .2, 0xe8e0c8, 0, -.25)); }
            foreach (Piece o in l)      // 每個零件繞哪個關節轉
            {
                int p = o.Part;
                if (p == 0) continue;
                bool shin = p == Part.ShinL || p == Part.ShinR;
                if (p == Part.LegL || p == Part.ShinL) o.Joint = V(0, Hip + y, -.105);
                else if (p == Part.LegR || p == Part.ShinR) o.Joint = V(0, Hip + y, .105);
                else o.Joint = V(0, Shoulder + y, two ? 0 : p == Part.ArmOff || p == Part.Shield ? -.27 : .27);
                if (shin) o.Knee = Hip - Knee;
            }
            return l;
        }

        private static void AddShield(List<Piece> l, Guard kind, Palette pal, double y)
        {
            const double x = .34, z = -.3;
            const int s = Part.Shield;
            double c = 1.08 + y;
            if (kind == Guard.Tall)
            {
                foreach ((double dz, double ry, double k) in new[] { (-.16, .32, .8), (0, 0, 1), (.16, -.32, .8) }) l.Add(Box(.05, .98, .18, x - Math.Abs(dz) * .28, c, z + dz, pal.Plate, s, 0, ry).Lit(k));
                l.Add(Box(.06, .08, .5, x - .03, c + .505, z, pal.Cloth, s)); l.Add(Box(.06, .08, .5, x - .03, c - .505, z, pal.Cloth, s)); l.Add(Box(.07, .96, .05, x + .012, c, z, pal.Cloth, s)); l.Add(Ball(.07, x + .04, c + .02, z, Bronze, s, 1, .5));
            }
            else if (kind == Guard.Round)
            {
                l.Add(Cyl(.37, .37, .04, x, c + .06, z, pal.Dark, s, 8, Math.PI / 2)); l.Add(Cyl(.3, .3, .05, x + .01, c + .06, z, pal.Cloth, s, 8, Math.PI / 2)); l.Add(Cyl(.09, .12, .07, x + .05, c + .06, z, Bronze, s, 6, Math.PI / 2));
            }
            else
            {
                l.Add(Box(.06, 1.08, .72, x, c - .02, z, 0x8a8558, s)); l.Add(Box(.065, .09, .74, x + .005, c + .5, z, pal.Dark, s)); l.Add(Box(.065, .09, .74, x + .005, c - .54, z, pal.Dark, s));
                l.Add(Box(.07, .9, .07, x + .01, c - .02, z - .2, pal.Cloth, s)); l.Add(Box(.07, .9, .07, x + .01, c - .02, z + .2, pal.Cloth, s)); l.Add(Ball(.09, x + .04, c, z, Bronze, s, 1, .5));
            }
        }

        /// <summary>馬：正面朝 +x。對角的兩條腿同一組（A：左前右後，B：右前左後），腿分上下兩段，跑起來會彎。</summary>
        private static List<Piece> Horse(Palette pal, int coat, bool saddle)
        {
            const int mane = 0x1d1512, neck = Part.Neck;
            var l = new List<Piece>
            {
                Cyl(.27, .29, 1.25, 0, 1.2, 0, coat, 0, 7, Math.PI / 2, 0, 1.12), Ball(.33, .55, 1.23, 0, coat, 0, 1.02, .9), Ball(.34, -.56, 1.25, 0, coat, 0, 1, .95), Rod(V(-.7, 1.4, 0), V(-.92, .72, 0), .07, .03, mane),
                Rod(V(.6, 1.3, 0), V(1.02, 1.98, 0), .22, .13, coat, neck, 6), Box(.5, .2, .2, 1.2, 1.9, 0, coat, neck, -.62), Box(.18, .15, .16, 1.42, 1.72, 0, coat, neck, -.62).Lit(.8),
                Box(.52, .12, .05, .74, 1.74, 0, mane, neck, 1.02), Cyl(0, .04, .11, 1.02, 2.08, .07, coat, neck, 3), Cyl(0, .04, .11, 1.02, 2.08, -.07, coat, neck, 3),
            };
            foreach (Piece p in l) if (p.Part == neck) p.Joint = V(.62, 1.35, 0);
            foreach ((double x, double z, bool a) in new[] { (.5, -.16, true), (-.55, .16, true), (.5, .16, false), (-.55, -.16, false) })
            {
                int up = a ? Part.LegA : Part.LegB, lo = a ? Part.ShinA : Part.ShinB;
                V3 j = V(x, 1.05, z);
                l.Add(Rod(V(x, 1.08, z), V(x, .55, z), x < 0 ? .125 : .105, .062, coat, up).Turn(j));
                l.Add(Rod(V(x, .55, z), V(x, .08, z), .052, .042, coat, lo).Lit(.72).Turn(j, .5));
                l.Add(Box(.12, .09, .11, x + .02, .045, z, 0x1a1412, lo).Turn(j, .5));
            }
            if (!saddle) return l;
            l.Add(Box(.62, .06, .64, 0, 1.53, 0, pal.Cloth)); l.Add(Box(.64, .035, .66, 0, 1.5, 0, pal.Trim));
            foreach (int s in Sides) { l.Add(Box(.5, .3, .03, 0, 1.36, s * .31, pal.Cloth)); l.Add(Box(.52, .045, .035, 0, 1.2, s * .31, pal.Trim)); }
            return l;
        }

        /// <summary>戰車：四馬並駕，輻條車輪，車上有傘蓋和三人（御者、弩手、戟手）。</summary>
        private static MeshData Chariot(Palette pal, string state)
        {
            const double floor = 1.02;
            var l = new List<Piece>();
            foreach (double z in new[] { -1.05, -.36, .36, 1.05 }) foreach (Piece p in Horse(pal, z * z > 1 ? 0x4a2c1c : 0x6e4428, false)) l.Add(p.Shift(2.75, 0, z));
            l.AddRange(new[]
            {
                Box(1.5, .14, 1.7, 0, .95, 0, Wood), Box(.1, .55, 1.7, .72, 1.27, 0, pal.Cloth), Box(1.4, .45, .08, 0, 1.22, .85, pal.Cloth), Box(1.4, .45, .08, 0, 1.22, -.85, pal.Cloth), Box(1.5, .08, .1, 0, 1.48, .86, pal.Trim), Box(1.5, .08, .1, 0, 1.48, -.86, pal.Trim), Box(.12, .08, 1.8, .73, 1.57, 0, pal.Trim),
                Rod(V(.7, .95, 0), V(3.5, 1.5, 0), .06, .05, Wood), Box(.1, .09, 2.6, 3.38, 1.6, 0, pal.Trim), Cyl(.06, .06, 2.5, 0, .72, 0, Bronze, 0, 5, 0, Math.PI / 2), Box(2.75, .015, .015, 2.05, 2, .1, 0x2a1c14, 0, -.13), Box(2.75, .015, .015, 2.05, 2, -.1, 0x2a1c14, 0, -.13),
                Rod(V(-.5, floor, 0), V(-.5, 3.25, 0), .03, .03, Wood), Cyl(0, .95, .3, -.5, 3.3, 0, pal.Cloth, 0, 8), Cyl(.95, .97, .05, -.5, 3.13, 0, pal.Trim, 0, 8, 0, 0, 1, true),      // 傘蓋
            });
            foreach (int s in Sides)      // 車輪：輪圈、八根輻條、轂
            {
                double z = s * 1.12;
                V3 j = V(0, .72, z);
                l.Add(new Piece { Shape = Shape.Torus(.67, .05, 4, 12).Move(0, .72, z), Color = 0x3a2418, Part = Part.Wheel, Joint = j });
                l.Add(Cyl(.1, .1, .16, 0, .72, z, Bronze, Part.Wheel, 6, 0, Math.PI / 2).Turn(j));
                for (int a = 0; a < 4; a++) l.Add(Box(.06, 1.3, .05, 0, .72, z, 0x8a5c34, Part.Wheel, a * Math.PI / 4).Turn(j));
            }
            foreach ((string kind, double x, double z) in new[] { ("driver", .32, 0.0), ("nu", -.15, -.5), ("ji", -.2, .5) })
                foreach (Piece p in Man(kind, pal, state, still: true))
                {
                    if (p.Part == Part.LegL || p.Part == Part.LegR || p.Part == Part.ShinL || p.Part == Part.ShinR) { p.Part = 0; p.Joint = default; p.Knee = 0; }
                    l.Add(p.Shift(x, floor, z));
                }
            return MeshData.Merge(l);
        }
    }
}
