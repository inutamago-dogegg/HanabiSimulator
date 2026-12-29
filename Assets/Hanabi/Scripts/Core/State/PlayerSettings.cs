using System;

namespace Hanabi.Core
{
    [Serializable]
    public sealed class PlayerSettings
    {
        public float master = .7f;
        public float fireworks = 1;
        public float ambience = 1;
        public bool reduceFlashing, noStartle;
        public bool shake = true;
        public bool showNames = true;

        public void Clamp()
        {
            master = ClampVolume(master, .7f);
            fireworks = ClampVolume(fireworks, 1);
            ambience = ClampVolume(ambience, 1);
        }

        static float ClampVolume(float value, float fallback) =>
            float.IsNaN(value) ? fallback : Math.Clamp(value, 0, 1);
    }
}
