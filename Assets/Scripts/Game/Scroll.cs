using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using Zhanguo.Art;

namespace Zhanguo.Game
{
    /// <summary>
    /// 主選單的竹簡：最右邊一塊題板，簡從捲筒裡往左一支一支攤開，一支一個選項；捲筒上掛著兩塊木籤，是音效和音樂的開關。
    /// 圖和字都在 ScrollSheet 那一張，攤開時每樣東西在哪裡由 Unroll 算，這裡只負責畫、滑鼠和鍵盤。
    /// </summary>
    internal sealed class Scroll : VisualElement
    {
        // 介面座標。整卷擺在畫面正中間；畫面高 860 剛好放滿，再高就上下置中
        private const float Wide = 900, High = 860, Top = 40, BoardLeft = Wide - 26 - 156, Edge = BoardLeft - 5, Pitch = (float)Unroll.Pitch, SlipHigh = (float)ScrollSheet.SlipHigh, Radius = (float)Unroll.Radius;
        private const float Rise = 14;      // 指到的那支往上抽多少
        private static readonly Color Ink = Kit.Hex(0x1e130b, .93f), Red = Kit.Hex(0x961c0e, .96f), Rest = new Color(.87f, .87f, .87f), Lit = new Color(1, .985f, .93f), Night = new Color(0, 0, 0, 1);

        /* ---- 圖 ---- */

        private static Task<byte[]> opening;
        private static Texture2D sheet;

        /// <summary>開遊戲就在背景把圖解開。</summary>
        public static void Warm()
        {
            if (sheet != null || opening != null) return;
            byte[] file = Resources.Load<TextAsset>("Art/" + ScrollSheet.File).bytes;
            opening = Task.Run(() => ScrollSheet.Open(file));
        }

        /// <summary>竹簡的圖，白樹上的字也在裡面。</summary>
        public static Texture2D Art()
        {
            if (sheet != null) return sheet;
            Warm();
            sheet = new Texture2D(ScrollSheet.SizeX, ScrollSheet.SizeY, TextureFormat.DXT5, ScrollSheet.Levels, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.6f };
            sheet.LoadRawTextureData(opening.Result);
            sheet.Apply(false, true);
            opening = null;
            return sheet;
        }

        /// <summary>圖上的一塊，換成貼圖座標。</summary>
        public static Rect Uv(ScrollSheet.Cell c) => new Rect(c.X / (float)ScrollSheet.SizeX, 1 - (c.Y + c.H) / (float)ScrollSheet.SizeY, c.W / (float)ScrollSheet.SizeX, c.H / (float)ScrollSheet.SizeY);

        /* ---- 一卷竹簡 ---- */

        /// <summary>一支簡。Do 是空的就只是文章，不能點。</summary>
        private sealed class Reed { public ScrollSheet.Strip Strip; public Action Do; public VisualElement Hit, Body; public Image Wood, Ink, Seal; public float Lift, Press = -1; }

        private sealed class Tag { public Button Box; public Image Art; public float X, Y, Angle, Speed; public bool Over; }

        private readonly Texture2D art;
        private readonly Func<int, bool> on;
        private readonly Action<string> sound;
        private readonly VisualElement row, box;
        private readonly Quilt shade, cords, roll;
        private readonly Tag[] tags = new Tag[2];
        private readonly List<Reed> reeds = new List<Reed>();
        private readonly Rolling rolling = new Rolling(before);
        private static bool before;      // 已經攤開過一次了
        private (string Id, Action Do)[] next;
        private Reed picked;
        private float middle, pace, slide;
        private bool shut, begun, placed;

