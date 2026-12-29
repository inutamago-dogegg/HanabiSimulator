using System;

namespace Hanabi.Core
{
    public enum FireworkClass { Shoboi, Classic, Odd, Big, Ultra }
    public enum BeatKind { Firework, Dud, Feint }

    [Serializable]
    public struct Beat
    {
        public BeatKind kind;
        public FireworkClass cls;
        public string id;
        public float wait, omen, omenSeconds, hang, tension;
        public double at; // Launch time, including the omen in wait.
        public double burstAt; // Scheduled opening, including rise and hang.
        internal float duration;
        public bool prelude;

        public bool IsLetdown => kind != BeatKind.Firework || cls == FireworkClass.Shoboi;
    }
}
