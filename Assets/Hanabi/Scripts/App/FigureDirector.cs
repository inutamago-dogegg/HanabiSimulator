using Hanabi.Core;
using Hanabi.Rendering;
using UnityEngine;

namespace Hanabi.App
{
    public sealed class FigureDirector
    {
        public void Pose(FrameState frame, ShotPlan plan, float elapsed)
        {
            float t = (float)(frame.worldTime % 120900);
            float rest = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Abs(t % 31 - 23) - 1.5f));
            float fan = Mathf.Sin(t * (2 * Mathf.PI / 2.6f)) * 13 * rest;
            float tilt = Mathf.Max(0, 1 - Mathf.Abs(t % 300 - 124) / 1.4f);
            var gaze = new Float2(.22f * tilt, .12f);
            if (plan != null)
            {
                // Sample the trajectory a quarter second behind the visible comet.
                float age = plan.warp.PictureAt(Mathf.Max(0, elapsed - .25f));
                var target = plan.center;
                foreach (var batch in plan.batches)
                {
                    if (!batch.isLaunch)
                        continue;
                    foreach (var star in batch.stars)
                    {
                        if (age >= star.birth && age < star.birth + star.life)
                        {
                            target = star.PositionAt(age - star.birth);
                            break;
                        }
                    }
                    break;
                }
                float follow = Mathf.SmoothStep(0, 1, elapsed * 3) *
                    Mathf.Clamp01((plan.endTime - elapsed) / .8f);
                gaze.x = Mathf.Lerp(gaze.x, Mathf.Clamp(target.x / 55, -1, 1), follow);
                gaze.y = Mathf.Lerp(gaze.y, Mathf.Clamp01((target.y - 17) / 62), follow);
                foreach (var cue in plan.stage)
                {
                    float phase = elapsed - cue.time - .25f;
                    float blend = Mathf.SmoothStep(0, 1, phase * 4) * Mathf.Clamp01((cue.duration - phase) * 3);
                    if (cue.kind == StageKind.Gaze)
                    {
                        gaze.x = Mathf.Lerp(gaze.x, cue.value, blend);
                        gaze.y = Mathf.Lerp(gaze.y, cue.value < 0 ? .05f : .48f, blend);
                    }
                    if (cue.kind == StageKind.Fan)
                    {
                        gaze.y = Mathf.Lerp(gaze.y, 0, blend);
                        gaze.x = Mathf.Lerp(gaze.x, -.5f, blend);
                        fan += 35 * blend * Mathf.Sin(phase * 26);
                    }
                }
                if (plan.specId == "mada")
                    gaze.y *= 1 - Mathf.SmoothStep(0, 1, age - plan.burstTime);
            }
            float attention = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.59f, .7f, frame.hush));
            frame.lean = attention;
            fan = Mathf.Lerp(fan, -52, attention);
            gaze.y = Mathf.Lerp(gaze.y, 1, attention);
            frame.gaze = gaze;
            frame.fanDegrees = fan;
        }
    }

    public sealed class AfterglowState
    {
        double floatingSince = double.NegativeInfinity;
        float origin, direction;
        readonly System.Collections.Generic.List<Float2> stars = new(5);

        public void Complete(ShotPlan plan, double world)
        {
            foreach (var cue in plan.stage)
            {
                if (cue.kind == StageKind.Duck)
                {
                    origin = cue.position.x;
                    direction = cue.value < 0 ? -1 : 1;
                    floatingSince = world - cue.time;
                }
                if (cue.kind == StageKind.LostStar)
                {
                    foreach (var batch in plan.batches)
                    foreach (var star in batch.stars)
                    {
                        if (star.motion != Hanabi.Core.Motion.LostStar)
                            continue;
                        if (stars.Count == 5)
                            stars.RemoveAt(0);
                        stars.Add(star.target);
                        return;
                    }
                }
            }
        }

        public void Apply(FrameState frame, float halfWidth)
        {
            frame.keptStars.Clear();
            frame.keptStars.AddRange(stars);
            frame.duckX = float.NaN;
            double age = frame.worldTime - floatingSince;
            if (age < 0 || age >= 720)
                return;
            float x = Mathf.Lerp(origin, direction * (halfWidth + 4), (float)age / 720);
            if (Mathf.Abs(x) > halfWidth + 2)
                floatingSince = double.NegativeInfinity;
            else
                frame.duckX = x;
        }
    }

    // Shared by the running show and the edit-mode contact sheet.
    public sealed class NightStage
    {
        readonly FigureDirector figure;
        readonly AfterglowState afterglow;
        readonly FrameState frame = new();
        double worldOffset;
        readonly int seed;
        double quietSince, busySince;
        bool wasBusy;
        double released = double.PositiveInfinity;
        float peakHush;

        // Smoke outlives its firework, so the next one can light it.
        readonly System.Collections.Generic.List<(ShotPlan plan, double launch, float until)> drifting = new();
        public FrameState Frame => frame;

        public NightStage(FigureDirector figure, AfterglowState afterglow, LaunchOptions options = null)
        {
            seed = options?.Seed ?? 0;
            this.figure = figure;
            this.afterglow = afterglow;
        }

        public void Finish(ShotPlan plan, double launch)
        {
            wasBusy = false;
            quietSince = launch + plan.endTime;
            Release(quietSince);
            afterglow.Complete(plan, launch + worldOffset);
            float until = 0;
            foreach (var puff in plan.smoke)
                until = Mathf.Max(until, puff.time + puff.life);
            if (!plan.stage.Exists(cue => cue.kind == StageKind.WaterOnly))
                drifting.Add((plan, launch + worldOffset, until));
            worldOffset += plan.warp.PictureAt(plan.endTime) - plan.endTime;
        }

        void Release(double night)
        {
            if (peakHush > 0 && double.IsPositiveInfinity(released))
                released = night;
        }

        void Waiting(double night, ShotPlan plan, float elapsed, float hush, float aspect)
        {
            // Keep a detail already underway, but suppress a blocked start for its entire lifetime.
            bool busy = plan != null || hush > 0;
            if (busy && !wasBusy)
                busySince = plan == null ? night : night - elapsed;
            if (!busy && wasBusy)
                quietSince = night;
            wasBusy = busy;
            var detail = NightEvent.At(seed, frame.worldTime);
            double start = detail.start - worldOffset;
            frame.nightEvent = start < quietSince || (busy && start >= busySince)
                ? default : detail;
            frame.stageShotCount = frame.shots.Count;

            // An overlapping omen can only hold the lights still out at that instant.
            // 0.70 at 7s, 0.30 at 20s. Each light crosses its own threshold once.
            float recovery = Mathf.Clamp01((float)((released + 20 - night) / 13));
            float remaining = Mathf.Min(peakHush, .3f + .4f * recovery);
            frame.lampHush = Mathf.Max(frame.hush, remaining);
            if (frame.hush > 0)
            {
                peakHush = frame.lampHush;
                released = double.PositiveInfinity;
            }

            Fireflies(aspect);
        }

        void Fireflies(float aspect)
        {
            // One insect per horizontal cell. The shader reads just the local cell.
            float t = (float)(frame.worldTime % 120900);
            for (int i = 0; i < frame.fireflies.Length; i++)
            {
                float phase = i * 7.13f + (seed & 255);
                float x = ((i + .5f) / frame.fireflies.Length - .5f) * 100 * aspect;
                x += Mathf.Min(2.4f, 3 * aspect) * Mathf.Sin(.48f * t + phase);
                float y = 19 + 3 * Mathf.Sin(phase * 2) + 1.5f * Mathf.Sin(.64f * t + phase);
                float rank = (i * 5 % 8) / 7f;
                float pulse = .5f + .5f * Mathf.Sin(t * (2 * Mathf.PI / (2 + 2 * rank)) + phase);
                float off = .30f + .16f * rank;
                float fade = Mathf.InverseLerp(off, off + (frame.reduceFlashing ? .052f : .023f), frame.lampHush);
                float glow = Mathf.Lerp(frame.reduceFlashing ? .24f : .05f, 1, pulse * pulse) * (1 - fade * fade * (3 - 2 * fade));
                frame.fireflies[i] = new Vector4(x, y, glow, 0);
            }
        }

        public AmbienceSample Sample(double night, ShotPlan plan, float elapsed, float hush,
            float hang, PlayerSettings settings, float aspect)
        {
            if (frame.hasReplay)
                quietSince = night;
            frame.shots.Clear();
            frame.worldTime = night + worldOffset;
            if (plan == null && frame.hush > 0 && hush < .3f)
                Release(night);
            frame.hush = hush < .3f ? 0 : hush;
            frame.wind = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.70f, .81f, hush));
            frame.zoom = 1;
            frame.shake = default;
            frame.dawn = frame.kaleidoscope = frame.kaleidoscopeAngle = 0;
            frame.reduceFlashing = settings.reduceFlashing;
            float hold = 0, muffle = 0;
            bool freeze = false;
            if (plan != null)
            {
                float picture = plan.warp.PictureAt(elapsed);
                frame.worldTime += picture - elapsed;
                var warp = plan.warp;
                freeze = warp.effect == ShowEffect.Freeze && elapsed >= warp.start && elapsed < warp.start + warp.duration;
                float since = elapsed - plan.burstTime;
                if (hang > 0 && since < 0)
                    hold = Mathf.Clamp01((since + hang) / Mathf.Min(.15f, hang));
                if (plan.specId == "kurage")
                    muffle = Mathf.Clamp01(Mathf.Min(since * 3, plan.endTime - elapsed));
                bool water = false;
                foreach (var cue in plan.stage)
                {
                    float age = elapsed - cue.time;
                    if (age < 0 || cue.duration <= 0)
                        continue;
                    float progress = Mathf.Clamp01(age / cue.duration);
                    if (cue.kind == StageKind.Zoom)
                    {
                        frame.zoom += cue.value * Mathf.SmoothStep(0, 1, progress) *
                            (1 - Mathf.SmoothStep(0, 1, since / .7f));
                    }
                    if (age > cue.duration)
                        continue;
                    switch (cue.kind)
                    {
                        case StageKind.WaterOnly:
                            water = true;
                            break;
                        case StageKind.Shake when settings.shake && !settings.reduceFlashing:
                            float amount = cue.value * Mathf.Pow(Mathf.Clamp01(1 - age / .5f), 2);
                            frame.shake = new Float2(Mathf.Cos(95 * age), Mathf.Sin(76 * age)) * amount;
                            break;
                        case StageKind.Dawn:
                            frame.dawn = Mathf.SmoothStep(0, 1, age * 2) * (1 - Mathf.SmoothStep(0, 1, progress));
                            break;
                        case StageKind.Kaleidoscope:
                            frame.kaleidoscope = Mathf.SmoothStep(0, 1, Mathf.Min(age, cue.duration - age));
                            frame.kaleidoscopeAngle = age * .24f;
                            break;
                    }
                }
                frame.shots.Add(new ActiveShot { plan = plan, pictureTime = picture, waterOnly = water });
            }
            for (int i = drifting.Count - 1; i >= 0; i--)
            {
                float age = (float)(frame.worldTime - drifting[i].launch);
                if (age >= drifting[i].until)
                    drifting.RemoveAt(i);
                else
                    frame.shots.Add(new ActiveShot { plan = drifting[i].plan, pictureTime = age });
            }
            Waiting(night, plan, elapsed, hush, aspect);
            afterglow.Apply(frame, 50 * aspect);
            figure.Pose(frame, plan, elapsed);
            return new AmbienceSample(hold, freeze, muffle);
        }
    }

    public readonly struct AmbienceSample
    {
        public readonly float hold, muffle;
        public readonly bool freeze;

        public AmbienceSample(float hold, bool freeze, float muffle)
        {
            this.hold = hold;
            this.freeze = freeze;
            this.muffle = muffle;
        }
    }
}
