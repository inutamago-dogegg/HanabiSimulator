using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Hanabi.Core;
using NUnit.Framework;

namespace Hanabi.Tests
{
    public sealed class PlannerTests
    {
        static ShotPlan Plan(FireworkSpec spec, int seed = 17, float aspect = 16f / 9, float wind = 0)
        {
            return FireworkPlanner.Plan(spec, new PlanRequest
            {
                seed = seed, aspect = aspect, density = 1, hangSeconds = 3.2f, wind = wind
            });
        }

        [Test]
        public void DurationsMatchTheCatalogWithoutWaitingForDriftingSmoke()
        {
            var catalog = BuiltinCatalog.Create();
            Assert.AreEqual(33, catalog.Count);
            foreach (var spec in catalog)
            {
                var plan = Plan(spec);
                Assert.AreEqual(plan.endTime, spec.EstimateDuration(3.2f), 1.5, spec.id);
                if (spec.effect == ShowEffect.SmokeRing)
                    Assert.AreEqual(plan.burstTime + spec.effectTiming.x + spec.effectTiming.y, plan.endTime, .0001);
                if (spec.id == "ponkashi")
                    Assert.IsTrue(plan.endTime < plan.burstTime + 2 && plan.smoke.Any(p => p.time + p.life > plan.endTime));

                var dud = FireworkPlanner.Plan(spec, new PlanRequest { isDud = true, hangSeconds = 2 });
                Assert.AreEqual(dud.endTime, spec.EstimateDuration(2, true), .0001, spec.id);
            }
        }

        [Test]
        public void CatalogPlansAreFiniteAndDeterministic()
        {
            var catalog = BuiltinCatalog.Create();
            Assert.AreEqual(33, catalog.Count);
            Assert.AreEqual(33, catalog.Select(spec => spec.id).Distinct().Count());
            Assert.AreEqual(StarInstance.Stride, Marshal.SizeOf<StarInstance>());
            Assert.IsTrue(StarInstance.Stride <= 192);
            foreach (var spec in catalog)
            {
                var plan = Plan(spec);
                var repeat = Plan(spec);
                Assert.IsTrue(plan.endTime >= plan.burstTime && plan.endTime < 120, spec.id);
                Assert.AreEqual(plan.batches.Count, repeat.batches.Count);
                Assert.IsTrue(plan.sounds.Count > 0, spec.id);
                for (int index = 0; index < plan.batches.Count; index++)
                {
                    var batch = plan.batches[index];
                    Assert.AreEqual(batch.stars.Length, repeat.batches[index].stars.Length);
                    Assert.AreEqual(batch.stars[0], repeat.batches[index].stars[0]);
                    foreach (var star in batch.stars)
                    {
                        for (int sample = 0; sample <= 12; sample++)
                        {
                            var point = star.PositionAt(star.life * sample / 12);
                            Assert.IsTrue(Math.Abs(point.x) < 10000 && Math.Abs(point.y) < 10000, spec.id);
                        }
                        Assert.IsTrue(star.depth >= -1 && star.depth <= 1);
                    }
                }
                foreach (var light in plan.lights)
                    Assert.IsTrue(light.time >= 0 && light.peak >= 0 && light.glow >= 0);
                foreach (var puff in plan.smoke)
                    Assert.IsTrue(puff.life > 0 && puff.endRadius >= puff.startRadius);
                foreach (var sound in plan.sounds)
                {
                    Assert.AreEqual(sound.sourceTime + sound.distanceMeters / 343, sound.arrivalTime, .00001, spec.id);
                    Assert.IsTrue(Math.Abs(sound.pan) <= 1 && sound.pitch > 0);
                }
            }
        }

        [Test]
        public void HangBeginsAtTheDarkApex()
        {
            foreach (var spec in BuiltinCatalog.Create())
            {
                var plan = Plan(spec);
                float dark = plan.burstTime - 3.2f;
                foreach (var batch in plan.batches)
                foreach (var star in batch.stars)
                {
                    Assert.IsTrue(star.birth >= plan.burstTime || star.birth + star.life <= dark + .0001f, spec.id);
                    if (!batch.isLaunch)
                        continue;
                    var apex = star.PositionAt(star.life);
                    var near = star.PositionAt(star.life - .01f);
                    Assert.AreEqual(spec.launch.height, apex.y, .002f, spec.id);
                    Assert.IsTrue(Math.Abs(apex.y - near.y) < .01f, spec.id);
                }
            }
        }

