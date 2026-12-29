using System;
using System.Collections.Generic;
using static System.MathF;

namespace Hanabi.Core
{
    internal sealed class BurstBuilder
    {
        readonly Random random;
        readonly float halfWidth, density, wind;
        readonly ShotPlan plan;
        readonly FireworkSpec spec;

        public BurstBuilder(FireworkSpec spec, PlanRequest request, ShotPlan plan, Random random)
        {
            this.spec = spec;
            this.plan = plan;
            this.random = random;
            halfWidth = request.aspect * 50;
            density = request.density;
            wind = request.wind;
        }

        float Sample() => (float)random.NextDouble();

        // Fibonacci sphere projected along z. The phase varies once per shell.
        static Float2 Sphere(int index, int count, float phase, out float depth)
        {
            float height = 1 - 2 * (index + .5f) / count;
            float horizontal = Sqrt(Max(0, 1 - height * height));
            float angle = index * 2.39996323f + phase;
            depth = Sin(angle) * horizontal;
            return new Float2(Cos(angle) * horizontal, height);
        }

        Float2 Direction(StarLayer layer, int index, int count, float phase, out float depth)
        {
            float fraction = (index + .5f) / count;
            float angle = fraction * 2 * PI;
            var radial = new Float2(Cos(angle), Sin(angle));
            depth = 0;
            switch (layer.pattern)
            {
                case Pattern.Half:
                    float theta = (Sample() - .5f) * PI;
                    float reach = Sqrt(.04f + .96f * Sample());
                    return new Float2(Cos(theta) * (layer.args.x < 0 ? -1 : 1), Sin(theta)) * reach;
                case Pattern.Canopy:
                case Pattern.Sphere:
                    return Sphere(index, count, phase, out depth);
                case Pattern.Lid:
                    float x = 2 * fraction - 1;
                    return new Float2(x, (index % 2 == 0 ? .56f : -.48f) * (1 - x * x));
                case Pattern.Iris:
                    float spoke = (index / 6) * 2.39996323f + phase;
                    return new Float2(Cos(spoke), Sin(spoke)) * (.48f + .104f * (index % 6));
                case Pattern.Ring:
                    return radial;
                case Pattern.Palm:
                    int arms = Math.Max(3, (int)layer.args.x);
                    float branch = 2 * PI * (index % arms) / arms + .08f * (Sample() - .5f);
                    return new Float2(Cos(branch), Sin(branch)) * (.78f + .22f * Sample());
                case Pattern.Cone:
                    return new Float2((2 * Sample() - 1) * layer.args.x, 1) * (.55f + .45f * Sample());
                case Pattern.Point:
                    return default;
                case Pattern.Line:
                    return new Float2(count == 1 ? 0 : 2f * index / (count - 1) - 1, 0);
                case Pattern.Spiral:
                    float turns = fraction * layer.args.y + index % Max(1, (int)layer.args.x) / Max(1, layer.args.x);
                    return new Float2(Cos(2 * PI * turns), Sin(2 * PI * turns)) * (.12f + .88f * fraction);
                case Pattern.Bell:
                    if (index % 4 == 0)
                        return new Float2(.55f * Cos(index / 4 * 2 * PI / 9), -.1f - 1.5f * fraction);
                    var cap = Sphere(index, count, phase, out depth);
                    return new Float2(cap.x, Abs(cap.y) * .8f);
                case Pattern.Scatter:
                    return Sphere(index, count, phase, out depth) * Pow(Sample(), .4f);
                default:
                    return Sphere(index, count, phase, out depth);
            }
        }

