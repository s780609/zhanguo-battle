using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Zhanguo.Art;
using Zhanguo.Game;

namespace Zhanguo.EditorTools
{
    /// <summary>音樂邊放邊讀，循環的聲音留在記憶體裡解壓，短音效先解壓好。</summary>
    internal sealed class SoundImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Sound/")) return;
            var importer = (AudioImporter)assetImporter;
            string name = Path.GetFileName(assetPath);
            bool music = name.StartsWith("music_");
            importer.forceToMono = !music;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : name.StartsWith("loop_") || name.StartsWith("air_") ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = .6f;
            importer.defaultSampleSettings = s;
        }
    }

    /// <summary>
    /// 產生不收進版本庫的東西：場景、材質、介面設定。第一次打開專案時自動執行，建置前也會重做一次。
    /// </summary>
    public static class ProjectSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity", Generated = "Assets/Resources/Generated";
        /// <summary>產生的東西有變就加一，開專案時才會重做，不會留著舊材質。</summary>
        private const int Edition = 13;
        private const string Stamp = Generated + "/edition.txt";
        private const string DefaultOutputPath = "build/StandaloneWindows64/ZhanguoBattle.exe";

        [InitializeOnLoadMethod]
        private static void OnOpen()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(ScenePath) && File.Exists(Stamp) && File.ReadAllText(Stamp) == Edition.ToString()) return;
                Prepare();
                EditorSceneManager.OpenScene(ScenePath);
            };
        }

        [MenuItem("戰國會戰/準備專案")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Generated);
            Material("Soldier", "Zhanguo/Soldier").enableInstancing = true;
            Material("Lit", "Zhanguo/Lit");
            Material grass = Material("Grass", "Zhanguo/Lit");
            grass.SetFloat("_Up", 1);
            grass.SetFloat("_Cull", (float)CullMode.Off);
            for (int k = 0; k < Carpet.Range.Length; k++)
            {
                Material turf = Material("Carpet" + k, "Zhanguo/Lit");
                turf.SetVector("_Carpet", new Vector4(1, (float)Carpet.Range[k].From, (float)Carpet.Range[k].To, 0));
                turf.SetFloat("_Cull", (float)CullMode.Off);
            }
            Material("Grade", "Zhanguo/Grade");
            Material("Flag", "Zhanguo/Flag");
            const BlendMode one = BlendMode.One, zero = BlendMode.Zero, src = BlendMode.SrcAlpha, rest = BlendMode.OneMinusSrcAlpha;
            Plain("Sky", one, zero, 1000, write: false, fog: false, cull: CullMode.Off);
            Plain("Far", one, zero, 2000, fog: false);
            Plain("Floor", one, zero, 2000);
            Plain("Line", one, zero, 2001, offset: -3);
            Plain("Ruts", src, rest, 2900, write: false, offset: -2).SetFloat("_Alpha", .17f);
            Material("Ground", "Zhanguo/Ground");
            Material("Water", "Zhanguo/Water").renderQueue = 2910;
            Material("Ink", "Zhanguo/Ink").renderQueue = 2905;
            Plain("Mark", src, rest, 2920, write: false, offset: -3, cull: CullMode.Off).SetFloat("_Shape", 1);
            Plain("Glow", one, one, 3100, write: false, fog: false, cull: CullMode.Off).SetFloat("_Shape", 2);
            Plain("Dust", src, rest, 3000, write: false, cull: CullMode.Off).SetFloat("_Shape", 3);
            // 大地圖
            Material("RealmLand", "Zhanguo/RealmLand");
            Material("RealmWater", "Zhanguo/RealmWater").renderQueue = 2910;
            Material("RealmTree", "Zhanguo/RealmTree");
            Material("RealmTreeShade", "Zhanguo/RealmTreeShade");
            Material("RealmRoad", "Zhanguo/RealmRoad");
            Material("RealmThing", "Zhanguo/RealmThing");
            Material("RealmTown", "Zhanguo/RealmTown");
            Material("RealmFigure", "Zhanguo/RealmFigure");
            Material("RealmFlag", "Zhanguo/RealmFlag");
            Plain("RealmMark", src, rest, 2920, write: false, fog: false, offset: -3, cull: CullMode.Off).SetFloat("_Shape", 1);
            MakePanel();
            AssetDatabase.SaveAssets();
            MakeScene();
            File.WriteAllText(Stamp, Edition.ToString());
        }

        private static Material Material(string name, string shader)
        {
            Shader s = Shader.Find(shader);
            if (s == null) throw new InvalidOperationException("找不到著色器 " + shader);
            string path = $"{Generated}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Plain(string name, BlendMode src, BlendMode dst, int queue, bool write = true, bool fog = true, float offset = 0, CullMode cull = CullMode.Back)
        {
            Material m = Material(name, "Zhanguo/Plain");
            m.SetFloat("_Src", (float)src);
            m.SetFloat("_Dst", (float)dst);
            m.SetFloat("_ZWrite", write ? 1 : 0);
            m.SetFloat("_Fogged", fog ? 1 : 0);
            m.SetFloat("_Offset", offset);
            m.SetFloat("_Cull", (float)cull);
            m.renderQueue = queue;
            return m;
        }

        private static void MakePanel()
        {
            string theme = Generated + "/Theme.tss", path = Generated + "/Panel.asset";
            if (!File.Exists(theme)) File.WriteAllText(theme, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(theme, ImportAssetOptions.ForceSynchronousImport);
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, path);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(theme);
            if (panel.themeStyleSheet == null) throw new InvalidOperationException("介面主題沒有匯入成功：" + theme);
            EditorUtility.SetDirty(panel);
        }

        private static void MakeScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Zhanguo", typeof(ZhanguoGame));
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.skybox = null;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("無法儲存場景 " + ScenePath);
        }

        /// <summary>輸出 Windows 執行檔。由 GitHub Actions（GameCI）呼叫，版本號由 -buildVersion 帶進來。</summary>
        [MenuItem("戰國會戰/輸出 Windows 版")]
        public static void Build()
        {
            try
            {
                Prepare();
                ApplySettings();
                string output = Argument("-customBuildPath") ?? DefaultOutputPath;
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
                BuildSummary s = report.summary;
                Debug.Log($"[戰國會戰] {s.result}：{output}，{s.totalSize / 1024 / 1024} MB，{s.totalTime.TotalSeconds:F0} 秒");
                if (s.result != BuildResult.Succeeded) Fail($"建置結果是 {s.result}，錯誤 {s.totalErrors} 個");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(e.Message);
            }
        }

        private static void ApplySettings()
        {
            string version = Argument("-buildVersion");
            if (version != null) PlayerSettings.bundleVersion = version;
            PlayerSettings.productName = "戰國會戰";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.stripEngineCode = false;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Editor/Icon.png");
            if (icon == null) throw new InvalidOperationException("找不到 Assets/Editor/Icon.png");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            // 士兵只用程式畫，場景裡看不到，Unity 會以為 instancing 沒人用而把它拿掉
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            graphics.FindProperty("m_InstancingStripping").intValue = 2;
            graphics.ApplyModifiedPropertiesWithoutUndo();
            PlayerSettings.runInBackground = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            int level = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.antiAliasing = 4;
                QualitySettings.shadows = ShadowQuality.All;
            }
            QualitySettings.SetQualityLevel(level, false);
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && args[i + 1].Length > 0 ? args[i + 1] : null;
        }

        private static void Fail(string reason)
        {
            Debug.LogError("[戰國會戰] 建置失敗：" + reason);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
