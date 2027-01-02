using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using Grid = Zhanguo.Core.Campaign.Terrain;

namespace Zhanguo.Game
{
    /// <summary>大戰略：大地圖上的一局。規則都在 Core 的 World，這裡只管輪到誰、滑鼠點了什麼、進出戰場。</summary>
    public sealed partial class ZhanguoGame
    {
        /// <summary>這一局；沒在玩大戰略是 null。</summary>
        internal World Era;
        internal readonly RealmRig Bird = new RealmRig();
        internal RealmView View;
        internal SaveSlots Saves;
        /// <summary>選到的軍隊（編號）和城（Place），沒有是 -1。</summary>
        internal int PickedHost = -1, PickedTown = -1;
        /// <summary>等玩家決定怎麼打的仗。</summary>
        internal Clash Asked { get; private set; }
        /// <summary>電腦各國正在行動，這時不能下令。</summary>
        internal bool Thinking { get; private set; }
        /// <summary>這一場戰鬥是從大地圖打進來的。</summary>
        internal bool InClash => clash != null || maling;
        /// <summary>這一仗輸了，我們的城就沒了。</summary>
        internal bool AtStake => clash != null && clash.Stakes(Era.Player);
        /// <summary>自動檢查在玩，不是人。</summary>
        internal bool Checking { get; private set; }
        internal bool OnMap => Phase == Phase.Map && !entering && leave == null;

        private Clash clash;
        private bool entering, lifting, seasonDone, unsaved;
        /// <summary>正在打的是大地圖上的馬陵之戰：現成的那一關，打完把結果帶回來。</summary>
        private bool maling;
        /// <summary>leave 在全暗時做；arrived 在大地圖亮起來以後做。</summary>
        private Action leave, arrived;
        private float quiet;

        private void NeedView()
        {
            View ??= new RealmView();
            Saves ??= new SaveSlots(Path.Combine(Application.persistentDataPath, "saves"));
        }

        internal SaveSlots.Entry LastSave() { NeedView(); return Saves.Latest(); }

        /* ---- 進出 ---- */

        internal void NewEra(string player, Skill skill, ulong? seed = null, int began = 350)
        {
            World w = World.Open(player, seed ?? (ulong)DateTime.UtcNow.Ticks, began);
            w.Skill = skill;
            StartEra(w, true);
        }

        /// <summary>讀檔。成功是 null，失敗是原因。</summary>
        internal string LoadEra(string name)
        {
            NeedView();
            World w = Saves.Load(name, out string why);
            if (w == null) return why;
            if (w.Player == "") return "這一局沒有玩家";
            hud.CloseSheet();
            StartEra(w, false);
            return null;
        }

        /// <summary>opening：新開的一局，不是讀檔。</summary>
        private void StartEra(World w, bool opening)
        {
            if (Veil.Busy && !Veil.Lifting) return;
            EnterMap(() =>
            {
                Era = w;
                seasonDone = w.Turn == 0 && w.Pending.Any(c => c.Kind == ClashKind.Last);      // 剛換季、糧盡決戰還沒打：打完要補換季的消息
                clash = Asked = null;
                maling = false;
                PickedHost = PickedTown = -1;
                View.Reset();
                Thinking = !w.PlayerTurn || w.Pending.Count > 0;      // 存檔可能停在別國的回合，或有一場仗還沒打
                Place seat = Atlas.Places[(w.TownsOf(w.Player).FirstOrDefault(t => Atlas.Places[t.Place].Kind == PlaceKind.Capital) ?? w.TownsOf(w.Player).First()).Place];
                Bird.X = seat.X; Bird.Z = seat.Z; Bird.D = 330; Bird.Yaw = 0; Bird.Tilt = 0;
                PickedHost = w.HostsOf(w.Player).FirstOrDefault()?.Id ?? -1;
                arrived = () =>
                {
                    hud.BeginGuide(opening);
                    if (!Thinking && (w.Matter != null || w.Asks.Count > 0)) hud.SeasonNews(null);      // 存檔時還沒決定的事
                };
            }, w.Player, w.Date);
        }

