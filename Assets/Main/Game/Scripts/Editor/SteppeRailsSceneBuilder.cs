using System.Collections.Generic;
using System.IO;
using Game.Runtime;
using Game.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    /// <summary>
    /// Menu Steppe Rails: makes the shared materials, the level asset and the game scene, opens the game, builds the player.
    /// </summary>
    public static class SteppeRailsSceneBuilder
    {
        private const string Root = "Assets/Main/Game/";
        private const string ScenePath = "Assets/Scenes/SteppeRails.unity";
        private const string KitPath = Root + "Resources/VisualKit.asset";
        private const string LevelsPath = Root + "Resources/Levels.asset";
        private const string VolumePath = Root + "Materials/World/Look.asset";

        [MenuItem("Steppe Rails/Oyunu Aç ve Oynat", priority = 0)]
        public static void OpenAndPlay()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Steppe Rails/Build Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildKit();
            if (AssetDatabase.LoadAssetAtPath<LevelCatalogAsset>(LevelsPath) == null) ResetLevels();
            TunePipeline();

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.53f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.4f, 0.3f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.95f, 0.8f, 0.62f);
            RenderSettings.fogStartDistance = 105f;
            RenderSettings.fogEndDistance = 230f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            sun.gameObject.AddComponent<Daylight>().Setup(sun,
                Ramp(new Color(1f, 0.93f, 0.8f), new Color(1f, 0.87f, 0.68f), new Color(1f, 0.72f, 0.48f)),
                Ramp(new Color(0.62f, 0.68f, 0.8f), new Color(0.64f, 0.64f, 0.74f), new Color(0.62f, 0.54f, 0.68f)));

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.orthographic = true;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 260f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            var follow = camGo.AddComponent<CameraFollow>();
            var f = new SerializedObject(follow);
            f.FindProperty("distance").floatValue = 80f;
            f.FindProperty("orthographicSize").floatValue = 17f;
            f.FindProperty("pitch").floatValue = 40f;
            f.FindProperty("yaw").floatValue = 45f;
            f.FindProperty("minSize").floatValue = 9f;
            f.FindProperty("maxSize").floatValue = 42f;
            f.ApplyModifiedPropertiesWithoutUndo();

            var volume = new GameObject("Look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = BuildLook();

            var gameGo = new GameObject("Steppe Rails");
            gameGo.AddComponent<Sfx>();
            gameGo.AddComponent<BuildController>();
            gameGo.AddComponent<GameUI>();
            var so = new SerializedObject(gameGo.AddComponent<SteppeRailsGame>());
            so.FindProperty("cameraRig").objectReferenceValue = follow;
            so.FindProperty("viewCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            // Only the game ships; the old test loop stays in the project but out of the build.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Steppe Rails: scene built at " + ScenePath + ". Press Play.");
        }

        [MenuItem("Steppe Rails/Reset Levels Asset")]
        public static void ResetLevels()
        {
            var asset = AssetDatabase.LoadAssetAtPath<LevelCatalogAsset>(LevelsPath);
            bool fresh = asset == null;
            if (fresh) asset = ScriptableObject.CreateInstance<LevelCatalogAsset>();
            asset.Fill(LevelCatalog.All());
            if (fresh) AssetDatabase.CreateAsset(asset, LevelsPath);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Steppe Rails/Build Windows Player")]
        public static void BuildPlayer()
        {
            const string path = "Builds/Windows/SteppeRails.exe";
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, path, BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"Steppe Rails: player build {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB at {path}");
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        private static Gradient Ramp(Color a, Color b, Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.5f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(1f, 0f) });
            return g;
        }

        private static void BuildKit()
        {
            Directory.CreateDirectory(Root + "Resources");
            Directory.CreateDirectory(Root + "Materials/World");
            Directory.CreateDirectory(Root + "tex/World");

            var kit = AssetDatabase.LoadAssetAtPath<VisualKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<VisualKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            kit.matte = Lit("Matte", 0.08f, 0f);
            kit.metal = Lit("Metal", 0.55f, 0.35f);
            kit.glow = Lit("Glow", 0.2f, 0f);
            kit.glow.EnableKeyword("_EMISSION");
            kit.glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            kit.glow.SetColor("_EmissionColor", Color.white * 1.15f);

            kit.water = Lit("Water", 0.86f, 0f);
            kit.water.SetColor("_BaseColor", new Color(0.16f, 0.46f, 0.5f, 0.82f));
            Transparent(kit.water);

            kit.overlay = Get("Overlay", "Universal Render Pipeline/Unlit");
            kit.overlay.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.55f));
            Transparent(kit.overlay);

            kit.smoke = Get("Smoke", "Universal Render Pipeline/Particles/Unlit");
            kit.smoke.SetTexture("_BaseMap", Puff());
            Transparent(kit.smoke);

            kit.titleFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "Fonts/AlfaSlabOne-Regular.ttf");
            kit.bodyFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "Fonts/FiraSans-Medium.ttf");
            kit.boldFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "Fonts/FiraSans-Bold.ttf");
            foreach (var m in new Object[] { kit, kit.matte, kit.metal, kit.glow, kit.water, kit.overlay, kit.smoke }) EditorUtility.SetDirty(m);
        }

        private static Material Get(string name, string shader)
        {
            string path = Root + "Materials/World/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material Lit(string name, float smoothness, float metallic)
        {
            var m = Get(name, "Universal Render Pipeline/Lit");
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Texture2D Puff()
        {
            const string path = Root + "tex/World/Puff.png";
            if (!File.Exists(path))
            {
                const int n = 128;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 0.95f, r));
                        float light = 0.86f + 0.14f * Mathf.Clamp01(0.5f + dy * 0.6f - dx * 0.2f);
                        t.SetPixel(x, y, new Color(light, light, light, a));
                    }
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static VolumeProfile BuildLook()
        {
            AssetDatabase.DeleteAsset(VolumePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.05f;
            bloom.intensity.value = 0.55f;
            bloom.scatter.value = 0.62f;
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.12f;
            color.contrast.value = 12f;
            color.saturation.value = 10f;
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.2f;
            vignette.smoothness.value = 0.5f;
            vignette.color.value = new Color(0.25f, 0.12f, 0.05f);

            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>The camera sits 80 units away, so shadows have to reach further than the template default.</summary>
        private static void TunePipeline()
        {
            foreach (string path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                so.FindProperty("m_ShadowDistance").floatValue = 150f;
                so.FindProperty("m_ShadowCascadeCount").intValue = 1;
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "tex/World/Icon.png");
            if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            PlayerSettings.productName = "Steppe Rails";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
        }
    }
}
