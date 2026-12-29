using System;
using System.Linq;
using static System.MathF;

namespace Hanabi.Core
{
    public static class FireworkPlanner
    {
        public static ShotPlan Plan(FireworkSpec spec, PlanRequest request)
        {
            if (request.aspect <= 0)
                request.aspect = 16f / 9;
            if (request.density <= 0)
                request.density = 1;
            request.density = Math.Clamp(request.density, .01f, 4);
            var random = new Random(request.seed);
            float rise = spec.RiseSeconds;
            float burst = spec.BurstTime(request.hangSeconds);
            var plan = new ShotPlan
            {
                specId = spec.id, burstTime = burst, endTime = burst,
                warp = new TimeWarp(request.isDud ? ShowEffect.None : spec.effect, burst, spec.effectTiming)
            };
            float halfWidth = request.aspect * 50;
            float scale = 1;
            float limit = halfWidth * .44f;
            if (spec.shellSize < 2 && spec.layers.Count > 0 && spec.effect != ShowEffect.EdgeBounce)
            {
                float extent = spec.layers.Max(layer => Abs(layer.offset.x) +
                    layer.radius * (1 + layer.radiusJitter) + (layer.split > 0 ? layer.splitRadius : 0));
                float available = halfWidth - 1 - Abs(request.wind) * spec.layers.Max(layer => layer.life);
                float extraTravel = spec.layers.Max(layer => layer.motion switch
                {
                    Motion.Bee => Abs(layer.motionArgs.x) * 1.43f,
                    Motion.Pupil => Abs(layer.motionArgs.x),
                    Motion.Flutter => Abs(layer.motionArgs.x),
                    _ => 0
                });
                available -= extraTravel;
                scale = Math.Clamp(available / Max(1, extent), .72f, 1);
                limit = Math.Clamp(available - extent * scale, 0, limit);
            }
            float horizontal = ((float)random.NextDouble() * 2 - 1) * limit;
            if (spec.effect == ShowEffect.FloatOnWater || spec.effect == ShowEffect.LostStar ||
                spec.layers.Any(layer => layer.motion == Motion.WaterRunner))
                horizontal = 0;
            if (spec.effect == ShowEffect.OffScreen && !request.isDud)
                horizontal = halfWidth + 12;
            if (spec.launch.fixedPlace)
                horizontal = spec.launch.x;
            if (spec.effect == ShowEffect.WaterOnly)
            {
                horizontal = Min(halfWidth < 50 ? 8 : 20, halfWidth * .4f);
                // Leave the same wind allowance as the ordinary portrait framing.
                float room = halfWidth - horizontal - 1 - Abs(request.wind) * spec.layers.Max(layer => layer.life);
                float radius = spec.layers.Max(layer => layer.radius * (1 + layer.radiusJitter));
                scale = Math.Clamp(room / Max(1, radius), .1f, scale);
            }
            plan.center = new Float2(horizontal, spec.launch.height);
            var builder = new BurstBuilder(spec, request, plan, random);
            int shots = request.isDud ? 1 : spec.shots;
            for (int index = 0; index < shots; index++)
            {
                float start = spec.ShotStart(index, shots, out bool finale);
                var center = plan.center;
                if (shots > 1 && !finale)
                    center.x = Math.Clamp(center.x + spec.shotSpread * ((float)random.NextDouble() * 2 - 1), -limit, limit);

                // All comets in a volley must be dark before the shared pause.
                float launchAt = spec.LaunchAt(index, shots, start);
                if (rise > 0)
                    Launch(plan, spec, launchAt, center, halfWidth, request, finale || shots == 1);
                if (request.isDud)
                {
                    Dud(plan, spec, halfWidth);
                    break;
                }

                // Vary the opening alone; the common lift apex and pause stay synchronized.
                if (shots > 1 && !finale)
                    center.y += 7 * ((float)random.NextDouble() * 2 - 1);
                float picture = burst + start;
                Palette? palette = spec.palettes.Count > 0 ? spec.palettes[random.Next(spec.palettes.Count)] : null;
                foreach (var layer in spec.layers)
                {
                    if (layer.finaleOnly && !finale || layer.volleyOnly && finale)
                        continue;
                    float opening = layer.secondAct ? plan.warp.destination : picture;
                    builder.Build(layer, center, opening + layer.delay, scale, palette);
                }
                foreach (var sound in spec.sounds)
                {
                    float source = sound.atBurst ? plan.warp.RealAt(picture + sound.time) : launchAt + sound.time;
                    if (sound.finaleOnly && !finale || sound.volleyOnly && finale)
                        continue;
                    Sound(plan, sound.cue, source, spec.distanceMeters, center.x / halfWidth + sound.pan,
                        sound.volumeDb + (float)random.NextDouble() * 3 - 1.5f,
                        sound.pitch * (.96f + .08f * (float)random.NextDouble()));
                }
            }

            if (!request.isDud)
                Effects(plan, spec, request, halfWidth);

            foreach (var batch in plan.batches)
            {
                foreach (var star in batch.stars)
                {
                    float end = plan.warp.RealAt(star.birth + star.life);
                    plan.endTime = Max(plan.endTime, end);
                }
            }
            foreach (var sound in plan.sounds)
                plan.endTime = Max(plan.endTime, sound.arrivalTime);
            foreach (var cue in plan.stage)
                plan.endTime = Max(plan.endTime, cue.time + cue.duration);
            foreach (var light in plan.lights)
                plan.endTime = Max(plan.endTime, plan.warp.RealAt(light.time + light.duration));

            // NightStage keeps drifting smoke alive across shots. SmokeRing ends in Effects.
            plan.sounds.Sort((left, right) => left.arrivalTime.CompareTo(right.arrivalTime));
            plan.stage.Sort((left, right) => left.time.CompareTo(right.time));
            return plan;
        }

