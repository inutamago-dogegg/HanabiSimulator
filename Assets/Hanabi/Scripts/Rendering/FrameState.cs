using System.Collections.Generic;
using Hanabi.Core;

namespace Hanabi.Rendering
{
    /// <summary>上がっている花火1発と、その絵の時刻(打ち上げからの秒)。</summary>
    public struct ActiveShot
    {
        public ShotPlan plan;
        public float pictureTime;
        /// <summary>水面にだけ映す。</summary>
        public bool waterOnly;
    }

    /// <summary>1枚の絵を決める値のすべて。同じ値なら必ず同じ絵になる。</summary>
    public sealed class FrameState
    {
        /// <summary>夜が始まってからの秒。雲、川、草、灯りのゆらぎに使う。</summary>
        public double worldTime;
        public readonly List<ActiveShot> shots = new List<ActiveShot>();

        /// <summary>前兆の強さ 0..1。灯りが消え、草が止まる。</summary>
        public float hush;
        public float wind = 1;
        public float lampHush, lean;
        public NightEvent nightEvent;
        // The driver may append a miniature replay after NightStage has sampled the show.
        public int stageShotCount;
        public bool hasReplay => shots.Count > stageShotCount;
        public readonly UnityEngine.Vector4[] fireflies = new UnityEngine.Vector4[8];

        /// <summary>頭の向き。x: -1 左..1 右、y: 0 水平..1 真上。</summary>
        public Float2 gaze;
        /// <summary>うちわの角度(度)。</summary>
        public float fanDegrees;

        public float zoom = 1;
        public Float2 shake;
        /// <summary>夜明けの度合い 0..1。</summary>
        public float dawn;
        /// <summary>万華鏡の度合い 0..1 と、回転(ラジアン)。</summary>
        public float kaleidoscope, kaleidoscopeAngle;

        /// <summary>水に浮くあひるの位置 x。NaN ならいない。</summary>
        public float duckX = float.NaN;
        /// <summary>迷子の星。その夜の間、空に残る。</summary>
        public readonly List<Float2> keptStars = new List<Float2>();

        public bool reduceFlashing;
    }

    public enum NightDetail { None, Train, Meteor, Plane, Window, Fish }

    public readonly struct NightEvent
    {
        public readonly NightDetail kind;
        public readonly double start;
        public readonly float age, variant;

        NightEvent(NightDetail kind, double start, float age, float variant)
        {
            this.kind = kind;
            this.start = start;
            this.age = age;
            this.variant = variant;
        }

        // Each 75-second slot has 35 seconds of jitter. Adjacent starts are 40..110s apart.
        public static NightEvent At(int seed, double seconds)
        {
            if (seconds < 40) return default;
            int slot = (int)((seconds - 40) / 75);
            var current = InSlot(seed, seconds, slot);
            // At the slot boundary a plane may have up to five seconds left.
            if (current.kind == NightDetail.None && slot > 0 && seconds < 40 + 75.0 * slot + 5)
                return InSlot(seed, seconds, slot - 1);
            return current;
        }

        static NightEvent InSlot(int seed, double seconds, int slot)
        {
            uint key = unchecked((uint)seed + (uint)slot * 0x9e3779b9u);
            key = unchecked((key ^ (key >> 16)) * 0x7feb352du);
            key = unchecked((key ^ (key >> 15)) * 0x846ca68bu);
            key ^= key >> 16;
            double start = 40 + 75.0 * slot + 35.0 * (key & 65535) / 65535;
            float age = (float)(seconds - start);
            if (age < 0) return default;
            var kind = (NightDetail)(1 + (key >> 16) % 5);
            float duration = kind switch
            {
                NightDetail.Train => 18,
                NightDetail.Meteor => .7f,
                NightDetail.Plane => 40,
                NightDetail.Fish => 3,
                _ => 24
            };
            if (age >= duration) return default;
            return new NightEvent(kind, start, age, (key >> 24) / 256f);
        }
    }

    public interface IShowRenderer
    {
        /// <summary>次に描く状態を渡す。描画はURPの描画の中で行う。</summary>
        void SetFrame(FrameState state);
    }
}
