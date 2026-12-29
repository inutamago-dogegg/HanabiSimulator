using System;
using NUnit.Framework;
using Hanabi.Core;

namespace Hanabi.Tests
{
    public sealed class DataTests
    {
        [Test]
        public void DistanceControlsDelayAndHighFrequencyLoss()
        {
            var near = AirSound.Calculate(100);
            var far = AirSound.Calculate(800);
            Assert.AreEqual(800f / 343, far.delay, .00001);
            Assert.AreEqual(-4, far.db1k, .00001);
            Assert.AreEqual(-20, far.db4k, .00001);
            Assert.AreEqual(-56, far.db8k, .00001);
            Assert.IsTrue(far.lowPassHz < near.lowPassHz);
            Assert.AreEqual(3, far.reflections.Length);
            float previous = far.delay;
            foreach (var reflection in far.reflections)
            {
                Assert.IsTrue(reflection.time > previous && reflection.time <= far.delay + 1.6f);
                Assert.IsTrue(reflection.volumeDb < 0 && Math.Abs(reflection.pan) <= 1);
                previous = reflection.time;
            }
        }

        [Test]
        public void SettingsAndHistoryUseOnlySuppliedData()
        {
            var settings = new PlayerSettings { master = float.NaN, fireworks = -3, ambience = 2 };
            settings.Clamp();
            Assert.AreEqual(.7f, settings.master);
            Assert.AreEqual(0f, settings.fireworks);
            Assert.AreEqual(1f, settings.ambience);
            var log = new FireworkLog();
            var utc = new DateTime(2026, 8, 1, 11, 30, 0, DateTimeKind.Utc);
            log.Record("kiku", utc);
            log.Record("hachi", utc.AddSeconds(42));
            log.Record("kiku", utc.AddMinutes(10));
            Assert.AreEqual(2, log.entries.Count);
            Assert.AreEqual("kiku", log.entries[0].id);
            Assert.AreEqual(2, log.entries[0].count);
            Assert.AreEqual(utc, log.entries[0].FirstSeenUtc);
            Assert.AreEqual("hachi", log.entries[1].id);
        }
    }
}