        [Test]
        public void OpeningDiameterUsesActualTrajectories()
        {
            foreach (var spec in BuiltinCatalog.Create())
            {
                if (spec.cls == FireworkClass.Odd || spec.effect == ShowEffect.OffScreen || spec.effect == ShowEffect.SmokeRing)
                    continue;
                var plan = Plan(spec);
                float maximum = 0;
                var stars = plan.batches.Where(batch => !batch.isLaunch).SelectMany(batch => batch.stars).ToArray();
                for (int frame = 0; frame <= 320; frame++)
                {
                    float time = plan.burstTime + frame * .05f;
                    float left = float.PositiveInfinity;
                    float right = float.NegativeInfinity;
                    foreach (var star in stars)
                    {
                        float age = time - star.birth;
                        if (age < 0 || age > star.life || star.motion == Motion.WaterRunner)
                            continue;
                        float position = star.PositionAt(age).x;
                        left = Math.Min(left, position);
                        right = Math.Max(right, position);
                    }
                    maximum = Math.Max(maximum, right - left);
                }
                bool fits = spec.cls switch
                {
                    FireworkClass.Shoboi => maximum >= 4 && maximum <= 14,
                    FireworkClass.Classic => maximum >= 38 && maximum <= 52,
                    FireworkClass.Big => maximum >= 80 && maximum <= 100,
                    _ => maximum >= 150
                };
                Assert.IsTrue(fits, $"{spec.id} {maximum}");
            }
        }

        [Test]
        public void PortraitKeepsSmallShellsAndReflectionsInside()
        {
            const float width = 28.125f;
            foreach (var spec in BuiltinCatalog.Create())
            {
                if (spec.shellSize >= 2 || spec.effect == ShowEffect.OffScreen || spec.launch.fixedPlace)
                    continue;
                foreach (int seed in new[] { 0, 1, 3, 16, 31 })
                {
                    var plan = Plan(spec, seed, .5625f, .3f);
                    Assert.IsTrue(Math.Abs(plan.center.x) <= width * .44f, spec.id);
                    foreach (var batch in plan.batches)
                    foreach (var star in batch.stars)
                    for (int step = 0; step <= 60; step++)
                    {
                        var point = star.PositionAt(star.life * step / 60);
                        if (Math.Abs(point.x) > width + .0001f)
                            Assert.IsTrue(false, $"{spec.id} {seed} x={point.x}");
                        if (star.motion == Motion.EdgeBounce)
                            Assert.IsTrue(point.y >= 0 && point.y <= 100);
                    }
                }
            }
        }

        [Test]
        public void FreezeAndRewindRespectBothClocks()
        {
            var catalog = BuiltinCatalog.Create();
            var freeze = Plan(catalog.Single(item => item.effect == ShowEffect.Freeze));
            float stop = freeze.burstTime + 1.2f;
            Assert.AreEqual(stop, freeze.warp.PictureAt(stop + 2), .0001);
            Assert.AreEqual(stop + .5f, freeze.warp.PictureAt(stop + 3.5f), .0001);
            var rewind = Plan(catalog.Single(item => item.effect == ShowEffect.Rewind));
            float turn = rewind.burstTime + 1.6f;
            Assert.AreEqual(turn - .8f, rewind.warp.PictureAt(turn + .8f), .0001);
            Assert.IsTrue(rewind.warp.PictureAt(turn + 1.95f) < rewind.burstTime);
            Assert.AreEqual(rewind.warp.destination, rewind.warp.PictureAt(turn + 2), .0001);
            Assert.IsTrue(rewind.batches.Any(batch => batch.stars[0].birth == rewind.warp.destination));
        }

        [Test]
        public void DudFallsToWaterWithoutOpening()
        {
            var spec = BuiltinCatalog.Create().Single(item => item.id == "kiku");
            var plan = FireworkPlanner.Plan(spec, new PlanRequest { isDud = true, hangSeconds = 2 });
            var dud = plan.batches.Single(batch => !batch.isLaunch).stars.Single();
            Assert.AreEqual(Scene.WaterLine, dud.PositionAt(dud.life).y, .001);
            Assert.IsTrue(plan.sounds.Any(sound => sound.cue == "plop"));
            Assert.IsTrue(plan.sounds.All(sound => !sound.cue.StartsWith("burst_")));
        }
    }
}
