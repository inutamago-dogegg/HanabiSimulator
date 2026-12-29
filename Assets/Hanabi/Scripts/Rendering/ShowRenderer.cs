using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Hanabi.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace Hanabi.Rendering
{
    public sealed partial class ShowRenderer : IShowRenderer, IDisposable
    {
        // Skip unopened and spent batches, even while the plan still owns smoke.
        readonly struct Batch
        {
            public readonly GraphicsBuffer buffer;
            readonly float first, last;

            public Batch(StarInstance[] stars)
            {
                first = float.PositiveInfinity;
                last = float.NegativeInfinity;
                foreach (ref readonly var star in stars.AsSpan())
                {
                    first = Mathf.Min(first, star.birth);
                    last = Mathf.Max(last, star.birth + star.life + Mathf.Max(star.trail, star.sparkLife));
                }
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, stars.Length, StarInstance.Stride);
            }

            public bool Visible(float time) => time >= first && time < last;
        }

        // A plan can leave the frame and return on rewind. Keep its upload while
        // the caller owns the plan, without keeping the whole night's plans alive.
        sealed class Upload : IDisposable
        {
            public readonly WeakReference<ShotPlan> plan;
            public readonly Batch[] batches;

            public Upload(ShotPlan source)
            {
                plan = new WeakReference<ShotPlan>(source);
                batches = new Batch[source.batches.Count];
                try
                {
                    for (int i = 0; i < batches.Length; i++)
                    {
                        var stars = source.batches[i].stars;
                        if (stars.Length == 0) continue;
                        batches[i] = new Batch(stars);
                        batches[i].buffer.SetData(stars);
                    }
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                foreach (var batch in batches) batch.buffer?.Dispose();
            }
        }

        readonly List<Upload> cache = new();
        readonly List<Upload> active = new();
        readonly MaterialPropertyBlock props = new();
        readonly Material fire, landscape;
        FrameState frame;
        float quality = 1;

        public float Quality
        {
            get => quality;
            set => quality = value >= .875f ? 1 : value >= .625f ? .75f : .5f;
        }

        public ShowRenderer(ShowRenderAssets assets)
        {
            if (!assets || !assets.fire || !assets.landscape)
                throw new ArgumentException("Assign both show shaders.", nameof(assets));
            Debug.Assert(Marshal.SizeOf<StarInstance>() == StarInstance.Stride);
            fire = CoreUtils.CreateEngineMaterial(assets.fire);
            landscape = CoreUtils.CreateEngineMaterial(assets.landscape);
            assets.Apply(landscape);
        }

        public void SetFrame(FrameState state)
        {
            if (!fire) throw new ObjectDisposedException(nameof(ShowRenderer));
            frame = state;
            active.Clear();
            for (int i = cache.Count - 1; i >= 0; i--)
            {
                if (cache[i].plan.TryGetTarget(out _)) continue;
                cache[i].Dispose();
                cache.RemoveAt(i);
            }
            if (state == null) return;
            foreach (var shot in state.shots)
            {
                Upload upload = null;
                foreach (var item in cache)
                    if (item.plan.TryGetTarget(out var plan) && plan == shot.plan)
                    {
                        upload = item;
                        break;
                    }
                if (upload == null)
                {
                    upload = new Upload(shot.plan);
                    cache.Add(upload);
                }
                active.Add(upload);
            }
        }

        public void Dispose()
        {
            frame = null;
            active.Clear();
            foreach (var item in cache) item.Dispose();
            cache.Clear();
            CoreUtils.Destroy(fire);
            CoreUtils.Destroy(landscape);
        }

        internal bool Ready => frame != null && fire && landscape;

        readonly Vector4[] centers = new Vector4[8];
        readonly Vector4[] colors = new Vector4[8];
        int lightCount;

        static void Pulse(Core.LightEvent e, float age, bool reduce, out float flash, out float glow)
        {
            float rise = Mathf.SmoothStep(0, 1, age / (reduce ? .25f : .035f));
            float decay = Mathf.Max(.001f, e.decay);
            flash = e.peak * rise * Mathf.Exp(-Mathf.Max(0, age - (reduce ? .25f : .035f)) / decay);
            if (reduce) flash *= .25f;
            glow = e.glow * rise * (1 - Mathf.SmoothStep(0, 1, age / Mathf.Max(.001f, e.duration)));
        }

        void GatherLights(bool water)
        {
            lightCount = 0;
            foreach (var shot in frame.shots)
            {
                if (shot.waterOnly != water) continue;
                foreach (var e in shot.plan.lights)
                {
                    float age = shot.pictureTime - e.time;
                    if (age < 0) continue;
                    Pulse(e, age, frame.reduceFlashing, out float flash, out float glow);
                    float power = flash + glow;
                    if (power < .0001f) continue;
                    int i = lightCount;
                    while (i > 0 && centers[i - 1].z < power)
                    {
                        if (i < 8)
                        {
                            centers[i] = centers[i - 1];
                            colors[i] = colors[i - 1];
                        }
                        i--;
                    }
                    if (i == 8) continue;
                    lightCount = Mathf.Min(8, lightCount + 1);
                    centers[i] = new Vector4(e.position.x, e.position.y, power, flash);
                    colors[i] = new Vector4(e.color.r, e.color.g, e.color.b, glow);
                }
            }
            props.SetInteger("_LightCount", lightCount);
            props.SetVectorArray("_Lights", centers);
            props.SetVectorArray("_Tints", colors);
        }

        void Setup(Vector4 view, bool water)
        {
            props.Clear();
            props.SetVector("_View", view);
            props.SetVector("_Night", new Vector4((float)frame.worldTime, frame.hush, frame.wind, frame.dawn));
            props.SetFloat("_Reduce", frame.reduceFlashing ? 1 : 0);
            props.SetVector("_Stillness", new Vector4(frame.lampHush, frame.lean, 0, 0));
            var detail = frame.hasReplay ? default : frame.nightEvent;
            props.SetVector("_Event", new Vector4((int)detail.kind, detail.age, detail.variant, 0));
            props.SetVectorArray("_Fireflies", frame.fireflies);
            GatherLights(water);
        }

        void DrawFire(RasterCommandBuffer cmd, bool water)
        {
            for (int i = 0; i < frame.shots.Count; i++)
            {
                var shot = frame.shots[i];
                if (shot.waterOnly != water) continue;
                props.SetFloat("_PictureTime", shot.pictureTime);
                for (int j = 0; j < shot.plan.batches.Count; j++)
                {
                    var batch = shot.plan.batches[j];
                    ref readonly var uploaded = ref active[i].batches[j];
                    if (!uploaded.Visible(shot.pictureTime)) continue;
                    props.SetBuffer("_Stars", uploaded.buffer);
                    int sparks = Mathf.RoundToInt(batch.sparks * quality);
                    props.SetInteger("_Sparks", sparks);
                    props.SetInteger("_Segments", batch.trailSegments);
                    if (batch.trailSegments > 0)
                        Draw(cmd, fire, 0, 6 * batch.trailSegments, batch.stars.Length);
                    Draw(cmd, fire, 1, 6, batch.stars.Length);
                    if (sparks > 0)
                        Draw(cmd, fire, 2, 6, batch.stars.Length * sparks);
                }
                foreach (var e in shot.plan.lights)
                {
                    float age = shot.pictureTime - e.time;
                    if (age < 0) continue;
                    Pulse(e, age, frame.reduceFlashing, out float flash, out _);
                    if (flash <= .0001f) continue;
                    Circle(cmd, e.position, 9 + e.peak * 2, flash, e.color, 3);
                }
            }
            if (!water)
                foreach (var star in frame.keptStars)
                    Circle(cmd, star, .27f, 1.6f, new Rgb(.78f, .88f, 1), 3);
        }

        void DrawSmoke(RasterCommandBuffer cmd, bool water)
        {
            foreach (var shot in frame.shots)
            {
                if (shot.waterOnly != water) continue;
                foreach (var puff in shot.plan.smoke)
                {
                    float age = shot.pictureTime - puff.time;
                    if (age < 0 || age >= puff.life) continue;
                    float t = age / puff.life;
                    float radius = Mathf.Lerp(puff.startRadius, puff.endRadius, Mathf.Sqrt(t));
                    float density = puff.density * (1 - t) * Mathf.Clamp01(age * 2);
                    props.SetFloat("_Drift", age);
                    Circle(cmd, puff.position + puff.velocity * age, radius, density, default, 4);
                }
            }
        }

        void Circle(RasterCommandBuffer cmd, Float2 position, float radius, float energy, Rgb color, int pass)
        {
            props.SetVector("_Circle", new Vector4(position.x, position.y, radius, energy));
            props.SetVector("_Tint", new Vector4(color.r, color.g, color.b, 0));
            Draw(cmd, fire, pass, 6, 1);
        }

        void Draw(RasterCommandBuffer cmd, Material material, int pass, int vertices = 3, int instances = 1)
        {
            cmd.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, vertices, instances, props);
        }
    }
}
