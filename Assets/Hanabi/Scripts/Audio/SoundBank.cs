using System;
using System.Collections.Generic;
using Hanabi.Core;
using UnityEngine;

namespace Hanabi.Audio
{
    public interface IMutePolicy
    {
        bool IsMuted { get; }
    }

    public readonly struct AmbienceState
    {
        public readonly float hush, hold, muffle, dawn;
        public readonly bool freeze;

        public AmbienceState(float hush, float hold, bool freeze, float muffle, float dawn)
        {
            this.hush = hush;
            this.hold = hold;
            this.freeze = freeze;
            this.muffle = muffle;
            this.dawn = dawn;
        }
    }

    public interface IShowAudio
    {
        double DspNow { get; }
        void Schedule(ShotPlan plan, double startDsp, float gainDb);
        void CancelAll();
        void SetAmbience(AmbienceState state);
        void ApplySettings(PlayerSettings settings);
    }

    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public struct Group
        {
            public string cue;
            public AudioClip[] clips;
        }

        public Group[] sounds = Array.Empty<Group>();
        public Group[] ambience = Array.Empty<Group>();

        public AudioClip[] Clips(string cue)
        {
            var groups = cue.StartsWith("amb_", StringComparison.Ordinal) ? ambience : sounds;
            foreach (var group in groups)
                if (group.cue == cue)
                    return group.clips;
            return Array.Empty<AudioClip>();
        }
    }
}
