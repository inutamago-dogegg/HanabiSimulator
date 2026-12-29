using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hanabi.Audio;
using Hanabi.Core;
using Hanabi.Rendering;
using Hanabi.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace Hanabi.App
{
    public sealed class ShowDriver : IStartable, ITickable, IDisposable
    {
        readonly NightClock clock;
        readonly LaunchOptions options;
        readonly ScriptedShow show;
        readonly NightStage stage;
        readonly IShowRenderer renderer;
        readonly ShowAudio audio;
        readonly INightUi ui;
        readonly ShowSettingsService settings;
        readonly PhotoService photos;
        readonly List<FireworkSpec> catalog;
        readonly CancellationTokenSource lifetime = new();
        readonly System.Random random;
        readonly Queue<(double scheduled, double actual)> history = new(65);
        public IReadOnlyCollection<(double scheduled, double actual)> History => history;

        Beat beat;
        ShotPlan plan, replay;
        FireworkSpec spec;
        double launch, replayStart, debugAt;
        bool prepared, launched, debug, fast;
        int captureIndex, selected;
        float lastSpeed;
        double Now => clock.Seconds;
        float Aspect => Screen.width / (float)Mathf.Max(1, Screen.height);

        public ShowDriver(NightClock clock, LaunchOptions options, ScriptedShow show, NightStage stage,
            IShowRenderer renderer, ShowAudio audio, INightUi ui, ShowSettingsService settings,
            PhotoService photos, List<FireworkSpec> catalog)
        {
            this.clock = clock;
            this.options = options;
            this.show = show;
            this.stage = stage;
            this.renderer = renderer;
            this.audio = audio;
            this.ui = ui;
            this.settings = settings;
            this.photos = photos;
            this.catalog = catalog;
            random = new System.Random(options.Seed);
        }

        public void Start()
        {
            var data = settings.Data;
            audio.ApplySettings(data.settings);
            settings.Changed += audio.ApplySettings;
            ui.Initialize(data.settings, data.introduced ? data.fullscreen : Screen.fullScreen, data.log, catalog, !data.introduced);
            if (!data.introduced)
            {
                data.fullscreen = Screen.fullScreen;
                data.introduced = true;
                settings.Dirty();
            }
            else if (Screen.fullScreen != data.fullscreen)
                Screen.fullScreen = data.fullscreen;
            ui.SettingsChanged += settings.Update;
            ui.ClearRequested += Clear;
            ui.PhotoRequested += Photo;
            ui.ReplayRequested += Replay;
            ui.BookClosed += StopReplay;
            Queue(show.Next(), 0);
        }

        void Clear()
        {
            settings.Data.log.entries.Clear();
            settings.Save();
        }

        void Queue(Beat next, double from)
        {
            beat = next;
            launch = from + beat.wait;
            beat.at = launch;

            spec = beat.kind == BeatKind.Feint ? null : show.Find(beat.id);
            prepared = launched = false;
            plan = null;
        }

        ShotPlan Plan(FireworkSpec item, float hang, bool dud, int seed)
        {
            return FireworkPlanner.Plan(item, new PlanRequest
            {
                aspect = Aspect, seed = seed, hangSeconds = hang, isDud = dud, density = 1, wind = .38f
            });
        }

        void Replay(string id)
        {
            if (prepared || launched || Now >= launch - beat.omenSeconds)
                return;
            var item = show.Find(id);
            if (item == null || !settings.Data.log.entries.Exists(entry => entry.id == id))
                return;
            StopReplay();
            var miniature = JsonUtility.FromJson<FireworkSpec>(JsonUtility.ToJson(item));
            miniature.launch.height = 55;
            foreach (var layer in miniature.layers)
            {
                layer.radius *= .26f;
                layer.offset *= .26f;
                layer.size *= .65f;
                layer.flash *= .1f;
            }
            replay = Plan(miniature, 0, false, options.Seed);
            replayStart = Now;
            audio.Schedule(replay, audio.DspNow, -16);
        }

        void StopReplay()
        {
            if (replay == null)
                return;
            replay = null;
            audio.CancelAll();
        }

        void Prepare()
        {
            StopReplay();
            if (spec != null)
            {
                plan = Plan(spec, beat.hang, beat.kind == BeatKind.Dud, random.Next());
                Schedule();
            }
            prepared = true;
        }

        void Schedule()
        {
            double start = audio.DspNow + (launch - Now) / clock.Speed;
            audio.Schedule(plan, start, 0);
        }

        void Finish()
        {
            if (plan != null)
            {
                stage.Finish(plan, launch);
                if (beat.kind == BeatKind.Firework)
                {
                    settings.Data.log.Record(spec.id, DateTime.UtcNow);
                    if (settings.Data.settings.showNames)
                        ui.Announce(spec.displayName);
                }
                settings.Save();
            }
            Queue(show.Next(), launch + (plan?.endTime ?? 5));
        }

        public void Tick()
        {
            Input();
            // A capture must see its requested frame, even when fast-forwarding or writing another PNG.
            double limit = captureIndex < options.Captures.Count ? options.Captures[captureIndex] : options.Quit;
            clock.Advance(Math.Min(limit, options.Quit));
            settings.Tick();
            audio.Speed = clock.Speed;
            audio.UpdateClock();
            if (lastSpeed != clock.Speed && plan != null)
            {
                audio.CancelAll();
                Schedule();
            }
            lastSpeed = clock.Speed;
            double left = launch - Now;
            if (!prepared && left <= .25 * clock.Speed)
                Prepare();
            if (!launched && left <= 0)
            {
                launched = true;
                if (history.Count == 64)
                    history.Dequeue();
                history.Enqueue((beat.at, Now));

            }
            if (launched && -left >= (plan?.endTime ?? 5))
            {
                Finish();
                left = launch - Now;
            }

            float elapsed = (float)-left;
            float omen = beat.omenSeconds <= 0 ? 0 : beat.omen *
                Mathf.Clamp01((beat.omenSeconds + elapsed) / beat.omenSeconds);
            if (launched && plan != null && elapsed >= plan.burstTime)
            {
                float arrival = plan.burstTime + spec.distanceMeters / AirSound.Speed;
                if (beat.cls == FireworkClass.Big || beat.cls == FireworkClass.Ultra)
                    omen = Mathf.Max(omen, Mathf.Clamp01((elapsed - arrival) * 12));
                omen *= 1 - Mathf.Clamp01((elapsed - arrival) / 1.5f);
            }
            bool busy = launched || left <= beat.omenSeconds;
            if (beat.kind == BeatKind.Feint && launched)
                omen *= Mathf.Clamp01(5 - elapsed);
            if (busy)
                StopReplay();
            ui.UpdateNight(busy, launched && plan != null);

            var sample = stage.Sample(Now, launched ? plan : null, elapsed, omen, beat.hang,
                settings.Data.settings, Aspect);
            var frame = stage.Frame;
            if (replay != null)
            {
                float age = (float)(Now - replayStart);
                if (age >= replay.endTime)
                    StopReplay();
                else
                    frame.shots.Add(new ActiveShot { plan = replay, pictureTime = replay.warp.PictureAt(age) });
            }
            audio.SetAmbience(new AmbienceState(omen, sample.hold, sample.freeze, sample.muffle, frame.dawn));
            renderer.SetFrame(frame);
            Development(left);
            Capture();
        }

        void Photo() => photos.TakeAsync(lifetime.Token).Forget();

        void Capture()
        {
            if (photos.Busy)
                return;
            if (captureIndex < options.Captures.Count && Now >= options.Captures[captureIndex])
            {
                double time = options.Captures[captureIndex++];
                string name = FormattableString.Invariant($"night-{time:000000.000}.png");
                photos.TakeAsync(lifetime.Token, Path.Combine(options.CaptureFolder, name)).Forget();
                return;
            }
            if (Now >= options.Quit)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        void Input()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0)
                    ui.Wheel(Mathf.Sign(wheel) * .04f);
            }
            var keys = Keyboard.current;
            if (keys == null)
                return;
            if (keys.escapeKey.wasPressedThisFrame)
                ui.Toggle();
            if (keys.pKey.wasPressedThisFrame)
                ui.Take();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (keys.f1Key.wasPressedThisFrame)
            {
                debug = !debug;
                debugAt = 0;
                if (!debug)
                    ui.SetDebug(0, 0, null, 0);
            }
            if (keys.f2Key.wasPressedThisFrame)
            {
                fast = !fast;
                clock.Speed = fast ? 8 : options.Speed;
            }
            if (keys.f3Key.wasPressedThisFrame)
            {
                clock.SkipTo(launched ? launch + (plan?.endTime ?? 5) : launch);
                audio.CancelAll();
                if (prepared && !launched && plan != null)
                    Schedule();
            }

            for (int i = 0; i < 5; i++)
            {
                if (!keys[(Key)((int)Key.F5 + i)].wasPressedThisFrame)
                    continue;
                int start = selected;
                do
                {
                    selected = (selected + 1) % catalog.Count;
                    if ((int)catalog[selected].cls != i)
                        continue;
                    if (launched && plan != null)
                        stage.Finish(plan, launch);
                    audio.CancelAll();
                    Queue(show.Select(catalog[selected].id, .25f), Now);
                    break;
                } while (start != selected);
            }
#endif
        }

        void Development(double left)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!debug || Time.unscaledTimeAsDouble < debugAt)
                return;
            debugAt = Time.unscaledTimeAsDouble + .25;
            ui.SetDebug(options.Seed, Math.Max(0, left), beat.id ?? beat.kind.ToString(),
                1 / Mathf.Max(Time.smoothDeltaTime, .0001f));
#endif
        }

        public void Dispose()
        {
            lifetime.Cancel();
            lifetime.Dispose();
            settings.Changed -= audio.ApplySettings;
            ui.SettingsChanged -= settings.Update;
            ui.ClearRequested -= Clear;
            ui.PhotoRequested -= Photo;
            ui.ReplayRequested -= Replay;
            ui.BookClosed -= StopReplay;
        }
    }
}
