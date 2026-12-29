using System;

namespace Hanabi.Core
{
    [Serializable]
    public struct Reflection
    {
        public float time, volumeDb, pan;

        public Reflection(float time, float volumeDb, float pan)
        {
            this.time = time;
            this.volumeDb = volumeDb;
            this.pan = pan;
        }
    }

    [Serializable]
    public struct AirSound
    {
        public const float Speed = 343;
        public float delay, db1k, db4k, db8k, lowPassHz;
        public Reflection[] reflections;

        public static AirSound Calculate(float distanceMeters)
        {
            float hundreds = Math.Max(0, distanceMeters) * .01f;
            float delay = Math.Max(0, distanceMeters) / Speed;
            // Approximate the -3 dB crossing by interpolation between the design bands.
            float cutoff = hundreds < 3f / 7 ? 20000 :
                hundreds < 1.2f ? 4000 + 4000 * (3 / hundreds - 2.5f) / 4.5f :
                1000 + 3000 * (3 / hundreds - .5f) / 2;
            return new AirSound
            {
                delay = delay, db1k = -.5f * hundreds, db4k = -2.5f * hundreds,
                db8k = -7 * hundreds, lowPassHz = Math.Max(1000, cutoff),
                // Direct sound + opposite bank, bridge and mountains.
                reflections = new[]
                {
                    new Reflection(delay + .16f, -9, -.3f),
                    new Reflection(delay + .48f, -14, .65f),
                    new Reflection(delay + 1.5f, -20, -.95f)
                }
            };
        }
    }
}