        static void Launch(ShotPlan plan, FireworkSpec spec, float start, Float2 center,
            float halfWidth, PlanRequest request, bool main)
        {
            var launch = spec.launch;
            float seconds = Max(.1f, launch.riseSeconds - start);
            float horizontal = center.x * .35f;
            if (launch.style == LaunchStyle.Wobble)
                horizontal = 0;
            var origin = new Float2(horizontal, Scene.WaterLine);
            // Solve p(T) = apex and v(T) = 0 on both axes, with a horizontal drift term.
            const float drag = .32f;
            float exponential = Exp(drag * seconds);
            float denominator = (exponential - 1) / drag - seconds;
            float terminalSpeed = (center.y - origin.y) / denominator;
            float terminalWind = (origin.x - center.x) / denominator;
            float velocityX = terminalWind * (1 - exponential);
            var color = new Rgb(1, .55f, .2f);
            var star = new StarInstance
            {
                origin = origin, center = origin, birth = start, life = seconds, halfWidth = halfWidth,
                velocity = new Float2(velocityX, terminalSpeed * (exponential - 1)),
                drag = drag, gravity = terminalSpeed * drag, wind = terminalWind, size = launch.thickness,
                color0 = color, color1 = color, color2 = color, change0 = 2, change1 = 2,
                brightness = launch.style == LaunchStyle.Bare ? .4f : 2.6f,
                trail = launch.style == LaunchStyle.Tiger ? 2.6f : .95f,
                trailBright = .5f, flicker = .35f, sparkLife = .9f, sparkSpread = .65f,
                sparkFall = 4, ember = color, seed = .37f
            };
            if (launch.style == LaunchStyle.Whistle || launch.style == LaunchStyle.Wobble)
            {
                star.motion = Motion.Helix;
                star.args = launch.style == LaunchStyle.Wobble ? new Float2(5, 5.5f) : new Float2(.7f, 17);
            }
            plan.batches.Add(new StarBatch
            {
                isLaunch = true, stars = new[] { star }, trailSegments = launch.style == LaunchStyle.Tiger ? 48 : 28,
                sparks = launch.style == LaunchStyle.Bare ? 0 : (int)((launch.style == LaunchStyle.Tiger ? 150 : 34) * request.density)
            });
            plan.lights.Add(new LightEvent
            {
                time = start, position = origin, color = color, peak = 1 + spec.shellSize * .45f,
                decay = .2f, glow = .45f, duration = seconds
            });
            plan.smoke.Add(new SmokePuff
            {
                time = start, position = origin, velocity = new Float2(request.wind, .45f),
                startRadius = .8f, endRadius = 5 + spec.shellSize, life = 16, density = .13f
            });
            int size = main ? spec.shellSize : 1;
            string lift = size switch { 0 => "lift_small", 1 => "lift_mid", 2 => "lift_big", _ => "lift_giant" };
            float distance = spec.distanceMeters * .5f;
            Sound(plan, lift, start, distance, horizontal / halfWidth, 0, 1);
            if (spec.Whistles)
                Sound(plan, launch.style == LaunchStyle.Wobble ? "whistle_bad" : "whistle",
                    start + .1f, distance, horizontal / halfWidth, 0, 1);
            if (size >= 2)
                Sound(plan, "rise_big", start + spec.LiftSoundOffset(main), distance, horizontal / halfWidth, 0, 1);
        }

