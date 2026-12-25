using System;
using System.IO;
using System.Linq;
using System.Text;
using DigitalWorld.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace DigitalWorld.EditorTools
{
    /// <summary>描画設定・材質・シーンの準備と、ビルド。メニュー「DIGITAL WORLD」またはコマンドラインの -executeMethod から。</summary>
    public static class ProjectSetup
    {
        private const string Root = "Assets/DigitalWorld/", ScenePath = "Assets/DigitalWorld/Main.unity";

        [MenuItem("DIGITAL WORLD/Setup")]
        public static void Setup()
        {
            Directory.CreateDirectory(Root + "Resources/Materials"); Directory.CreateDirectory(Root + "Settings");
            Pipeline(); Materials(); Ui(); Scene(); Player(); CheckGlyphs();
            AssetDatabase.SaveAssets();
            Debug.Log("[DW] Setup 完了");
        }

        private static void Pipeline()
        {
            const string rendererPath = Root + "Settings/DW_Renderer.asset", assetPath = Root + "Settings/DW_URP.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            if (renderer.postProcessData == null) renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(renderer);
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null) { urp = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(urp, assetPath); }
            urp.supportsHDR = true; urp.msaaSampleCount = 4; urp.shadowDistance = 90; urp.shadowCascadeCount = 2; urp.maxAdditionalLightsCount = 8;
            var so = new SerializedObject(urp);
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            for (var i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; QualitySettings.vSyncCount = 1; }

            const string volume = Root + "Resources/DW_Volume.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(volume) == null)
            {
                var p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, volume);
                var bloom = p.Add<Bloom>(true); bloom.threshold.value = 1.15f; bloom.intensity.value = 0.5f; bloom.scatter.value = 0.62f;
                var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
                var color = p.Add<ColorAdjustments>(true); color.postExposure.value = 0.2f; color.contrast.value = 6; color.saturation.value = 12;
                var vig = p.Add<Vignette>(true); vig.intensity.value = 0.22f;
                foreach (var c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
                EditorUtility.SetDirty(p);
            }
        }

        private static Material Mat(string name, string shader, Action<Material> set)
        {
            var path = Root + "Resources/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var s = Shader.Find(shader) ?? throw new InvalidOperationException("シェーダーが見つからない: " + shader);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
            m.shader = s;
            set(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Materials()
        {
            Mat("Lit", "Universal Render Pipeline/Lit", m =>
            {
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", Color.white * 0.01f);
            });
            Mat("Glow", "Universal Render Pipeline/Unlit", m => { });
            Mat("Holo", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            });
            Mat("Spark", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetOverrideTag("RenderType", "Transparent"); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            });
            Mat("Sky", "DigitalWorld/Sky", m => { m.SetColor("_Top", Art.Hex(0x2F7FC8)); m.SetColor("_Mid", Art.Hex(0x7CCBE0)); m.SetColor("_Horizon", Art.Hex(0xFBE8BE)); m.SetColor("_Ground", Art.Hex(0xA9D8DC)); });
            var settings = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(settings);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in new[] { "TextMeshPro/Distance Field", "TextMeshPro/Mobile/Distance Field" })
            {
                var shader = Shader.Find(name);
                if (shader == null) throw new InvalidOperationException("シェーダーが見つからない: " + name);
                if (Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == shader)) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedProperties();
        }

        private static void Ui()
        {
            const string tss = Root + "Resources/DW_Theme.tss", panel = Root + "Resources/DW_Panel.asset";
            if (!File.Exists(tss)) { File.WriteAllText(tss, "@import url(\"unity-theme://default\");\n"); AssetDatabase.ImportAsset(tss); }
            var p = AssetDatabase.LoadAssetAtPath<PanelSettings>(panel);
            if (p == null) { p = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(p, panel); }
            p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(tss);
            p.scaleMode = PanelScaleMode.ScaleWithScreenSize; p.referenceResolution = new Vector2Int(1600, 900); p.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; p.match = 0.6f;
            EditorUtility.SetDirty(p);
        }

        private static void Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<GameManager>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void Player()
        {
            PlayerSettings.productName = "DIGITAL WORLD"; PlayerSettings.companyName = "Lumiere"; PlayerSettings.bundleVersion = "1.0.1";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = false;
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            so.FindProperty("activeInputHandler").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>ソースに書いた文字が、すべて同梱フォントにあるか確かめる。</summary>
        private static void CheckGlyphs()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(Root + "Resources/Fonts/NotoSansJP-Regular.otf");
            var missing = new StringBuilder();
            foreach (var c in Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("Editor")).SelectMany(File.ReadAllText).Distinct())
                if (c > 127 && c != '\uFEFF' && !font.HasCharacter(c)) missing.Append(c);
            if (missing.Length > 0) Debug.LogError("[DW] フォントに無い文字: " + missing); else Debug.Log("[DW] フォントの文字：問題なし");
        }

        private static void Build(BuildTarget target, string path)
        {
            Setup();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = path, target = target });
            Debug.Log("[DW] Build " + target + ": " + report.summary.result + " / " + report.summary.totalErrors + " errors");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("DIGITAL WORLD/Build WebGL")]
        public static void BuildWebGL()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; PlayerSettings.WebGL.decompressionFallback = true; PlayerSettings.WebGL.template = "PROJECT:DigitalWorld";
            PlayerSettings.WebGL.nameFilesAsHashes = true; // 更新したとき、ブラウザに残った古いファイルと混ざらないように
            if (Directory.Exists("Builds/WebGL")) Directory.Delete("Builds/WebGL", true);
            Build(BuildTarget.WebGL, "Builds/WebGL");
        }

        [MenuItem("DIGITAL WORLD/Build Windows")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/DigitalWorld.exe");
    }
}
