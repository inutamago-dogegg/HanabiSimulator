using System;
using System.Collections.Generic;
using System.Linq;

namespace Hanabi.Core
{
    public sealed class ShowDirector
    {
        readonly DirectorConfig config;
        readonly Random random;
        readonly List<FireworkSpec> catalog;
        readonly HashSet<string> known;
        readonly List<string> recent = new List<string>();
        readonly Queue<Beat> script = new Queue<Beat>();
        const float FeintSeconds = 5; // ShowDriver.Finish
        const float PreludeLead = 60;
        readonly float preludeRoom;
        double clock, lastUltra, preludeEnd;
        int letdowns, shortRun, ultraCount;
        int opening;
        bool previousLong, afterUltra, first = true;
        string lastId;

        public int Seed { get; }

        public ShowDirector(DirectorConfig config, IEnumerable<FireworkSpec> catalog,
            int seed, IEnumerable<string> knownIds = null)
        {
            this.config = config;
            this.catalog = catalog.Where(item => item.weight > 0).ToList();
            known = new HashSet<string>(knownIds ?? Array.Empty<string>());
            Seed = seed;
            random = new Random(seed);
            // The low is picked last so it can avoid repeating the previous id.
            float longestLow = this.catalog.Max(item => item.cls == FireworkClass.Shoboi
                ? item.EstimateDuration() : item.cls == FireworkClass.Classic ? item.EstimateDuration(2, true) : 0);
            preludeRoom = config.bands[0].seconds.x + longestLow;
            ScheduleUltra();
        }

        public ShowDirector(DirectorConfig config, IEnumerable<FireworkSpec> catalog)
            : this(config, catalog, config.seed) { }

        float Sample() => (float)random.NextDouble();
        float Range(Float2 limits) => limits.Lerp(Sample());

        public float Tension(float wait)
        {
            float fraction = Math.Clamp(wait / config.tensionFullAt, 0, 1);
            return fraction * fraction * (3 - 2 * fraction);
        }

        // Reserve the entire prelude before admitting any more ordinary beats.
        void ScheduleUltra()
        {
            if (!catalog.Any(item => item.cls == FireworkClass.Ultra))
            {
                preludeEnd = double.PositiveInfinity;
                return;
            }

            double earliest = lastUltra + config.ultraMinMinutes * 60;
            double latest = lastUltra + config.ultraGuaranteeMinutes * 60;
            if (ultraCount == 0)
            {
                earliest = config.firstUltraMinutes.x * 60;
                latest = config.firstUltraMinutes.y * 60;
            }
            // The first half-hour window needs two openings. Only the second draw is capped.
            if (ultraCount == 1 && earliest < 1800)
                latest = Math.Min(latest, 1800);

            float fraction = ultraCount == 0 ? Sample() : MathF.Pow(Sample(), 1 / config.ultraCurve);
            // A late bounce depends on the drawing seed. Keep the draw inside the opening window.
            double margin = Math.Min(1.5, (latest - earliest) * .5);
            double target = Math.Clamp(earliest + (latest - earliest) * fraction, earliest + margin, latest - margin);
            float silence = Range(config.ultraSilence);
            float falseStart = Sample() < config.ultraFalseStart ? 40 + 35 * Sample() : 0;
            float hang = Range(config.ultraHang);
            var giant = Choose(FireworkClass.Ultra);
            plannedUltra = Make(giant, silence, .9f + .1f * Sample(), hang);
            preludeEnd = target - plannedUltra.burstAt - silence;
            if (falseStart > 0)
                preludeEnd -= falseStart + FeintSeconds;
            plannedUltra.omenSeconds = config.omenSeconds.y + 4 * Sample();
            fakeWait = falseStart;
        }

        Beat plannedUltra;
        float fakeWait;

        public Beat Next()
        {
            Beat beat = script.Count > 0 ? script.Dequeue() : Compose();
            beat.at = clock + beat.wait;
            beat.burstAt += beat.at;
            clock = beat.at + beat.duration;
            first = false;
            letdowns = beat.IsLetdown ? letdowns + 1 : 0;
            if (beat.id != null)
            {
                lastId = beat.id;
                known.Add(beat.id);
                recent.Add(beat.id);
                if (recent.Count > config.recentMemory)
                    recent.RemoveAt(0);
            }

            afterUltra = beat.cls == FireworkClass.Ultra;
            if (afterUltra)
            {
                lastUltra = beat.burstAt;
                ultraCount++;
                ScheduleUltra();
            }
            return beat;
        }