        /// <summary>on、flip 是兩個開關現在的樣子和按下去做什麼（0 音效、1 音樂）。</summary>
        public Scroll(Func<int, bool> on, Action<int> flip, Action<string> sound)
        {
            art = Art(); this.on = on; this.sound = sound;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            Add(new Quilt(art, q =>      // 背後壓暗，竹簡才跳得出來
            {
                float c = layout.width / 2;
                q.Plain(c - 620, 0, 300, layout.height, Tone(0), Tone(.46f));
                q.Plain(c - 320, 0, 640, layout.height, Tone(.46f), Tone(.46f));
                q.Plain(c + 320, 0, 300, layout.height, Tone(.46f), Tone(0));
            }));

            box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = Length.Percent(50); box.style.marginLeft = -Wide / 2;
            box.style.width = Wide;
            box.style.top = Length.Percent(50); box.style.marginTop = -High / 2;
            box.style.height = High;
            Add(box);
            box.Add(shade = new Quilt(art, q => q.Shadow(middle - Radius - 8, Top + 26, Edge - middle + Radius + 158, SlipHigh, 26, .62f)));
            box.Add(row = new VisualElement { pickingMode = PickingMode.Ignore });
            Fill(row);
            box.Add(cords = new Quilt(art, Bind));
            Image board = Picture(ScrollSheet.Board);
            Place(board, BoardLeft, 24, 156, 812);
            box.Add(board);
            box.Add(roll = new Quilt(art, Coil));
            for (int i = 0; i < tags.Length; i++)
            {
                int k = i;
                var t = tags[k] = new Tag { X = k == 0 ? 31 : -31, Y = Top + (float)Unroll.Cords[1] + (k == 0 ? 2 : 14) };
                t.Box = new Button(() => { flip(k); Paint(k); t.Speed += 90; this.sound("reed"); }) { focusable = false };
                Bare(t.Box);
                float w = ScrollSheet.Tag(0, true).W * .4286f, h = ScrollSheet.Tag(0, true).H * .4286f;
                Place(t.Box, -w / 2, t.Y, w, h);
                t.Box.style.transformOrigin = new TransformOrigin(Length.Percent(50), 0);
                t.Box.Add(new Quilt(art, q => q.Shadow(0, h * .22f, w - 3, h * .78f, 5, .55f)));
                t.Art = Picture(ScrollSheet.Tag(k, true));
                Fill(t.Art);
                t.Box.Add(t.Art);
                t.Box.RegisterCallback<PointerEnterEvent>(_ => { t.Over = true; t.Speed += 46; Paint(k); });
                t.Box.RegisterCallback<PointerLeaveEvent>(_ => { t.Over = false; Paint(k); });
                box.Add(t.Box);
                Paint(k);
            }
            Arrange();
        }

        /// <summary>捲完了，不會再動。</summary>
        public bool Gone => shut && rolling.Share <= 0;
        /// <summary>全攤開了，可以按。</summary>
        public bool Open => rolling.Open && next == null;

        /// <summary>寫上這幾支，從右邊排起。已經攤著別的，就先捲起來再換。</summary>
        public void Write((string Id, Action Do)[] strips)
        {
            Pick(null);
            if (!begun) { Lay(strips); return; }
            next = strips;
            rolling.Up();
            sound("scroll_up");
        }

        /// <summary>捲起來就不再攤開，換到別的頁面時用。</summary>
        public void Close()
        {
            Pick(null);
            next = null;
            shut = true;
            rolling.Up();
        }

        /// <summary>每幀。go 是可以開始攤了（還被切換畫面遮著的時候先等著）。</summary>
        public void Step(float dt, bool go)
        {
            float was = middle;
            if (go && !(shut && rolling.Share <= 0))
            {
                if (!begun) { begun = before = true; sound("scroll_open"); }
                double share = rolling.Share;
                if (rolling.Step(dt) && next != null) { Lay(next); next = null; sound("scroll_open"); }
                if (rolling.Share != share) Arrange();
            }
            float want0 = Wide / 2 - Centre(next?.Length ?? reeds.Count);      // 每一篇長短不同，都要在正中間
            slide = !placed ? want0 : Mathf.Lerp(slide, want0, Mathf.Min(1, dt * 9));
            placed = true;
            box.style.translate = new Translate(slide, 0);
            Swing(dt, dt > 0 ? (middle - was) / dt : 0);
            foreach (Reed r in reeds)
            {
                float want = r == picked ? 1 : 0;
                if (r.Lift != want) { r.Lift = Mathf.MoveTowards(r.Lift, want, dt / .13f); Raise(r); }
                if (r.Press < 0 || r.Press >= 1) continue;
                r.Press = Mathf.Min(1, r.Press + dt / .11f);      // 印從上面蓋下來
                float k = 1 + .7f * (1 - r.Press) * (1 - r.Press);
                r.Seal.style.scale = new Scale(new Vector2(k, k));
                r.Seal.style.opacity = Mathf.Min(1, r.Press * 2);
            }
        }

