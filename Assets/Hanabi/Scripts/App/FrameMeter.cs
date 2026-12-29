using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;

namespace Hanabi.App
{
    /// <summary>With -hanabiMeter, writes frame times to the log every five seconds of the night.</summary>
    public sealed class FrameMeter : IStartable, ITickable, IDisposable
    {
        readonly bool active;
        readonly NightClock clock;
        readonly List<float> total = new(4096), gpu = new(4096);
        readonly FrameTiming[] timing = new FrameTiming[1];
        double next = 5;
        int vSync = -1;

        public FrameMeter(LaunchOptions options, NightClock clock)
        {
            active = options.Meter;
            this.clock = clock;
        }

        public void Start()
        {
            if (!active)
                return;
            vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
        }

        // The editor keeps quality settings after Play Mode, so put the old value back.
        public void Dispose()
        {
            if (vSync >= 0)
                QualitySettings.vSyncCount = vSync;
        }

        public void Tick()
        {
            if (!active)
                return;
            FrameTimingManager.CaptureFrameTimings();
            total.Add(Time.unscaledDeltaTime * 1000);
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
                gpu.Add((float)timing[0].gpuFrameTime);
            if (clock.Seconds < next)
                return;
            Debug.Log(FormattableString.Invariant(
                $"[Hanabi] meter t={next:0} {Screen.width}x{Screen.height} frame {Report(total)} gpu {Report(gpu)}"));
            next += 5;
        }

        static string Report(List<float> values)
        {
            if (values.Count == 0)
                return "-";
            values.Sort();
            string text = FormattableString.Invariant(
                $"median={values[values.Count / 2]:0.0} p95={values[values.Count * 95 / 100]:0.0} max={values[^1]:0.0}");
            values.Clear();
            return text;
        }
    }
}
