using System;
using System.Collections.Generic;
using System.Globalization;
using Hanabi.Core;
using UnityEngine;

namespace Hanabi.App
{
    public sealed class NightClock
    {
        public double Seconds { get; private set; }
        public float Speed { get; set; }
        double previous;

        public NightClock(LaunchOptions options)
        {
            Speed = options.Speed;
            previous = Time.realtimeSinceStartupAsDouble;
        }

        public void Advance(double limit = double.PositiveInfinity)
        {
            double real = Time.realtimeSinceStartupAsDouble;
            double delta = Math.Clamp(real - previous, 0, .1) * Speed;
            Seconds = Math.Max(Seconds, Math.Min(limit, Seconds + delta));
            previous = real;
        }

        public void SkipTo(double time) => Seconds = Math.Max(time, Seconds);
    }

    public sealed class LaunchOptions
    {
        public readonly int Seed;
        public readonly float Speed;
        public readonly string Only, CaptureFolder;
        public readonly bool Slice, Meter;
        public readonly List<double> Captures = new();
        public readonly double Quit = double.PositiveInfinity;

        public LaunchOptions(DirectorConfig config, string[] args)
        {
            string Value(string key, int offset = 1)
            {
                int i = Array.IndexOf(args, "-hanabi" + key);
                return i >= 0 && i + offset < args.Length ? args[i + offset] : null;
            }

            Meter = Array.IndexOf(args, "-hanabiMeter") >= 0;
            Slice = Value("Script") == "slice";
            Seed = Slice ? 314159 : int.TryParse(Value("Seed"), out int seed) ? seed :
                config.seed != 0 ? config.seed : Environment.TickCount;
            Speed = Mathf.Clamp(Number(Value("Speed"), 1), .01f, 64);
            Only = Value("Only");
            CaptureFolder = Value("Capture");
            if (CaptureFolder != null)
            {
                foreach (var part in (Value("Capture", 2) ?? "").Split(','))
                {
                    float time = Number(part, -1);
                    if (time >= 0)
                        Captures.Add(time);
                }
                Captures.Sort();
            }
            Quit = Number(Value("Quit"), float.PositiveInfinity);
        }

        float Number(string value, float fallback) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && float.IsFinite(parsed) && parsed >= 0 ? parsed : fallback;
    }

    public sealed class ScriptedShow
    {
        readonly List<FireworkSpec> catalog;
        readonly LaunchOptions options;
        readonly ShowDirector director;
        readonly Beat[] slice;
        int index;

        public ScriptedShow(List<FireworkSpec> catalog, LaunchOptions options, ShowDirector director)
        {
            this.catalog = catalog;
            this.options = options;
            this.director = director;
            if (options.Only != null && Find(options.Only) == null)
                System.Diagnostics.Trace.TraceWarning($"Unknown -hanabiOnly id: {options.Only}");
            if (!options.Slice)
            {
                slice = Array.Empty<Beat>();
                return;
            }
            slice = new[]
            {
                Select("ponkashi", 16), Select("kiku", 34), new Beat
                {
                    kind = BeatKind.Feint, wait = 32, omenSeconds = 10, omen = .9f
                },
                Select("hanbun", 15), Select("yonshaku", 14, 3.6f, 14), Select("senko", 40)
            };
        }

        public FireworkSpec Find(string id)
        {
            foreach (var item in catalog)
                if (item.id == id)
                    return item;
            return null;
        }

        public Beat Select(string id, float wait, float hang = 0, float omenSeconds = 0)
        {
            var spec = Find(id) ?? throw new ArgumentException($"Unknown firework: {id}");
            return new Beat
            {
                kind = BeatKind.Firework, id = spec.id, cls = spec.cls, wait = wait,
                hang = hang, omenSeconds = omenSeconds, omen = omenSeconds > 0 ? 1 : 0
            };
        }

        public Beat Next()
        {
            if (options.Slice)
                return index < slice.Length ? slice[index++] : new Beat { kind = BeatKind.Feint, wait = float.MaxValue };
            if (options.Only != null && Find(options.Only) != null)
                return Select(options.Only, 2);
            return director.Next();
        }
    }
}
