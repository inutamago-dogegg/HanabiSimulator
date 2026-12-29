using System;
using System.Runtime.InteropServices;
using static System.MathF;

namespace Hanabi.Core
{
    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct StarInstance
    {
        // HLSL StructuredBuffer, 12 float4s, 192 bytes. Enum values are numeric floats.
        // float4 origin_depth_birth, velocity_drag_life, gravity_wind_size_seed;
        // float4 color0_change0, color1_change1, color2_brightness, trail_bright_strobe_flicker;
        // float4 motion_args_extra, center_halfWidth_sparkFall, sparkLife_spread_crackle_phase;
        // float4 ember_glow, target_duration_flags;
        // flags: 1 = drift down to the water, 2 = water pass only, 4 = synchronized strobe from duration.
        // 8 = four-shaku gold rain (sparkling tips and hot trails).
        public Float2 origin;
        public float depth, birth;
        public Float2 velocity;
        public float drag, life;
        public float gravity, wind, size, seed;
        public Rgb color0;
        public float change0;
        public Rgb color1;
        public float change1;
        public Rgb color2;
        public float brightness;
        public float trail, trailBright, strobeHz, flicker;
        public float motionId;
        public Float2 args;
        public float extra;
        public Float2 center;
        public float halfWidth, sparkFall;
        public float sparkLife, sparkSpread, crackle, phase;
        public Rgb ember;
        public float glow;
        public Float2 target;
        public float duration, flags;

        public const int Stride = 192;
        public Motion motion
        {
            get => (Motion)motionId;
            set => motionId = (float)value;
        }

        static float Smooth(float fraction)
        {
            float value = Math.Clamp(fraction, 0, 1);
            return value * value * (3 - 2 * value);
        }

        static float Reflect(float value, float span)
        {
            float wrapped = value - 2 * span * Floor(value / (2 * span));
            return span - Abs(wrapped - span);
        }

        public Float2 PositionAt(float age)
        {
            float time = Max(age, 0);
            float resistance = Max(drag, .0001f);
            var terminal = new Float2(wind, -gravity / resistance);
            float travel = (1 - Exp(-resistance * time)) / resistance;
            var position = origin + terminal * time + (velocity - terminal) * travel;
            var offset = position - center;
            float progress = time / Max(life, .001f);
            float envelope = Smooth(time * 3);
            float width = Max(.01f, halfWidth);
            switch (motion)
            {
                case Motion.Helix:
                    float swing = Sin(PI * progress);
                    position.x += args.x * Sin(args.y * time) * swing * swing;
                    position.y += extra * Sin(2 * args.y * time) * swing * swing;
                    break;
                case Motion.Bee:
                    float buzz = phase + args.y * time;
                    position.x += args.x * envelope * (Sin(buzz) + .43f * Sin(2.7f * buzz));
                    position.y += args.x * envelope * Sin(1.67f * buzz + phase);
                    if (extra > 0)
                        position += (target - position) * Smooth(time - extra + 1);
                    break;
                case Motion.Flutter:
                    position.x += args.x * Sin(args.y * time + phase) * envelope;
                    position.y += extra * Sin(args.y * 2 * time + phase) * envelope;
                    break;
                case Motion.Jellyfish:
                    float pulse = 6 * PI * progress;
                    position.x = center.x + offset.x * (1 - args.x * (.5f - .5f * Cos(pulse)));
                    position.y += args.y * (progress - Sin(pulse) / (6 * PI));
                    break;
                case Motion.Eye:
                case Motion.Pupil:
                    float open = Smooth(time / .65f) * (1 - Smooth((time - 5) / .9f));
                    open *= Smooth(Abs(time - 4.45f) / .17f);
                    position = center + velocity * (1 / resistance);
                    if (motion == Motion.Pupil)
                    {
                        float look = Smooth((time - .65f) / .45f) - 2 * Smooth((time - 1.65f) / .55f)
                            + Smooth((time - 2.8f) / .55f);
                        position.x += args.x * look;
                    }
                    position.y = center.y + (position.y - center.y) * open;
                    break;
                case Motion.LostStar:
                    float settle = Smooth((time - 16) / 4);
                    position.x += args.x * envelope * Sin(1.31f * time + phase);
                    position.y += args.y * envelope * Sin(.93f * time);
                    position += (target - position) * settle;
                    break;
                case Motion.EdgeBounce:
                    position.x = Reflect(position.x + width, 2 * width) - width;
                    position.y = Reflect(position.y, 100);
                    break;
                case Motion.WaterRunner:
                    float lap = progress + .5f;
                    position.x = 2 * width * (lap - Floor(lap) - .5f);
                    position.y = Scene.WaterLine + .35f * Sin(45 * time);
                    break;
                case Motion.Droop:
                    // args = onset and drop distance. Slightly different speeds loosen the tips.
                    float fallTime = Max(0, time - args.x);
                    float descent = fallTime / Max(.01f, life - args.x);
                    // The lower hemisphere falls first. Preserve the rounded top as the skirt opens.
                    float spread = args.y > 10 ? Math.Clamp(velocity.y / (resistance * Max(1, args.y)), -1, 1) : 0;
                    float skirt = 1 - .42f * spread * Smooth(fallTime / 2);
                    position.y -= args.y * Pow(descent, 1.4f) * (.86f + .28f * seed) * skirt;
                    position.x += extra * descent * Sin(phase + 1.7f * fallTime);
                    break;
                case Motion.TurnToFront:
                    position.x = center.x + offset.x * (.38f + .62f * Smooth(time / 2));
                    break;
            }
            // Flag bit 0 hands the shrunken outline to the floating sprite at the waterline.
            if (flags == 1)
            {
                float fall = Smooth((time - duration + 2) * .5f);
                position += ((target + offset * .35f) - position) * fall;
            }
            return position;
        }
    }
}
