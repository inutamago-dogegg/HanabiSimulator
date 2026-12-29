using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hanabi.App;
using Hanabi.Audio;
using Hanabi.Core;
using Hanabi.Rendering;
using Hanabi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hanabi.Editor
{
    public static class HanabiSetup
    {
        public const string Root = "Assets/Hanabi/";
        public const string Data = Root + "Data/";
        public const string ScenePath = Root + "Scenes/Night.unity";

        [MenuItem("Hanabi/作り直す")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Playを止めてから作り直してください。");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Folder("Data");
            Folder("Scenes");
            var catalog = Load<FireworkCatalogAsset>("Catalog");
            var list = new List<FireworkAsset>();
            foreach (var spec in BuiltinCatalog.Create())
            {
                string path = Data + spec.id + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<FireworkAsset>(path);
                if (!asset)
                {
                    asset = ScriptableObject.CreateInstance<FireworkAsset>();
                    asset.spec = spec;
                    AssetDatabase.CreateAsset(asset, path);
                }
                list.Add(asset);
            }
            // Fireworks added by hand stay in the catalog.
            if (catalog.items != null)
                list.AddRange(catalog.items.Where(item => item && !list.Contains(item)));
            catalog.items = list.ToArray();
            EditorUtility.SetDirty(catalog);
            var direction = Load<DirectorConfigAsset>("Direction");
            var bank = ImportAudio();
            var assets = ImportArt();
            var feature = Pipeline();
            var panel = Load<PanelSettings>("NightPanel");
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            if (!panel.themeStyleSheet)
            {
                string themePath = Data + "Night.tss";
                if (!File.Exists(themePath))
                {
                    File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                    AssetDatabase.ImportAsset(themePath);
                }
                panel.themeStyleSheet = Required<ThemeStyleSheet>(themePath);
            }
            EditorUtility.SetDirty(panel);
            var tree = Required<VisualTreeAsset>(Root + "Scripts/UI/Night.uxml");
            BuildScene(catalog, direction, bank, assets, feature, panel, tree);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Hanabi] {catalog.items.Length} 種、{bank.sounds.Length} 音、{bank.ambience.Length} 環境音");
        }

        [MenuItem("Hanabi/花火と間隔を標準の値に戻す")]
        static void AskReset()
        {
            if (EditorUtility.DisplayDialog("標準の値に戻す",
                "手で調整した標準の33種と間隔の値が消えます。自分で足した花火は残ります。", "戻す", "やめる"))
                ResetData();
        }

        public static void ResetData()
        {
            foreach (var spec in BuiltinCatalog.Create())
            {
                var asset = Load<FireworkAsset>(spec.id);
                asset.spec = spec;
                EditorUtility.SetDirty(asset);
            }
            var direction = Load<DirectorConfigAsset>("Direction");
            direction.config = new DirectorConfig();
            EditorUtility.SetDirty(direction);
            AssetDatabase.SaveAssets();
        }

        static void Folder(string name)
        {
            if (!AssetDatabase.IsValidFolder(Root + name))
                AssetDatabase.CreateFolder("Assets/Hanabi", name);
        }

        static T Required<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        static T Load<T>(string name) where T : ScriptableObject
        {
            string path = Data + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static SoundBank ImportAudio()
        {
            var groups = new SortedDictionary<string, List<AudioClip>>(StringComparer.Ordinal);
            if (Directory.Exists(Root + "Audio"))
            foreach (var file in Directory.GetFiles(Root + "Audio", "*.wav").OrderBy(path => path, StringComparer.Ordinal))
            {
                string path = file.Replace('\\', '/');
                string name = Path.GetFileNameWithoutExtension(path);
                int suffix = name.LastIndexOf('_');
                if (suffix < 1 || !int.TryParse(name.Substring(suffix + 1), out _))
                    continue;
                string cue = name.Substring(0, suffix);
                bool loop = cue.StartsWith("amb_", StringComparison.Ordinal);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var original = importer.defaultSampleSettings;
                var sample = original;
                sample.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                sample.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                sample.preloadAudioData = true;
                if (importer.forceToMono || !original.Equals(sample))
                {
                    importer.forceToMono = false;
                    importer.defaultSampleSettings = sample;
                    importer.SaveAndReimport();
                }
                if (!groups.TryGetValue(cue, out var recordings))
                    groups.Add(cue, recordings = new List<AudioClip>());
                recordings.Add(Required<AudioClip>(path));
            }
            var bank = Load<SoundBank>("SoundBank");
            var cues = groups.Select(pair => new SoundBank.Group { cue = pair.Key, clips = pair.Value.ToArray() }).ToArray();
            bank.sounds = cues.Where(entry => !entry.cue.StartsWith("amb_", StringComparison.Ordinal)).ToArray();
            bank.ambience = cues.Where(entry => entry.cue.StartsWith("amb_", StringComparison.Ordinal)).ToArray();
            EditorUtility.SetDirty(bank);
            return bank;
        }

        static ShowRenderAssets ImportArt()
        {
            var art = Load<ShowRenderAssets>("ShowRenderAssets");
            var fields = new SerializedObject(art);
            var png = AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Art" });
            foreach (string guid in png)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.wrapMode != TextureWrapMode.Clamp || !importer.mipmapEnabled ||
                    importer.maxTextureSize != 8192 || !importer.sRGBTexture || !importer.alphaIsTransparency)
                {
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.mipmapEnabled = true;
                    importer.maxTextureSize = 8192;
                    importer.sRGBTexture = true;
                    importer.alphaIsTransparency = true;
                    importer.SaveAndReimport();
                }
                var property = fields.FindProperty(Path.GetFileNameWithoutExtension(path));
                if (property != null)
                    property.objectReferenceValue = Required<Texture2D>(path);
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            art.fire = Required<Shader>(Root + "Shaders/HanabiFire.shader");
            art.landscape = Required<Shader>(Root + "Shaders/HanabiLandscape.shader");
            EditorUtility.SetDirty(art);
            return art;
        }

        static ShowRendererFeature Pipeline()
        {
            var data = Load<UniversalRendererData>("NightRenderer");
            var feature = data.rendererFeatures.OfType<ShowRendererFeature>().FirstOrDefault();
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<ShowRendererFeature>();
                feature.name = nameof(ShowRendererFeature);
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
            }
            feature.SetActive(true);
            data.SetDirty();
            EditorUtility.SetDirty(data);
            string path = Data + "NightPipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(pipeline, path);
            }
            pipeline.supportsHDR = true;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.supportsCameraDepthTexture = false;
            var pipelineFields = new SerializedObject(pipeline);
            pipelineFields.FindProperty("m_MainLightShadowsSupported").boolValue = false;
            pipelineFields.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            pipelineFields.ApplyModifiedPropertiesWithoutUndo();
            pipeline.msaaSampleCount = 1;
            pipeline.useSRPBatcher = true;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;

            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            levels.arraySize = 1;
            quality.FindProperty("m_CurrentQuality").intValue = 0;
            var defaults = quality.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
                defaults.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = 0;
            quality.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(0, true);
            QualitySettings.renderPipeline = pipeline;
            QualitySettings.vSyncCount = 1;
            QualitySettings.antiAliasing = 0;
            QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
            return feature;
        }

        static void BuildScene(FireworkCatalogAsset catalog, DirectorConfigAsset direction, SoundBank bank,
            ShowRenderAssets art, ShowRendererFeature feature, PanelSettings panel, VisualTreeAsset tree)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Night Camera", typeof(Camera), typeof(AudioListener), typeof(OutputLimiter))
                .GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 50;
            camera.transform.position = new Vector3(0, 50, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.GetUniversalAdditionalCameraData().renderShadows = false;

            var document = new GameObject("Night UI").AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            var view = document.gameObject.AddComponent<NightView>();
            view.document = document;

            var scope = new GameObject("Night").AddComponent<NightLifetimeScope>();
            scope.catalog = catalog;
            scope.direction = direction;
            scope.bank = bank;
            scope.art = art;
            scope.feature = feature;
            scope.nightCamera = camera;
            scope.view = view;
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException(ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
