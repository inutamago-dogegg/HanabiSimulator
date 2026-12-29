using System;
using System.IO;
using System.Linq;
using Hanabi.App;
using Hanabi.Audio;
using Hanabi.Core;
using Hanabi.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hanabi.Editor
{
    public static class ContactSheet
    {
        [MenuItem("Hanabi/連続画像")]
        static void Choose()
        {
            var selected = Selection.activeObject as FireworkAsset;
            string id = selected ? selected.spec.id : "kiku";
            string path = EditorUtility.SaveFilePanel("連続画像", "Builds", id, "png");
            if (!string.IsNullOrEmpty(path))
                Render(id, path, 16f / 9);
        }

        [MenuItem("Hanabi/全種の連続画像")]
        static void All()
        {
            string directory = EditorUtility.OpenFolderPanel("連続画像", "Builds", "");
            if (string.IsNullOrEmpty(directory))
                return;
            var list = Catalog().Read();
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    string id = list[i].id;
                    if (EditorUtility.DisplayCancelableProgressBar("連続画像", id, (float)i / list.Count))
                        return;
                    Render(id, Path.Combine(directory, id + ".png"), 16f / 9);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        static FireworkCatalogAsset Catalog() =>
            AssetDatabase.LoadAssetAtPath<FireworkCatalogAsset>(HanabiSetup.Data + "Catalog.asset")
            ?? throw new InvalidOperationException("Hanabi/作り直す を先に実行してください。");

        public static void Render(string id, string path, float aspect)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !float.IsFinite(aspect) || aspect <= 0)
                throw new ArgumentException("Edit Mode と正の縦横比が必要です。");
            var spec = Catalog().Read().Single(item => item.id == id);
            var art = AssetDatabase.LoadAssetAtPath<ShowRenderAssets>(HanabiSetup.Data + "ShowRenderAssets.asset");
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(HanabiSetup.Data + "NightRenderer.asset");
            var feature = data.rendererFeatures.OfType<ShowRendererFeature>().Single();
            var plan = FireworkPlanner.Plan(spec, new PlanRequest
            {
                seed = 314159, aspect = aspect, density = 1, wind = .38f,
                hangSeconds = spec.cls == FireworkClass.Ultra ? 3.6f : 0
            });
            var stage = new NightStage(new FigureDirector(), new AfterglowState());
            var settings = new Hanabi.Core.PlayerSettings();
            float[] times = { .15f, .4f, .8f, 1.5f, 2.5f, 4, 6, 9, 12 };
            int height = Mathf.Min(540, Mathf.FloorToInt(SystemInfo.maxTextureSize / (3 * Mathf.Max(1, aspect))));
            int width = Mathf.RoundToInt(height * aspect);
            if (width < 1 || height < 1)
                throw new ArgumentOutOfRangeException(nameof(aspect));

            using var renderer = new ShowRenderer(art);
            var previous = RenderTexture.active;
            var cameraObject = new GameObject("Contact Sheet", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 50;
            camera.transform.position = new Vector3(0, 50, -10);
            camera.backgroundColor = Color.black;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.aspect = aspect;
            camera.GetUniversalAdditionalCameraData().renderShadows = false;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var sheet = new Texture2D(3 * width, 3 * height, TextureFormat.RGB24, false);
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                feature.Bind(renderer);
                for (int i = 0; i < times.Length; i++)
                {
                    float elapsed = plan.burstTime + times[i];
                    stage.Sample(elapsed, plan, elapsed, 0, 0, settings, aspect);
                    renderer.SetFrame(stage.Frame);
                    if (RenderPipeline.SupportsRenderRequest(camera, request))
                        RenderPipeline.SubmitRenderRequest(camera, request);
                    else
                    {
                        camera.targetTexture = target;
                        camera.Render();
                    }
                    RenderTexture.active = target;
                    sheet.ReadPixels(new Rect(0, 0, width, height), width * (i % 3), height * (2 - i / 3), false);
                }
                sheet.Apply(false);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllBytes(path, sheet.EncodeToPNG());
            }
            finally
            {
                feature.Bind(null);
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(sheet);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