        /// <summary>鍵盤往左（1）、往右（-1）換一支。</summary>
        public void Move(int step)
        {
            List<Reed> can = reeds.Where(r => r.Do != null).ToList();
            if (!Open || can.Count == 0) return;
            int i = can.IndexOf(picked);
            Pick(can[i < 0 ? step > 0 ? 0 : can.Count - 1 : (i + step + can.Count) % can.Count]);
        }

        /// <summary>選現在這支。</summary>
        public void Enter() { if (picked != null) Choose(picked); }

        /// <summary>按下寫著這一項的那支。</summary>
        public void Press(string id) => Choose(reeds.First(r => r.Strip.Id == id));

        /* ---- 簡 ---- */

        private void Lay((string Id, Action Do)[] strips)
        {
            row.Clear();
            reeds.Clear();
            picked = null;
            for (int i = 0; i < strips.Length; i++)
            {
                var r = new Reed { Strip = ScrollSheet.Strips.First(s => s.Id == strips[i].Id), Do = strips[i].Do };
                r.Hit = r.Do == null ? new VisualElement() : new Button(() => Choose(r)) { focusable = false };
                Bare(r.Hit);
                Place(r.Hit, Edge - Pitch * (i + 1) + 2, Top, Pitch - 4, SlipHigh);
                r.Hit.Add(r.Body = new VisualElement { pickingMode = PickingMode.Ignore });      // 動的是裡面，點的範圍不動，游標停在最底下時才不會一直抽上抽下
                Fill(r.Body);
                r.Body.Add(new Quilt(art, q => q.Shadow(0, 7, Pitch - 6, SlipHigh - 2, 5, .5f)));
                foreach (Image e in new[] { r.Wood = Picture(ScrollSheet.Front(r.Strip.Front)), r.Ink = Picture(ScrollSheet.Ink(r.Strip.Id)) }) { Fill(e); r.Body.Add(e); }
                if (r.Do != null)
                {
                    r.Body.Add(r.Seal = Picture(ScrollSheet.Seal));
                    Place(r.Seal, 3, 636, 54, 54);
                    r.Seal.style.rotate = new Rotate(-6 + i * 5 % 11);
                    r.Seal.style.opacity = 0;
                    r.Hit.RegisterCallback<PointerEnterEvent>(_ => Pick(r));
                    r.Hit.RegisterCallback<PointerLeaveEvent>(_ => { if (picked == r) Pick(null); });
                }
                row.Add(r.Hit);
                reeds.Add(r);
                Raise(r);
            }
            Arrange();
        }

        private void Pick(Reed r)
        {
            if (r == picked || r != null && r.Press >= 0) return;
            picked = r;
            if (r != null) sound("reed");
        }

        private void Choose(Reed r)
        {
            if (r.Press >= 0 || next != null || shut) return;
            r.Press = 0;
            sound("reed_pick");
            r.Do();
        }

        private void Raise(Reed r)
        {
            float k = Mathf.SmoothStep(0, 1, r.Lift);
            r.Body.style.translate = new Translate(0, -Rise * k);
            r.Wood.tintColor = Color.Lerp(Rest, Lit, k);
            Color c = Color.Lerp(Ink, Red, k);
            r.Ink.tintColor = c;
        }

        /// <summary>攤開 n 支以後，整卷的正中間在哪裡。</summary>
        private static float Centre(int n) => (BoardLeft + 156 + Edge - (float)Unroll.Middle(Unroll.Length(n, 1)) - Radius) / 2;

        /// <summary>照攤開多少，把該出現的簡、編繩、捲筒擺好。</summary>
        private void Arrange()
        {
            double length = Unroll.Length(reeds.Count, rolling.Eased);
            middle = Edge - (float)Unroll.Middle(length);
            for (int i = 0; i < reeds.Count; i++)
            {
                Reed r = reeds[i];
                r.Hit.visible = Unroll.Shows(i, length);
                r.Hit.pickingMode = r.Do != null && !shut && next == null && (i + 1) * Unroll.Pitch <= length + 1 ? PickingMode.Position : PickingMode.Ignore;
            }
            shade.MarkDirtyRepaint();
            cords.MarkDirtyRepaint();
            roll.MarkDirtyRepaint();
            foreach (Tag t in tags) Hang(t);
        }

