using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 發佈前的自動檢查：用 -check 資料夾 啟動時，自己打一小段自由會戰、存下截圖，再用結束代碼回報成敗。
    /// 平常玩不會執行。由 .github/workflows/release.yml 使用。
    /// </summary>
    internal sealed class SelfCheck : MonoBehaviour
    {
        private ZhanguoGame game;
        private string folder, problem;
        private bool broken;
        private string note = "";

        public static void StartIfAsked(ZhanguoGame game)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-check");
            if (i < 0 || i + 1 >= args.Length) return;
            Application.runInBackground = true;
            var c = game.gameObject.AddComponent<SelfCheck>();
            c.game = game;
            c.folder = args[i + 1];
            Directory.CreateDirectory(c.folder);
            Application.logMessageReceived += c.Listen;
            c.StartCoroutine(c.Run());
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
            File.WriteAllText(Path.Combine(folder, "result.txt"), problem ?? $"ok，{SystemInfo.graphicsDeviceName}，{SystemInfo.graphicsDeviceType}{note}");
            Application.Quit(problem == null ? 0 : 1);
        }

        private void Fail(string why)
        {
            if (problem == null) problem = why;
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(3);
            yield return Shot("1-menu");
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
            note = speed + dissolve;
            while (game.Veil.Busy) yield return null;      // 等切換畫面完全亮起來，截圖才看得清楚
            // 待命：從正面近看一隊還沒動的短兵，每個人的姿勢都要不一樣
            Unit rest = game.Mine.First(u => u.Type == "dao");
            Man post = rest.Men[rest.Files / 2];
            game.Look(post.X, post.Z, 5, Math.PI);
            yield return new WaitForSecondsRealtime(.6f);
            yield return Shot("14-idle");
            // 目的地的框和箭頭
            var some = game.Mine.Where(u => u.General == null).Take(4).ToList();
            game.Only(some);
            double mx = some.Average(u => u.Cx), mz = some.Average(u => u.Cz) - 45;
            game.MoveTo(some, mx, mz, false);
            game.Look(mx, mz + 14, 62, .3);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("9-orders");
            // 射程圈和技能的印章：選弩兵，打開避敵
            Unit bow = game.Mine.First(u => u.T.Archer);
            game.Only(new[] { bow });
            game.UseSkill(0);
            if (!Abilities.Evade.On(bow)) Fail("按了避敵卻沒有打開");
            game.Look(bow.Cx, bow.Cz - 20, 150, .3);
            yield return new WaitForSecondsRealtime(1);
            yield return Shot("12-skill");
            game.UseSkill(0);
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
            Finish();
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
            Color32[] now = Grab();      // 這時還在換場的那一幀末尾
            // 只比上面四成，那裡沒有選單
            int from = Screen.width * (int)(Screen.height * .6f);
            double off = 0;
            for (int i = from; i < was.Length; i += 7) off += Math.Abs(was[i].r - now[i].r) + Math.Abs(was[i].g - now[i].g) + Math.Abs(was[i].b - now[i].b);
            off /= (was.Length - from) / 7.0 * 3;
            dissolve = $"\n換場那一刻和前一幀差 {off:F1}（滿分 255）";
            if (off > 25) Fail($"換場時畫面跳掉了，差 {off:F1}");
        }

        private string dissolve = "";

        private static Color32[] Grab()
        {
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] px = t.GetPixels32();
            Destroy(t);
            return px;
        }

        /// <summary>存一張截圖，順便看畫面是不是空白的，或有著色器壞掉時的洋紅色。</summary>
        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Color32[] px = t.GetPixels32();
            Destroy(t);
            int colors = px.Select(c => c.r >> 3 << 10 | c.g >> 3 << 5 | c.b >> 3).Distinct().Count(), broken = px.Count(c => c.r > 240 && c.g < 15 && c.b > 240);
            if (colors < (name == "7-switch" ? 20 : 200)) Fail($"{name}：畫面只有 {colors} 種顏色");
            if (broken > px.Length / 1000) Fail($"{name}：有 {broken} 個洋紅色像素，著色器沒有編好");
        }
    }
}
