Shader "Hidden/Hanabi/Fire"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off
        Blend One One
        HLSLINCLUDE
        #pragma target 4.5
        #include "HanabiCommon.hlsl"
        #include "HanabiStar.hlsl"

        StructuredBuffer<Star> _Stars;
        float _PictureTime, _Drift;
        uint _Segments, _Sparks;
        float4 _Circle, _Tint;

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 local : TEXCOORD0;
            float3 energy : TEXCOORD1;
            float2 world : TEXCOORD2;
        };

        float2 Corner(uint id)
        {
            // Two triangles share the diagonal from bottom-right to top-left.
            uint index = id < 3 ? id : 6 - id;
            return float2(index & 1, index >> 1) * 2 - 1;
        }

        Varyings Output(float2 p, float2 local, float3 energy)
        {
            Varyings o;
            o.positionCS = ClipUV(WorldUV(p) * float2(1, .8));
            o.local = local;
            o.energy = energy;
            o.world = p;
            return o;
        }

        float3 ColorAt(Star s, float u)
        {
            float3 c = lerp(s.color0_change0.rgb, s.color1_change1.rgb, Smooth((u - s.color0_change0.w) * 22 + .5));
            return lerp(c, s.color2_brightness.rgb, Smooth((u - s.color1_change1.w) * 22 + .5));
        }

        float Intensity(Star s, float age)
        {
            float seed = s.gravity_wind_size_seed.w;
            float life = max(.001, s.velocity_drag_life.w);
            float fade = 1 - Smooth((age / life - .72) / .28);
            int motion = (int)s.motion_args_extra.x;
            if (motion == 2 && s.motion_args_extra.w > 0)
                fade = 1 - Smooth((age - life + .1) / .1);
            if (motion == 6)
                fade *= Smooth(age / .55) * Smooth(abs(age - 4.45) / .17) * (1 - Smooth((age - 5) / .75));
            bool lateStrobe = s.target_duration_flags.w == 4;
            if (lateStrobe)
                fade = 1 - Smooth((age - life + .2) / .2);
            float rise = Smooth(age / lerp(min(.065, .2 * life), .25, _Reduce));
            float frequency = s.trail_bright_strobe_flicker.z;
            float phase = s.sparkLife_spread_crackle_phase.w;
            float modulation = 1;
            if (frequency > 0 && (!lateStrobe || age >= s.target_duration_flags.z))
            {
                if (_Reduce > 0) frequency = min(3, frequency);
                float wave = .5 + .5 * cos(TWO_PI * frequency * age + phase);
                modulation = lerp(.06, 1, Smooth((wave - .44) * 2));
            }
            float variation = sin(phase + age * lerp(42 + seed * 19, 12, _Reduce));
            modulation *= 1 + variation * saturate(s.trail_bright_strobe_flicker.w) * lerp(.65, .14, _Reduce);
            float pop = s.sparkLife_spread_crackle_phase.z;
            if (pop > 0 && _Reduce == 0)
                modulation *= 1 + pop * 3 * step(.83, Hash(float2(floor(age * 24), seed)));
            float rim = 1 - saturate(s.origin_depth_birth.z * s.origin_depth_birth.z);
            return rise * fade * modulation * (.36 + .64 * rim * rim * rim)
                * (.55 + seed) * s.color2_brightness.w;
        }

        // Lift stars start at the water with positive vertical speed. Extinguish
        // their sparks and ribbons with the head at the beginning of the hang.
        float LiftFade(Star s, float age)
        {
            if (s.origin_depth_birth.y == WATER_LINE && s.velocity_drag_life.y > 0 && s.gravity_wind_size_seed.x > 0)
                return Smooth((s.velocity_drag_life.w - age) / .23);
            return 1;
        }

        Varyings Trail(uint id : SV_VertexID, uint instance : SV_InstanceID)
        {
            Star s = _Stars[instance];
            float age = _PictureTime - s.origin_depth_birth.w;
            float span = s.trail_bright_strobe_flicker.x;
            float life = s.velocity_drag_life.w;
            if (age <= 0 || age >= life + span || span <= 0) return (Varyings)0;

            float2 corner = Corner(id % 6);
            float from = min(age, life);
            float to = max(0, age - span);
            float dt = (from - to) / _Segments;
            float start = from - (id / 6) * dt;
            // WaterRunner teleports across the river. Never bridge the two edges.
            if ((int)s.motion_args_extra.x == 9 &&
                floor(start / life + .5) != floor((start - dt) / life + .5))
                return (Varyings)0;
            float t = start - (.5 + .5 * corner.y) * dt;
            float2 p = PositionAt(s, t);
            float2 tangent = PositionAt(s, t + max(dt * .4, .001)) - p;
            if ((int)s.motion_args_extra.x == 9)
                tangent.x += step(tangent.x, -s.center_halfWidth_sparkFall.z) * 2 * s.center_halfWidth_sparkFall.z;
            float2 normal = float2(-tangent.y, tangent.x) * rsqrt(max(1e-10, dot(tangent, tangent)));
            float heat = saturate(1 - (age - t) / span);
            float width = s.gravity_wind_size_seed.z * .25 * heat;
            float radius = max(.58 * _View.y, width);
            p += normal * radius * corner.x;
            float3 tip = ColorAt(s, t / max(.001, life));
            float3 tint = lerp(s.ember_glow.rgb, tip, heat * heat * heat);
            if (s.target_duration_flags.w == 8)
            {
                float3 gold = lerp(float3(1, .31, .035), float3(1, .67, .15), heat * heat);
                tint = lerp(s.ember_glow.rgb, gold, heat);
            }
            tint = lerp(tint, 1, .1 * Smooth((heat - .93) / .07));
            // Cut off the shared root as the shell opens. Slow falling threads keep their full width.
            float speed = length(s.velocity_drag_life.xy);
            // Reflected stars travel fast even while their low drag barely changes their speed.
            float shell = (int)s.motion_args_extra.x == 8 ? 0 : smoothstep(32, 60, speed);
            float root = 1 - Smooth((age - .15) * 5);
            float spread = smoothstep(.09, .58, t * s.velocity_drag_life.z);
            float weight = lerp(1, max(root, spread), shell);
            float power = Intensity(s, t) * s.trail_bright_strobe_flicker.y * heat * heat * width / radius;
            power *= weight * lerp(1, .62 * heat, shell * (1 - Smooth((t - 1.5) / 1.5)));
            return Output(p, float2(corner.x, 0), tint * power * LiftFade(s, age));
        }

        Varyings Head(uint id : SV_VertexID, uint instance : SV_InstanceID)
        {
            Star s = _Stars[instance];
            float age = _PictureTime - s.origin_depth_birth.w;
            float life = max(.001, s.velocity_drag_life.w);
            if (age <= 0 || age >= life) return (Varyings)0;
            float2 corner = Corner(id);
            float size = s.gravity_wind_size_seed.z * .61 * (1 - Smooth((age / life - .78) / .22));
            if (((int)s.motion_args_extra.x == 2 && s.motion_args_extra.w > 0) || s.target_duration_flags.w == 4)
                size = s.gravity_wind_size_seed.z * .61;
            float radius = max(1.1 * _View.y, size);
            float area = size / radius;
            float power = Intensity(s, age) * area * area;
            if (s.target_duration_flags.w == 8)
            {
                float glint = .5 + .5 * cos(s.sparkLife_spread_crackle_phase.w + age * (13 + 15 * s.gravity_wind_size_seed.w));
                power *= lerp(1, lerp(.2, 1.65, glint * glint), Smooth((age - 4) / 1.4) * (1 - _Reduce));
            }
            float3 tipColor = ColorAt(s, age / life);
            if (s.target_duration_flags.w == 8)
                tipColor = lerp(tipColor, float3(1, .96, .81), 1 - Smooth((age - 9) / 4));
            return Output(PositionAt(s, age) + corner * radius, corner, tipColor * power);
        }

        Varyings Spark(uint id : SV_VertexID, uint instance : SV_InstanceID)
        {
            Star s = _Stars[instance / _Sparks];
            float age = _PictureTime - s.origin_depth_birth.w;
            float life = s.sparkLife_spread_crackle_phase.x;
            if (age <= 0 || life <= 0 || age >= s.velocity_drag_life.w + life) return (Varyings)0;
            float2 key = float2(instance % _Sparks, s.gravity_wind_size_seed.w * 917);
            float cycle = age / life + Hash(key);
            float since = frac(cycle) * life;
            float emitted = age - since;
            if (emitted < 0 || emitted >= s.velocity_drag_life.w) return (Varyings)0;
            float2 p = PositionAt(s, emitted);
            float2 scatter = float2(Hash(key + floor(cycle) + 19), Hash(key + floor(cycle) + 67)) * 2 - 1;
            p += scatter * (since * s.sparkLife_spread_crackle_phase.y);
            p.y -= .5 * s.center_halfWidth_sparkFall.w * since * since;
            float heat = 1 - since / life;
            float size = s.gravity_wind_size_seed.z * .35 * heat;
            float radius = max(.9 * _View.y, size);
            float3 color = lerp(s.ember_glow.rgb, ColorAt(s, emitted / max(.001, s.velocity_drag_life.w)), heat * heat);
            if (length(s.velocity_drag_life.xy) > 32)
                color *= smoothstep(.035, .29, emitted);
            float2 corner = Corner(id);
            return Output(p + corner * radius, corner, color * (.15 * LiftFade(s, age) * Intensity(s, emitted) * heat * size / radius));
        }

        Varyings Circle(uint id : SV_VertexID)
        {
            float2 corner = Corner(id);
            return Output(_Circle.xy + corner * _Circle.z, corner, _Tint.rgb * _Circle.w);
        }

        Varyings Opening(uint id : SV_VertexID)
        {
            if (_Circle.z < 16.9 || _Reduce > 0) return Circle(id);
            float2 corner = Corner(id);
            float2 p = (corner + float2(0, 1)) * float2(.5 * _View.x, 62.5);
            return Output(p, (p - _Circle.xy) / _Circle.z, _Tint.rgb * _Circle.w);
        }

        bool IsSmokeRing()
        {
            float t = saturate(_Drift / 13);
            float ringRadius = lerp(.35, 2, sqrt(t));
            float ringDensity = .32 * (1 - t) * saturate(_Drift * 2);
            return abs(_Circle.z - ringRadius) < .0001 && abs(_Circle.w - ringDensity) < .0001;
        }

        Varyings SmokeVertex(uint id : SV_VertexID)
        {
            Varyings o = Circle(id);
            // The ring travels one screen width in its 13 s lifetime. Keep it in view
            // by removing most of that translation, preserving wind and radial expansion.
            if (IsSmokeRing())
            {
                o.world.x -= .72 * _View.x * saturate(_Drift / 13);
                o.positionCS = ClipUV(WorldUV(o.world) * float2(1, .8));
            }
            return o;
        }

        float4 Ribbon(Varyings i) : SV_Target
        {
            return float4(i.energy * exp(-3.2 * i.local.x * i.local.x), 0);
        }

        float4 Dot(Varyings i) : SV_Target
        {
            float r2 = dot(i.local, i.local);
            return float4(i.energy * exp(-4.5 * r2) + max(i.energy.r, max(i.energy.g, i.energy.b)) * exp(-23 * r2), 0);
        }

        float4 Flash(Varyings i) : SV_Target
        {
            float r2 = dot(i.local, i.local);
            float wash = _Circle.z >= 16.9 && _Reduce == 0 ? .36 * smoothstep(.14, .75, _Circle.w) : 0;
            return float4(i.energy * (wash + exp(-8 * r2) + 5 * exp(-120 * r2)), 0);
        }

        float4 Puff(Varyings i) : SV_Target
        {
            float2 q = i.local * 3 + float2(0, _Drift * .14);
            float grain = Noise(q) * .65 + Noise(q * 2.3) * .35;
            float fog = saturate(1 - dot(i.local, i.local)) * lerp(.25, 1, smoothstep(.19, .72, grain)) * _Circle.w;
            float broad;
            float3 light = Illumination(i.world, broad);
            float3 scatter = float3(.045, .073, .118) + .23 * light;
            if (broad > 0 && !IsSmokeRing())
                scatter = lerp(scatter, float3(.014, .004, .001) + .065 * light * float3(1, .49, .19), broad);
            return float4(scatter * fog, fog);
        }
        ENDHLSL
        Pass
        {
            Name "Trail"
            HLSLPROGRAM
            #pragma vertex Trail
            #pragma fragment Ribbon
            ENDHLSL
        }
        Pass
        {
            Name "Head"
            HLSLPROGRAM
            #pragma vertex Head
            #pragma fragment Dot
            ENDHLSL
        }
        Pass
        {
            Name "Sparks"
            HLSLPROGRAM
            #pragma vertex Spark
            #pragma fragment Dot
            ENDHLSL
        }
        Pass
        {
            Name "Flash"
            HLSLPROGRAM
            #pragma vertex Opening
            #pragma fragment Flash
            ENDHLSL
        }
        Pass
        {
            Name "Smoke"
            HLSLPROGRAM
            #pragma vertex SmokeVertex
            #pragma fragment Puff
            ENDHLSL
        }
    }
}