        /* ---- 編繩和捲筒 ---- */

        /// <summary>三道編繩：每支簡一格，最右邊多一小段伸到題板底下。</summary>
        private void Bind(Quilt q)
        {
            ScrollSheet.Cell c = ScrollSheet.Cord;
            float k = c.W / (float)ScrollSheet.Knots, h = c.H / 2f;
            double length = Unroll.Length(reeds.Count, rolling.Eased);
            foreach (double cord in Unroll.Cords)
            {
                float y = Top + (float)cord - h / 2;
                q.Put(c.X + c.W, c.Y, c.X + c.W + 12, c.Y + c.H, Edge, y, 6, h, Color.white, Color.white);
                for (int i = 0; Unroll.Shows(i, length); i++)
                {
                    float u = c.X + (ScrollSheet.Knots - 1 - i % ScrollSheet.Knots) * k;
                    q.Put(u, c.Y, u + k, c.Y + c.H, Edge - Pitch * (i + 1), y, Pitch, h, Color.white, Color.white);
                }
            }
        }

        /// <summary>還捲著的那一段：一圈簡背，從左邊受光，影子落在右邊攤平的簡上。</summary>
        private void Coil(Quilt q)
        {
            double length = Unroll.Length(reeds.Count, rolling.Eased);
            q.Plain(middle + 10, Top + 4, Radius + 34, SlipHigh - 8, Tone(.62f), Tone(0));
            q.Plain(middle - Radius + 4, Top + 4, Radius * 2 - 8, SlipHigh - 8, new Color(.07f, .035f, .015f, 1), new Color(.03f, .015f, .005f, 1));
            foreach (Unroll.Face f in Unroll.Faces(length))
            {
                float x = middle + (float)f.Left, w = (float)(f.Right - f.Left);
                if (w < 1.5f) continue;
                int uneven = new[] { 0, 3, -2, 2, -3, 1, -1, 2, 0, -2 }[f.Stave % 10];      // 簡沒有對得很齊
                ScrollSheet.Cell b = ScrollSheet.Back(f.Stave), c = ScrollSheet.Cord;
                Color Shaded(double k) { float l = Mathf.Min(1, (float)k * .92f); return new Color(l, l, l, 1); }
                Color from = Shaded(f.From), to = Shaded(f.To);
                q.Put(b.X + 21, b.Y, b.X + b.W - 21, b.Y + b.H, x + .8f, Top + uneven, w - 1.6f, SlipHigh, from, to);
                float k = c.W / (float)ScrollSheet.Knots, u = c.X + f.Stave % ScrollSheet.Knots * k, h = c.H / 2f;
                foreach (double cord in Unroll.Cords) q.Put(u, c.Y, u + k, c.Y + c.H, x, Top + (float)cord - h / 2, w, h, from, to);
            }
        }

        /* ---- 木籤 ---- */

        private void Paint(int k)
        {
            Tag t = tags[k];
            t.Art.uv = Uv(ScrollSheet.Tag(k, on(k)));
            t.Art.tintColor = t.Over ? Color.white : new Color(.9f, .9f, .9f);
            t.Art.MarkDirtyRepaint();
        }

        private void Hang(Tag t)
        {
            t.Box.style.translate = new Translate(middle + t.X, 0);
            t.Box.style.rotate = new Rotate(t.Angle);
        }

        /// <summary>捲筒一動，掛著的木籤就慢半拍地晃。speed 是捲筒每秒走多遠，往左是負的。</summary>
        private void Swing(float dt, float speed)
        {
            pace = Mathf.Lerp(pace, speed, Mathf.Min(1, dt * 14));
            foreach (Tag t in tags)
            {
                float want = Mathf.Clamp(pace * .02f, -13, 13);
                if (Mathf.Abs(t.Angle - want) < .03f && Mathf.Abs(t.Speed) < .3f) continue;
                for (float left = dt; left > 0; left -= .01f)
                {
                    float s = Mathf.Min(.01f, left);
                    t.Speed += ((want - t.Angle) * 85 - t.Speed * 4.2f) * s;
                    t.Angle += t.Speed * s;
                }
                Hang(t);
            }
        }

