using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>滑鼠和鍵盤。戰場那層介面元件收到的指標事件都交給它。</summary>
    internal sealed class Controls
    {
        private enum Kind { Box, Order, Turn }

        private sealed class Gesture
        {
            public Kind Kind;
            public int Button;
            public Vector2 Start, Last;
            public bool Moved, Add, Queue, HasFrom;
            public double FromX, FromZ;
        }

        /// <summary>框選的範圍，沒有在框就是 null。</summary>
        public Rect? Box;

        private readonly ZhanguoGame game;
        private Gesture g;
        private Vector2? mouse;
        private Unit lastTap, lastNumber;
        private float tapTime, numberTime, orderTime;
        private Vector2 orderAt;

        public Controls(ZhanguoGame game) { this.game = game; }

        public void Cancel()
        {
            g = null;
            Box = null;
            mouse = null;
            game.Plan = null;
        }

        public void Listen(VisualElement field)
        {
            field.RegisterCallback<PointerDownEvent>(e => { if (Down(e)) field.CapturePointer(e.pointerId); });
            field.RegisterCallback<PointerMoveEvent>(e =>
            {
                Move(e.position);
                // 按著一個鍵又按、放另一個鍵時，介面系統只送移動事件，所以在這裡補判斷
                if (g != null && (e.pressedButtons & 1 << g.Button) == 0) { field.ReleasePointer(e.pointerId); Up(e.position); }
            });
            field.RegisterCallback<PointerUpEvent>(e =>
            {
                field.ReleasePointer(e.pointerId);
                Up(e.position);
            });
            field.RegisterCallback<PointerCancelEvent>(_ => Cancel());
            field.RegisterCallback<PointerLeaveEvent>(_ => mouse = null);
            field.RegisterCallback<WheelEvent>(e => Wheel(e.localMousePosition, e.delta.y));
        }

        public bool Dragging => g != null && g.Moved;

        public Unit UnderMouse() => mouse != null && g == null ? game.UnitAt(mouse.Value) : null;

        private bool Down(PointerDownEvent e)
        {
            if (game.Phase != Phase.Play) return false;
            Vector2 p = e.position;
            game.StopFlight();
            game.Plan = null;
            Box = null;
            g = new Gesture { Kind = e.button == 1 ? Kind.Order : e.button == 2 ? Kind.Turn : Kind.Box, Button = e.button, Start = p, Last = p, Add = e.shiftKey || e.ctrlKey, Queue = e.shiftKey };
            if (g.Kind == Kind.Order) g.HasFrom = game.Ground(p, out g.FromX, out g.FromZ);
            return true;
        }

        private void Move(Vector2 p)
        {
            mouse = p;
            if (g == null || !g.Moved && (p - g.Start).magnitude < 5) return;
            Vector2 d = p - g.Last;
            g.Moved = true;
            g.Last = p;
            switch (g.Kind)
            {
                case Kind.Box: Box = Between(g.Start, p); break;
                case Kind.Turn: game.Rig.Turn(d.x, d.y); break;
                case Kind.Order:
                    List<Unit> us = game.Picked;
                    game.Plan = g.HasFrom && us.Count > 0 && game.Ground(p, out double x, out double z) ? Orders.Line(us, g.FromX, g.FromZ, x, z) : null;
                    Orders.Snap(game.W, game.Plan);
                    break;
            }
        }

        private static Rect Between(Vector2 a, Vector2 b) => Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

        private void Up(Vector2 p)
        {
            if (g == null) return;
            Gesture was = g;
            g = null;
            Box = null;
            if (game.W.Won != null || game.Phase != Phase.Play) { game.Plan = null; return; }
            if (was.Moved)
            {
                if (was.Kind == Kind.Box)
                {
                    if (!was.Add) game.Selected.Clear();
                    foreach (Unit u in Boxed(Between(was.Start, p))) if (!game.Selected.Contains(u)) game.Selected.Add(u);
                }
                else if (game.Plan != null) game.ApplyPlan();
                return;
            }
            if (was.Kind == Kind.Turn) return;
            Unit at = game.UnitAt(p);
            if (game.Hud.GateAt(p) && (at == null || game.FlagAt(p) == null))
            {
                // 點城門的牌子就是撞門
                List<Unit> ours = game.Picked;
                if (ours.Count > 0) game.BreachGate(ours); else game.Tell("先選步兵，再點城門去撞。", 3);
                return;
            }
            if (was.Kind == Kind.Order)
            {
                List<Unit> us = game.Picked;
                if (us.Count > 0) Order(us, at, p, was.Queue); else game.Tell("先用左鍵選部隊，再按右鍵下令。", 3);
            }
            else if (at != null && at.Side == 0) Choose(at, was.Add);
            else if (at != null && game.FlagAt(p) == at)
            {
                // 點敵人頭上的旗就是進攻，連點兩下用跑的
                List<Unit> us = game.Picked;
                if (us.Count > 0) Order(us, at, p, false); else game.Tell("先選自己的部隊，再點敵人的旗進攻。", 3);
            }
            else
            {
                if (!was.Add) game.Selected.Clear();
                game.PickGround(p);
            }
        }

        private void Order(List<Unit> us, Unit at, Vector2 p, bool queue)
        {
            // 連按兩下右鍵（或連點兩下敵旗）就用跑的。第一下已經下過令，第二下只要改步伐
            bool twice = Time.unscaledTime - orderTime < .4f && (p - orderAt).magnitude < 14;
            orderTime = Time.unscaledTime;
            orderAt = p;
            if (at != null && at.Side == 1) game.AttackUnit(us, at, twice);
            else if (twice) { foreach (Unit u in us) Orders.Run(u, true); game.PingAgain(); }
            else if (game.Ground(p, out double x, out double z)) game.MoveTo(us, x, z, queue);
        }

        private IEnumerable<Unit> Boxed(Rect r) => game.Mine.Where(u => u.Live && u.Men.Any(m => game.ToScreen(m.X, m.H + 1, m.Z, out Vector2 s) && r.Contains(s))).ToList();

        /// <summary>點戰場上的部隊：連點兩下選取所有同兵種。</summary>
        private void Choose(Unit u, bool add)
        {
            if (game.Hud.Host(u) is { } all)      // 拉遠時一面大旗是一整支軍隊
            {
                if (!add) game.Selected.Clear();
                foreach (Unit v in all) if (!game.Selected.Contains(v)) game.Selected.Add(v);
                return;
            }
            bool twice = Tapped(u, .35f);
            if (twice) game.Only(game.Mine.Where(v => v.Live && v.Type == u.Type)); else if (add) game.Toggle(u); else game.Only(new[] { u });
        }

        /// <summary>點下方的名牌：連點兩下飛過去。</summary>
        public void Card(Unit u, bool add)
        {
            if (Tapped(u, .4f) && u.Men.Count > 0) game.GoTo(u);
            if (add) game.Toggle(u); else game.Only(new[] { u });
        }

        private bool Tapped(Unit u, float within)
        {
            bool twice = lastTap == u && Time.unscaledTime - tapTime < within;
            lastTap = u;
            tapTime = Time.unscaledTime;
            return twice;
        }

        public void Wheel(Vector2 p, float dy)
        {
            if (game.Phase != Phase.Play || dy == 0) return;
            game.StopFlight();
            bool hit = game.Ground(p, out double x, out double z);
            game.Rig.ZoomAt(Mathf.Exp(Mathf.Clamp(dy, -1, 1) * .19f), hit ? x : (double?)null, z);
        }

        public void Keys(float dt)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.ctrlKey.isPressed)
            {
                if (k.aKey.wasPressedThisFrame) game.Only(game.Mine.Where(u => u.Live));
                return;
            }
            if (k.altKey.isPressed) return;
            int On(params Key[] keys) => keys.Any(q => k[q].isPressed) ? 1 : 0;
            int mx = On(Key.D, Key.RightArrow) - On(Key.A, Key.LeftArrow), mz = On(Key.S, Key.DownArrow) - On(Key.W, Key.UpArrow), turn = On(Key.Q) - On(Key.E);
            if (mx != 0 || mz != 0 || turn != 0) game.StopFlight();
            game.Rig.Walk(mx, mz, dt * (k.shiftKey.isPressed ? 1.8 : .9));
            game.Rig.Yaw += turn * dt * 1.4;
            if (k.spaceKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) game.Paused = !game.Paused;
            foreach (Ability a in Abilities.All) if (k[Key.A + (a.Key - 'A')].wasPressedThisFrame) game.UseSkill(a);
            if (k.backspaceKey.wasPressedThisFrame) game.UseSkill(Abilities.Stand);
            if (k.escapeKey.wasPressedThisFrame) { game.Plan = null; game.Selected.Clear(); }
            int n = -1;
            for (int i = 0; i < 9; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) n = i;
            Unit u = n < 0 ? null : game.Mine.ElementAtOrDefault(n);
            if (u == null || u.Men.Count == 0) return;
            if (lastNumber == u && Time.unscaledTime - numberTime < .4f) game.GoTo(u);
            lastNumber = u;
            numberTime = Time.unscaledTime;
            if (k.shiftKey.isPressed) game.Toggle(u); else game.Only(new[] { u });
        }
    }
}