        static void Dud(ShotPlan plan, FireworkSpec spec, float halfWidth)
        {
            var falling = FallingStar(plan.center, plan.burstTime, halfWidth);
            plan.batches.Add(new StarBatch { stars = new[] { falling }, trailSegments = 14, sparks = 6 });
            Sound(plan, "fizz", plan.burstTime, spec.distanceMeters, plan.center.x / halfWidth, 0, 1);
            Sound(plan, "plop", plan.burstTime + falling.life, spec.distanceMeters,
                falling.PositionAt(falling.life).x / halfWidth, 0, 1);
        }

        internal static StarInstance FallingStar(Float2 center, float burst, float halfWidth)
        {
            var ember = new Rgb(1, .2f, .03f);
            var falling = new StarInstance
            {
                birth = burst, origin = center, center = center,
                velocity = new Float2(1, 0), drag = .18f, gravity = 9, brightness = .8f,
                size = .35f, color0 = ember, color1 = ember, color2 = ember, ember = ember,
                trail = .5f, trailBright = .4f, flicker = .8f, halfWidth = halfWidth
            };
            float low = 0;
            float high = 8;
            for (int index = 0; index < 20; index++)
            {
                float middle = (low + high) * .5f;
                if (falling.PositionAt(middle).y > Scene.WaterLine)
                    low = middle;
                else
                    high = middle;
            }
            falling.life = high;
            return falling;
        }

        internal static void Sound(ShotPlan plan, string cue, float time, float distance,
            float pan, float volumeDb, float pitch)
        {
            plan.sounds.Add(new PlannedSound
            {
                cue = cue, sourceTime = time, arrivalTime = time + distance / AirSound.Speed,
                distanceMeters = distance, pan = Math.Clamp(pan, -1, 1), volumeDb = volumeDb, pitch = pitch
            });
        }