        public void Build(StarLayer layer, Float2 center, float time, float scale, Palette? palette)
        {
            layer = layer.ForPicture(spec);
            var origin = center + layer.offset * scale;
            int count = layer.count <= 40 ? layer.count : Math.Max(40, (int)Round(layer.count * density));
            var shape = layer.pattern == Pattern.Shape ? Shapes.Sample(layer.shape, count) : null;
            var stars = new StarInstance[count];
            var children = new List<StarInstance>(count * layer.split);
            bool willow = spec.id == "yonshaku" && layer.pattern == Pattern.Sphere && layer.radius > 80;
            float phase = Sample() * 2 * PI;
            float drag = Max(.01f, layer.drag);
            float radius = layer.radius * scale;
            var first = layer.usePalette && palette.HasValue ? palette.Value.first : layer.color0;
            var second = layer.usePalette && palette.HasValue ? palette.Value.second : layer.color1;

            for (int index = 0; index < count; index++)
            {
                float depth = 0;
                bool accent = shape != null && shape[index].accent;
                Float2 direction = shape == null ? Direction(layer, index, count, phase, out depth) : shape[index].point;
                float distance = radius * (1 + (2 * Sample() - 1) * layer.radiusJitter);
                var offset = direction * distance;
                float life = layer.life * (1 + (2 * Sample() - 1) * layer.lifeJitter);
                var star = new StarInstance
                {
                    origin = origin, depth = depth, birth = time + layer.stagger * Sample(),
                    velocity = offset * drag + layer.velocity, drag = drag, life = life,
                    gravity = layer.gravity, wind = wind, size = layer.size * (.85f + .3f * Sample()),
                    seed = Sample(), color0 = accent ? second : first, color1 = shape == null ? second : first,
                    color2 = layer.color2, change0 = layer.changeAt.x, change1 = layer.changeAt.y,
                    brightness = layer.brightness, trail = layer.trail, trailBright = layer.trailBright,
                    strobeHz = layer.strobeHz * (.8f + .4f * Sample()), flicker = layer.flicker,
                    motion = layer.motion, args = layer.motionArgs, extra = layer.motionExtra,
                    center = origin, halfWidth = halfWidth, sparkFall = layer.sparkFall,
                    sparkLife = layer.sparkLife, sparkSpread = layer.sparkSpread, crackle = layer.crackle,
                    phase = 2 * PI * Sample(), ember = layer.ember, glow = layer.glow
                };
                if (layer.pattern == Pattern.Canopy)
                {
                    star.args.y *= 1.35f * (.9f + .2f * star.seed);
                }
                if (willow)
                {
                    star.flags = 8; // Shared with the head and trail shaders.
                    star.size *= 1.3f;
                    star.brightness *= 1.6f;
                    star.gravity = 0;
                    star.motion = Motion.Droop;
                    star.args = new Float2(2, 182);
                    star.extra = 1.25f;
                    star.color0 = new Rgb(1, .93f, .73f);
                    star.color1 = new Rgb(1, .62f, .115f);
                    star.color2 = new Rgb(1, .24f, .045f);
                    star.change0 = .26f;
                    star.change1 = .82f;
                    star.ember = new Rgb(1, .105f, .018f);
                    star.sparkSpread = 1.05f;
                    star.flicker = .7f;
                    star.trailBright = .16f;
                    star.life = layer.life;
                    if (index % 3 == 0)
                        Fork(star, children);
                }
                if (layer.pattern == Pattern.Line)
                {
                    star.origin += offset;
                    star.velocity = layer.velocity;
                }
                if (spec.effect == ShowEffect.WaterOnly)
                    star.flags = 2;
                if (layer.strobeFrom > 0)
                {
                    star.flags = 4;
                    star.strobeHz = layer.strobeHz;
                    star.phase = 0;
                    star.duration = layer.strobeFrom;
                }
                if (spec.effect == ShowEffect.FloatOnWater)
                {
                    star.flags = 1;
                    star.target = new Float2(center.x, 34);
                    star.duration = spec.effectTiming.x;
                }
                if (star.motion == Motion.Bee && star.extra > 0)
                    star.target = new Float2(halfWidth < 50 ? 0 : -9, 34);
                if (star.motion == Motion.LostStar)
                    star.target = new Float2((Sample() - .5f) * halfWidth, 89 + Sample() * 9);
                if (layer.split > 0)
                    Split(star, layer, children, scale);

                stars[index] = star;
            }

            AddBatch(stars, layer.trail, layer.sparks);
            if (children.Count > 0)
                AddBatch(children.ToArray(), willow ? 1.4f : layer.splitTrail, 0);

            bool large = spec.shellSize >= 2 && !layer.volleyOnly;
            bool openingFlash = spec.id == "yonshaku" && layer.pattern == Pattern.Point;
            if (layer.flash > 0 || layer.glow > 0)
            {
                float lightScale = spec.shellSize switch
                {
                    0 => .2f,
                    2 when !layer.volleyOnly => 1.65f,
                    3 => 3,
                    _ => 1
                };
                plan.lights.Add(new LightEvent
                {
                    time = time, position = origin, color = openingFlash ? new Rgb(1, .91f, .69f) : first,
                    peak = openingFlash ? 4 : layer.flash * Min(1, lightScale),
                    decay = openingFlash ? .026f : .22f,
                    glow = openingFlash ? 0 : layer.glow * lightScale, duration = layer.life + layer.stagger
                });
            }
            if (layer.smoke > 0)
            {
                plan.smoke.Add(new SmokePuff
                {
                    time = large ? time + 3 : time, position = origin, velocity = new Float2(wind, -.42f),
                    life = 32 + 28 * Sample(), startRadius = 2, endRadius = Max(radius, 5),
                    density = (large ? .013f : .12f) * layer.smoke
                });
            }
        }

