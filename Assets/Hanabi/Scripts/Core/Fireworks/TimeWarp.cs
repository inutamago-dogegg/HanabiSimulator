using System;

namespace Hanabi.Core
{
    [Serializable]
    public sealed class TimeWarp
    {
        public ShowEffect effect;
        public float start, duration, destination;

        public TimeWarp(ShowEffect effect, float burstTime, Float2 timing)
        {
            this.effect = effect;
            start = burstTime + timing.x;
            duration = timing.y;
            // The second act occupies a disjoint interval so the original stars cannot reappear.
            destination = start + 1;
        }

        public float PictureAt(float realTime)
        {
            if (realTime < start)
                return realTime;
            float elapsed = realTime - start;
            if (effect == ShowEffect.Freeze)
                return start + Math.Max(0, elapsed - duration);
            if (effect == ShowEffect.Rewind)
                return realTime < start + duration ? start - elapsed : destination + elapsed - duration;
            return realTime;
        }

        // First forward traversal, or the new act after the jump.
        public float RealAt(float pictureTime)
        {
            if (effect == ShowEffect.Freeze && pictureTime > start)
                return pictureTime + duration;
            if (effect == ShowEffect.Rewind && pictureTime >= destination)
                return start + duration + (pictureTime - destination);
            return pictureTime;
        }
    }
}
