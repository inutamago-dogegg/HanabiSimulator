using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hanabi.Rendering
{
    public sealed class ShowRendererFeature : ScriptableRendererFeature
    {
        sealed class ShowPass : ScriptableRenderPass
        {
            public ShowRenderer show;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer data)
            {
                var camera = data.Get<UniversalCameraData>();
                if (camera.cameraType != CameraType.Game || show?.Ready != true) return;
                var descriptor = camera.cameraTargetDescriptor;
                show.Record(graph, data.Get<UniversalResourceData>().activeColorTexture,
                    descriptor.width, descriptor.height);
            }
        }

        ShowPass pass;
        ShowRenderer show;

        // The composition root owns the renderer. Bind(null) detaches it.
        public void Bind(ShowRenderer renderer)
        {
            show = renderer;
            if (pass != null) pass.show = renderer;
        }

        public override void Create()
        {
            pass = new ShowPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (renderingData.cameraData.cameraType != CameraType.Game ||
                renderingData.cameraData.renderType != CameraRenderType.Base || show?.Ready != true) return;
            pass.show = show;
            renderer.EnqueuePass(pass);
        }
    }

    public sealed partial class ShowRenderer
    {
        enum Step { Down, Up, Upper, Final, Fire, Smoke }

        sealed class Data
        {
            public ShowRenderer show;
            public Vector4 view;
            public Step step;
            public bool water;
            public TextureHandle target, source, bloom, smoke, reflection;
        }

        readonly TextureHandle[] levels = new TextureHandle[6];

        static TextureHandle Target(RenderGraph graph, string name, int w, int h, bool clear = false)
        {
            return graph.CreateTexture(new TextureDesc(Mathf.Max(1, w), Mathf.Max(1, h))
            {
                name = name, format = GraphicsFormat.R16G16B16A16_SFloat,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                clearBuffer = clear, clearColor = Color.clear
            });
        }

        internal void Record(RenderGraph graph, TextureHandle camera, int width, int height)
        {
            bool visible = frame.keptStars.Count > 0;
            bool reflected = false;
            foreach (var shot in frame.shots)
            {
                if (shot.waterOnly) reflected = true;
                else visible = true;
            }
            int w = Mathf.Max(1, Mathf.RoundToInt(width * quality));
            int h = Mathf.Max(1, Mathf.RoundToInt(height * quality));
            var view = new Vector4(100f * width / height, 100f / h, 1f / width, 1f / height);
            // Long waits need only the two landscape passes.
            TextureHandle upper;
            if (visible)
                upper = Sky(graph, view, width, height, w, h, false);
            else
            {
                upper = Target(graph, "Upper", width, height);
                Raster(graph, "Hanabi Upper", Step.Upper, view, upper);
            }
            var extra = reflected ? Sky(graph, view, width, height, w, h, true) : default;
            Raster(graph, "Hanabi Final", Step.Final, view, camera, upper, reflection: extra);
        }

        TextureHandle Sky(RenderGraph graph, Vector4 view, int width, int height, int w, int h, bool water)
        {
            int padded = (h * 5 + 3) / 4;
            var flame = Target(graph, "Fire", w, padded, true);
            var smoke = Target(graph, "Smoke", (width + 3) / 4, (height * 5 + 15) / 16, true);
            Raster(graph, "Hanabi Fire", Step.Fire, view, flame, water: water);
            Raster(graph, "Hanabi Smoke", Step.Smoke, view, smoke, water: water);

            var input = flame;
            for (int i = 0; i < levels.Length; i++)
            {
                var level = Target(graph, "Bloom", w >> (i + 1), padded >> (i + 1));
                Raster(graph, "Hanabi Down", Step.Down, view, level, input);
                levels[i] = input = level;
            }
            for (int i = levels.Length - 1; i > 0; i--)
                Raster(graph, "Hanabi Up", Step.Up, view, levels[i - 1], levels[i]);

            var upper = Target(graph, water ? "Reflection" : "Upper", width, height);
            Raster(graph, "Hanabi Upper", Step.Upper, view, upper, flame, levels[0], smoke, water: water);
            return upper;
        }

        void Raster(RenderGraph graph, string name, Step step, Vector4 view, TextureHandle target,
            TextureHandle source = default, TextureHandle bloom = default, TextureHandle smoke = default,
            TextureHandle reflection = default, bool water = false)
        {
            using var builder = graph.AddRasterRenderPass<Data>(name, out var data);
            data.show = this;
            data.view = view;
            data.step = step;
            data.water = water;
            data.target = target;
            data.source = source;
            data.bloom = bloom;
            data.smoke = smoke;
            data.reflection = reflection;

            if (step == Step.Fire)
                for (int i = 0; i < active.Count; i++)
                {
                    if (frame.shots[i].waterOnly != water) continue;
                    foreach (var batch in active[i].batches)
                        if (batch.Visible(frame.shots[i].pictureTime))
                            builder.UseBuffer(graph.ImportBuffer(batch.buffer));
                }

            if (source.IsValid()) builder.UseTexture(source);
            if (bloom.IsValid()) builder.UseTexture(bloom);
            if (smoke.IsValid()) builder.UseTexture(smoke);
            if (reflection.IsValid()) builder.UseTexture(reflection);
            var access = step == Step.Up ? AccessFlags.ReadWrite :
                step == Step.Fire || step == Step.Smoke ? AccessFlags.Write : AccessFlags.WriteAll;
            builder.SetRenderAttachment(target, 0, access);
            builder.SetRenderFunc(static (Data d, RasterGraphContext context) => d.show.Execute(d, context));
        }

        void Execute(Data data, RasterGraphContext context)
        {
            if (data.step == Step.Down || data.step == Step.Up)
            {
                props.Clear();
                Texture source = data.source;
                props.SetTexture("_Source", source);
                props.SetVector("_Texel", new Vector4(1f / source.width, 1f / source.height, 0, 0));
                Draw(context.cmd, landscape, (int)data.step);
                return;
            }

            Setup(data.view, data.water);
            switch (data.step)
            {
                case Step.Fire:
                    DrawFire(context.cmd, data.water);
                    break;
                case Step.Smoke:
                    DrawSmoke(context.cmd, data.water);
                    break;
                case Step.Upper:
                    props.SetFloat("_HasFire", data.source.IsValid() ? 1 : 0);
                    if (data.source.IsValid())
                    {
                        props.SetTexture("_Source", data.source);
                        props.SetTexture("_Bloom", data.bloom);
                        props.SetTexture("_Smoke", data.smoke);
                    }
                    props.SetFloat("_WaterOnly", data.water ? 1 : 0);
                    Draw(context.cmd, landscape, (int)data.step);
                    break;
                case Step.Final:
                    props.SetTexture("_Source", data.source);
                    props.SetTexture("_Reflection", data.reflection.IsValid() ? (Texture)data.reflection : Texture2D.blackTexture);
                    props.SetFloat("_HasReflection", data.reflection.IsValid() ? 1 : 0);
                    props.SetFloat("_TopOrigin", context.GetTextureUVOrigin(data.target) == TextureUVOrigin.TopLeft ? 1 : 0);
                    // StageCue shake is a fraction of screen height.
                    float scale = frame.reduceFlashing ? 0 : 100;
                    props.SetVector("_CameraMotion", new Vector4(frame.zoom, scale * frame.shake.x,
                        scale * frame.shake.y, frame.kaleidoscope));
                    props.SetFloat("_Angle", frame.kaleidoscopeAngle);
                    props.SetVector("_Figure", new Vector4(frame.gaze.x, frame.gaze.y, frame.fanDegrees * Mathf.Deg2Rad,
                        float.IsNaN(frame.duckX) ? 100000 : frame.duckX));
                    props.SetFloat("_Runner", RunnerLap(frame));
                    Draw(context.cmd, landscape, (int)data.step);
                    break;
            }
        }

        // The ground spinner's lap, 0..1, or -1 while none is running.
        static float RunnerLap(FrameState frame)
        {
            foreach (var shot in frame.shots)
            {
                float lap = (shot.pictureTime - shot.plan.burstTime) / 5;
                if (shot.plan.specId == "nezumi" && lap >= 0 && lap <= 1)
                    return lap;
            }
            return -1;
        }
    }
}