        Beat Compose()
        {
            if (first)
                return Make(Choose(FireworkClass.Shoboi), Range(config.firstWait), .1f, 0);

            float remaining = (float)(preludeEnd - clock);
            int reserve = fakeWait > 0 ? 2 : 1;
            if (remaining <= PreludeLead)
            {
                var low = Sample() < .75f
                    ? Make(Choose(FireworkClass.Shoboi), remaining, 0, 0)
                    : Make(Choose(FireworkClass.Classic), remaining, .5f, 2, BeatKind.Dud);
                low.wait = Math.Max(config.bands[0].seconds.x, remaining - low.duration);
                low.omenSeconds = Math.Min(low.omenSeconds, low.wait * .7f);
                low.tension = Tension(low.wait);
                low.prelude = true;
                if (fakeWait > 0)
                {
                    var fake = Make(null, fakeWait, .85f + .15f * Sample(), 0, BeatKind.Feint);
                    fake.prelude = true;
                    script.Enqueue(fake);
                }

                script.Enqueue(plannedUltra);
                return low;
            }

            bool early = opening < config.openingWaits.Length;
            float wait = afterUltra ? Range(config.ultraRest) :
                early ? Range(config.openingWaits[opening]) : PickWait();
            bool nearPrelude = remaining - wait <= PreludeLead + preludeRoom;
            // The second beat of the night always blooms: one fizzle, then the real thing.
            var beat = early && opening == 0
                ? Make(Choose(FireworkClass.Classic), wait, 0, .35f * Sample())
                : Ordinary(wait, nearPrelude && letdowns + reserve >= config.maxLetdowns);
            opening++;
            float available = remaining - beat.duration - preludeRoom;
            if (wait > available)
            {
                beat.wait = Math.Max(config.bands[0].seconds.x, available);
                beat.omenSeconds = Math.Min(beat.omenSeconds, beat.wait * .7f);
                beat.tension = Tension(beat.wait);
            }
            return beat;
        }

        Beat Ordinary(float wait, bool needOpening)
        {
            if (afterUltra && Sample() < config.shoboiAfterUltra)
                return Make(Choose(FireworkClass.Shoboi), wait, 0, 0);

            float tension = Tension(wait);
            float down = letdowns >= config.maxLetdowns || needOpening
                ? 0 : letdowns == config.maxLetdowns - 1 ? .5f : 1;
            var weights = new[]
            {
                config.shoboiWeight.Lerp(tension) * down,
                config.classicWeight.Lerp(tension),
                config.oddWeight.Lerp(tension),
                config.bigWeight.Lerp(tension) * MathF.Pow(config.bigPerLetdown, letdowns),
                config.dudWeight.Lerp(tension) * down,
                config.feintWeight.Lerp(tension) * down
            };
            switch (Pick(weights))
            {
                case 0:
                    var small = Choose(FireworkClass.Shoboi);
                    if (Sample() < config.bluff * (.6f + tension))
                        return Make(small, wait, .6f + .4f * Sample(), 1.2f + 2.6f * Sample());
                    return Make(small, wait, .25f * Sample() * Sample(), .3f * Sample());
                case 1:
                    return Make(Choose(FireworkClass.Classic), wait, .35f * Sample() * tension, .35f * Sample());
                case 2:
                    return Make(Choose(FireworkClass.Odd), wait, .5f * Sample() * tension, .6f * Sample());
                case 3:
                    return Make(Choose(FireworkClass.Big), wait, .45f + .45f * Sample(), Range(config.bigHang));
                case 4:
                    return Make(Choose(FireworkClass.Classic), wait, .2f + .7f * Sample(), 1.5f + 2 * Sample(), BeatKind.Dud);
                default:
                    return Make(null, wait, .55f + .45f * Sample(), 0, BeatKind.Feint);
            }
        }

        Beat Make(FireworkSpec spec, float wait, float omen, float hang, BeatKind kind = BeatKind.Firework)
        {
            float length = config.omenSeconds.Lerp(omen * (.6f + .4f * Sample()));
            return new Beat
            {
                kind = kind, cls = spec?.cls ?? FireworkClass.Classic, id = spec?.id,
                wait = wait, omen = omen, omenSeconds = Math.Min(length, wait * .7f),
                hang = hang, tension = Tension(wait), burstAt = spec?.BurstTime(hang) ?? 0,
                duration = spec?.EstimateDuration(hang, kind == BeatKind.Dud) ?? FeintSeconds
            };
        }

        float PickWait()
        {
            var weights = new float[config.bands.Length];
            for (int index = 0; index < weights.Length; index++)
            {
                var band = config.bands[index];
                weights[index] = band.weight;
                if (band.isLong && previousLong)
                    weights[index] *= config.longAfterLong;
                if (index == 0 && shortRun >= 2)
                    weights[index] *= config.shortAfterShorts;
            }
            int selected = Pick(weights);
            previousLong = config.bands[selected].isLong;
            shortRun = selected == 0 ? shortRun + 1 : 0;
            var seconds = config.bands[selected].seconds;
            return seconds.x * MathF.Pow(seconds.y / seconds.x, Sample());
        }

        FireworkSpec Choose(FireworkClass cls)
        {
            var choices = catalog.Where(item => item.cls == cls && item.id != lastId).ToList();
            if (choices.Count == 0)
                throw new InvalidOperationException($"No eligible firework for {cls}");
            var weights = new List<float>();
            foreach (var item in choices)
            {
                float weight = item.weight;
                if (recent.Contains(item.id))
                    weight *= .05f;
                if (!known.Contains(item.id))
                    weight *= config.undiscoveredBoost;
                weights.Add(weight);
            }
            return choices[Pick(weights)];
        }

        int Pick(IList<float> weights)
        {
            float draw = Sample() * weights.Sum();
            for (int index = 0; index < weights.Count; index++)
            {
                draw -= weights[index];
                if (draw < 0)
                    return index;
            }
            return weights.Count - 1;
        }
    }
}
