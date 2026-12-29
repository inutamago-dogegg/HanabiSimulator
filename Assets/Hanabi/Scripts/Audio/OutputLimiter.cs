using System;
using UnityEngine;

namespace Hanabi.Audio
{
    [RequireComponent(typeof(AudioListener))]
    public sealed class OutputLimiter : MonoBehaviour
    {
        // Replace the whole delay line when the output device changes.
        sealed class Delay
        {
            public readonly float[] samples;
            public readonly int frames;
            public readonly float release;
            public readonly float[] maxima;
            public readonly long[] dates;
            public int index, head, count;
            public long frame;
            public float gain = 1;

            public Delay(int rate)
            {
                frames = Math.Max(1, rate / 500);
                samples = new float[frames * 8];
                maxima = new float[frames + 1];
                dates = new long[frames + 1];
                release = 1 - Mathf.Exp(-1f / (.08f * rate));
            }
        }

        volatile Delay line;

        void OnEnable()
        {
            ResetLine(false);
            AudioSettings.OnAudioConfigurationChanged += ResetLine;
        }

        void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= ResetLine;

        void ResetLine(bool changed) => line = new Delay(Math.Max(8000, AudioSettings.outputSampleRate));

        void OnAudioFilterRead(float[] data, int channels)
        {
            var delay = line;
            if (delay == null || channels < 1 || channels > 8)
                return;

            const float ceiling = .84139514f;
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = ceiling;
                for (int c = 0; c < channels; c++)
                    peak = Math.Max(peak, Math.Abs(data[i + c]));

                // Keep the loudest peak from the delayed frame through the incoming frame.
                int capacity = delay.maxima.Length;
                if (delay.count > 0 && delay.dates[delay.head] < delay.frame - delay.frames)
                {
                    delay.head = (delay.head + 1) % capacity;
                    delay.count--;
                }
                while (delay.count > 0)
                {
                    int tail = (delay.head + delay.count - 1) % capacity;
                    if (delay.maxima[tail] > peak)
                        break;
                    delay.count--;
                }
                int next = (delay.head + delay.count) % capacity;
                delay.maxima[next] = peak;
                delay.dates[next] = delay.frame++;
                delay.count++;
                float limit = ceiling / delay.maxima[delay.head];
                delay.gain = Math.Min(limit, delay.gain + (1 - delay.gain) * delay.release);

                int offset = delay.index * channels;
                for (int c = 0; c < channels; c++)
                {
                    float input = data[i + c];
                    data[i + c] = delay.samples[offset + c] * delay.gain;
                    delay.samples[offset + c] = input;
                }
                if (++delay.index == delay.frames)
                    delay.index = 0;
            }
        }
    }
}