        static void Effects(ShotPlan plan, FireworkSpec spec, PlanRequest request, float halfWidth)
        {
            float burst = plan.burstTime;
            float start = burst + spec.effectTiming.x;
            float duration = spec.effectTiming.y;
            void Stage(StageKind kind, float time, float length, float value)
            {
                plan.stage.Add(new StageCue
                {
                    time = time, kind = kind, duration = length, value = value, position = plan.center
                });
            }

            if (spec.shellSize >= 2)
            {
                Stage(StageKind.Zoom, spec.launch.riseSeconds, request.hangSeconds, .03f);
                float shakeAt = burst + spec.distanceMeters / AirSound.Speed;
                if (spec.finaleDelay > 0)
                    shakeAt += (spec.shots - 1) * spec.shotInterval + spec.finaleDelay;
                Stage(StageKind.Shake, shakeAt, FireworkSpec.ShakeSeconds, spec.shellSize == 3 ? .012f : .004f);
            }

            switch (spec.effect)
            {
                case ShowEffect.SmokeRing:
                    for (int index = 0; index < 64; index++)
                    {
                        float angle = 2 * PI * index / 64;
                        var ring = new Float2(Cos(angle), Sin(angle));
                        plan.smoke.Add(new SmokePuff
                        {
                            time = start, position = plan.center + ring * .5f,
                            velocity = new Float2(request.wind + 2 * halfWidth / duration, -.3f) + ring * .4f,
                            life = duration, startRadius = .35f, endRadius = 2, density = .32f
                        });
                    }
                    plan.endTime = start + duration;
                    break;
                case ShowEffect.OffScreen:
                    Stage(StageKind.Gaze, 0, start + duration, 1);
                    break;
                case ShowEffect.NameLaunch:
                    Stage(StageKind.Name, 0, burst, 1);
                    break;
                case ShowEffect.WaterOnly:
                    Stage(StageKind.WaterOnly, start, duration, 1);
                    break;
                case ShowEffect.Dawn:
                    Stage(StageKind.Dawn, start, duration, 1);
                    break;
                case ShowEffect.Kaleidoscope:
                    Stage(StageKind.Kaleidoscope, start, duration, spec.effectValue);
                    break;
                case ShowEffect.PerchOnFan:
                    Stage(StageKind.Fan, start, duration, 1);
                    break;
                case ShowEffect.Eye:
                    Stage(StageKind.Gaze, start, duration, -1);
                    break;
                case ShowEffect.FloatOnWater:
                    Stage(StageKind.Duck, start, duration, request.wind);
                    break;
                case ShowEffect.LostStar:
                    Stage(StageKind.LostStar, start, duration, 1);
                    break;
                case ShowEffect.EdgeBounce:
                    Bounces(plan, spec, halfWidth);
                    break;
            }
        }

        static void Bounces(ShotPlan plan, FireworkSpec spec, float halfWidth)
        {
            var sparks = new System.Collections.Generic.List<StarInstance>();
            foreach (var batch in plan.batches)
            foreach (var star in batch.stars)
            {
                if (star.motion != Motion.EdgeBounce)
                    continue;
                var previous = star.origin;
                for (int step = 1; step <= 60 * star.life; step++)
                {
                    float age = step / 60f;
                    var position = star.PositionAt(age);
                    var next = star.PositionAt(age + 1 / 60f);
                    if ((position.x - previous.x) * (next.x - position.x) < 0 ||
                        (position.y - previous.y) * (next.y - position.y) < 0)
                    {
                        float hit = star.birth + age;
                        Sound(plan, "knock", hit, spec.distanceMeters, position.x / halfWidth, 0, 1);
                        // Only a wall impact throws sparks. A vertical apex can also reverse velocity.
                        bool side = halfWidth - Abs(position.x) < 1.3f;
                        if (side || Min(position.y, 100 - position.y) < 1.3f)
                        {
                            var normal = side ? new Float2(-Sign(position.x), 0) : new Float2(0, position.y < 50 ? 1 : -1);
                            for (int k = -2; k <= 2; k++)
                            {
                                var spark = star;
                                spark.birth = hit;
                                spark.origin = position;
                                spark.velocity = normal * (16 - 3 * Abs(k)) + new Float2(-normal.y, normal.x) * (8 * k);
                                spark.life = .24f;
                                spark.drag = 4;
                                spark.gravity = 12;
                                spark.size = .24f;
                                spark.color0 = new Rgb(1, .93f, .56f);
                                spark.trail = .1f;
                                sparks.Add(spark);
                            }
                        }
                    }
                    previous = position;
                }
            }
            if (sparks.Count > 0)
                plan.batches.Add(new StarBatch { stars = sparks.ToArray(), trailSegments = 6 });
        }
    }
}
