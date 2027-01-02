using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 發佈前的自動檢查：用 -check 資料夾 啟動時，自己打一小段自由會戰、存下截圖，再用結束代碼回報成敗。
    /// 平常玩不會執行。由 .github/workflows/release.yml 使用，那裡分成 -battle、-realm、-tales 三份同時跑；都沒寫就全部跑。
    /// </summary>
    internal sealed class SelfCheck : MonoBehaviour
    {
        private ZhanguoGame game;
        private string folder, problem;
        private bool broken;
        private string note = "";

        /// <summary>要檢查的話就開始，回傳有沒有開始。</summary>
        public static bool StartIfAsked(ZhanguoGame game)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-check");
            if (i < 0 || i + 1 >= args.Length) return false;
            Application.runInBackground = true;
            var c = game.gameObject.AddComponent<SelfCheck>();
            c.game = game;
            c.folder = args[i + 1];
            Directory.CreateDirectory(c.folder);
            Application.logMessageReceived += c.Listen;
            c.StartCoroutine(c.Run());
            return true;
        }

        private void Listen(string text, string stack, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning) Fail($"{text}\n{stack}");
            if (type == LogType.Exception) broken = true;
        }

        /// <summary>程式出錯就馬上結束，不讓打包流程空等到逾時。</summary>
        private void Update()
        {
            if (broken) Finish();
        }

        private void Finish()
        {
            broken = false;
            StopAllCoroutines();
            File.WriteAllText(Path.Combine(folder, "result.txt"), (problem ?? "ok") + $"，{SystemInfo.graphicsDeviceName}，{SystemInfo.graphicsDeviceType}{note}");
            Application.Quit(problem == null ? 0 : 1);
        }

        private void Fail(string why)
        {
            if (problem == null) problem = why;
        }

        private IEnumerator Run()
        {
            string[] args = Environment.GetCommandLineArgs(), parts = { "-battle", "-siege", "-realm", "-tales", "-world" };
            bool On(string part) => args.Contains(part) || !parts.Any(args.Contains);
            yield return new WaitForSecondsRealtime(3);
            if (On("-battle")) yield return Battle();
            if (On("-siege")) yield return Siege();
            if (On("-realm")) yield return Realm();
            if (On("-world")) yield return World();
            if (On("-tales")) { yield return Stories(); yield return Storms(); }
            Finish();
        }

        /// <summary>一張天下：從主選單進去，推拉鏡頭、建設、招兵、行軍、野戰、攻城，再回主選單打一場普通的。</summary>
        private IEnumerator World()
        {
            IEnumerator Unfurled() { while (!game.Hud.Unfurled || game.Hud.Dissolving) yield return null; }
            yield return Unfurled();
            IEnumerator Frames(string what)
            {
                float t = Time.realtimeSinceStartup, cost = game.Cost, rules = game.Rules, land = game.LandCost;
                int n = 0;
                while (Time.realtimeSinceStartup - t < 2) { n++; yield return null; }
                note += $"，{what} {n / 2f:0} 幀（程式 {(game.Cost - cost) / n:0.0} ms，其中規則 {(game.Rules - rules) / n:0.0}、地形 {(game.LandCost - land) / n:0.0}）";
            }
            yield return Frames("主選單的戰場");      // 拿原本的戰場當對照
            yield return Shot("80-menu");
            float began = Time.realtimeSinceStartup;
            game.Hud.Press("theater");
            while (game.Phase != Phase.Play || game.Veil.Busy) { if (Time.realtimeSinceStartup - began > 120) { Fail("一張天下兩分鐘還沒開好"); yield break; } yield return null; }
            note += $"，一張天下載入 {Time.realtimeSinceStartup - began:0.0} 秒";
            yield return new WaitForSecondsRealtime(5);
            yield return Shot("81-start");
            Core.Theater.War war = game.War;
            Core.Theater.City home = war.Cities[0], near = war.Cities[1];
            IEnumerator See(string name, double x, double z, double d, double yaw)
            {
                game.Look(x, z, d, yaw);
                yield return new WaitForSecondsRealtime(d < 600 ? 3.5f : 1.2f);      // 近的地形和草是走到才做的
                yield return Shot(name);
            }
            void Run(double seconds, Func<bool> done)
            {
                for (int i = 0; i < seconds * 30 && !done(); i++) { war.Step(); war.Field.Events.Clear(); war.News.Clear(); }
            }
            game.Paused = false;
            yield return See("82-sky", 0, 200, 3000, 0);
            yield return Frames("高空");
            yield return See("83-land", home.X + 300, home.Z + 100, 1100, .2);
            yield return See("84-city", home.X, home.Z + 60, 420, .35);
            yield return See("85-gate", home.Fort.Gate, home.Fort.ZOf(16), 60, .5);
            yield return Frames("城門前");
            yield return new WaitForSecondsRealtime(8);
            yield return Frames("城門前停一會兒");
            var farm = home.Plot(Core.Theater.Work.Farm);
            yield return See("86-farm", farm.X, farm.Z + 30, 150, .6);
            var camp = home.Plot(Core.Theater.Work.Camp);
            yield return See("87-camp", camp.X, camp.Z, 90, -.4);
            var market = home.Plot(Core.Theater.Work.Market);
            yield return See("88-market", market.X, market.Z, 80, .3);
            game.Look(800, 1500, 120, .3);      // 最密的林子，點最多
            yield return Frames("剛進林子");
            yield return See("88b-woods", 800, 1500, 120, .3);
            yield return new WaitForSecondsRealtime(8);
            yield return Frames("林子裡停一會兒");
            game.Hud.OpenCity(home);
            war.Gold[0] = 2000;
            if (!war.Build(home, Core.Theater.Work.Camp) || !war.Hire(home, "ji")) Fail("咸陽不能建設或招兵");
            yield return See("89-panel", home.X, home.Z + 80, 330, 0);
            int before = game.Mine.Count();
            Run(700, () => home.Building == null && home.Hiring.Count == 0);
            if (home.Built[1] != 2 || game.Mine.Count() != before + 1) Fail("兵營沒有蓋好，或新兵沒有練成");
            yield return new WaitForSecondsRealtime(.5f);
            game.Hud.OpenCity(null);
            // 全軍走去少梁，路上看一眼
            game.Only(game.Mine.Where(u => u.Live));
            game.MoveTo(game.Picked, near.Fort.Gate, near.Fort.ZOf(-60), false);
            game.Rate = 20;
            yield return new WaitForSecondsRealtime(10);
            Unit head = game.Mine.First(u => u.Live && u.General == null);
            yield return Frames("行軍二十倍");
            yield return See("90-march", head.Cx, head.Cz, 110, .6);
            yield return See("91-route", head.Cx + 300, head.Cz - 400, 1500, 0);
            game.Rate = 1;
            Run(2400, () => near.Siege && war.Field.Engines.Count > 0);
            if (!near.Siege) Fail("大軍沒有走到少梁城下");
            yield return new WaitForSecondsRealtime(1);
            yield return See("92-siege", near.X, near.Fort.ZOf(70), 300, .2);
            game.MainOrder();
            Run(200, () => war.Field.Men.Count(m => m.Up && m.U.Side == 0) > 12 || war.Field.Gate != null && war.Field.Gate.Free);
            yield return See("93-storm", near.Fort.Gate, near.Fort.ZOf(20), 90, .5);
            yield return Frames("攻城");
            yield return See("94-above", near.X, near.Z, 700, 0);
            game.Hud.OpenCity(near);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("95-foe-panel");
            for (int k = 0; k < 4 && near.Side == 1; k++) { Run(60, () => near.Side == 0); game.MainOrder(); }
            yield return new WaitForSecondsRealtime(1);
            yield return See("96-after", near.X, near.Fort.ZOf(20), 260, .2);
            war.Won = true;
            for (float at = Time.realtimeSinceStartup; game.Phase != Phase.End && Time.realtimeSinceStartup - at < 60;) yield return null;      // 檢查機一秒兩三幀，兩秒半要等很久
            yield return new WaitForSecondsRealtime(2);
            if (game.Phase != Phase.End) Fail("贏了沒有跳出結果");
            yield return Shot("97-won");
            game.Hud.Menu();
            while (game.Loading) yield return null;
            yield return Unfurled();
            yield return new WaitForSecondsRealtime(1);
            if (game.War != null) Fail("回到主選單，一張天下還沒收掉");
            yield return Shot("98-menu-again");
        }

        /// <summary>自由會戰：選單、編制、換地圖、下令、打一小段。</summary>
        private IEnumerator Battle()
        {
            IEnumerator Unfurled() { while (!game.Hud.Unfurled || game.Hud.Dissolving) yield return null; }
            yield return Unfurled();
            yield return Shot("1-menu");
            game.Hud.Press("keys");
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("19-keys");
            game.Hud.Menu();
            yield return Unfurled();
            game.Hud.Press("maling");
            yield return new WaitForSecondsRealtime(.6f);      // 舊的收起來、新的攤到一半
            yield return Shot("17-unroll");
            yield return Unfurled();
            yield return Shot("18-story");
            // 開始埋伏要換成新的一場，不是背景短片裡走到一半的那場；打到一半回主選單，短片要重新開始
            Core.Battle film = game.W;
            game.Hud.Press("ambush");
            while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
            if (game.W == film || game.Filming || game.Scen.Field) Fail("按了開始埋伏，打的還是背景短片");
            yield return new WaitForSecondsRealtime(2);
            yield return Shot("26-ambush");
            // 戰鬥中叫出選單：停下來、同一卷竹簡；設定看完回到這一卷，繼續作戰就接著打
            double when = game.W.T;
            game.Hud.Halt();
            yield return Unfurled();
            yield return Shot("27-halt");
            game.Hud.Press("settings");
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("28-settings");
            if (!game.Paused || game.W.T > when + .3) Fail("叫出選單以後仗還在打");
            game.Hud.Halt();
            yield return Unfurled();
            game.Hud.Press("resume");
            yield return new WaitForSecondsRealtime(1);
            if (game.Paused || game.Hud.Halted || game.W.T <= when) Fail("按了繼續作戰，仗沒有接著打");
            game.Hud.Menu();
            while (game.Loading) yield return null;
            yield return Unfurled();
            if (!game.Filming) Fail("回主選單以後背景短片沒有放");
            if (game.Sounds.Missing.Count > 0) Fail("音效沒有打包進去：" + string.Join("、", game.Sounds.Missing));
            game.Hud.Fresh();
            while (game.Loading || game.Hud.Dissolving) yield return null;
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("6-setup");
            game.Hud.ShowEnlist();
            while (game.Loading || game.Hud.Dissolving) yield return null;
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("8-cards");
            // 像玩家一樣連換國家和地圖，看主執行緒最久停多久；最後一次還沒準備好就按開戰
            string speed = "";
            foreach ((string a, string b, string map) in new[] { ("wei", "qin", "plain"), ("chu", "qin", "plain"), ("chu", "zhao", "river:2026"), ("wei", "qin", "plain:7") })
            {
                // 要比對淡出的那一次，得等上一次先淡完，不然拍不到換場前的畫面；其他幾次照玩家連點的樣子接著換
                if (map.StartsWith("river")) while (game.Hud.Dissolving) yield return null;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                game.Load(Army.Field(a, b, map, 1500, null));
                double click = clock.Elapsed.TotalMilliseconds;
                game.Worst = 0;
                if (map.StartsWith("river")) yield return Dissolves();
                if (a != "wei" || speed == "") while (game.Loading) yield return null;
                else
                {
                    game.Begin();
                    while (!game.Veil.Shut) yield return null;
                    yield return Shot("7-switch");
                    while (game.Starting) yield return null;
                }
                speed += $"\n換成 {a}、{b}、{map}：按下 {click:F1} ms，之後最久一次 {game.Worst:F1} ms，共 {clock.Elapsed.TotalMilliseconds:F0} ms";
            }
            note += speed + dissolve;
            while (game.Veil.Busy) yield return null;      // 等切換畫面完全亮起來，截圖才看得清楚
            // 待命：從正面近看一隊還沒動的短兵，每個人的姿勢都要不一樣
            Unit rest = game.Mine.First(u => u.Type == "dao");
            Man post = rest.Men[rest.Files / 2];
            game.Look(post.X, post.Z, 5, Math.PI);
            yield return new WaitForSecondsRealtime(.6f);
            yield return Shot("14-idle");
            // 軍旗：近看主將的旗和旁邊幾隊，字、旗徽、飄帶、羽毛都要看得清楚
            Unit lead = game.Mine.First(u => u.General != null);
            game.Look(lead.Cx, lead.Cz, 18, .35);
            yield return new WaitForSecondsRealtime(.6f);
            yield return Shot("53-flag");
            // 目的地的框和箭頭
            var some = game.Mine.Where(u => u.General == null).Take(4).ToList();
            game.Only(some);
            double mx = some.Average(u => u.Cx), mz = some.Average(u => u.Cz) - 45;
            game.MoveTo(some, mx, mz, false);
            game.Look(mx, mz + 14, 62, .3);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("9-orders");
            // 射程圈和牌上方的小選項：選弩兵，打開避敵
            Unit bow = game.Mine.First(u => u.T.Archer);
            game.Only(new[] { bow });
            game.UseSkill(Abilities.Evade);
            if (!Abilities.Evade.On(bow)) Fail("按了避敵卻沒有打開");
            game.Look(bow.Cx, bow.Cz - 20, 150, .3);
            yield return new WaitForSecondsRealtime(1);
            // 小選項淡入以後要一直亮著，不能每次重算介面就閃一下
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime)
            {
                if (game.Hud.SkillsShown < .999f) Fail($"牌上方的選項在閃：淡入一秒後透明度又變成 {game.Hud.SkillsShown:F2}");
                yield return null;
            }
            yield return Shot("12-skill");
            game.UseSkill(Abilities.Evade);
            // 盾牆、架戟：按下去要開、人要真的擺出來，再按一次要收起來
            foreach ((string type, Ability a, string shot) in new[] { ("dun", Abilities.Wall, "54-wall"), ("ji", Abilities.Brace, "55-brace") })
            {
                Unit u = game.Mine.First(q => q.Type == type && q.General == null);
                game.Only(new[] { u });
                game.UseSkill(a);
                if (!a.On(u)) Fail($"按了{a.Name}卻沒有打開");
                game.Look(u.Cx, u.Cz - 2, 10, Math.PI + .55);
                for (int i = 0; i < 30 * 4; i++) game.W.Step();      // 檢查機畫得很慢，等真實時間的話戰場上才過一秒
                if (u.Poise < 1) Fail($"{a.Name}四秒了還沒擺好");
                // 畫面上的人一排一排擺好，每一幀最多算 .1 秒，所以等到真的擺好再拍
                for (float t = 0; t < 60 && u.Men.Any(m => game.Troops.Of(m).Stance.Set < 1); t += Time.unscaledDeltaTime) yield return null;
                if (u.Men.Any(m => game.Troops.Of(m).Stance.Set < 1)) Fail($"{a.Name}的姿勢一直沒有擺好");
                yield return Shot(shot);
                game.UseSkill(a);
                if (a.On(u)) Fail($"再按一次{a.Name}沒有收起來");
            }
            // 部隊牌：動搖裂開、快潰逃缺角、潰逃斷成兩截，士氣回來要補好。暫停著改數字，看完改回去
            game.Paused = true;
            List<Unit> hurt = game.Mine.Where(u => u.General == null).Skip(1).Take(3).ToList();
            double[] spirit = hurt.Select(u => u.Morale).ToArray();
            yield return new WaitForSecondsRealtime(.5f);
            yield return new WaitForEndOfFrame();
            Color32[] whole = Grab();
            hurt[0].Morale = Pace.Waver - 4; hurt[1].Morale = Tally.Ruin - 4; hurt[2].Morale = 5; hurt[2].Rout = true;
            game.Look(hurt[1].Cx, hurt[1].Cz - 10, 45, .3);
            yield return new WaitForSecondsRealtime(.5f);
            if (!hurt.Select(game.Hud.TallyOf).SequenceEqual(new[] { Tally.Cracked, Tally.Ruined, Tally.Snapped })) Fail("士氣掉了，牌沒有跟著破：" + string.Join("、", hurt.Select(game.Hud.TallyOf)));
            yield return Shot("16-tally");
            yield return new WaitForEndOfFrame();
            Color32[] torn = Grab();
            string change = string.Join("、", hurt.Select(u => Apart(whole, torn, game.Hud.CardFace(u)).ToString("F1")));
            note += "\n裂開、快碎、斷掉的牌和完整的差 " + change + "（滿分 255）";
            if (hurt.Any(u => Apart(whole, torn, game.Hud.CardFace(u)) < 3)) Fail("牌該破了，畫面上卻沒有變：" + change);
            for (int i = 0; i < hurt.Count; i++) { hurt[i].Morale = spirit[i]; hurt[i].Rout = false; }
            yield return new WaitForSecondsRealtime(.3f);
            if (hurt.Any(u => game.Hud.TallyOf(u) != Tally.Whole)) Fail("士氣回來了，牌沒有補好");
            game.Paused = false;
            // 跑步：從側面看一隊正在跑的短兵
            Unit runner = game.Mine.First(u => u.Type == "dao");
            game.Only(new[] { runner });
            game.W.OrderMove(runner, runner.Cx, runner.Cz - 90, null, 0, false, true);
            for (int i = 0; i < 30 * 9; i++) game.W.Step();
            if (runner.Men.Count(m => Strides.Running(Pace.Gait(m.V, m.U.T.Speed)) > .9) < runner.Men.Count / 2) Fail("下令跑步，九秒後還有一半以上的人在走");
            Man flank = runner.Men.OrderByDescending(m => m.X).First();      // 鏡頭在 +x 那一側，看最外面的一排
            game.Look(flank.X, flank.Z, 7, Math.PI / 2);
            yield return new WaitForSecondsRealtime(.4f);
            yield return Shot("13-run");
            game.Only(new Unit[0]);
            // 戰車：從右後方近看最外面的一輛，車輪、藤編的車廂和站人的地方有沒有破洞，要畫出來才看得到
            Man car = game.Mine.First(u => u.Type == "che").Men.OrderByDescending(m => m.X + m.Z).First();
            game.Look(car.X, car.Z, 8, .9);
            yield return new WaitForSecondsRealtime(.4f);
            yield return Shot("15-chariot");
            Orders.AllOut(game.W);
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("2-battle");
            Unit wuzu = game.Mine.First(u => u.Type == "wuzu");
            game.Look(wuzu.Cx, wuzu.Cz, 9, Math.PI + .6);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("3-wuzu");
            // 弩兵裝填：等到有人正彎腰上弦
            Man loader = null;
            int steps = 0;
            for (; steps < 30 * 40 && loader == null && game.W.Won == null; steps++) { game.W.Step(); loader = game.W.Men.FirstOrDefault(m => m.U.T.Archer && !m.U.T.Cav && Figure.Loading(m) && m.Load > .17 && m.Load < .2); }
            if (loader == null) Fail("打了四十秒沒有弩兵在裝填");
            else
            {
                game.Look(loader.X, loader.Z, 7, Math.PI / 2 - loader.A + .9);
                yield return new WaitForSecondsRealtime(.4f);
                yield return Shot("10-reload");
            }
            for (int i = steps; i < 30 * 45 && game.W.Won == null; i++) game.W.Step();
            if (game.W.Kills.Sum() < 20) Fail($"打了 {game.W.T:F0} 秒只有 {game.W.Kills.Sum()} 人陣亡");
            // 弩兵被近身就拔劍；這場剛好沒有人被纏住就不拍
            Man blade = game.W.Men.Where(m => m.Dead <= 0 && m.Down <= 0 && m.Foe != null && ModelFile.Drawn(ModelFile.Dress(m.U)) != null).OrderBy(m => m.Id).FirstOrDefault();
            if (blade != null)
            {
                game.Look(blade.X, blade.Z, 7, Math.PI / 2 - blade.A + 2.2);
                yield return new WaitForSecondsRealtime(.6f);
                yield return Shot("11-blade");
            }
            Unit front = game.Mine.Where(u => u.Live).OrderBy(u => u.Cz).First();
            game.Only(new[] { front, game.Mine.First(u => u.General != null) });      // 選到的旗要放大發亮，能力圈也看得到
            game.Look(front.Cx, front.Cz, 40, .5);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("4-melee");
            Grove wood = game.W.Map.Woods[0];
            game.Look(wood.X + wood.Rx, wood.Z, 26, .8);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("5-woods");
            note += "\n放過的音樂：" + string.Join("、", game.Sounds.Played);
            if (game.Sounds.Missing.Count > 0) Fail("音樂沒有打包進去：" + string.Join("、", game.Sounds.Missing));
        }

        /// <summary>攻城：選單、看城、全軍攻城、爬梯子、撞門、城頭、城裡，再換成守城。</summary>
        private IEnumerator Siege()
        {
            while (!game.Hud.Unfurled || game.Hud.Dissolving) yield return null;
            IEnumerator Fight(string a, string b, string map, int ours, int theirs)
            {
                game.Load(Army.Siege(a, b, map, 1800, Army.AutoPicks(a, ours), Army.AutoPicks(b, theirs)));
                while (game.Loading) yield return null;
                game.Begin();
                while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
                game.StopFlight();
            }
            void Run(double seconds, Func<bool> done) { for (int i = 0; i < seconds * 30 && game.W.Won == null && !done(); i++) { game.W.Step(); game.W.Events.Clear(); } }
            IEnumerator See(string name, double x, double o, double d, double yaw)
            {
                game.Look(x, game.W.Fort.ZOf(o), d, yaw);
                yield return new WaitForSecondsRealtime(1);
                yield return Shot(name);
            }
            game.Pick.Mode = "storm"; game.Pick.Wall = 2;
            game.Hud.Fresh();
            while (game.Loading || game.Hud.Dissolving) yield return null;
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("60-siege");
            game.Pick.Mode = "field";
            yield return Fight("wei", "chu", "siege:2026:2:1", 1800, 1000);
            Core.Battle w = game.W;
            Fort f = w.Fort;
            yield return See("61-city", f.Gate, 30, 150, .25);
            yield return See("62-gate", f.Gate + 4, 8, 26, .5);
            game.MainOrder();
            if (game.Mine.Count(u => u.Breach) != 1 || !game.Mine.Any(u => u.Goal != null && f.At(u.Goal.Value.X, u.Goal.Value.Z) == Ward.Wall)) Fail("全軍攻城沒有派人撞門或上牆");
            Run(260, () => w.Ladders.Any(s => s.On.Count(m => m.H > 3) > 7));
            Stair busy = w.Ladders.OrderByDescending(s => s.On.Count).FirstOrDefault();
            if (busy == null || busy.On.Count == 0) Fail("沒有人爬上雲梯");
            else yield return See("63-ladder", busy.X, 8, 17, .7);
            Run(200, () => w.Gate.Struck > 0);
            if (w.Gate.Struck <= 0) Fail("衝車一直沒有撞到城門");
            yield return See("64-ram", f.Gate, 7, 22, .75);
            Run(90, () => w.Men.Count(m => m.Up && m.U.Side == 0) > 20);
            Man top = w.Men.Where(m => m.Up && m.U.Side == 0).OrderBy(m => m.Id).FirstOrDefault();
            if (top == null) Fail("沒有人登上城牆"); else yield return See("65-wall", top.X, 0, 24, .9);
            yield return See("66-town", f.Gate, -95, 60, .3);
            yield return Fight("qin", "qi", "siege:7:3:0", 850, 1800);
            w = game.W;
            Run(150, () => w.Men.Any(m => m.U.Side == 1 && m.On != null));
            yield return See("67-guard", w.Fort.Gate, 10, 120, 0);
            if (w.Kills.Sum() == 0) Fail("守城打了兩分鐘沒有人陣亡");
            // 援軍：先看倒數，再看進場的人、旗、牌都有補上
            Scenario both = Army.Field("zhao", "yan", "plain:5", 1800, Army.AutoPicks("zhao", 1800), Army.AutoPicks("yan", 1800));
            Army.Reinforce(both, 0, "zhao", Army.AutoPicks("zhao", 1800), 40, Approach.Left, "裨將");
            Army.Reinforce(both, 1, "yan", Army.AutoPicks("yan", 1800), 40, Approach.Right, "裨將");
            game.Load(both);
            while (game.Loading) yield return null;
            game.Begin();
            while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
            game.StopFlight();
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("68-coming");
            int had = game.Mine.Count();
            while (game.W.T < 39.9) { game.W.Step(); game.W.Events.Clear(); }
            for (float t = 0; t < 60 && game.W.Coming.Count > 0; t += Time.unscaledDeltaTime) yield return null;
            yield return null;
            if (game.Mine.Count() <= had || game.Hud.CardCount != game.Mine.Count()) Fail("援軍到了，牌沒有補上");
            Unit fresh = game.Mine.First(u => u.Army == 1 && u.General == null);
            game.Look(fresh.Cx + 25, fresh.Cz, 70, -.6);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("69-relief");
            var step = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 90; i++) { game.W.Step(); game.W.Events.Clear(); }
            note += $"\n{game.W.Units.Count} 隊 {game.W.Men.Count} 人，規則一步 {step.Elapsed.TotalMilliseconds / 90:F1} ms";
        }

        /// <summary>大戰略：開新局、看近看遠、招兵、走一步、過一季、打一場、回地圖、存檔讀檔。</summary>
        private IEnumerator Realm()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            game.NewEra("yan", Skill.Normal, 7, 286);
            while (!game.OnMap || game.Veil.Busy) yield return null;
            note += $"\n進大地圖 {clock.Elapsed.TotalSeconds:F1} 秒";
            // 前 286 年的天下：秦國已經有巴蜀和宜陽，齊國剛吞掉宋國
            if (game.Era.Year != 286 || game.Era.TownsOf("qin").Count() <= game.Era.TownsOf("wei").Count()) Fail("開的不是前 286 年那一局");
            yield return Settle(1000, 720, 1300, 0);
            yield return Shot("55-five");
            // 又回主選單：背景要重新載入戰場，不能留著大地圖的天色
            Core.Battle film = game.W;
            game.ToMenu();
            while (game.Phase != Phase.Title || game.Veil.Busy || !game.Hud.Unfurled) yield return null;
            if (game.W == film || !game.Filming) Fail("從大地圖回主選單，背景沒有重新載入");
            yield return Shot("27-menu");
            game.Hud.PickEra(286);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("54-epoch");
            game.Hud.PickEra(350);
            game.NewEra("qin", Skill.Normal, 7);
            while (!game.OnMap || game.Veil.Busy) yield return null;
            IEnumerator Settle(double x, double z, double d, double yaw)
            {
                game.Bird.X = x; game.Bird.Z = z; game.Bird.D = d; game.Bird.Yaw = yaw;
                yield return new WaitForSecondsRealtime(.5f);
                for (float t = 0; t < 40 && !game.View.Grown; t += Time.unscaledDeltaTime) yield return null;
                int from = Time.frameCount;
                float at = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(1.5f);
                note += $"\n大地圖距離 {d:F0}：每幀 {(Time.realtimeSinceStartup - at) * 1000 / (Time.frameCount - from):F1} ms";
            }
            Core.Campaign.World w = game.Era;
            Core.Campaign.Host mine = w.HostsOf("qin").First();
            game.PickHost(mine.Id);
            yield return Settle(game.Bird.X + 60, game.Bird.Z, 330, 0);
            yield return Shot("20-realm");
            game.PickNone();
            yield return Settle(735, 785, 110, .5);
            yield return Shot("21-pass");
            Core.Campaign.Place seat = Core.Campaign.Atlas.Places.First(p => p.Name == "大梁");
            yield return Settle(seat.X, seat.Z + 2, 40, .3);
            yield return Shot("70-city");
            yield return Settle(870, 782, 40, 0);
            yield return Shot("71-ferry");
            // 圍城營只在有人圍城時出現：借魏國一支軍隊擺一下，看完放回去
            Core.Campaign.Host siege = w.HostsOf("wei").First();
            Core.Campaign.Place sacked = Core.Campaign.Atlas.Of("新鄭");
            int camp = siege.Cell, ring = Core.Campaign.World.CellOf(sacked.Id);
            siege.Cell = Core.Campaign.World.ZoneOf(ring).First(c => c != ring); siege.Siege = sacked.Id;
            yield return Settle(sacked.X, sacked.Z + 3, 48, 0);
            if (GameObject.Find(sacked.Name + "圍城營") == null) Fail("圍了城，城外卻沒有圍城營");
            yield return Shot("72-camp");
            siege.Cell = camp; siege.Siege = -1;
            yield return null; yield return null;
            if (GameObject.Find(sacked.Name + "圍城營") != null) Fail("解圍了，圍城營還在");
            yield return Settle(1000, 720, 1300, 0);
            yield return Shot("22-states");
            // 治理：招兵、蓋農田、改稅，看城的面板和國庫
            Core.Campaign.Town home = w.TownAt(mine);
            game.PickTown(home.Place);
            game.Hud.ShowHire();
            int gold = w.Of("qin").Gold;
            if (!game.Did(w.Hire(home.Place, "ji")) || w.Of("qin").Gold >= gold) Fail("招不了兵");
            yield return Settle(game.Bird.X, game.Bird.Z, 330, 0);
            game.See(mine.Cell);
            yield return new WaitForSecondsRealtime(1.5f);
            Fits("招募");
            yield return Shot("23-hire");
            gold = w.Of("qin").Gold;
            if (!game.Did(w.Build(home.Place, Core.Campaign.World.Farm)) || w.Of("qin").Gold >= gold || home.Building != Core.Campaign.World.Farm) Fail("蓋不了農田");
            game.Hud.ShowYield();
            yield return new WaitForSecondsRealtime(.5f);
            Fits("資源地");
            yield return Shot("26-town");
            // 空地列出能蓋的；蓋過的列出每一級。借市的級數擺一下，看完放回去
            game.Hud.ShowLot(0);
            yield return new WaitForSecondsRealtime(.5f);
            Fits("空地");
            yield return Shot("73-lots");
            int[] built = home.Level.ToArray();
            home.Level[Core.Campaign.World.Market] = 1; home.Level[Core.Campaign.World.Wall] = 3;
            game.Hud.ShowLot(Core.Campaign.World.Market);
            yield return new WaitForSecondsRealtime(.5f);
            Fits("升級");
            yield return Shot("74-steps");
            built.CopyTo(home.Level, 0);
            game.Hud.ShowLot(-1);
            foreach (object step in Merging(w, mine, home)) yield return step;
            yield return Settle(game.Bird.X, game.Bird.Z, 330, 0);
            if (!game.Did(w.SetTax("qin", 2)) || w.Of("qin").Tax != 2) Fail("改不了稅");
            game.Hud.ShowBooks();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("27-books");
            game.Hud.ShowTowns();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("28-towns");
            // 用人：名單和一個能升級的人、替軍隊挑主將再真的換上去、結束前的提醒、操作說明
            Core.Campaign.Hero lead = mine.Hero, fresh = w.HeroesOf("qin").First(h => w.HostOf(h) == null && w.TownOf(h) == null);
            if (lead == null) { Fail("秦軍沒有主將"); yield break; }
            lead.Level = 1; lead.Spare = 1; lead.Merit = Core.Campaign.World.Need(0);
            game.Hud.ShowHeroes(lead.Name);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("35-heroes");
            int ruled = lead.Skill[Core.Campaign.Hero.Lead];
            if (!game.Did(w.Train(lead, Core.Campaign.Hero.Lead)) || lead.Skill[Core.Campaign.Hero.Lead] <= ruled || lead.Spare != 0) Fail("升級的點數加不上去");
            game.Hud.ShowPick(mine, null);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("36-pick");
            if (!game.Did(w.Appoint(fresh, mine.Id, -1)) || mine.Hero != fresh || w.HostOf(lead) != null) Fail("換不了主將");
            game.Hud.CloseSheet();
            game.Hud.AskEndSeason();
            yield return new WaitForSecondsRealtime(.5f);
            if (!game.Hud.Modal) Fail("商鞅閒著、還有人來求見，結束前卻沒有提醒");
            yield return Shot("37-remind");
            game.Hud.ShowRealmKeys();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("38-how");
            game.Hud.CloseSheet();
            foreach (object step in Courts(w)) yield return step;
            game.Did(w.Declare("qin", "wei"));
            string Others() => string.Join(" ", w.Hosts.Where(h => h.Realm != "qin").Select(h => $"{h.Id}:{h.Cell}:{h.Troops.Count}"));
            string stood = Others();
            int waited = 0;
            clock.Restart();
            game.EndSeason();
            for (; game.Thinking; waited++) yield return null;
            note += $"\n各國行動一季 {clock.Elapsed.TotalSeconds:F1} 秒，{waited} 格";
            if (Others() == stood) Fail("過了一季，別國的軍隊沒有動也沒有招兵");
            if (w.Season != 1) Fail($"過了一季，季數卻是 {w.Season}");
            // 有國家提議停戰時，上一季的消息寫在同一張表單上，答完接著問下一國
            w.Asks.Clear();
            foreach (string who in new[] { "wei", "zhao" }) w.Asks.Add(new Core.Campaign.Deal { From = who, To = "qin", Both = { new Core.Campaign.Term { Kind = Core.Campaign.Good.Truce } } });
            w.Asks[0].Give.Add(new Core.Campaign.Term { Kind = Core.Campaign.Good.Gold, N = 200 });
            w.Asks[0].Give.Add(new Core.Campaign.Term { Kind = Core.Campaign.Good.Town, N = Core.Campaign.Atlas.Of("少梁").Id });
            game.Hud.SeasonNews(null);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("29-truce");
            for (int i = 0; i < 2; i++) { if (!game.Hud.Modal) Fail("還有國家提議停戰，卻沒有問"); else game.Hud.Acts.Last().Do(); }
            if (game.Hud.Modal || w.Asks.Count > 0) Fail("兩國都答覆了，卻還在問");
            game.Hud.CloseSheet();
            // 秦軍深入魏境，魏軍站到糧道中間：地圖上的糧道變紅，面板說得出被誰截斷
            mine = w.HostsOf("qin").First();
            Core.Campaign.Host foe = w.HostsOf("wei").First();
            mine.Cell = Core.Campaign.Terrain.Shared.At(720, 760); mine.Supply = 40;
            foe.Cell = Core.Campaign.Terrain.Shared.At(645, 785);
            if (w.Line(mine).Cut == null) Fail("魏軍站在糧道上，糧道卻沒有斷");
            game.PickHost(mine.Id);
            (double hx, double hz) = Core.Campaign.Terrain.Shared.Center(mine.Cell);
            for (float t = 0; t < 40 && (game.View.Where(mine.Id).Value - new Vector2((float)hx, (float)hz)).magnitude > 1; t += Time.unscaledDeltaTime) yield return null;
            yield return Settle(660, 775, 270, 0);
            yield return Shot("39-road");
            // 糧道的點要看得清楚。以前點的大小用公里定，拉遠只剩一兩個像素，畫了等於沒畫
            int along = 0, seen = 0;
            foreach (int c in w.Line(mine).Path)
            {
                if (!game.OnScreen(game.View.At(c), out Vector2 q)) continue;
                int x = (int)(q.x * game.Hud.Scale), y = Screen.height - 1 - (int)(q.y * game.Hud.Scale);
                if (x < Screen.width * .34f || x > Screen.width - 12 || y < 12 || y > Screen.height - 12) continue;      // 左邊是面板
                along++;
                bool Red(int k) { Color32 o = shown[(y + k / 19 - 9) * Screen.width + x + k % 19 - 9]; return o.r > 185 && o.r - o.g > 75 && o.r - o.b > 85; }
                if (Enumerable.Range(0, 19 * 19).Any(Red)) seen++;
            }
            note += $"\n糧道在畫面上 {along} 格，看得到紅點的 {seen} 格";
            if (along < 5 || seen < along * .7f) Fail($"糧道的點看不清楚：畫面上 {along} 格，看得到紅點的只有 {seen} 格");
            game.PickNone();
            // 再把魏軍搬到秦軍旁邊，看交戰的表單，再真的打進去。補給剩 20，有人餓得上不了場
            mine.Supply = 20;
            mine.Cell = Core.Campaign.Terrain.Shared.At(690, 790); mine.Points = 100;
            foe.Cell = Core.Campaign.World.ZoneOf(mine.Cell).First(c => c != mine.Cell && w.TownAt(foe) == null | c != foe.Cell);
            w.Pending.Add(new Core.Campaign.Clash { Kind = Core.Campaign.ClashKind.Field, Host = foe.Id, Foe = mine.Id, Cell = mine.Cell });
            game.Did(null);
            for (float t = 0; t < 10 && game.Asked == null; t += Time.unscaledDeltaTime) yield return null;
            if (game.Asked == null) { Fail("交戰沒有跳出來問"); yield break; }
            yield return new WaitForSecondsRealtime(2);
            yield return Shot("24-clash");
            int men = mine.Troops.Sum(t => t.N);
            game.FightClash();
            while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
            Orders.AllOut(game.W);
            for (int i = 0; i < 30 * 200 && game.W.Won == null; i++) game.W.Step();
            if (game.W.Won == null) game.RetreatClash();
            // 檢查機沒有顯示卡，一秒只有幾格，要多等一下
            for (float t = 0; t < 90 && game.Phase != Phase.End; t += Time.unscaledDeltaTime) yield return null;
            if (game.Phase != Phase.End) { Fail("打完了卻沒有出現戰果"); yield break; }
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("25-result");
            if (w.Find(mine.Id) is Core.Campaign.Host back && back.Troops.Sum(t => t.N) >= men) Fail("打完一場，人數沒有變少");
            game.Hud.PressBack();
            while (!game.OnMap || game.Veil.Busy) yield return null;
            string was = Core.Campaign.SaveFile.Write(w), no = game.Saves.Save("check", w) ?? game.LoadEra("check");
            if (no != null) Fail("存檔讀檔：" + no);
            while (!game.OnMap || game.Veil.Busy) yield return null;
            if (game.Era == w || was != Core.Campaign.SaveFile.Write(game.Era)) Fail("讀回來的存檔和原本不一樣");
            // 資源地和四季：直接改等級和季節，只看畫面，不存檔
            w = game.Era;
            foreach (Core.Campaign.Town t in w.Towns) { t.Level[Core.Campaign.World.Site] = 1 + t.Place % 2; if (t.Place % 3 == 0) t.People = Core.Campaign.World.PlainPeople(t) + 400; }
            game.PickNone();
            IEnumerator Year(int season) { w.Season = season; yield return new WaitForSecondsRealtime(4); }
            int yong = Core.Campaign.Atlas.Of("雍").Id;
            (_, double sx, double sz) = Core.Campaign.Atlas.Sites[yong];
            yield return Settle(sx, sz, 46, .4);
            Vector2 sign = Vector2.zero;
            if (!game.OnScreen(game.View.At(sx, sz, 1.6), out sign) || game.Hud.YieldAt(sign - new Vector2(0, 16)) != yong) Fail("點不到雍的鐵山");
            else if (game.Hint(sign - new Vector2(0, 16))?.Contains("雍的鐵山") != true) Fail("鐵山沒有說明");
            yield return Shot("30-iron");
            // 軍隊站到鐵山上：點旗子選到軍隊，牌子讓到腳下，還是點得到
            Core.Campaign.Host stand = w.HostsOf("qin").First();
            stand.Cell = Core.Campaign.Terrain.Shared.At(sx, sz);
            yield return new WaitForSecondsRealtime(4);
            (int _, Vector3 foot, Vector3 top) = game.View.Banners.First(b => b.Host == stand.Id);
            if (!game.OnScreen(Vector3.Lerp(foot, top, .7f), out Vector2 flag)) Fail("看不到站在鐵山上的軍隊");
            else { game.MapPick(flag); if (game.PickedHost != stand.Id) Fail("點旗子選不到站在鐵山上的軍隊"); }
            if (!Enumerable.Range(-60, 160).Any(k => game.Hud.YieldAt(sign + new Vector2(0, k)) == yong && game.HostUnder(sign + new Vector2(0, k)) == null)) Fail("軍隊站上去以後，點不到鐵山的牌子");
            game.PickNone();
            yield return Year(2);
            (_, sx, sz) = Core.Campaign.Atlas.Sites[Core.Campaign.Atlas.Of("大梁").Id];
            yield return Settle(sx + 14, sz + 6, 120, 0);
            yield return Shot("31-autumn");
            yield return Year(3);
            yield return Settle(1150, 260, 330, 0);
            yield return Shot("32-winter");
            yield return Settle(1000, 720, 1300, 0);
            yield return Shot("33-snow");
            yield return Year(4);
            yield return Settle(735, 785, 110, .5);
            yield return Shot("34-spring");
        }

        /// <summary>合軍：在城外擺一支殘軍，指著主力看提示，右鍵走過去，面板跳出來，再整支併過去。看完把多的兵拿掉。</summary>
        private System.Collections.IEnumerable Merging(Core.Campaign.World w, Core.Campaign.Host main, Core.Campaign.Town home)
        {
            Core.Campaign.Troop[] had = main.Troops.ToArray();
            int[] men = had.Select(t => t.N).ToArray();
            int guard = main.Guard, supply = main.Supply;
            double points = main.Points;
            if (w.Raise(home.Place) is string no) { Fail("建不了新的軍隊：" + no); yield break; }
            Core.Campaign.Host band = w.Hosts.Last();
            foreach (int n in new[] { 30, 45, 20 }) band.Troops.Add(new Core.Campaign.Troop { Id = w.NextId++, Type = "ji", N = n });
            main.Troops[0].N = main.Troops[0].Full / 2;
            (double x, double z) = Core.Campaign.Terrain.Shared.Center(main.Cell);
            band.Cell = Enumerable.Range(0, 24).Select(i => Core.Campaign.Terrain.Shared.At(x + 14 * Math.Cos(i * Math.PI / 12), z + 14 * Math.Sin(i * Math.PI / 12))).First(c => !double.IsInfinity(Core.Campaign.Terrain.Shared.Cost(c)) && w.Lord(c) == "qin");
            band.Points = 100;
            game.PickHost(band.Id);
            game.Bird.X = x; game.Bird.Z = z; game.Bird.D = 110; game.Bird.Yaw = .3f;
            yield return new WaitForSecondsRealtime(4);
            (int _, Vector3 foot, Vector3 top) = game.View.Banners.First(b => b.Host == main.Id);
            if (!game.OnScreen(Vector3.Lerp(foot, top, .7f), out Vector2 flag)) { Fail("看不到主力的軍旗"); yield break; }
            game.Hud.Point(flag);
            yield return null; yield return null;
            if (game.Mate != main || game.Hint(flag)?.Contains("合軍") != true) Fail("指著自己的另一支軍隊，沒有說可以合軍");
            yield return Shot("75-join");
            game.MapOrder(flag);
            game.Hud.Point(null);
            for (float t = 0; t < 40 && !game.Hud.Modal; t += Time.unscaledDeltaTime) yield return null;
            if (!game.Hud.Modal) { Fail("走到了，合軍的面板沒有打開"); yield break; }
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("76-merge");
            int all = main.Troops.Concat(band.Troops).Sum(t => t.N);
            if (!game.Did(w.Absorb(band.Id, main.Id)) || w.Find(band.Id) != null || main.Troops.Sum(t => t.N) != all) Fail("整支併不過去");
            game.Hud.CloseSheet();
            main.Troops.Clear(); main.Troops.AddRange(had);
            for (int i = 0; i < had.Length; i++) had[i].N = men[i];
            main.Guard = guard; main.Points = points; main.Supply = supply;
            game.PickTown(home.Place);
        }

        /// <summary>下方面板和上面的選項要整塊在畫面裡，不能蓋到左邊的城、右下角的鈕和引導的牌子。</summary>
        private void Fits(string what)
        {
            foreach (string no in game.Hud.FootClash()) Fail($"下方面板（{what}）：{no}");
        }

        /// <summary>新手引導、史事、親自打馬陵之戰再回大地圖、各國的興衰、結局。另開一局齊國。</summary>
        private IEnumerator Stories()
        {
            game.NewEra("qi", Skill.Normal, 7);
            while (!game.OnMap || game.Veil.Busy) yield return null;
            Core.Campaign.World w = game.Era;
            int linzi = Core.Campaign.Atlas.Of("臨淄").Id;
            if (game.Hud.Lesson >= 0) Fail("自動檢查時不該跳出新手引導");
            // 引導：點都城那一步框住城名；點了以後框住空格；蓋了就到下一步
            game.Hud.Teach(1);
            game.Bird.D = 330;
            yield return new WaitForSecondsRealtime(3);
            if (!(game.Hud.Ringed is Rect name) || game.Hud.TownLabelAt(name.center) != linzi) Fail("引導沒有框住臨淄的城名");
            game.PickTown(linzi);
            yield return new WaitForSecondsRealtime(1);
            if (game.Hud.Lesson != 2 || game.Hud.Ringed == null) Fail($"點了都城，引導卻在第 {game.Hud.Lesson + 1} 步，{(game.Hud.Ringed == null ? "沒有金框" : "有金框")}");
            Fits("引導");
            yield return Shot("46-guide");
            if (!game.Did(w.Build(linzi, Core.Campaign.World.Farm))) Fail("蓋不了農田");
            yield return new WaitForSecondsRealtime(1);
            if (game.Hud.Lesson != 3) Fail("蓋了農田，引導沒有往下走");
            game.Hud.Enough();
            if (game.Hud.Lesson >= 0) Fail("說了不用教，引導還在");
            // 史事：魏國圍住新鄭，韓國來求救。季節先往後撥，再擺出馬陵的局面
            w.Season = 32;
            Core.Campaign.Host pang = w.Hosts.First(h => h.General == "龐涓");
            w.Declare("wei", "han");
            w.Season++;
            pang.Cell = Core.Campaign.World.CellOf(Core.Campaign.Atlas.Of("新鄭").Id); pang.Siege = Core.Campaign.Atlas.Of("新鄭").Id;
            w.Affair = "maling";
            if (w.Matter == null || w.Maling() == null) { Fail("擺不出馬陵的局面"); yield break; }
            int men = pang.Troops.Sum(t => t.N);
            game.Hud.SeasonNews(null);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("47-tale");
            game.Hud.Acts[0].Do();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("48-trap");
            game.Hud.Acts[0].Do();      // 親自指揮
            while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
            if (!game.Scen.Torch) Fail("親自指揮馬陵，打的卻不是夜裡的埋伏");
            yield return new WaitForSecondsRealtime(2);
            yield return Shot("49-maling");
            Orders.AllOut(game.W);
            for (int i = 0; i < 30 * 20; i++) game.W.Step();
            foreach (Unit u in game.W.Units.Where(u => u.Side == 1)) { u.Morale = 0; u.Rout = true; }      // 只看結果帶不帶得回來，不等它打完
            for (int i = 0; i < 30 * 200 && game.W.Won == null; i++) game.W.Step();
            for (float t = 0; t < 90 && game.Phase != Phase.End; t += Time.unscaledDeltaTime) yield return null;
            if (game.Phase != Phase.End) { Fail("馬陵打完了卻沒有出現戰果"); yield break; }
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("50-won");
            if (w.Affair != null || !w.Epic.Any(e => e.Text.StartsWith("馬陵之戰"))) Fail("打完馬陵，大地圖上沒有記下結果");
            if (pang.Troops.Sum(t => t.N) >= men) Fail("龐涓敗了，他的軍隊卻沒有變少");
            game.Hud.PressBack();
            while (!game.OnMap || game.Veil.Busy) yield return null;
            yield return new WaitForSecondsRealtime(1);
            // 各國的興衰：三十年裡每年有一座城易手，看圖疊不疊得對；再看三十年到了的結局
            w.Asks.Clear();
            for (int year = w.Years.Count; year < 30; year++)
            {
                int[] towns = w.Years[w.Years.Count - 1].Towns.ToArray();
                int from = year * 3 % 7, to = year * 5 % 7;
                if (towns[from] > 0) { towns[from]--; towns[to]++; }
                w.Years.Add(new Core.Campaign.Year { Season = year * 4, Towns = towns });
            }
            w.Season = 120;
            game.Hud.ShowNews(2);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("51-ages");
            if (w.End != Core.Campaign.Ending.TimeUp) Fail("三十年到了，卻還沒結束");
            game.Hud.RealmEnd(w.End);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("52-ending");
            game.Hud.Acts.Last().Do();
            if (!w.Onward || game.Hud.Modal) Fail("選了繼續打下去，結局還蓋在畫面上");
        }

        /// <summary>從大地圖親自攻下一座城，再親自守一座城、最後棄城。另開一局秦國。</summary>
        private IEnumerator Storms()
        {
            game.NewEra("qin", Skill.Normal, 7);
            while (!game.OnMap || game.Veil.Busy) yield return null;
            game.Hud.CloseSheet();
            Core.Campaign.World w = game.Era;
            Core.Campaign.Town Named(string n) => w.Towns[Core.Campaign.Atlas.Of(n).Id];
            Core.Campaign.Host Ring(string realm, Core.Campaign.Town t)
            {
                int at = Core.Campaign.World.CellOf(t.Place);
                foreach (Core.Campaign.Host h in w.Hosts.Where(h => h.Cell == at || h.Siege == t.Place).ToArray()) { h.Siege = -1; h.Cell = Core.Campaign.World.CellOf(Named(h.Realm == "qin" ? "咸陽" : "新鄭").Place); }
                Core.Campaign.Host a = w.HostsOf(realm).First();
                a.Cell = Core.Campaign.World.ZoneOf(at).First(c => c != at); a.Siege = t.Place; a.Points = 100;
                return a;
            }
            IEnumerator Ask(Core.Campaign.Host a)
            {
                if (w.Storm(a.Id) is string no) Fail("不能強攻：" + no);
                game.Did(null);
                for (float t = 0; t < 10 && game.Asked == null; t += Time.unscaledDeltaTime) yield return null;
                if (game.Asked == null) { Fail("強攻沒有跳出來問"); yield break; }
                yield return new WaitForSecondsRealtime(1);
            }
            IEnumerator Enter(int holder)
            {
                game.FightClash();
                while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
                if (game.W.Fort == null || game.W.Fort.Holder != holder) { Fail("攻城打的不是有城牆的戰場，或攻守弄反了"); yield break; }
                game.StopFlight();
            }
            IEnumerator Home()
            {
                for (float t = 0; t < 90 && game.Phase != Phase.End; t += Time.unscaledDeltaTime) yield return null;
                if (game.Phase != Phase.End) { Fail("攻城打完了卻沒有出現戰果"); yield break; }
                yield return new WaitForSecondsRealtime(1);
            }
            w.Declare("qin", "han"); w.Season++;
            // 攻：宜陽二級城牆，守軍只有一隊
            Core.Campaign.Town yi = Named("宜陽");
            yi.Level[Core.Campaign.World.Wall] = 2; yi.Stores = 1; yi.Watch.RemoveRange(1, yi.Watch.Count - 1);
            yield return Ask(Ring("qin", yi));
            if (game.Asked == null) yield break;
            yield return Shot("56-storm");
            yield return Enter(1);
            if (game.W.Fort == null) yield break;
            game.Look(game.W.Fort.Gate, game.W.Fort.ZOf(40), 150, .2f);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("57-wall");
            game.MainOrder();
            game.W.Appoint(0, game.W.General(0, Skill.Hard));
            for (int i = 0; i < 30 * 900 && game.W.Won == null; i++) { game.W.Step(); game.W.Events.Clear(); }
            yield return Home();
            yield return Shot("58-taken");
            if (yi.Realm != "qin") Fail("親自攻下宜陽，大地圖上卻還不是我們的");
            game.Hud.PressBack();
            while (!game.OnMap || game.Veil.Busy) yield return null;
            // 守：韓軍回來攻宜陽。看一眼城頭，再棄城
            for (float t = 0; t < 30 && (game.Thinking || game.Asked != null || game.Hud.Modal); t += Time.unscaledDeltaTime) { game.Hud.CloseSheet(); yield return null; }
            yi.Level[Core.Campaign.World.Wall] = 2;
            yield return Ask(Ring("han", yi));
            if (game.Asked == null) yield break;
            yield return Enter(0);
            if (game.W.Fort == null) yield break;
            for (int i = 0; i < 30 * 40 && game.W.Won == null; i++) { game.W.Step(); game.W.Events.Clear(); }
            game.Look(game.W.Fort.Gate, game.W.Fort.ZOf(8), 90, 0);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("59-hold");
            if (game.W.Won == null) game.RetreatClash();
            yield return Home();
            if (yi.Realm != "han") Fail("棄了城，大地圖上卻還是我們的");
            game.Hud.PressBack();
            while (!game.OnMap || game.Veil.Busy) yield return null;
            for (float t = 0; t < 30 && (game.Thinking || game.Asked != null || game.Hud.Modal); t += Time.unscaledDeltaTime) { game.Hud.CloseSheet(); yield return null; }
            // 會師：秦軍打韓軍，旁邊還有一支秦軍會趕來
            int plain = Core.Campaign.Terrain.Shared.At(1000, 800), south = Core.Campaign.Terrain.Shared.W;
            Core.Campaign.Host Put(string realm, int cell, int n)
            {
                var h = new Core.Campaign.Host { Id = w.NextId++, Realm = realm, Cell = cell, Guard = 32, Supply = 100, Points = 100 };
                for (int i = 0; i < n; i++) h.Troops.Add(new Core.Campaign.Troop { Id = w.NextId++, Type = i % 2 == 0 ? "ji" : "nu", N = 80 });
                w.Hosts.Add(h); return h;
            }
            w.Hosts.Clear();
            Core.Campaign.Host foe = Put("han", plain, 5), first = Put("qin", plain + south, 3), second = Put("qin", plain - 2, 4);
            foe.Withdrew = true;      // 不然韓軍看到兩支秦軍，開戰前就先退走了
            if (w.Attack(first.Id, foe.Id) is string why) Fail("不能進攻：" + why);
            game.Did(null);
            for (float t = 0; t < 10 && game.Asked == null; t += Time.unscaledDeltaTime) yield return null;
            if (game.Asked == null) { Fail("進攻沒有跳出來問"); yield break; }
            if (game.Asked.Sides[0].Aid == null) { Fail("旁邊的秦軍沒有來會師"); yield break; }
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("60-join");
            game.FightClash();
            while (game.Phase != Phase.Play || game.Veil.Busy) yield return null;
            game.StopFlight();
            if (game.W.Coming.Count != 1) Fail("戰場上沒有在等援軍");
            game.W.Appoint(0, game.W.General(0, Skill.Hard));
            for (int i = 0; i < 30 * 900 && game.W.Won == null; i++) { game.W.Step(); game.W.Events.Clear(); }
            yield return Home();
            yield return Shot("61-both");
            if (w.Find(second.Id) is Core.Campaign.Host back && back.Troops.Count == 0) Fail("援軍打完剩下空的隊伍");
            game.Hud.PressBack();
            while (!game.OnMap || game.Veil.Busy) yield return null;
        }

        /// <summary>外交、談判、變法：真的簽一個約、派一個使者、號召一次合縱、推行一條法令，看每張表。</summary>
        private IEnumerable Courts(Core.Campaign.World w)
        {
            Core.Campaign.Term T(Core.Campaign.Good kind, int n = 0) => new Core.Campaign.Term { Kind = kind, N = n };
            Core.Campaign.Realm qin = w.Of("qin");
            int gold = qin.Gold;
            qin.Gold = 3000;
            // 韓：互市加上使者。韓在他們那邊有一份約、一個敵人，右邊那一欄才看得出排版
            w.Nudge("han", "qin", 60); w.Nudge("wei", "qin", -45);
            if (!game.Did(w.Propose(new Core.Campaign.Deal { From = "qin", To = "han", Both = { T(Core.Campaign.Good.Trade), T(Core.Campaign.Good.Ally) } })) || !w.Bound("qin", "han", Core.Campaign.Treaty.Trade)) Fail("和韓簽不了互市和同盟");
            Core.Campaign.Hero sent = w.HeroesOf("qin").First(h => w.HostOf(h) == null && w.TownOf(h) == null && h.Due < 0);
            if (!game.Did(w.Dispatch(sent, "han")) || sent.Envoy != "han") Fail("派不了使者");
            w.Sign("han", "wei", Core.Campaign.Treaty.Ally); w.Declare("zhao", "han");
            game.Hud.ShowCourts("han");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("40-courts");
            // 和楚談：賣商，換金和一起打魏，看秤和「補到剛好」
            game.Hud.ShowDeal("chu", new Core.Campaign.Deal { From = "qin", To = "chu", Both = { T(Core.Campaign.Good.Trade) }, Give = { T(Core.Campaign.Good.Town, Core.Campaign.Atlas.Of("商").Id), T(Core.Campaign.Good.Gold, 150) }, Take = { T(Core.Campaign.Good.Grain, 100) } });
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("41-deal");
            // 毀約宣戰：韓是我們的盟國，魏有義務幫它
            game.Hud.AskWar("han");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("42-breach");
            if (w.Breaks("qin", "han") == null) Fail("和韓有盟約，宣戰卻不算毀約");
            // 魏一國獨大：號召合縱的那一條
            w.Feared = "wei";
            foreach (string r in new[] { "zhao", "qi", "chu", "yan" }) w.Nudge(r, "wei", -80);
            game.Hud.ShowCourts("wei");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("43-giant");
            if (!game.Did(w.Rally("qin")) || !w.InUnion("qin")) Fail("號召不了合縱：" + w.NoRally("qin"));
            game.Hud.ShowCourts("zhao");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("44-union");
            game.Did(w.Quit("qin"));
            w.Union = null; w.Feared = null; w.Calls.Clear();
            // 到魏國用計：看表單，真的派出去，再取消把金拿回來
            game.Hud.ShowPlots("wei");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("53-plots");
            int purse = qin.Gold;
            game.Hud.Acts[0].Do();
            Core.Campaign.Hero spy = w.HeroesOf("qin").FirstOrDefault(h => h.Plot != 0);
            if (spy == null || spy.Envoy != "wei" || qin.Gold != purse - spy.Purse) Fail("派不了人去用計");
            else if (!game.Did(w.CallOff(spy)) || qin.Gold != purse) Fail("取消用計，金沒有拿回來");
            // 變法
            if (!game.Did(w.Enact("qin", Core.Campaign.Laws.Fields)) || qin.Law != Core.Campaign.Laws.Fields) Fail("變不了法");
            game.Hud.ShowLaws();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("45-laws");
            game.Hud.CloseSheet();
            qin.Gold = gold;
        }

        /// <summary>換場的那一刻，畫面應該還是舊的那一場（疊著剛拍的照片），不能跳掉，照片也不能上下顛倒。</summary>
        private IEnumerator Dissolves()
        {
            Color32[] was = null;
            var end = new WaitForEndOfFrame();
            while (!game.Hud.Dissolving)
            {
                yield return end;
                if (!game.Hud.Dissolving) was = Grab();
                if (!game.Loading && !game.Hud.Dissolving) { Fail("換地圖時沒有淡出舊畫面"); yield break; }
            }
            // 這時還在換場的那一幀末尾。只比上面四成，那裡沒有選單
            int from = (int)(Screen.height * .6f);
            double off = Apart(was, Grab(), new RectInt(0, from, Screen.width, Screen.height - from));
            dissolve = $"\n換場那一刻和前一幀差 {off:F1}（滿分 255）";
            if (off > 25) Fail($"換場時畫面跳掉了，差 {off:F1}");
        }

        private string dissolve = "";

        /// <summary>兩張畫面的同一塊平均差多少，0 到 255。</summary>
        private static double Apart(Color32[] a, Color32[] b, RectInt r)
        {
            double off = 0;
            for (int y = r.yMin; y < r.yMax; y++)
                for (int x = r.xMin, i = y * Screen.width + r.xMin; x < r.xMax; x++, i++) off += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            return off / (r.width * r.height * 3.0);
        }

        private static Color32[] Grab()
        {
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] px = t.GetPixels32();
            Destroy(t);
            return px;
        }

        /// <summary>存一張截圖，順便看畫面是不是空白的，或有著色器壞掉時的洋紅色。</summary>
        /// <summary>剛拍的那一張，由下往上一列一列。</summary>
        private Color32[] shown;

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Color32[] px = shown = t.GetPixels32();
            Destroy(t);
            int colors = px.Select(c => c.r >> 3 << 10 | c.g >> 3 << 5 | c.b >> 3).Distinct().Count(), broken = px.Count(c => c.r > 240 && c.g < 15 && c.b > 240);
            if (colors < (name == "7-switch" ? 20 : 200)) Fail($"{name}：畫面只有 {colors} 種顏色");
            if (broken > px.Length / 1000) Fail($"{name}：有 {broken} 個洋紅色像素，著色器沒有編好");
        }
    }
}
