using System;
using System.Collections.Generic;
using System.Linq;
using Hanabi.Core;
using NUnit.Framework;

namespace Hanabi.Tests
{
    public sealed class DirectorTests
    {
        [Test]
        public void SameSeedAndHistoryReproduceEveryBeat()
        {
            var catalog = BuiltinCatalog.Create();
            var known = catalog.Take(17).Select(item => item.id).ToArray();
            var left = new ShowDirector(new DirectorConfig(), catalog, 42, known);
            var right = new ShowDirector(new DirectorConfig(), catalog, 42, known.Reverse());
            var other = new ShowDirector(new DirectorConfig(), catalog, 43, known);
            bool different = false;
            for (int index = 0; index < 600; index++)
            {
                var beat = left.Next();
                Assert.AreEqual(beat, right.Next());
                different |= beat.id != other.Next().id;
            }
            Assert.IsTrue(different);
        }

        [Test]
        public void HalfHourWindowsUseActualOpenings()
        {
            var config = new DirectorConfig();
            var catalog = BuiltinCatalog.Create();
            var specs = catalog.ToDictionary(item => item.id);
            var counts = new List<int>();
            var varieties = new List<int>();
            var totals = new Dictionary<string, int>();
            double longest = 0;
            double maxDrift = 0;
            double firstMin = double.MaxValue, firstMax = 0, gapMin = double.MaxValue, gapMax = 0;
            double silenceMin = double.MaxValue, silenceMax = 0;
            int falseStarts = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var director = new ShowDirector(config, catalog, seed);
                var random = new Random(seed);
                var previous = default(Beat);
                var seen = new HashSet<string>();
                int count = 0, launches = 0;
                double last = 0, end = 0;
                // Continue through the first opening beyond 30 minutes to test the full 28-minute limit.
                for (int index = 0; index < 200; index++)
                {
                    var beat = director.Next();
                    double launch = end + beat.wait;
                    if (index == 0)
                    {
                        Assert.AreEqual(FireworkClass.Shoboi, beat.cls);
                        Assert.IsTrue(beat.wait >= 11 && beat.wait <= 16);
                    }
                    var plan = beat.kind == BeatKind.Feint ? null : FireworkPlanner.Plan(specs[beat.id], new PlanRequest
                    {
                        seed = random.Next(), hangSeconds = beat.hang, isDud = beat.kind == BeatKind.Dud,
                        density = 1, aspect = 16f / 9, wind = .38f
                    });
                    double opening = launch + (plan?.burstTime ?? 0);
                    maxDrift = Math.Max(maxDrift, Math.Abs(launch - beat.at));
                    Assert.AreEqual(beat.at + (plan?.burstTime ?? 0), beat.burstAt, .0001);
                    Assert.AreEqual(launch, beat.at, 1.5, $"seed {seed} {beat.id}");
                    Assert.AreEqual(opening, beat.burstAt, 1.5, $"seed {seed} {beat.id}");
                    if (beat.prelude && beat.kind == BeatKind.Feint)
                    {
                        Assert.IsTrue(previous.prelude && previous.kind != BeatKind.Feint && previous.IsLetdown);
                        Assert.IsTrue(beat.wait >= 40 && beat.wait <= 75);
                        falseStarts++;
                    }
                    if (previous.cls == FireworkClass.Ultra)
                        Assert.IsTrue(launch - end >= 55 && launch - end <= 95);
                    if (launch <= 1800)
                    {
                        longest = Math.Max(longest, launch - end);
                        string key = beat.kind == BeatKind.Firework ? beat.cls.ToString() : beat.kind.ToString();
                        totals[key] = totals.TryGetValue(key, out int total) ? total + 1 : 1;
                        if (plan != null)
                            launches++;
                        if (beat.kind == BeatKind.Firework)
                            seen.Add(beat.id);
                    }
                    if (beat.cls == FireworkClass.Ultra)
                    {
                        Assert.IsTrue(previous.prelude && previous.IsLetdown);
                        double silence = launch - end;
                        Assert.IsTrue(silence >= 75 && silence <= 135, $"silence {seed} {silence}");
                        silenceMin = Math.Min(silenceMin, silence);
                        silenceMax = Math.Max(silenceMax, silence);
                        if (count == 0)
                        {
                            firstMin = Math.Min(firstMin, opening);
                            firstMax = Math.Max(firstMax, opening);
                            Assert.IsTrue(opening >= 300 && opening <= 720, $"first {seed}: {opening}");
                        }
                        else
                        {
                            gapMin = Math.Min(gapMin, opening - last);
                            gapMax = Math.Max(gapMax, opening - last);
                            Assert.IsTrue(opening - last >= 540 && opening - last <= 1680, $"gap {seed}: {opening - last}");
                        }
                        if (opening > 1800)
                            break;
                        last = opening;
                        count++;
                    }
                    end = launch + (plan?.endTime ?? 5);
                    previous = beat;
                }
                Assert.IsTrue(count == 2 || count == 3, $"seed {seed}: {count}");
                counts.Add(launches);
                varieties.Add(seen.Count);
            }
            Console.WriteLine($"first {firstMin}-{firstMax}, gap {gapMin}-{gapMax}, silence {silenceMin}-{silenceMax}");
            Assert.IsTrue(falseStarts > 0);
            int inRange = counts.Count(n => n >= 20 && n <= 32);
            Console.WriteLine($"20-32 launches in {inRange} of {counts.Count} runs");
            counts.Sort();
            varieties.Sort();
            Console.WriteLine($"launches {counts.First()} / {(counts[99] + counts[100]) * .5} / {counts.Last()}, " +
                $"types {varieties.First()} / {(varieties[99] + varieties[100]) * .5} / {varieties.Last()}, " +
                $"longest {longest}, totals {string.Join(", ", totals.Select(pair => $"{pair.Key} {pair.Value}"))}, drift {maxDrift}");
        }

        [Test]
        public void LongRunsRespectStreaksAndDeadlines()
        {
            var catalog = BuiltinCatalog.Create();
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 200; seed++)
            {
                var director = new ShowDirector(new DirectorConfig(), catalog, seed);
                int streak = 0;
                string previous = null;
                double last = 0;
                for (int index = 0; index < 450; index++)
                {
                    var beat = director.Next();
                    streak = beat.IsLetdown ? streak + 1 : 0;
                    Assert.IsTrue(streak <= 3 && beat.wait >= 11 && beat.wait <= 210, $"seed {seed}, {beat.at}, {beat.wait}");
                    if (beat.id != null)
                    {
                        Assert.IsTrue(beat.id != previous, beat.id);
                        seen.Add(beat.id);
                        previous = beat.id;
                    }
                    if (beat.cls == FireworkClass.Ultra)
                    {
                        double minutes = (beat.burstAt - last) / 60;
                        Assert.IsTrue(last == 0 ? minutes >= 5 && minutes <= 12 : minutes >= 9 && minutes <= 28);
                        last = beat.burstAt;
                    }
                }
            }
            Assert.AreEqual(33, seen.Count);
        }
    }
}
