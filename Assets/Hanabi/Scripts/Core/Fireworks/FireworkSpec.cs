using System;
using System.Collections.Generic;

namespace Hanabi.Core
{
    public enum LaunchStyle { Comet, Bare, Whistle, Wobble, Tiger, None }

    public enum ShowEffect
    {
        None, Freeze, Rewind, Dawn, Kaleidoscope, EdgeBounce, WaterOnly, OffScreen,
        NameLaunch, Eye, SmokeRing, FloatOnWater, LostStar, PerchOnFan
    }

    [Serializable]
    public sealed class LaunchSpec
    {
        public LaunchStyle style = LaunchStyle.Comet;
        public float height = 68;
        public float riseSeconds = 3.6f;
        public float thickness = .4f;
        public bool whistle;
        /// <summary>真なら、左右の位置を抽選せず x に固定する。</summary>
        public bool fixedPlace;
        public float x;
    }

    [Serializable]
    public struct Palette
    {
        public Rgb first, second;

        public Palette(Rgb first, Rgb second)
        {
            this.first = first;
            this.second = second;
        }
    }

    [Serializable]
    public sealed class SoundCue
    {
        public string cue;
        public float time, volumeDb, pan;
        public float pitch = 1;
        public bool atBurst = true;
        public bool volleyOnly, finaleOnly;
    }

    [Serializable]
    public sealed class FireworkSpec
    {
        public string id, displayName, note = "";
        public FireworkClass cls = FireworkClass.Classic;
        public float weight = 1;
        public LaunchSpec launch = new LaunchSpec();
        public float distanceMeters = 420;
        public int shellSize = 1;
        public int shots = 1;
        public float shotInterval = .5f;
        public float shotSpread, finaleDelay;
        public List<Palette> palettes = new List<Palette>();
        public List<StarLayer> layers = new List<StarLayer>();
        public ShowEffect effect;
        public Float2 effectTiming;
        public float effectValue;
        public List<SoundCue> sounds = new List<SoundCue>();

        internal float RiseSeconds => launch.style == LaunchStyle.None ? 0 : launch.riseSeconds;
        internal float BurstTime(float hang) => RiseSeconds + Math.Max(0, hang);

        internal float ShotStart(int index, int count, out bool finale)
        {
            finale = finaleDelay > 0 && index == count - 1;
            return index * shotInterval + (finale ? finaleDelay : 0);
        }

        internal float LaunchAt(int index, int count, float start) =>
            count > 1 ? index * (RiseSeconds * .45f / (count - 1)) : start;

        internal const float ShakeSeconds = .65f;

        internal bool Whistles => launch.whistle || launch.style == LaunchStyle.Whistle || launch.style == LaunchStyle.Wobble;

        internal float LiftSoundOffset(bool main)
        {
            if (main && shellSize >= 2)
                return .3f;
            return Whistles ? .1f : 0;
        }

        // Estimate the last visible event or sound without constructing individual stars.
        public float EstimateDuration(float hangSeconds = 0, bool isDud = false)
        {
            float burst = BurstTime(hangSeconds);
            float travel = distanceMeters / AirSound.Speed;
            if (isDud)
            {
                var falling = FireworkPlanner.FallingStar(new Float2(0, launch.height), burst, 1);
                return burst + falling.life + travel;
            }

            var warp = new TimeWarp(effect, burst, effectTiming);
            float end = burst;
            if (effect != ShowEffect.None && effect != ShowEffect.NameLaunch)
                end = Math.Max(end, burst + effectTiming.x + effectTiming.y);

            for (int index = 0; index < shots; index++)
            {
                float start = ShotStart(index, shots, out bool finale);
                float launchAt = LaunchAt(index, shots, start);
                float picture = burst + start;
                if (RiseSeconds > 0)
                {
                    float lift = LiftSoundOffset(finale || shots == 1);
                    end = Math.Max(end, launchAt + lift + travel * .5f);
                }
                if (shellSize >= 2 && (finale || finaleDelay <= 0 && index == 0))
                    end = Math.Max(end, picture + travel + ShakeSeconds);

                foreach (var layer in layers)
                {
                    if (layer.finaleOnly && !finale || layer.volleyOnly && finale)
                        continue;
                    float birth = (layer.secondAct ? warp.destination : picture) + layer.delay + layer.stagger;
                    float life = layer.life * (1 + layer.lifeJitter);
                    end = Math.Max(end, warp.RealAt(birth + life));
                    if (layer.split > 0)
                    {
                        float split = birth + life * layer.splitAt;
                        end = Math.Max(end, warp.RealAt(split + layer.splitLife));
                        if (!string.IsNullOrEmpty(layer.splitSound))
                            end = Math.Max(end, warp.RealAt(split) + travel);
                    }
                    if (layer.motion == Motion.EdgeBounce)
                        end = Math.Max(end, burst + life + travel);
                }
                foreach (var sound in sounds)
                {
                    if (sound.finaleOnly && !finale || sound.volleyOnly && finale)
                        continue;
                    float source = sound.atBurst ? warp.RealAt(picture + sound.time) : launchAt + sound.time;
                    end = Math.Max(end, source + travel);
                }
            }
            return end;
        }
    }
}