        /* ---- 小工具 ---- */

        private static Color Tone(float a) { Color c = Night; c.a = a; return c; }

        private Image Picture(ScrollSheet.Cell c) => new Image { image = art, uv = Uv(c), pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };

        private static void Place(VisualElement e, float x, float y, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.left = x; e.style.top = y; e.style.width = w; e.style.height = h;
        }

        private static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.right = e.style.top = e.style.bottom = 0;
        }

        /// <summary>去掉按鈕原本的底色、框線和留白。</summary>
        private static void Bare(VisualElement e)
        {
            e.style.backgroundColor = Color.clear;
            e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = 0;
            e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = 0;
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = 0;
        }

        /// <summary>用那張圖拼出來的一塊畫面：重畫時把四邊形一塊一塊排好，一次交出去。</summary>
        private sealed class Quilt : VisualElement
        {
            private readonly Texture2D art;
            private readonly Action<Quilt> paint;
            private readonly List<Vertex> points = new List<Vertex>();

            public Quilt(Texture2D art, Action<Quilt> paint)
            {
                this.art = art; this.paint = paint;
                pickingMode = PickingMode.Ignore;
                Fill(this);
                generateVisualContent += Draw;
            }

            /// <summary>圖上 u0 v0 到 u1 v1（像素，從左上角量）那一塊，畫到 x y w h。a、b 是左右兩邊染的顏色。</summary>
            public void Put(float u0, float v0, float u1, float v1, float x, float y, float w, float h, Color a, Color b)
            {
                void P(float px, float py, float u, float v, Color c) => points.Add(new Vertex { position = new Vector3(px, py, Vertex.nearZ), uv = new Vector2(u / ScrollSheet.SizeX, 1 - v / ScrollSheet.SizeY), tint = c });
                P(x, y + h, u0, v1, a); P(x, y, u0, v0, a); P(x + w, y, u1, v0, b); P(x + w, y + h, u1, v1, b);
            }

            /// <summary>沒有圖的一塊，左右可以不同色。借影子正中間那一點，是實心的白。</summary>
            public void Plain(float x, float y, float w, float h, Color a, Color b)
            {
                ScrollSheet.Cell c = ScrollSheet.Shade;
                float u = c.X + c.W / 2f, v = c.Y + c.H / 2f;
                Put(u, v, u, v, x, y, w, h, a, b);
            }

            /// <summary>一塊長方形的影子，邊緣模糊 blur（高斯的標準差）。</summary>
            public void Shadow(float x, float y, float w, float h, float blur, float dark)
            {
                ScrollSheet.Cell c = ScrollSheet.Shade;
                float z = blur * 2.97f;
                const int s = ScrollSheet.Soft;
                float[] px = { x - z, x + z, x + w - z, x + w + z }, py = { y - z, y + z, y + h - z, y + h + z }, u = { c.X, c.X + s, c.X + c.W - s, c.X + c.W }, v = { c.Y, c.Y + s, c.Y + c.H - s, c.Y + c.H };
                for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) Put(u[i], v[j], u[i + 1], v[j + 1], px[i], py[j], px[i + 1] - px[i], py[j + 1] - py[j], Tone(dark), Tone(dark));
            }

            private void Draw(MeshGenerationContext m)
            {
                points.Clear();
                paint(this);
                if (points.Count == 0) return;
                MeshWriteData d = m.Allocate(points.Count, points.Count / 4 * 6, art);
                Rect r = d.uvRegion;
                foreach (Vertex p in points)
                {
                    Vertex q = p;
                    q.uv = new Vector2(r.x + p.uv.x * r.width, r.y + p.uv.y * r.height);
                    d.SetNextVertex(q);
                }
                for (int i = 0; i < points.Count; i += 4) foreach (int k in new[] { 0, 1, 2, 2, 3, 0 }) d.SetNextIndex((ushort)(i + k));
            }
        }
    }
}