        /// <summary>降下切換畫面，全暗後換到大地圖。then 在全暗時做。</summary>
        private void EnterMap(Action then, string realm, string text)
        {
            if (!Veil.Drop()) return;
            NeedView();
            View.Want();
            entering = true;
            Controls.Cancel();
            hud.Drape(text, realm);
            leave = then;
        }

        /// <summary>從大地圖離開：降下切換畫面，全暗後做 then。</summary>
        private void LeaveMap(Action then, string text, params string[] realms)
        {
            if (!Veil.Drop()) return;
            hud.Drape(text, realms);
            leave = then;
        }

        internal void ToMenu() => LeaveMap(() => { Era = null; clash = Asked = null; maling = false; Thinking = false; Phase = Phase.Title; hud.Menu(); lifting = true; }, "戰國");

        private void ShowMap(bool on)
        {
            View.Show(on);
            grade.enabled = High && !on;      // 大地圖有自己的顏色
            if (on) world.Show(false);
            cam.cullingMask = on ? 1 << RealmView.Layer : ~(1 << RealmView.Layer);
            cam.farClipPlane = on ? 6000 : 1800;
            if (!on) cam.nearClipPlane = .3f;
            if (on) cam.backgroundColor = new Color(.68f, .74f, .8f);
            hud.RealmOn(on);
        }

        /// <summary>大地圖的一幀。回傳 false 表示現在是戰場或選單，照原來的做。</summary>
        private bool RealmTurn(float dt)
        {
            if (Phase != Phase.Map && !(entering && Veil.Shut)) return false;
            if (Phase != Phase.Map)
            {
                Phase = Phase.Map;
                Paused = false;
                coming = null;
                reel = -1;      // 主選單的短片到此為止；回去時重新載入，天色和霧才會換回來
                leave?.Invoke();
                leave = null;
                hud.CloseMenus();
                ShowMap(true);
            }
            else if (leave != null && !entering && Veil.Shut)
            {
                Action then = leave;
                leave = null;
                ShowMap(false);
                then();
                return true;
            }
            if (entering && Veil.Shut && leave != null) { leave(); leave = null; }      // 在大地圖上讀別的存檔
            if (entering)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                View.Prepare(() => clock.ElapsedMilliseconds > 40);
                if (View.Ready && Veil.MayLift)
                {
                    entering = false;
                    Veil.Lift();
                    hud.RealmRefresh();
                    Reached();
                    Action then = arrived;
                    arrived = null;
                    then?.Invoke();
                }
            }
            Veil.Update(dt, entering ? View.Share * .98 + (View.Ready ? .02 : 0) : 1);
            hud.Resize();
            if (Keyboard.current?.f11Key.wasPressedThisFrame == true) FullScreen();
            Sounds.Update(W, Phase, true, false, dt);
            if (View.Ready)
            {
                if (OnMap) Glide(dt);
                if (OnMap && !hud.Modal && !hud.Halted) MapKeys(dt);
                if (OnMap) Think(dt);
                Vector3 eye = PlaceBird();
                View.Frame(Era, Bird, eye, cam.fieldOfView, cam.aspect, High, dt);
                Marks();
                View.Flush();
                hud.RealmFrame();
            }
            hud.Animate(dt);
            return true;
        }

        private Vector3 PlaceBird()
        {
            Bird.Place(View.Land, out double x, out double y, out double z, out double look);
            cam.fieldOfView = Screen.width < Screen.height ? 54 : 42;
            cam.nearClipPlane = (float)Math.Max(1, Bird.D * .03);
            var eye = new Vector3((float)x, (float)y, -(float)z);
            cam.transform.position = eye;
            cam.transform.LookAt(new Vector3((float)Bird.X, (float)look, -(float)Bird.Z));
            return eye;
        }

        /* ---- 輪流 ---- */

