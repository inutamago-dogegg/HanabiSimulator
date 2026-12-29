#ifndef HANABI_COMMON_INCLUDED
#define HANABI_COMMON_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

// Same value as Hanabi.Core.Scene.WaterLine.
#define WATER_LINE 28.0

// All transient images store world bottom at texture coordinate zero.
// The final attachment may instead be a native top-origin backbuffer.
float4 ClipUV(float2 uv)
{
    float2 clipXY = uv * 2 - 1;
#if UNITY_UV_STARTS_AT_TOP
    clipXY.y = -clipXY.y;
#endif
    return float4(clipXY, 0, 1);
}

float4 _View;  // world width, fire pixel height, output texel xy
float4 _Night; // world seconds, hush, wind, dawn
float _Reduce;
int _LightCount;
float4 _Lights[8], _Tints[8];

float2 WorldUV(float2 p)
{
    return float2(.5 + p.x / _View.x, p.y * .01);
}

float LightFalloff(float2 delta, int index)
{
    // The sustained glow sets the footprint, independent of the short opening flash.
    float power = _Lights[index].z;
    float glow = _Tints[index].w;
    if (_Lights[index].y == WATER_LINE && _Lights[index].w > 0 && glow > .2 && glow <= .45)
        power *= .2;
    float radius = 13 + 29 * smoothstep(.95, 1.65, glow) + 46 * smoothstep(1.65, 2.55, glow);
    // Bias the broad reflection of a big shell toward the bank.
    float lowerSky = smoothstep(1, 1.65, glow) * (1 - smoothstep(1.65, 2.55, glow));
    delta.y *= lerp(1, delta.y < 0 ? 1.85 : .78, lowerSky);
    float d2 = dot(delta, delta) / (radius * radius);
    return power / (1 + d2 * (1 + .7 * d2));
}

// Broad shells tint the air less than the ground. Collect their strength in the same loop.
float3 Illumination(float2 p, out float broad)
{
    broad = 0;
    float3 result = 0;
    [loop] for (int i = 0; i < _LightCount; i++)
    {
        float2 delta = _Lights[i].xy - p;
        result += _Tints[i].rgb * LightFalloff(delta, i);
        broad = max(broad, smoothstep(1.04, 1.55, _Tints[i].w));
    }
    return result;
}

float3 Illumination(float2 p)
{
    float broad;
    return Illumination(p, broad);
}

float Hash(float2 p)
{
    float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
}
#endif
