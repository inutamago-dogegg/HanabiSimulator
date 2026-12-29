using System;
using System.Collections.Generic;
using Hanabi.Core;
using UnityEngine;

namespace Hanabi.Audio
{
    public sealed class ShowAudio : IShowAudio, IDisposable
    {
        public struct Reservation
        {
            public PlannedSound sound;
            public double at;
            public float pitch, db;
        }

        sealed class Voice
        {
            public AudioSource source;
            public AudioLowPassFilter filter;
            public double start, end;
            public float gain, quietGain;
            public bool busy;
        }

        readonly SoundBank bank;
        readonly IMutePolicy mute;
        readonly Voice[] voices = new Voice[48];
        readonly Voice[] loops = new Voice[7];
        readonly float[] insects = { 1, 1, 1, 1 };
        readonly List<Reservation> reservations = new();
        readonly Dictionary<string, int> previous = new();
        readonly HashSet<string> missing = new();
        readonly GameObject root;
        readonly System.Random random;
        PlayerSettings settings = new();
        bool muted;
        float freezeGain = 1, returnAge = 14, returnDuration = 10, previousHush;
        double lastDsp, lastReal;

        public IReadOnlyList<Reservation> Reservations => reservations;
        public double DspNow { get; private set; }
        public float Speed { get; set; } = 1;

        public ShowAudio(SoundBank bank, IMutePolicy mute, Transform parent, int seed)
        {
            this.bank = bank;
            this.mute = mute;
            random = new System.Random(seed);
            lastDsp = DspNow = AudioSettings.dspTime;
            lastReal = Time.realtimeSinceStartupAsDouble;
            root = new GameObject("Show Audio");
            root.transform.SetParent(parent, false);
            muted = mute.IsMuted;
            if (muted)
                AudioListener.volume = 0;
            for (int i = 0; i < voices.Length; i++)
                voices[i] = CreateVoice("Shot", false);

            string[] names = { "amb_insect_a", "amb_insect_b", "amb_insect_c", "amb_insect_d",
                "amb_frog", "amb_river", "amb_air" };
            for (int i = 0; i < loops.Length; i++)
            {
                var voice = loops[i] = CreateVoice(names[i], true);
                voice.source.clip = Choose(names[i]);
            }
        }

        Voice CreateVoice(string name, bool loop)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0;
            source.loop = loop;
            var filter = child.AddComponent<AudioLowPassFilter>();
            filter.enabled = false;
            return new Voice { source = source, filter = filter };
        }

        AudioClip Choose(string cue)
        {
            var clips = bank.Clips(cue);
            if (clips == null || clips.Length == 0)
            {
                if (missing.Add(cue))
                    Debug.LogWarning($"[Hanabi] missing sound: {cue}");
                return null;
            }
            int index = random.Next(clips.Length);
            if (clips.Length > 1 && previous.TryGetValue(cue, out int last) && last == index)
                index = (index + random.Next(1, clips.Length)) % clips.Length;
            previous[cue] = index;
            return clips[index];
        }

        public void ApplySettings(PlayerSettings value)
        {
            settings = value;
            AudioListener.volume = mute.IsMuted ? 0 : value.master;
        }

        public void CancelAll()
        {
            foreach (var voice in voices)
            {
                if (voice.busy)
                    voice.source.Stop();
                voice.busy = false;
            }
            reservations.Clear();
        }

        Voice Acquire()
        {
            Voice smallest = voices[0];
            foreach (var voice in voices)
            {
                if (!voice.busy || DspNow >= voice.end)
                    return voice;
                if (voice.gain < smallest.gain)
                    smallest = voice;
            }
            return smallest;
        }

        // The recordings already hold the balance between shells (docs/sound-spec.md).
        // Bring the largest two down to the ordinary burst plus 2 dB.
        static float StartleCut(string cue) => cue == "burst_giant" ? 7 : cue == "burst_big" ? 3 : 0;

        float Jitter(float range) => (float)(2 * random.NextDouble() - 1) * range;