        /// <summary>輪到電腦時一步一步做，每幀不超過十毫秒；碰到玩家的仗就停下來問。</summary>
        private void Think(float dt)
        {
            if (!Thinking || Asked != null || hud.Modal) return;
            quiet -= dt;
            if (quiet > 0) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 10)
            {
                int turn = Era.Turn;
                Clash before = Era.Next();
                string foe = before != null && before.Has(Era.Player) ? before.Sides[before.Sides[0].Realm == Era.Player ? 1 : 0].Realm : null;
                if (Regent.Step(Era))
                {
                    if (foe != null && Era.Next() != before) hud.RealmSay($"{Lords.Name(foe)}軍不敢接戰，先退走了。");
                    if (Era.Turn == 0 && turn != 0) seasonDone = true;
                    continue;
                }
                Clash c = Era.Next();
                if (c != null) { Asked = c; hud.AskClash(c); return; }
                Thinking = false;
                if (Finished()) return;
                if (seasonDone) NewSeason();
                hud.RealmRefresh();
                Reached();
                return;
            }
        }

        private void NewSeason()
        {
            seasonDone = false;
            string bad = Saves.Auto(Era);
            if (Era.Find(PickedHost) == null) PickedHost = -1;
            Sounds.Drums(1);
            hud.SeasonNews(bad);
        }

        private bool Finished()
        {
            Ending e = Era.End;
            if (e == Ending.None) return false;
            hud.RealmEnd(e);
            return true;
        }

        /// <summary>稱霸或年限到了之後選擇繼續。</summary>
        internal void Resume() => Thinking = true;

        /// <summary>命令做完之後叫：有理由就說出來，沒有就更新畫面，有仗就去問。</summary>
        internal bool Did(string no)
        {
            if (no != null) { hud.RealmSay(no); return false; }
            if (Era.Pending.Count > 0) Thinking = true;
            hud.RealmRefresh();
            Reached();
            return true;
        }

        internal void EndSeason()
        {
            if (!OnMap || Thinking || Asked != null) return;
            string no = Era.EndTurn();
            if (no != null) { hud.RealmSay(no); return; }
            Thinking = true;
            seasonDone = false;
            hud.CloseSheet();
            Reached();
            hud.RealmRefresh();
        }

        /* ---- 交戰 ---- */

        /// <summary>親自指揮。先自動存一份，打到一半關掉也能從開戰前接著玩。</summary>
        internal void FightClash()
        {
            Clash c = Asked;
            if (c == null || Veil.Busy || !Kept()) return;
            Scenario sc = c.Open(Era.Player, Era.Skill);
            LeaveMap(() =>
            {
                clash = c;
                Asked = null;
                Load(sc);
                Starting = true;
            }, sc.Map.Fort != null ? Atlas.Places[c.Town].Name : sc.Map.Name, c.Sides[0].Realm == Era.Player ? c.Sides[0].Realm : c.Sides[1].Realm, c.Sides[0].Realm == Era.Player ? c.Sides[1].Realm : c.Sides[0].Realm);
        }

        /// <summary>開打前自動存一份。存不成先說一聲，再按一次才不存檔直接打。</summary>
        private bool Kept()
        {
            string bad = Saves.Auto(Era);
            if (bad != null && !unsaved) { unsaved = true; hud.RealmSay(bad + "。再按一次就不存檔，直接開打。"); return false; }
            unsaved = false;
            return true;
        }

        /// <summary>馬陵之戰親自指揮：打現成的那一關，帶兵的換成現在的主將。</summary>
        internal void FightMaling()
        {
            Trap t = Era?.Affair == "maling" ? Era.Maling() : null;
            if (t == null || Thinking || Veil.Busy || !Kept()) return;
            Scenario sc = Army.Maling();
            foreach (Squad q in sc.Armies[0].Units.Where(q => q.General != null)) q.General = q.Name = t.Ambushers.General ?? Clash.Nameless;
            LeaveMap(() =>
            {
                maling = true;
                Load(sc);
                Starting = true;
            }, "馬陵", "qi", "wei");
        }

        private void FinishMaling(string text, List<(string, string)> rows)
        {
            bool Dead(int side) => W.Result(side).Any(u => u.General != null && !u.GeneralAlive);
            bool win = W.Won == true;
            string said = Era.Spring(win, Dead(1), Dead(0));
            GoHome(win, win ? "得勝" : "敗退", said == null ? text : win && !Dead(1) ? said + "。" : $"{text}\n{said}。", rows);      // 讓他逃了的話，兩句講的是同一件事
            arrived = hud.Later;
        }

        internal void RollClash()
        {
            Clash c = Asked;
            Asked = null;
            Outcome o = Odds.Roll(c, Era.Luck);
            Report(c, o, out string title, out string text, out List<(string, string)> rows);
            Era.Settle(c, o);
            text += Caught(c);
            AfterClash();
            hud.ClashNews(title, text, rows);
        }

        internal void LeaveClash()
        {
            string no = Era.Withdraw(Asked);
            if (no != null) { hud.RealmSay(no); return; }
            Asked = null;
            AfterClash();
            hud.CloseSheet();
        }

        private void AfterClash()
        {
            Thinking = true;
            if (Era.Find(PickedHost) == null) PickedHost = -1;
            Reached();
            hud.RealmRefresh();
        }

        internal void RetreatClash()
        {
            W.Retreat(0);
            Paused = false;
            Tell(AtStake ? "棄城突圍！" : "鳴金收兵！", 3);
        }

        /// <summary>戰場打完：結果帶回大地圖，按了按鈕才回去。</summary>
        private void FinishClash()
        {
            Clash c = clash;
            Outcome o = c.Read(W, Era.Player);
            Report(c, o, out string title, out string text, out List<(string, string)> rows);
            Era.Settle(c, o);
            text += Caught(c);
            Thinking = true;
            GoHome(o.Won == (c.Sides[0].Realm == Era.Player), title, text, rows);
        }

        /// <summary>戰果頁，按了回大地圖。</summary>
        private void GoHome(bool win, string title, string text, List<(string, string)> rows)
        {
            hud.ClashResult(title, text, rows, () => EnterMap(() =>
            {
                clash = null;
                maling = false;
                if (Era.Find(PickedHost) == null) PickedHost = -1;
                Reached();
            }, Era.Player, Era.Date));
            Sounds.End(win);
            if (win) Sounds.Horn(2);
            Sounds.Drums(win ? 3 : 1);
        }

        /// <summary>這一仗誰被抓了。結算之後才知道。</summary>
        private string Caught(Clash c) => string.Concat(Enumerable.Range(0, 4).Select(c.Army).Select(s => s?.Hero).Where(h => h?.Holder != null).Select(h => h.Holder == Era.Player ? $"俘虜了{Lords.Name(h.Realm)}的{h.Name}，去「武將」看怎麼處置。" : $"{h.Name}被{Lords.Name(h.Holder)}俘虜了。"));

        private void Report(Clash c, Outcome o, out string title, out string text, out List<(string, string)> rows)
        {
            int me = c.Sides[0].Realm == Era.Player ? 0 : 1;
            bool win = o.Won == (me == 0);
            var list = new List<(string, string)>();
            string town = c.Kind == ClashKind.Storm || c.Kind == ClashKind.Last ? Atlas.Places[c.Town].Name : null, foe = Lords.Name(c.Sides[1 - me].Realm);
            bool late = clash == c && W.Fort != null && !o.Fled && !o.Won && W.T >= Scen.Limit;
            string words = town != null ? c.Sides[me].Town < 0 ? win ? $"攻下{town}，{foe}軍敗退。" : late ? $"打了太久還沒攻下{town}，只好解圍，退回最近的城。" : o.Fled ? $"沒有攻下{town}，我軍收兵，退了半季的路。" : $"沒有攻下{town}，我軍敗退，殘兵退回最近的城。"
                : win ? $"守住了{town}，{(late ? "敵軍攻不下來，" : "")}{foe}軍退走了{(Era.Hosts.Any(h => h.Siege == c.Town && h.Id != c.Host) ? "，可是還有別的軍隊圍著" : "")}。" : o.Fled ? $"棄了{town}突圍，城裡的人只有一半衝得出來。" : $"{town}失守了。" : win ? $"{Lords.Name(c.Sides[1 - me].Realm)}軍敗退。" : o.Fled ? "我軍收兵退走，退了半季的路。" : "我軍敗退，殘兵退回最近的城。";
            foreach (int s in new[] { me, me + 2, 1 - me, 3 - me })
            {
                if (!(c.Army(s) is Side side)) continue;
                int had = side.Out, left = o.Left[s].Sum() + o.Guard[s];
                list.Add(($"{Lords.Name(side.Realm)}{(s < 2 ? "軍" : "援軍")}", $"出戰 {had} 人，剩 {left} 人"));
                if (!o.LeadAlive[s] && side.General != null) words += $"{Lords.Name(side.Realm)}的{(Era.Find(side.Host)?.Hero == side.Hero ? "主將" : "郡守")}{side.General}戰死。";
            }
            if (win) words += "戰後有部分傷兵歸隊。";
            title = win ? "得勝" : "敗退"; text = words; rows = list;
        }

        /* ---- 選取與命令 ---- */

        internal Host Chosen => Era?.Find(PickedHost);
        internal Town ChosenTown => PickedTown < 0 || Era == null ? null : Era.Towns[PickedTown];

        internal void PickHost(int id) { PickedHost = id; PickedTown = -1; hud.RealmRefresh(); Reached(); }
        internal void PickTown(int place) { PickedTown = place; PickedHost = -1; hud.RealmRefresh(); Reached(); }
        internal void PickNone() { PickedHost = PickedTown = -1; hud.RealmRefresh(); Reached(); }

        internal void See(int cell) { (double x, double z) = Grid.Shared.Center(cell); goal = new Vector2((float)x, (float)z); }

        private Vector2? goal;

        /// <summary>重算走得到的範圍。</summary>
        private void Reached()
        {
            plan = null;
            planCell = -1;
            haul = null;
            Host h = Chosen;
            if (h != null && !Thinking && !Era.Of(h.Realm).Minor && (h.Realm == Era.Player || Era.Hostile(Era.Player, h.Realm)))
            {
                (_, List<int> road, Host cut) = Era.Line(h);
                if (road != null && road.Count > 0) { haul = road; haulSeasons = road.Select(_ => 0).ToList(); severed = cut != null; }
            }
            if (h == null || h.Realm != Era.Player || Thinking || h.Points <= 0) { View.Range(null); return; }
            var on = new byte[Grid.Shared.Lands.Length];
            Func<int, Entry> rule = Era.RuleFor(h);
            foreach (int c in Era.Reach(h.Id).Keys) on[c] = (byte)(rule(c) == Entry.Stop ? 2 : 1);
            View.Range(on);
        }

        /// <summary>介面座標指到的格子，沒指到地面是 -1。</summary>
        internal int CellUnder(Vector2 p)
        {
            Ray r = cam.ScreenPointToRay(new Vector3(p.x * hud.Scale, Screen.height - p.y * hud.Scale, 0));
            if (!RealmRig.Ground(View.Land, r.origin.x, r.origin.y, -r.origin.z, r.direction.x, r.direction.y, -r.direction.z, out double x, out double z)) return -1;
            return x < 0 || z < 0 || x >= View.Land.Wide || z >= View.Land.Deep ? -1 : Grid.Shared.At(x, z);
        }

        internal bool OnScreen(Vector3 w, out Vector2 p)
        {
            Vector3 s = cam.WorldToScreenPoint(w);
            p = new Vector2(s.x / hud.Scale, (Screen.height - s.y) / hud.Scale);
            return s.z > cam.nearClipPlane;
        }

        /// <summary>軍旗在畫面上佔的範圍，看不到是 null。點選和擺牌子都用它。</summary>
        internal Rect? FlagBox(Vector3 foot, Vector3 top)
        {
            if (!OnScreen(foot, out Vector2 a) || !OnScreen(top, out Vector2 b)) return null;
            float tall = Mathf.Max(24, a.y - b.y), wide = Mathf.Max(14, tall * .34f);
            return Rect.MinMaxRect(a.x - wide * .7f, a.y - tall - 6, a.x + wide * 1.6f, a.y + 8);
        }

        /// <summary>點到哪支軍隊：人數或旗面，沒有是 null。</summary>
        internal Host HostUnder(Vector2 p)
        {
            int label = hud.HostLabelAt(p);
            if (label >= 0) return Era.Find(label);
            Host best = null;
            float near = 1e9f;
            foreach ((int id, Vector3 foot, Vector3 top) in View.Banners)
            {
                if (!(FlagBox(foot, top) is Rect r) || !r.Contains(p)) continue;
                float d = Mathf.Abs(p.x - r.center.x);
                if (d < near) { near = d; best = Era.Find(id); }
            }
            return best;
        }

        internal Town TownUnder(Vector2 p)
        {
            int at = hud.TownLabelAt(p);
            if (at >= 0) return Era.Towns[at];
            int cell = CellUnder(p);
            if (cell < 0) return null;
            return Era.Towns.Where(t => World.Apart(World.CellOf(t.Place), cell) <= 10).OrderBy(t => World.Apart(World.CellOf(t.Place), cell)).FirstOrDefault();
        }

        /// <summary>左鍵。</summary>
        internal void MapPick(Vector2 p)
        {
            Host h = HostUnder(p);      // 軍旗先，資源地的牌子和城名後
            if (h != null) { PickHost(h.Id); return; }
            int site = hud.YieldAt(p);
            if (site >= 0) { PickTown(site); hud.ShowYield(); return; }
            Town t = TownUnder(p);
            if (t != null) PickTown(t.Place); else PickNone();
        }

        /// <summary>右鍵：選到的軍隊過去；點敵軍、敵城就是進攻。</summary>
        internal void MapOrder(Vector2 p)
        {
            if (Thinking || Asked != null) { hud.RealmSay("各國還在行動，等一下。"); return; }
            Host h = Chosen;
            if (h == null || h.Realm != Era.Player) { hud.RealmSay("先用左鍵選自己的軍隊，再按右鍵下令。"); return; }
            Host foe = HostUnder(p);
            int site = foe == null ? hud.YieldAt(p) : -1;
            if (site >= 0) { Did(Era.March(h.Id, YieldCell(site))); return; }
            Town t = TownUnder(p);
            if (foe != null && foe.Realm != Era.Player) Did(Era.Strike(h.Id, foe.Id, -1));
            else if (t != null && t.Realm != Era.Player) Did(Era.Strike(h.Id, -1, t.Place));
            else if (MateAt(h, foe, t) is Host mate) Did(Era.Meet(h.Id, mate.Id));      // 走到就開「合軍」
            else
            {
                int cell = foe != null ? foe.Cell : t != null ? World.CellOf(t.Place) : CellUnder(p);
                if (cell >= 0) Did(Era.March(h.Id, cell));
            }
        }

        /// <summary>點這支軍隊（at）或這座城（t），h 會去和誰合軍；沒有是 null。城裡有好幾支，挑放得下最多的。</summary>
        private Host MateAt(Host h, Host at, Town t) =>
            at != null ? at != h && at.Realm == h.Realm ? at : null
            : t == null || t.Realm != h.Realm ? null : Era.HostsOf(h.Realm).Where(o => o != h && o.Cell == World.CellOf(t.Place)).OrderBy(o => o.Troops.Count).ThenBy(o => o.Id).FirstOrDefault();

        /// <summary>游標正指著可以合軍的自己人。游標的樣子、腳下那一圈都看它。</summary>
        internal Host Mate { get; set; }

        /// <summary>游標下的地方，用來預覽路線和說明地形。</summary>
        internal string Hint(Vector2 p)
        {
            Mate = null;
            Host at = HostUnder(p);
            int site = at == null ? hud.YieldAt(p) : -1;
            Town t = site < 0 && at == null ? TownUnder(p) : null;
            int cell = site >= 0 ? YieldCell(site) : at != null ? at.Cell : t != null ? World.CellOf(t.Place) : CellUnder(p);
            if (cell < 0) return null;
            string land = site >= 0 ? YieldName(Era.Towns[site]) : at != null ? $"{Lords.Name(at.Realm)}　{at.General ?? Clash.Nameless}　{at.Troops.Sum(x => x.N) + at.Guard} 人" : t != null ? $"{t.Name}　{Lords.Name(t.Realm)}" : LandName(cell);
            Host h = Chosen;
            if (h != null && h.Realm == Era.Player && !Thinking) Mate = MateAt(h, at, t);
            if (h == null || h.Realm != Era.Player || Thinking || h.Cell == cell) { plan = null; planCell = -1; return Mate == null ? land : $"{land}\n右鍵和{Mate.General ?? Clash.Nameless}合軍"; }
            if (cell != planCell)
            {
                planCell = cell;
                Func<int, Entry> rule = Era.RuleFor(h);
                string lord = at != null ? at.Realm : t?.Realm;
                int to = cell;
                bool foe = lord != null && lord != Era.Player;
                if (foe && Era.Hostile(Era.Player, lord))
                {
                    if (World.Close(cell, h.Cell)) to = -1;
                    else
                    {
                        Dictionary<int, double> reach = Marching.Reach(Grid.Shared, h.Cell, 5000, rule);
                        int[] near = World.ZoneOf(cell).Where(reach.ContainsKey).OrderBy(c => reach[c]).ThenBy(c => c).ToArray();
                        to = near.Length > 0 ? near[0] : -2;
                    }
                }
                plan = to < 0 || double.IsInfinity(Grid.Shared.Cost(to)) || rule(to) == Entry.Shut ? null : Marching.Path(Grid.Shared, h.Cell, to, rule);
                planText = to == -1 ? h.Siege >= 0 && t != null && t.Place == h.Siege ? "右鍵強攻" : t != null ? "右鍵圍城" : "右鍵進攻" : foe && !Era.Hostile(Era.Player, lord) ? "還沒開戰" : plan == null ? "過不去" : Split(h, rule) + (Era.Lord(to) == Era.Player || Era.Fed(h, to) ? "" : "，糧送不到那裡");
            }
            return land + "\n" + (Mate != null && plan != null ? $"右鍵去和{Mate.General ?? Clash.Nameless}合軍，" : "") + planText;
        }

        private static int YieldCell(int town) => Grid.Shared.At(Atlas.Sites[town].X, Atlas.Sites[town].Z);

        private string YieldName(Town t)
        {
            int level = t.Level[World.Site];
            return $"{t.Name}的{Works.Sites[World.SiteOf(t)].Name}　{(level == 0 ? "還沒開發" : $"{level} 級")}{(level > 0 && Era.Halted(t) ? "，停產中" : "")}　{Lords.Name(t.Realm)}";
        }

        internal static string LandName(int cell)
        {
            Grid g = Grid.Shared;
            Place gate = Atlas.Places.FirstOrDefault(p => !p.Town && World.Apart(g.At(p.X, p.Z), cell) < 15);
            string land = g.Lands[cell] switch { Land.Hill => "丘陵", Land.Peak => "高山", Land.River => "大河", Land.Sea => "海", Land.Road => "大路", Land.Trail => "山路", Land.Ferry => "渡口", _ => "平地" };
            return (gate != null ? $"{gate.Name}　" : "") + land + (g.Wood[cell] ? "、樹林" : "");
        }

        /* ---- 路線 ---- */

        private List<int> plan, planSeasons;
        private int planCell = -1;
        private string planText;

        /// <summary>每一步是第幾季走到的，順便回傳要走幾季。</summary>
        private string Split(Host h, Func<int, Entry> rule)
        {
            planSeasons = Era.Pace(h, plan, rule);
            int n = planSeasons.Count == 0 ? 0 : planSeasons[planSeasons.Count - 1];
            return n == 0 ? "這一季走得到" : $"要走 {n + 1} 季";
        }

        private static readonly Color32 Path1 = new Color32(255, 232, 170, 245), Ours = new Color32(255, 226, 150, 255), Theirs = new Color32(255, 96, 60, 255), Friends = new Color32(150, 232, 130, 255), Fire = new Color32(255, 80, 40, 245), Grain = new Color32(214, 240, 150, 245);

        /// <summary>選到的軍隊的糧道，從軍隊到城；自己的和敵國的都畫，看得出要守哪裡、截哪裡。在城裡、接不上城的是 null。severed：被截斷了。</summary>
        private List<int> haul, haulSeasons;
        private bool severed;

        private void Marks()
        {
            // 大小照畫面上幾個像素算：用公里定的話，鏡頭一拉遠就細到看不見
            float dot = (float)(Bird.D * PixelSize);
            Host h = Chosen;
            if (h != null && View.Where(h.Id) is Vector2 p)
            {
                View.Ring(p, dot * 15, dot * 3, h.Realm == Era.Player ? Ours : Theirs);
                if (haul != null)
                {
                    (double x, double z) = Grid.Shared.Center(h.Cell);      // 旗子還在走的時候，也從軍隊真正的位置畫起
                    View.Trail(new Vector2((float)x, (float)z), haul, haulSeasons, severed ? Fire : Grain, dot * 2.4f);
                }
                if (h.Realm == Era.Player && !Thinking)
                {
                    if (plan != null && plan.Count > 0) View.Trail(p, plan, planSeasons, Path1, dot * 3.6f);
                    else if (h.Route.Count > 0) View.Trail(p, h.Route, Era.Pace(h, h.Route, _ => Entry.Free), Path1, dot * 3.2f);
                }
            }
            if (Mate != null && View.Where(Mate.Id) is Vector2 q0) View.Ring(q0, dot * (17 + 2 * Mathf.Sin(now * 5)), dot * 3, Friends);
            if (ChosenTown != null) { Place t = Atlas.Places[PickedTown]; View.Ring(new Vector2((float)t.X, (float)t.Z), 8.5f + dot * 3, dot * 3, ChosenTown.Realm == Era.Player ? Ours : Theirs); }
            foreach (Town t in Era.Towns)      // 被圍的城外面一圈紅
                if (Era.Besieged(t)) { Place q = Atlas.Places[t.Place]; View.Ring(new Vector2((float)q.X, (float)q.Z), 10.5f + dot * 4 + Mathf.Sin(now * 3) * .5f, dot * 3.5f, Fire); }
        }

        /* ---- 鍵盤與滑鼠 ---- */

        /// <summary>鏡頭滑到要看的地方。表單開著也照走，才看得到仗在哪裡打。</summary>
        private void Glide(float dt)
        {
            if (goal is Vector2 g)
            {
                Bird.X = M.Mix(Bird.X, g.x, 1 - Math.Exp(-dt * 6)); Bird.Z = M.Mix(Bird.Z, g.y, 1 - Math.Exp(-dt * 6));
                if (M.Hyp(Bird.X - g.x, Bird.Z - g.y) < 1) goal = null;
            }
        }

        private void MapKeys(float dt)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            int On(params Key[] keys) => keys.Any(q => k[q].isPressed) ? 1 : 0;
            int mx = On(Key.D, Key.RightArrow) - On(Key.A, Key.LeftArrow), mz = On(Key.S, Key.DownArrow) - On(Key.W, Key.UpArrow), turn = On(Key.Q) - On(Key.E);
            if (mx != 0 || mz != 0) goal = null;
            Bird.Walk(mx, mz, dt * (k.shiftKey.isPressed ? 1.7 : .85));
            Bird.Yaw += turn * dt * 1.2;
            if (k.escapeKey.wasPressedThisFrame) hud.RealmEscape();
            if (k.tabKey.wasPressedThisFrame) NextHost();
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) hud.AskEndSeason();
        }

        internal void MapWheel(Vector2 p, float dy)
        {
            if (!OnMap || dy == 0) return;
            goal = null;
            Ray r = cam.ScreenPointToRay(new Vector3(p.x * hud.Scale, Screen.height - p.y * hud.Scale, 0));
            bool hit = RealmRig.Ground(View.Land, r.origin.x, r.origin.y, -r.origin.z, r.direction.x, r.direction.y, -r.direction.z, out double x, out double z);
            Bird.ZoomAt(Mathf.Exp(Mathf.Clamp(dy, -1, 1) * .17f), hit ? x : (double?)null, z);
        }

        /// <summary>還能動、也沒有在圍城或走路的軍隊。</summary>
        internal IEnumerable<Host> Idle => Era.HostsOf(Era.Player).Where(h => h.Points >= Era.StepsOf(h, Era.Season) * .5 && h.Siege < 0 && h.Route.Count == 0);

        /// <summary>跳到下一支還沒動的軍隊。</summary>
        internal void NextHost()
        {
            List<Host> all = (Idle.Any() ? Idle : Era.HostsOf(Era.Player)).OrderBy(h => h.Id).ToList();
            if (all.Count == 0) return;
            Host next = all.FirstOrDefault(h => h.Id > PickedHost) ?? all[0];
            PickHost(next.Id);
            See(next.Cell);
        }
    }
}