        static void Fork(StarInstance parent, List<StarInstance> children)
        {
            float age = 1.5f + 2.5f * parent.seed;
            var tip = parent.PositionAt(age);
            var velocity = (parent.PositionAt(age + .01f) - tip) * 100;
            for (int side = -1; side <= 1; side += 2)
            {
                var child = parent;
                child.birth += age;
                child.origin = child.center = tip;
                child.velocity = velocity + new Float2(side * (4 + 4 * parent.seed), 1 + 3 * Cos(parent.phase + side));
                child.drag = .78f;
                child.args = new Float2(0, 138);
                child.life = 13.25f - age;
                child.size *= .72f;
                child.brightness *= .64f;
                child.phase += side * 1.8f;
                child.color0 = new Rgb(1, .8f, .36f);
                child.trail = 1.4f;
                children.Add(child);
            }
        }

        void Split(StarInstance parent, StarLayer layer, List<StarInstance> children, float scale)
        {
            float age = parent.life * layer.splitAt;
            var origin = parent.PositionAt(age);
            float time = parent.birth + age;
            float phase = Sample() * 2 * PI;
            Rgb color = layer.splitRainbow ? new Rgb(.5f + .5f * Sin(phase),
                .5f + .5f * Sin(phase + 2.094f), .5f + .5f * Sin(phase + 4.189f)) : layer.splitColor;
            for (int index = 0; index < layer.split; index++)
            {
                var direction = Sphere(index, layer.split, phase, out float depth);
                if (layer.splitCross)
                {
                    float angle = phase + index * PI * .5f;
                    direction = new Float2(Cos(angle), Sin(angle));
                    depth = 0;
                }
                children.Add(new StarInstance
                {
                    origin = origin, center = origin, depth = depth, birth = time,
                    velocity = direction * (layer.splitRadius * scale * 2.4f),
                    drag = 2.4f, gravity = 2, wind = wind, life = layer.splitLife,
                    size = layer.splitSize, seed = Sample(), color0 = color, color1 = color,
                    color2 = color, change0 = 2, change1 = 2, brightness = layer.splitBrightness,
                    trail = layer.splitTrail, trailBright = .5f, flicker = .2f, ember = layer.ember,
                    crackle = layer.splitCrackle, halfWidth = halfWidth
                });
            }
            if (!string.IsNullOrEmpty(layer.splitSound))
                FireworkPlanner.Sound(plan, layer.splitSound, plan.warp.RealAt(time), spec.distanceMeters,
                    origin.x / halfWidth, -8, 1);
        }

        void AddBatch(StarInstance[] stars, float trail, int sparks)
        {
            plan.batches.Add(new StarBatch
            {
                stars = stars,
                trailSegments = trail > 0 ? Math.Clamp((int)Ceiling(trail * 20), 6, 64) : 0,
                sparks = (int)Round(sparks * density)
            });
        }
    }
}