        public void Schedule(ShotPlan plan, double startDsp, float gainDb)
        {
            reservations.Clear();
            bool silent = mute.IsMuted;
            if (silent)
                AudioListener.volume = 0;

            foreach (var sound in plan.sounds)
            {
                double at = startDsp + sound.arrivalTime / Speed;
                float pitch = Mathf.Clamp(sound.pitch * (1 + Jitter(.04f)), .01f, 3);
                float db = sound.volumeDb + gainDb + Jitter(1.5f);
                float quiet = db - StartleCut(sound.cue);
                reservations.Add(new Reservation
                {
                    sound = sound, at = at, pitch = pitch, db = settings.noStartle ? quiet : db
                });
                var clip = Choose(sound.cue);
                if (silent || !clip || (startDsp < DspNow - .1 && at < DspNow - .1))
                    continue;

                var voice = Acquire();
                var source = voice.source;
                if (voice.busy)
                    source.Stop();
                source.clip = clip;
                source.pitch = pitch;
                source.panStereo = sound.pan * .6f;
                voice.gain = Mathf.Pow(10, db / 20);
                voice.quietGain = Mathf.Pow(10, quiet / 20);
                voice.start = at < DspNow + .1 ? DspNow : at;
                voice.end = voice.start + clip.length / pitch;
                voice.busy = true;
                source.volume = settings.noStartle ? 0 : voice.gain * settings.fireworks;
                if (voice.start == DspNow)
                    source.Play();
                else
                    source.PlayScheduled(at);
            }
        }

        public void UpdateClock()
        {
            double dsp = AudioSettings.dspTime;
            double real = Time.realtimeSinceStartupAsDouble;
            float dt = (float)Math.Max(0, real - lastReal);
            DspNow = dsp > lastDsp ? dsp : DspNow + dt;
            lastReal = real;
            lastDsp = dsp;
            delta = dt;
        }

        float delta;

        public void SetAmbience(AmbienceState state)
        {
            float dt = delta;

            bool silent = mute.IsMuted;
            if (silent != muted)
            {
                muted = silent;
                AudioListener.volume = silent ? 0 : settings.master;
                if (silent)
                {
                    foreach (var voice in voices)
                    {
                        voice.source.Stop();
                        voice.busy = false;
                    }
                    foreach (var loop in loops)
                        loop.source.Stop();
                }
            }

            freezeGain = Mathf.MoveTowards(freezeGain, state.freeze ? 0 : 1, dt / (state.freeze ? .05f : .15f));
            float cutoff = Mathf.Lerp(22000, 700, state.muffle);
            foreach (var voice in voices)
            {
                if (!voice.busy)
                    continue;
                if (DspNow >= voice.end)
                {
                    voice.source.Stop();
                    voice.busy = false;
                    continue;
                }
                float attack = settings.noStartle ? Mathf.Clamp01((float)(DspNow - voice.start) / .06f) : 1;
                float gain = settings.noStartle ? voice.quietGain : voice.gain;
                SetLevel(voice, gain * attack * settings.fireworks, cutoff);
            }

            if (previousHush > .6f && state.hush < previousHush && returnAge >= returnDuration)
            {
                returnAge = 0;
                returnDuration = 6 + (float)random.NextDouble() * 8;
            }
            previousHush = state.hush;
            returnAge += dt * Speed;
            for (int i = 0; i < loops.Length; i++)
            {
                var loop = loops[i];
                if (!loop.source.clip)
                    continue;
                float level;
                if (i < 4)
                {
                    float target = Mathf.Clamp01(1 - (state.hush * 5 - (3 - i)));
                    target = Mathf.Min(target, Mathf.Clamp01(4 * returnAge / returnDuration - i));
                    insects[i] = Mathf.MoveTowards(insects[i], target, dt * Speed / 1.5f);
                    level = insects[i] * (1 - state.hold) * (1 - state.dawn);
                }
                else if (i == 4)
                    level = (1 - state.hush) * (1 - state.hold) * (1 - state.dawn);
                else if (i == 5)
                    level = Mathf.Pow(10, -.7f * Mathf.Clamp01(state.hush * 5 - 4)) * (1 - state.hold);
                else
                    level = 1;
                SetLevel(loop, level * settings.ambience, cutoff);
                if (!silent && !loop.source.isPlaying)
                    loop.source.Play();
            }
        }

        void SetLevel(Voice voice, float gain, float cutoff)
        {
            voice.source.volume = gain * freezeGain;
            bool filter = cutoff < 21999;
            if (voice.filter.enabled != filter)
                voice.filter.enabled = filter;
            if (filter)
                voice.filter.cutoffFrequency = cutoff;
        }

        public void Dispose()
        {
            CancelAll();
            if (root)
                UnityEngine.Object.Destroy(root);
        }
    }
}
