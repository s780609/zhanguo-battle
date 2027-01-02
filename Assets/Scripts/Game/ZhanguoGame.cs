using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    internal enum Phase { Title, Play, End, Map }

    /// <summary>自由會戰選了什麼。Army 是我方編制，null 表示用預設編制。</summary>
    [Serializable]
    internal sealed class Choice
    {
        public string A = "qi", B = "qin";
        /// <summary>哪一種地形，any 是隨機。Ground 是地圖的種子，換一次就是另一張圖。</summary>
        public string Map = Any;
        public int Ground;
        public const string Any = "any";
        /// <summary>field 野戰，storm 我方攻城，guard 我方守城；Wall 是城牆的等級。</summary>
        public string Mode = "field";
        public int Wall = 2;
        /// <summary>援軍：0 沒有，1 我方，2 敵方，3 雙方。</summary>
        public int Relief;
        public bool Siege => Mode != "field";
        public string Field => Siege ? $"siege:{Ground}:{Wall}:{(Mode == "guard" ? 0 : 1)}" : $"{Map}:{Ground}";
        /// <summary>這一方有多少軍費：守城的人少一些，城牆補上差距。</summary>
        public int Purse(int side) => Siege && side == (Mode == "guard" ? 0 : 1) ? (int)(Budget / Storm.Worth[Wall] / 50) * 50 : Budget;
        public int Budget = 1500;
        public Skill Skill = Skill.Normal;
        /// <summary>敵軍編制的抽籤，換一次就是另一支敵軍。</summary>
        public int Draw = 1;
        public List<string> Army = new List<string>();      // 每隊一個兵種代號
        public bool Own;
    }

    /// <summary>
    /// 場景裡唯一的物件，其他東西都由它在執行時建立。
    /// 每幀：讀輸入 → 推進模擬 → 更新畫面和介面 → 播放事件的音效。
    /// </summary>
    public sealed partial class ZhanguoGame : MonoBehaviour
    {
        private const int Crowd = 2400;

        internal Phase Phase = Phase.Title;
        internal bool Paused, Attacked, High = true;
        internal double Rate = 1;
        internal Battle W;
        internal Scenario Scen;
        internal readonly CameraRig Rig = new CameraRig();
        internal readonly List<Unit> Selected = new List<Unit>();
        internal List<LineSlot> Plan;
        internal Choice Pick = new Choice();
        internal string Message;
        internal float MessageTime;
        internal Unit Hover;
        internal Sounds Sounds;
        internal Controls Controls;

        /// <summary>開戰、重打時的切換畫面。一開始是遮住的，遊戲準備好就亮起來。</summary>
        internal readonly Curtain Veil = new Curtain();
        /// <summary>切換畫面全暗以後就開打。</summary>
        internal bool Starting { get; private set; }

        private Snapshot snapshot;
        private Grade grade;
        private float asked;
        private Hud hud;
        internal Hud Hud => hud;
        private Camera cam;
        private FieldView field;
        private TroopView troops;
        internal TroopView Troops => troops;
        private FlagView flags;
        private FortView fort;
        private Quads marks, glow;
        private ArrowView arrows;
        private Dust dust;
        private double acc;
        private float now, uiTime, endTime, shake;
        private bool flame;
        private Color32 dustColor;

        private struct Ping { public double X, Z; public bool Hot; public float T; }
        private struct Spark { public Vector3 P; public float Life; }
        private struct Flight { public CameraRig To; public double X, Z, D, Yaw, Tilt; public float T, Seconds; }

        private readonly List<Ping> pings = new List<Ping>();
        private readonly List<Spark> sparks = new List<Spark>();
        private Flight? flight;

        /* ---- 建立 ---- */

        private void Awake()
        {
            High = PlayerPrefs.GetInt("zhanguo.high", 1) == 1;
            LoadChoice();

            QualitySettings.vSyncCount = 1;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.shadowCascades = 2;

            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.gameObject.AddComponent<AudioListener>();
            cam.nearClipPlane = .3f;
            cam.farClipPlane = 1800;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = false;
            grade = cam.gameObject.AddComponent<Grade>();      // 要掛在拍照的前面，拍到的才是調過色的
            snapshot = cam.gameObject.AddComponent<Snapshot>();
            snapshot.enabled = false;

            Transform root = new GameObject("World").transform;
            Kit.Grain();
            field = new FieldView(root);
            world = new TheaterView(root);
            troops = new TroopView();
            flags = new FlagView(root);
            fort = new FortView(root);
            marks = new Quads(root, "Marks", Kit.Load("Mark"), Crowd * 4);
            glow = new Quads(root, "Glow", Kit.Load("Glow"), 300);
            arrows = new ArrowView();
            dust = new Dust(root);
            Sounds = new Sounds(gameObject) { On = PlayerPrefs.GetInt("zhanguo.sound", 1) == 1, Music = PlayerPrefs.GetInt("zhanguo.music", 1) == 1 };
            Controls = new Controls(this);
            hud = new Hud(this, gameObject);
            Checking = SelfCheck.StartIfAsked(this);      // 要在主選單之前，開場就出錯才抓得到
            hud.Menu();
            Veil.Lift();
        }

        private void LoadChoice()
        {
            Choice c = null;
            try { c = JsonUtility.FromJson<Choice>(PlayerPrefs.GetString("zhanguo.pick", "")); }
            catch (ArgumentException) { /* 存檔壞了就用預設 */ }
            if (c == null || c.A == c.B || !States.All.ContainsKey(c.A ?? "") || !States.All.ContainsKey(c.B ?? "") || c.Map != Choice.Any && !Core.Map.Fields.Contains(c.Map) || !Army.Budgets.Contains(c.Budget)) return;
            if (c.Mode != "storm" && c.Mode != "guard") c.Mode = "field";
            c.Wall = Math.Max(1, Math.Min(3, c.Wall));
            c.Relief = Math.Max(0, Math.Min(3, c.Relief));
            if (c.Ground == 0) c.Map = Choice.Any;      // 舊版的存檔，那時地圖還是固定的
            Pick = c;
            if (c.Army == null || c.Army.Count > Army.MaxUnits || c.Army.Any(t => !Army.Roster(c.A).Contains(t)) || c.Army.Sum(Army.CostOf) > c.Purse(0)) SetArmy(null);
        }

        internal void Save()
        {
            PlayerPrefs.SetString("zhanguo.pick", JsonUtility.ToJson(Pick));
            PlayerPrefs.SetInt("zhanguo.high", High ? 1 : 0);
            PlayerPrefs.SetInt("zhanguo.sound", Sounds.On ? 1 : 0);
            PlayerPrefs.SetInt("zhanguo.music", Sounds.Music ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>敵軍編制：照 Draw 這個種子抽，換一場才會變。</summary>
        internal Dictionary<string, int> FoeArmy() => Pick.Siege ? Army.SiegePicks(Pick.B, Pick.Purse(1), new System.Random(Pick.Draw).NextDouble) : Army.EnemyPicks(Pick.B, Pick.Budget, new System.Random(Pick.Draw).NextDouble);

        /// <summary>我方編制：自己配過就用自己的，否則用預設編制。</summary>
        internal Dictionary<string, int> MyArmy() => Pick.Own ? Pick.Army.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count()) : Army.AutoPicks(Pick.A, Pick.Purse(0));

        /// <summary>照目前的選擇排出兩軍。</summary>
        internal Scenario Compose(Dictionary<string, int> mine)
        {
            Scenario sc = Pick.Siege ? Army.Siege(Pick.A, Pick.B, Pick.Field, Pick.Budget, mine, FoeArmy()) : Army.Field(Pick.A, Pick.B, Pick.Field, Pick.Budget, mine, FoeArmy());
            sc.Skill = Pick.Skill;
            // 援軍是半支軍隊，兩三分鐘後到；從哪一邊來由這張圖決定
            var dice = new System.Random(Pick.Ground);
            for (int side = 0; side < 2; side++)
            {
                string id = side == 0 ? Pick.A : Pick.B;
                double at = 120 + dice.Next(7) * 10;
                var from = (Approach)dice.Next(4);
                int purse = Pick.Purse(side) / 2;
                if ((Pick.Relief >> side & 1) == 0) continue;
                Army.Reinforce(sc, side, id, Pick.Siege ? Army.SiegePicks(id, purse, dice.NextDouble) : side == 0 ? Army.AutoPicks(id, purse) : Army.EnemyPicks(id, purse, dice.NextDouble), at, from, "裨將");
            }
            return sc;
        }

        internal void SetArmy(Dictionary<string, int> army)
        {
            Pick.Own = army != null;
            Pick.Army = army == null ? new List<string>() : army.SelectMany(p => Enumerable.Repeat(p.Key, p.Value)).ToList();
        }

        /* ---- 場次 ---- */

        /// <summary>下一場：在背景準備，好了才換上，這段時間繼續畫舊的那場，選單照樣能按。</summary>
        private sealed class Coming { public Scenario Sc; public Battle W; public Action Then; public bool World; public Core.Theater.War War; }

        private Coming coming;
        internal bool Loading => coming != null;
        /// <summary>準備下一場時，主執行緒最久的一次花了幾毫秒（給自動檢查看）。</summary>
        internal double Worst;

        /// <summary>then 在換上之後才做，例如把鏡頭移到新的軍隊前面。</summary>
        internal void Load(Scenario sc, Action then = null)
        {
            Phase = Phase.Title;
            Paused = false;
            coming = new Coming { Sc = sc, W = new Battle(sc), Then = then };
            field.Want(sc.Map);
            troops.Want(coming.W);
            // 剛開遊戲還沒有東西可以畫，只能等
            if (W == null) while (!Prepare(1000)) System.Threading.Thread.Sleep(1);
        }

        /// <summary>準備下一場，最多用掉 budget 毫秒。換上了就回傳 true。</summary>
        private bool Prepare(double budget)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool Late() => clock.Elapsed.TotalMilliseconds > budget;
            bool done = (coming.World ? Scout(coming, Late) : field.Ready(Late) & troops.Ready(Late)) && MaySwap();
            if (done)
            {
                Coming c = coming;
                coming = null;
                Scen = c.Sc;
                flight = null;
                Rig.Tilt = 0;
                Build(c.W, c.War);
                c.Then?.Invoke();
            }
            Worst = Math.Max(Worst, clock.Elapsed.TotalMilliseconds);
            return done;
        }

        /// <summary>現在換場玩家會不會看到畫面跳掉。被切換畫面遮住就直接換，否則先拍下舊的畫面，換了以後讓它慢慢淡掉。</summary>
        private bool MaySwap()
        {
            if (W == null || Veil.Shut) { snapshot.Forget(); return true; }
            if (Starting || hud.Dissolving) return false;      // 正要全暗，或上一張還沒淡完
            if (!snapshot.Taken)
            {
                if (!snapshot.enabled) asked = now;
                snapshot.Ask();
                if (now - asked < .5f) return false;      // 拍不到就算了，不能卡在這裡
            }
            else hud.Dissolve(snapshot.Picture, reel >= Film.Length ? 1.3f : .55f);      // 短片接回開頭時淡得慢一點
            snapshot.Forget();
            return true;
        }

        private void Build(Battle w, Core.Theater.War war = null)
        {
            if (war == null && War != null) Depart();
            War = war;
            if (war == null) field.Show(High);
            if (war != null) world.SetQuality(High);
            grade.enabled = High;
            cam.backgroundColor = Kit.Hex(Scene.Sky);
            dustColor = Color.Lerp(Kit.Hex(Scene.Path), Color.white, .15f);
            bool mal = !Scen.Field;
            Rig.ReachX = mal ? 80 : Map.FieldX - 2; Rig.ReachZ0 = mal ? -125 : -Map.FieldZ + 2; Rig.ReachZ1 = mal ? 105 : Map.FieldZ + 28; Rig.ReachD = mal ? 190 : 300;
            if (Scen.Map.Fort is { } city)
            {
                Rig.ReachX = Fort.Edge; Rig.ReachZ0 = Math.Min(city.ZOf(-Fort.Rear), city.ZOf(Fort.Start + 90)); Rig.ReachZ1 = Math.Max(city.ZOf(-Fort.Rear), city.ZOf(Fort.Start + 90)); Rig.ReachD = 240;
            }
            if (war != null) Settle(war);
            W = w;
            reel = -1;
            if (war == null) W.Appoint(0, new Officers(W, 0));      // 閒著的隊伍由部隊長自己找事做
            if (war == null) troops.Muster(W); else troops.Muster(W, war.Samples().Concat(W.Units));
            flags.Muster(W);
            fort.Muster(W, war == null ? null : W.Blocks);
            Selected.Clear();
            pings.Clear();
            sparks.Clear();
            arrows.Clear();
            dust.Clear();
            Sounds.Reset();
            shake = 0;
            Hover = null;
            Plan = null;
            Message = null;
            MessageTime = endTime = 0;
            acc = 0;
            Attacked = flame = false;
            field.SetFire(0);
            hud?.Muster();
            roster.Clear();
            if (war != null) Abreast();
        }

        /// <summary>按了開戰：先降下切換畫面，全暗、也都準備好了才開打。</summary>
        internal void Begin()
        {
            if (Starting || !Veil.Drop()) return;
            Starting = true;
            Controls.Cancel();
            hud.Drape(coming?.World == true ? null : coming?.Sc ?? Scen);
        }

        private void Fight()
        {
            Starting = false;
            if (Phase != Phase.Title) { if (War != null) { Core.Theater.War again = Found(); Build(again.Field, again); Scen = W.Sc; } else Build(new Battle(Scen)); }
            Controls.Cancel();
            Phase = Phase.Play;
            Paused = false;
            hud.Fight();
            if (War != null) { Descend(); return; }
            if (Scen.Map.Fort is { } city)
            {
                // 攻城從陣後看城，守城從城裡看牆外
                bool guard = city.Holder == 0;
                FlyTo(city.Gate, city.ZOf(guard ? 12 : 74), guard ? 105 : 125, 0, 0, 2.4f);
                Sounds.Horn(0); Sounds.Drums(2);
                Tell(guard ? "敵軍推著雲梯和衝車來了。守住牆頭和城門，撐到他們退兵。" : "點城牆就爬，點城門就撞。按「全軍攻城」會自動分派雲梯和衝車。", 9);
                return;
            }
            FlyTo(0, Scen.Field ? 56 : 14, Scen.Field ? 130 : 108, 0, 0, 2);
            if (Scen.Field) { Sounds.Horn(0); Sounds.Drums(2); Tell($"{Scen.Names[1]}軍開始推進。先佈陣，或直接全軍出擊。", 7); }
            else Tell("魏軍正沿山道走來。先別動，他們還沒發現你。", 6);
        }

        private void Finish()
        {
            Phase = Phase.End;
            if (clash != null) { FinishClash(); return; }
            if (War != null) { FinishWar(); return; }
            bool win = W.Won == true, f = Scen.Field;
            int lost = W.Kills[1];
            string a = Scen.Names[0], b = Scen.Names[1];
            bool theirsDead = W.Result(1).Any(u => u.General != null && !u.GeneralAlive), mineDead = W.Result(0).Any(u => u.General != null && !u.GeneralAlive);
            string foe = W.Units.First(u => u.Side == 1 && u.General != null).General, text;
            int trapped = W.Sprung ? W.TrappedAt : W.Trapped;
            if (f) text = win ? $"{b}軍潰敗，" + (theirsDead ? $"{foe}戰死。" : $"{foe}帶殘兵退走。") : $"{a}軍撐不住了。" + (mineDead ? "主將陣亡後，全軍士氣大跌。" : "試試先用弩兵消耗，再讓騎兵或戰車繞到側面。");
            else if (!win) text = trapped < 150 ? "魏軍還沒走深，埋伏就發動了。下次等更多人入伏再放箭。" : "入伏的人夠多，但防線被衝垮了。下次派近戰部隊擋在弩兵前面，或早點全軍出擊。";
            else text = theirsDead ? "龐涓戰死馬陵。《史記》記他臨死前說：「遂成豎子之名！」" : "魏軍潰散，但龐涓趁亂逃脫了。";
            if (W.Fort != null)
            {
                bool guard = W.Fort.Holder == 0;
                text = guard ? win ? "城守住了，" + (theirsDead ? $"{foe}死在城下。" : $"{foe}撤圍而去。") : "城破了，" + (mineDead ? "主將力戰而死。" : "殘兵從後門突圍。")
                    : win ? "城破了，" + (theirsDead ? $"{foe}戰死城中。" : $"{foe}棄城而走。") : W.T >= Scen.Limit ? "攻了太久還沒拿下來，只好退兵。" : "攻城的兵力耗盡了，只好退兵。";
            }
            int s = (int)Math.Round(W.T);
            var rows = new List<(string, string)>();
            if (!f) rows.Add(("放箭時入伏", $"{trapped} / {W.Total[1]} 人"));
            rows.Add((a + "軍陣亡", $"{lost} / {W.Total[0]} 人"));
            rows.Add((b + "軍陣亡", $"{W.Kills[0]} / {W.Total[1]} 人"));
            rows.Add(("箭矢命中", $"雙方共 {W.Shots} 發，中 {W.Hits} 發"));
            rows.Add(("用時", $"{s / 60} 分 {s % 60} 秒"));
            if (maling) { FinishMaling(win ? text : W.Fled(0) ? "我軍收兵退走。" : trapped < 150 ? "魏軍還沒走深，埋伏就發動了。" : "入伏的人夠多，但防線被衝垮了。", rows); return; }
            double share = lost / (double)W.Total[0];
            hud.Result(!win ? "敗退" : share < .38 ? "大勝" : share < .58 ? "得勝" : "慘勝", text, rows);
            Sounds.End(win);
            if (win) Sounds.Horn(2);
            Sounds.Drums(win ? 3 : 1);
        }

        /* ---- 命令 ---- */

        internal IEnumerable<Unit> Mine => W.Units.Where(u => u.Side == 0);
        internal List<Unit> Picked => Selected.Where(u => u.Live).ToList();

        internal void Only(IEnumerable<Unit> us)
        {
            List<Unit> list = us.ToList();
            Selected.Clear();
            Selected.AddRange(list);
        }

        internal void Toggle(Unit u)
        {
            if (!Selected.Remove(u)) Selected.Add(u);
        }

        internal void Tell(string text, float seconds)
        {
            Message = text;
            MessageTime = seconds;
        }

        internal void PingAt(double x, double z, bool hot = false) => pings.Add(new Ping { X = x, Z = z, Hot = hot });

        private void Exposed()
        {
            if (!W.Sprung) Tell("下令移動會暴露位置，離魏軍太近就會被發現。", 4);
        }

        internal void MoveTo(List<Unit> us, double x, double z, bool queue)
        {
            if (War != null) War.Go(us, x, z, queue); else Orders.Move(W, us, x, z, queue);
            PingAt(x, z);
            Exposed();
        }

        internal void BreachGate(List<Unit> us)
        {
            Fort f = W.Fort;
            Orders.Move(W, us, f.Gate, f.ZOf(Fort.Block), false);
            PingAt(f.Gate, f.ZOf(Fort.Block + 1.5), true);
        }

        /// <summary>改成跑步時，再亮一次剛才的落點。</summary>
        internal void PingAgain()
        {
            foreach (Unit u in Picked) if (u.Goal != null) PingAt(u.Goal.Value.X, u.Goal.Value.Z);
        }

        /// <summary>選取的隊伍在走和跑之間切換：有人在走就全部跑。</summary>
        internal void AttackUnit(List<Unit> us, Unit foe, bool run)
        {
            if (!W.Sprung) { Tell("還沒放箭。先按「放箭」發動伏擊。", 4); return; }
            Orders.Attack(W, us, foe, run);
            foreach (Unit f in us.Where(u => u.Foe != null).Select(u => u.Foe).Append(foe).Distinct()) PingAt(f.Cx, f.Cz, true);      // 分派到別隊的也亮一下
        }

        internal void ApplyPlan()
        {
            Orders.Snap(W, Plan);
            Orders.Apply(W, Plan);
            Plan = null;
            Exposed();
        }

        internal void MainOrder()
        {
            if (!W.Sprung) { W.Spring(true); return; }
            Attacked = true;
            if (War != null && Besieged == null) Orders.Charge(W); else Orders.AllOut(W);
            if (W.Fort != null && (War == null || Besieged != null)) Tell(W.Gate.Free ? "城門開了，全軍進城！" : "雲梯上牆，衝車撞門，弓弩掩護！", 5);
            Sounds.Horn(1);
            Sounds.Drums(2);
        }

        /// <summary>按下一個小選項（牌的上方那一排，或快捷鍵）。</summary>
        internal void UseSkill(Ability a)
        {
            List<Unit> us = Picked.Where(u => a.Fits(u.T)).ToList();
            if (us.Count == 0) return;
            Abilities.Press(W, us, a);
            Tell(a.On(us[0]) ? $"{a.Name}：開。{a.Tip(us[0])}" : $"{a.Name}：關。", 3);
        }

        internal void SetQuality(bool high)
        {
            High = high;
            field.SetQuality(high);
            grade.enabled = high && Phase != Phase.Map;
            world.SetQuality(high);
            Save();
        }

        /// <summary>全螢幕和視窗互換。</summary>
        internal void FullScreen()
        {
            if (Screen.fullScreen) { Screen.SetResolution(1280, 720, FullScreenMode.Windowed); return; }
            Resolution r = Screen.currentResolution;
            Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
        }

        /* ---- 鏡頭 ---- */

        internal void Look(double x, double z, double d, double yaw)
        {
            flight = null;
            Rig.X = x; Rig.Z = z; Rig.D = d; Rig.Yaw = yaw; Rig.Tilt = 0;
        }

        private void FlyTo(double x, double z, double d, double yaw, double tilt, float seconds) =>
            flight = new Flight { To = new CameraRig { X = x, Z = z, D = d, Yaw = yaw, Tilt = tilt }, X = Rig.X, Z = Rig.Z, D = Rig.D, Yaw = Rig.Yaw, Tilt = Rig.Tilt, Seconds = seconds };

        internal void GoTo(Unit u) => FlyTo(u.Cx, u.Cz + 4, 55, Rig.Yaw, Rig.Tilt, .5f);

        internal void StopFlight() => flight = null;

        private void MoveCamera(float dt)
        {
            if (flight != null)
            {
                Flight f = flight.Value;
                f.T = Mathf.Min(1, f.T + dt / f.Seconds);
                double k = M.Smooth(0, 1, f.T);
                Rig.X = M.Mix(f.X, f.To.X, k); Rig.Z = M.Mix(f.Z, f.To.Z, k); Rig.D = M.Mix(f.D, f.To.D, k); Rig.Yaw = M.Mix(f.Yaw, f.To.Yaw, k); Rig.Tilt = M.Mix(f.Tilt, f.To.Tilt, k);
                flight = f.T >= 1 ? (Flight?)null : f;
            }
            else if (Filming) Film.Aim(take, reel, Rig);
            else if (Phase == Phase.Title) Rig.Yaw += Math.Cos(now * .25) * .054 * dt;
            cam.fieldOfView = Screen.width < Screen.height ? 54 : 42;
            Rig.Place(W.Map, out double x, out double y, out double z, out double look);
            cam.transform.position = new Vector3((float)x, (float)y, -(float)z);
            cam.transform.LookAt(new Vector3((float)Rig.X, (float)look, -(float)Rig.Z));
            if (Filming) cam.transform.Rotate(0, (float)Film.Aside * Mathf.Rad2Deg, 0, Space.World);
            shake = Mathf.MoveTowards(shake, 0, dt * 2.5f);
            if (shake > 0) cam.transform.position += new Vector3(Mathf.Sin(now * 71) * .6f, Mathf.Sin(now * 93), 0) * shake * shake * .09f;
            if (War != null) Soar(); else field.Follow(cam.transform.position, (float)Rig.D);
        }

        /// <summary>介面座標（y 向下）換成地面位置。</summary>
        internal bool Ground(Vector2 p, out double x, out double z)
        {
            Ray r = cam.ScreenPointToRay(new Vector3(p.x * hud.Scale, Screen.height - p.y * hud.Scale, 0));
            return CameraRig.Ground(W.Map, r.origin.x, r.origin.y, -r.origin.z, r.direction.x, r.direction.y, -r.direction.z, out x, out z);
        }

        /// <summary>戰場上一點在介面上的位置；在鏡頭後面就回傳 false。</summary>
        internal bool ToScreen(double x, double y, double z, out Vector2 p)
        {
            Vector3 s = cam.WorldToScreenPoint(new Vector3((float)x, (float)y, -(float)z));
            p = new Vector2(s.x / hud.Scale, (Screen.height - s.y) / hud.Scale);
            return s.z > cam.nearClipPlane;
        }

        /// <summary>點到誰：量游標到「腳—頭」這條線段的距離。拉近後人很大，可點範圍跟著放寬。</summary>
        /// <summary>點到哪一隊頭上的旗。</summary>
        internal Unit FlagAt(Vector2 p) => hud.FlagAt(p);

        internal Unit UnitAt(Vector2 p)
        {
            Unit best = FlagAt(p);
            if (best != null) return best;
            if (War != null && Rig.D > Afar) return null;
            float bk = 1;
            foreach (Man m in W.Men)
            {
                if (m.U.Rout || !ToScreen(m.X, m.H + .1, m.Z, out Vector2 a) || !ToScreen(m.X, m.H + (m.U.T.Big ? 3 : m.U.T.Cav ? 2.8 : 2), m.Z, out Vector2 b)) continue;
                Vector2 v = b - a;
                float l2 = v.sqrMagnitude, t = l2 > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, v) / l2) : 0, k = (a + v * t - p).magnitude / Mathf.Max(26, Mathf.Sqrt(l2) * .3f);
                if (k < bk) { bk = k; best = m.U; }
            }
            return best;
        }

        /// <summary>一個螢幕像素在距離 1 時對應的公尺數。</summary>
        internal double PixelSize => 2 * Math.Tan(cam.fieldOfView * Math.PI / 360) / (Screen.height / hud.Scale);

        /* ---- 每幀 ---- */

        private void Update()
        {
            double began = Time.realtimeSinceStartupAsDouble;
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            now += dt;
            if (RealmTurn(dt)) return;
            // 每幀撥一點時間準備下一場；畫面慢的電腦一幀本來就長，按比例多撥一些才不會等太久
            float frame = Time.unscaledDeltaTime * 1000;
            if (coming != null) Prepare(Veil.Shut ? Mathf.Clamp(frame * .6f, 12, 80) : Mathf.Clamp(frame * .25f, 4, 40));
            if (lifting && coming == null && Veil.MayLift) { lifting = false; Veil.Lift(); }
            Veil.Update(dt, coming == null ? 1 : ((coming.World ? world.Share : field.Share) + troops.Share) / 2 * .98);
            if (Starting && coming == null && Veil.MayLift) { Fight(); Veil.Lift(); }
            hud.Resize();
            if (Phase == Phase.Play && !hud.Halted) Controls.Keys(dt);
            if (Filming) Reel(dt);
            else if (War != null) { if (Phase != Phase.Title && !Paused) March(dt); }
            else if (Phase != Phase.Title && !Paused)
            {
                acc = Math.Min(.2, acc + dt * (Phase == Phase.Play ? Rate : 1));
                while (acc >= Pace.Dt) { W.Step(); acc -= Pace.Dt; }
                Events();
                if (W.Won != null && Phase == Phase.Play && (endTime += dt) > 2.2f) Finish();
            }
            MessageTime -= dt;
            if ((uiTime += dt) > .1f)
            {
                uiTime = 0;
                Hover = Phase == Phase.Play ? Controls.UnderMouse() : null;
                if (Phase == Phase.Play) hud.Refresh();
            }
            Sounds.Listen(Rig.X, Rig.Z, Rig.D, cam.transform.right);
            Sounds.Update(W, Phase, Paused, Filming, dt);
            if (Keyboard.current?.f11Key.wasPressedThisFrame == true) FullScreen();
            MoveCamera(dt);
            Draw(Paused || Phase == Phase.Title && !Filming ? 1 : (float)(acc / Pace.Dt), dt);
            hud.Tags();
            hud.Animate(dt);
            Cost += (float)(Time.realtimeSinceStartupAsDouble - began) * 1000;
        }

        /// <summary>規則和畫面的程式到現在一共算了幾毫秒，不含顯示卡；自動檢查用來看快慢。</summary>
        internal float Cost, Rules, LandCost;

        private void Events()
        {
            foreach (BattleEvent e in W.Events)
                switch (e.Kind)
                {
                    case EventKind.Crash:
                        dust.Burst(W.Map, e.X, e.Z);
                        if (Rig.D < 70) shake = Mathf.Max(shake, (float)Hearing.Near(Rig.X, Rig.Z, Rig.D, e.X, e.Z));      // 拉近看才會震
                        break;
                    case EventKind.Parry:      // 兵器、盾牌碰出火星
                    case EventKind.Block:
                        if (sparks.Count < 80) sparks.Add(new Spark { P = new Vector3((float)e.X, (float)e.H + 1.4f, -(float)e.Z), Life = 1 });
                        break;
                    case EventKind.Arrive:
                        troops.Join(W);
                        flags.Join(W);
                        hud.Muster();
                        Tell($"{(e.U.Side == 0 ? "援軍" : "敵方的援軍")}從{Hud.Where(W, e.U.Side, e.From)}到了！", 6);
                        Sounds.Horn(e.U.Side);
                        break;
                    case EventKind.Ram:
                    case EventKind.Breach:
                        for (int i = 0; i < (e.Kind == EventKind.Breach ? 10 : 2); i++) dust.Burst(W.Map, e.X + (i % 5 - 2) * 1.2, e.Z);
                        if (Rig.D < 90) shake = Mathf.Max(shake, (float)Hearing.Near(Rig.X, Rig.Z, Rig.D, e.X, e.Z) * (e.Kind == EventKind.Breach ? 1 : .5f));
                        if (e.Kind == EventKind.Ram || W.Fort == null) break;
                        Tell(W.Fort.Holder == 0 ? "城門失守！快派人堵住門口。" : W.Gate.Broken ? "城門撞破了，衝進去！" : "我軍從裡面打開了城門！", 6);
                        Sounds.Drums(3);
                        break;
                    case EventKind.Stick:
                        arrows.Stick(e.Arrow);
                        break;
                    case EventKind.Spring:
                        Sounds.Drums(3);
                        flame = !Scen.Field;
                        Tell(e.Order ? "萬弩齊發！魏軍亂了陣腳。" : "伏兵被發現了，魏軍搶先反應！", 6);
                        break;
                    case EventKind.Rout:
                        if (e.U.General == null) Tell($"{Scen.Names[e.U.Side]}軍{e.U.Name}潰逃了！", 3.5f);
                        else { Tell($"{Scen.Names[e.U.Side]}軍主將隊潰逃，全軍士氣低落！", 6); Sounds.Drums(2); }
                        break;
                    case EventKind.Rally:
                        Tell($"{Scen.Names[e.U.Side]}軍{e.U.Name}重整隊伍，回來了！", 4);
                        if (e.U.Side == 0) Sounds.Drums(1);
                        break;
                    case EventKind.General: Tell($"{e.U.General}陣亡，{Scen.Names[e.U.Side]}軍士氣大跌！", 6); Sounds.Drums(2); break;
                }
            Sounds.Fight(W.Events);
            W.Events.Clear();
        }

        /// <summary>貼著地面坡度放一個圓或環。</summary>
        private void Lay(double x, double z, double sx, double sz, Color32 c, float inner = 0, double lift = .09)
        {
            double h = W.Map.Surface(x, z), gx = (W.Map.Surface(x + .6, z) - h) / .6, gz = (W.Map.Surface(x, z + .6) - h) / .6;
            marks.Add(new Vector3((float)x, (float)(h + lift), -(float)z), new Vector3((float)sx, (float)(gx * sx), 0), new Vector3(0, (float)(gz * sz), -(float)sz), c, inner);
        }

        private static readonly Color32 White = new Color32(255, 255, 255, 242), Gold = new Color32(255, 226, 160, 230), Red = new Color32(255, 58, 34, 242), Sky = new Color32(206, 240, 255, 235);

        private void Draw(float al, float dt)
        {
            Shader.SetGlobalFloat("_ZgTime", now);
            troops.Bear(flags.Standards);
            troops.Draw(cam, High, al, dt, W.T, War != null ? Specks : 1e6f);
            flags.Draw(troops.Of, dt, now);
            fort.Draw(al, cam.transform.position, High);
            marks.Clear();
            glow.Clear();
            float half = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) / 2;      // 火光大小用和網頁版相同的算法
            Vector3 right = cam.transform.right, up = cam.transform.up;
            void Glow(Vector3 p, float w, float h, Color32 c) => glow.Add(p, right * w, up * h, c);

            if (!High || Scen.Torch)
            {
                Color32 shade = Kit.Hex(0x1c0f22, (float)Scene.Blob);
                foreach (Figure f in troops.Figures)
                {
                    Man m = f.M;
                    if (f.Hidden || m.Dead > 0) continue;
                    UnitType t = m.U.T;
                    if (!High) Lay(f.Px + .55, -f.Pz - .12, t.Big ? 3.6 : t.Cav ? 1.9 : 1.15, t.Big ? 2.2 : t.Cav ? .8 : .5, shade);
                    if (!Scen.Torch || m.U.Side != 1 || m.Id % 4 != 0) continue;
                    float c = Mathf.Cos((float)m.A), s = Mathf.Sin((float)m.A);
                    var at = new Vector3(f.Px + c * .5f + s * .4f, f.Py + (t.Cav ? 3.3f : 2.6f) + Mathf.Sin(now * 11 + m.Id) * .06f, f.Pz - s * .5f + c * .4f);
                    Glow(at, 3.6f * half, 3.6f * half, White);
                    Glow(at + Vector3.down * 1.2f, 13 * half, 13 * half, new Color32(255, 255, 255, 76));
                }
            }
            if (Phase == Phase.Play) { if (War == null || Rig.D < 700) { Circles(); Ranges(); } Selection(); }
            for (int i = pings.Count - 1; i >= 0; i--)
            {
                Ping p = pings[i];
                p.T += dt * 1.8f;
                if (p.T >= 1) { pings.RemoveAt(i); continue; }
                pings[i] = p;
                for (int k = 0; k < 20; k++)
                {
                    double a = k / 20.0 * Math.PI * 2, r = 1 + p.T * 5;
                    Lay(p.X + Math.Cos(a) * r, p.Z + Math.Sin(a) * r, .5 * (1 - p.T), .5 * (1 - p.T), p.Hot ? Red : Gold, 0, .22);
                }
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark s = sparks[i];
                s.Life -= dt * 6;
                if (s.Life <= 0) { sparks.RemoveAt(i); continue; }
                sparks[i] = s;
                Glow(s.P, 1.5f * half, 1.5f * half, White);
            }
            if (flame)
            {
                float k = 3 + Mathf.Sin(now * 13) * .25f + Mathf.Sin(now * 7.3f) * .25f;
                Glow(field.Flame, k, k * 1.3f, White);
                field.SetFire(1.9f + Mathf.Sin(now * 11) * .25f);
            }
            marks.Flush();
            glow.Flush();
            dust.Draw(W, cam, dustColor, Filming ? dt : Phase == Phase.Title || Paused ? 0 : dt * (float)Rate);
            arrows.Draw(cam, W, al, High);
        }

        /// <summary>主將的能力圈：自己的金色、對方的紅色。選了主將，圈裡得到加成的人腳下也有金環。</summary>
        private void Circles()
        {
            foreach (Unit g in W.Units)
            {
                if (!Battle.Leads(g)) continue;
                bool on = Picked.Contains(g) || Hover == g;
                Color32 c = g.Side == 0 ? Gold : Red;
                c.a = (byte)(on ? 240 : g.Side == 0 ? 170 : 125);
                // 貼著地面的一圈線。鏡頭拉遠時加粗才看得見，貼近時只是一條細線
                const int parts = 180;
                double wide = Math.Max(on ? .13 : .09, Rig.D * (on ? .0055 : .004));
                Vector3 In(int i) => Edge(i, g.Aura - wide);
                Vector3 Out(int i) => Edge(i, g.Aura + wide);
                Vector3 Edge(int i, double r)
                {
                    double a = i * Math.PI * 2 / parts, x = g.Cx + Math.Cos(a) * r, z = g.Cz + Math.Sin(a) * r;
                    return new Vector3((float)x, (float)(W.Map.Surface(x, z) + .22), -(float)z);
                }
                for (int i = 0; i < parts; i++) marks.Strip(In(i), Out(i), In(i + 1), Out(i + 1), c);
                if (!on) continue;
                foreach (Unit u in W.Units)
                    if (u.Inspired && u.Side == g.Side && !Picked.Contains(u))
                        foreach (Man m in u.Men) Ring(m, c, .12);
            }
        }

        /// <summary>選到的遠程部隊射得多遠：地上一圈虛線。滑鼠指著敵人的遠程部隊時，用紅色畫它的。</summary>
        private void Ranges()
        {
            var ours = new List<RangeRing.Circle>();
            var theirs = new List<RangeRing.Circle>();
            void Take(Unit u, List<RangeRing.Circle> to) { if (RangeRing.Of(u) > 0) to.Add(RangeRing.Around(W, u)); }
            foreach (Unit u in Picked) Take(u, ours);
            if (Hover != null && !Selected.Contains(Hover)) Take(Hover, Hover.Side == 0 ? ours : theirs);
            double wide = Math.Max(.07, Rig.D * .003);      // 貼近看時也只是一條細線
            void Draw(List<RangeRing.Circle> all, Color32 c)
            {
                foreach (RangeRing.Dash d in RangeRing.Dashes(all))
                    for (int i = 0; i < 2; i++)
                    {
                        double a = M.Mix(d.A0, d.A1, i / 2.0), b = M.Mix(d.A0, d.A1, (i + 1) / 2.0);
                        marks.Strip(At(d.On, a, -wide), At(d.On, a, wide), At(d.On, b, -wide), At(d.On, b, wide), c);
                    }
            }
            Vector3 At(RangeRing.Circle o, double a, double off)
            {
                double r = o.Far(a) + off, x = o.X + Math.Cos(a) * r, z = o.Z + Math.Sin(a) * r;
                return new Vector3((float)x, (float)(W.Map.Surface(x, z) + .24), -(float)z);
            }
            Draw(ours, Sky);
            Draw(theirs, Red);
        }

        /// <summary>一個人腳下的細環：步兵是圓的，馬和車是長的、順著朝向。大小照身體，旁邊的人不會疊在一起；線寬照公尺算，車的環才不會白成一片。</summary>
        private void Ring(Man m, Color32 c, double lift)
        {
            UnitType t = m.U.T;
            double l = t.Big ? 2.9 : t.Cav ? 1.5 : .56, w = t.Big ? 2.3 : t.Cav ? .78 : .56, fwd = t.Big ? 1.5 : 0;
            double line = Math.Max(t.Big ? .15 : t.Cav ? .12 : .09, Rig.D * .0021), ca = Math.Cos(m.A), sa = Math.Sin(m.A), x = m.X + ca * fwd, z = m.Z + sa * fwd;
            double h = W.Map.Height(x, z), gx = (W.Map.Height(x + .6, z) - h) / .6, gz = (W.Map.Height(x, z + .6) - h) / .6;
            if (m.H > h + .5) { h = m.H; gx = gz = 0; }      // 在牆上、梯子上
            marks.Add(new Vector3((float)x, (float)(h + lift), -(float)z), new Vector3((float)(ca * l), (float)((gx * ca + gz * sa) * l), -(float)(sa * l)),
                new Vector3((float)(-sa * w), (float)((-gx * sa + gz * ca) * w), -(float)(ca * w)), c, (float)Math.Max(.35, 1 - line / w));
        }

        /// <summary>選取的人腳下一圈白環；要去的地方畫出站位和路線。</summary>
        private void Selection()
        {
            void Ghost(Unit u, double x, double z, double a, int files)
            {
                // 每個人一點：步兵圓的，馬和車是長的，順著朝向
                double c = Math.Cos(a), s = Math.Sin(a), l = u.T.Big ? 2.3 : u.T.Cav ? 1.15 : .36, w = u.T.Big ? 1.5 : u.T.Cav ? .5 : .36;
                Color32 pale = Gold;
                pale.a = 150;
                for (int i = 0; i < u.Men.Count; i++)
                {
                    Battle.SlotPos(i, u.Men.Count, x, z, a, files, u.T, out double px, out double pz);
                    W.Map.Clear(ref px, ref pz, u.T.Body);
                    double h = W.Map.Surface(px, pz), gx = (W.Map.Surface(px + .6, pz) - h) / .6, gz = (W.Map.Surface(px, pz + .6) - h) / .6;
                    marks.Add(new Vector3((float)px, (float)(h + .16), -(float)pz), new Vector3((float)(c * l), (float)((gx * c + gz * s) * l), -(float)(s * l)), new Vector3((float)(-s * w), (float)((-gx * s + gz * c) * w), -(float)(c * w)), pale);
                }
                Vector3 At(V3 p) => new Vector3((float)p.X, (float)p.Y, -(float)p.Z);
                foreach (V3[] b in Footprint.Frame(W.Map, u, x, z, a, files, Math.Max(.16, Rig.D * .0022))) marks.Strip(At(b[0]), At(b[1]), At(b[2]), At(b[3]), Gold);
            }
            void Trail(double x0, double z0, double x1, double z1, Color32 c)
            {
                // 拉遠時點放大、隔開，走很遠的路也看得到往哪裡去
                double gap = Math.Max(3.2, Rig.D * .022), size = Math.Max(.42, Rig.D * .003);
                int n = (int)(M.Hyp(x1 - x0, z1 - z0) / gap);
                for (int i = 1; i < n; i++) Lay(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n, size, size, c, 0, .2 + size * .3);
            }
            bool close = War == null || Rig.D < Afar;
            if (Plan != null) foreach (LineSlot o in Plan) Ghost(o.U, o.X, o.Z, o.A, o.Files);
            foreach (Unit u in Picked)
            {
                if (close) foreach (Man m in u.Men) Ring(m, White, .13);
                if (u.Goal != null && !u.Kiting)
                {
                    Goal g = u.Goal.Value;
                    if (Plan == null && close) Ghost(u, g.X, g.Z, g.A, u.Files);
                    double fx = u.Cx, fz = u.Cz;
                    foreach ((double lx, double lz) in u.Legs) { Trail(fx, fz, lx, lz, Gold); fx = lx; fz = lz; }
                    Trail(fx, fz, g.X, g.Z, Gold);
                    foreach (Goal q in u.Queue) { Trail(g.X, g.Z, q.X, q.Z, Gold); g = q; }
                }
                else if (u.Foe != null && u.Busy < 3) Trail(u.Cx, u.Cz, u.Foe.Cx, u.Foe.Cz, Red);
            }
        }

        /// <summary>切到別的視窗時，收掉拖到一半的動作。</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Controls?.Cancel();
        }

        internal void Quit() => Application.Quit();
    }
}
