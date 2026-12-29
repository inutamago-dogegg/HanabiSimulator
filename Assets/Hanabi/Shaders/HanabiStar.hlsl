#ifndef HANABI_STAR_INCLUDED
#define HANABI_STAR_INCLUDED


// StarInstance, 12 float4 lanes. Keep float2 and float3 inside their original
// lanes so Vulkan and D3D use the same offsets (including motionId as a float).
struct Star
{
    float4 origin_depth_birth;
    float4 velocity_drag_life;
    float4 gravity_wind_size_seed;
    float4 color0_change0;
    float4 color1_change1;
    float4 color2_brightness;
    float4 trail_bright_strobe_flicker;
    float4 motion_args_extra;
    float4 center_halfWidth_sparkFall;
    float4 sparkLife_spread_crackle_phase;
    float4 ember_glow;
    float4 target_duration_flags;
};

float Smooth(float fraction)
{
    float value = saturate(fraction);
    return value * value * (3 - 2 * value);
}

float Reflect(float value, float span)
{
    float wrapped = value - 2 * span * floor(value / (2 * span));
    return span - abs(wrapped - span);
}

float2 PositionAt(Star s, float age)
{
    float2 origin = s.origin_depth_birth.xy;
    float2 velocity = s.velocity_drag_life.xy;
    float drag = s.velocity_drag_life.z, life = s.velocity_drag_life.w;
    float gravity = s.gravity_wind_size_seed.x, wind = s.gravity_wind_size_seed.y;
    int motion = (int)s.motion_args_extra.x;
    float2 args = s.motion_args_extra.yz;
    float extra = s.motion_args_extra.w;
    float2 center = s.center_halfWidth_sparkFall.xy;
    float halfWidth = s.center_halfWidth_sparkFall.z;
    float phase = s.sparkLife_spread_crackle_phase.w;
    float2 target = s.target_duration_flags.xy;

    float time = max(age, 0);
    float resistance = max(drag, .0001);
    float2 terminal = float2(wind, -gravity / resistance);
    float travel = (1 - exp(-resistance * time)) / resistance;
    float2 position = origin + terminal * time + (velocity - terminal) * travel;
    float2 offset = position - center;
    float progress = time / max(life, .001);
    float envelope = Smooth(time * 3);
    float width = max(.01, halfWidth);
    switch (motion)
    {
        case 0: // Ballistic
            break;
        case 1: // Helix
            position.x += args.x * sin(args.y * time) * sin(PI * progress);
            position.y += extra * sin(2 * args.y * time) * sin(PI * progress);
            break;
        case 2: // Bee
        {
            float buzz = phase + args.y * time;
            position.x += args.x * envelope * (sin(buzz) + .43 * sin(2.7 * buzz));
            position.y += args.x * envelope * sin(1.67 * buzz + phase);
            if (extra > 0)
                position += (target - position) * Smooth(time - extra + 1);
            break;
        }
        case 3: // Flutter
            position.x += args.x * sin(args.y * time + phase) * envelope;
            position.y += extra * sin(args.y * 2 * time + phase) * envelope;
            break;
        case 4: // Jellyfish
        {
            float pulse = 6 * PI * progress;
            position.x = center.x + offset.x * (1 - args.x * (.5 - .5 * cos(pulse)));
            position.y += args.y * (progress - sin(pulse) / (6 * PI));
            break;
        }
        case 5: // Eye
        case 6: // Pupil
        {
            float aperture = Smooth(time / .65) * (1 - Smooth((time - 5) / .9));
            aperture *= Smooth(abs(time - 4.45) / .17);
            position = center + velocity / resistance;
            if (motion == 6)
            {
                float look = Smooth((time - .65) / .45) - 2 * Smooth((time - 1.65) / .55)
                    + Smooth((time - 2.8) / .55);
                position.x += args.x * look;
            }
            position.y = center.y + (position.y - center.y) * aperture;
            break;
        }
        case 7: // LostStar
        {
            float settle = Smooth((time - 16) / 4);
            position.x += args.x * envelope * sin(1.31 * time + phase);
            position.y += args.y * envelope * sin(.93 * time);
            position += (target - position) * settle;
            break;
        }
        case 8: // EdgeBounce
            position.x = Reflect(position.x + width, 2 * width) - width;
            position.y = Reflect(position.y, 100);
            break;
        case 9: // WaterRunner
        {
            float lap = progress + .5;
            position.x = 2 * width * (lap - floor(lap) - .5);
            position.y = WATER_LINE + .35 * sin(45 * time);
            break;
        }
        case 11: // Droop
        {
            float fallTime = max(0, time - args.x);
            float descent = fallTime / max(.01, life - args.x);
            float spread = args.y > 10 ? clamp(velocity.y / (resistance * max(1, args.y)), -1, 1) : 0;
            float skirt = 1 - .42 * spread * Smooth(fallTime / 2);
            position.y -= args.y * pow(descent, 1.4) * (.86 + .28 * s.gravity_wind_size_seed.w) * skirt;
            position.x += extra * descent * sin(phase + 1.7 * fallTime);
            break;
        }
        case 10: // TurnToFront
            position.x = center.x + offset.x * (.38 + .62 * Smooth(time / 2));
            break;
    }
    return position;
}
#endif
