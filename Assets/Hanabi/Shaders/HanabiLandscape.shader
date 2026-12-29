Shader "Hidden/Hanabi/Landscape"
{
    Properties
    {
        _Hills("hills", 2D) = "black" {}
        _Shore("shore", 2D) = "black" {}
        _ShoreLights("shore_lights", 2D) = "black" {}
        _Bank("bank", 2D) = "black" {}
        _ReedsLeft("reeds_left", 2D) = "black" {}
        _ReedsRight("reeds_right", 2D) = "black" {}
        _Body("figure_body", 2D) = "black" {}
        _Head("figure_head", 2D) = "black" {}
        _Arm("figure_arm", 2D) = "black" {}
        _Props("props", 2D) = "black" {}
        _Duck("duck", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "HanabiCommon.hlsl"

        Texture2D _Source, _Bloom, _Smoke, _Reflection;
        Texture2D _Hills, _Shore, _ShoreLights, _Bank, _ReedsLeft, _ReedsRight;
        Texture2D _Body, _Head, _Arm, _Props, _Duck;
        SamplerState hanabi_linear_clamp_sampler;
        #define READ(tex, uv) tex.SampleLevel(hanabi_linear_clamp_sampler, uv, 0)
        float2 _Texel;
        float _TopOrigin, _WaterOnly, _HasReflection, _HasFire;
        float4 _CameraMotion, _Figure;
        float _Angle, _Runner;

        struct Screen
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        Screen Full(uint id : SV_VertexID)
        {
            Screen o;
            o.uv = float2((id << 1) & 2, id & 2);
            o.positionCS = ClipUV(o.uv);
            return o;
        }

        Screen CameraVertex(uint id : SV_VertexID)
        {
            Screen o = Full(id);
            if (_TopOrigin > 0) o.positionCS.y = -o.positionCS.y;
            return o;
        }

        float4 Filter4(float2 uv, float2 d)
        {
            float2 other = float2(d.x, -d.y);
            return .25 * (READ(_Source, uv + d) + READ(_Source, uv - d)
                        + READ(_Source, uv + other) + READ(_Source, uv - other));
        }

        float4 Down(Screen i) : SV_Target
        {
            return Filter4(i.uv, .65 * _Texel);
        }

        float4 Up(Screen i) : SV_Target
        {
            return .86 * Filter4(i.uv, .5 * _Texel);
        }

        float3 Over(float3 background, float4 layer)
        {
            return lerp(background, layer.rgb, layer.a);
        }

        // _Event.x follows NightDetail. Only one detail can be active at a time.
        float4 _Event; // kind, seconds since start, variation, unused
        float4 _Stillness; // staggered light hush, forward lean
        float4 _Fireflies[8];

        float3 PassingLights(float2 p)
        {
            float t = _Event.y, r = _Event.z;
            if (_Event.x == 2)
            {
                float2 head = float2((r - .5) * _View.x * .48, 83 + r * 9) + float2(38, -16) * t;
                float2 d = p - head;
                float trail = -dot(d, float2(.9216, -.3881));
                float thin = abs(dot(d, float2(.3881, .9216)));
                float fade = smoothstep(0, .25, t) * (1 - smoothstep(.36, .7, t));
                return float3(.54, .75, .94) * fade * saturate(1 - thin / max(.07, 90 * _View.w))
                     * saturate(1 - trail / 11) * smoothstep(-.24, 0, trail);
            }
            if (_Event.x == 3)
            {
                float2 d = p - float2((t / 40 - .5) * (_View.x + 4), 63 + 16 * r + t * .08);
                float beat = cos(t * 4.1);
                float2 blink = lerp(.55 + .45 * float2(beat, -beat), .6, _Reduce);
                float2 red = d + float2(.29, 0);
                float2 white = d - float2(.29, 0);
                return float3(.94, .044, .02) * blink.x * exp(-64 * dot(red, red))
                     + float3(.55, .7, .84) * blink.y * exp(-85 * dot(white, white));
            }
            return 0;
        }

        float3 Starlight(float2 p, float veil, float cloud)
        {
            // One jittered star per cell, with a denser diagonal band of fine stars.
            float band = p.y - 76 - .32 * p.x;
            float mist = exp(-.009 * band * band);
            float dust = saturate((.76 - cloud) * 1.8);
            float3 glow = float3(.005, .007, .014) * mist * (.26 + .95 * dust * dust);
            float2 field = p * .32;
            float2 cell = floor(field);
            float mag = Hash(cell + 47);
            [branch] if (mag > .80 - .38 * mist)
            {
                float2 offset = float2(Hash(cell), Hash(cell - 91));
                float2 delta = (frac(field) - .12 - .76 * offset) / .32;
                float radius = .034 + .116 * pow(mag, 24);
                float aa = 60 * _View.w;
                float d = length(delta);
                float core = 1 - smoothstep(radius - aa, radius + aa, d);
                float pulse = .81 + (.19 - .13 * _Reduce) * sin(_Night.x * (.54 + offset.y) + mag * 313);
                float3 color = lerp(float3(.43, .65, 1), float3(1, .97, .87), smoothstep(.1, .68, offset.x));
                color = lerp(color, float3(1, .61, .33), smoothstep(.86, 1, offset.x));
                glow += color * pulse * (.18 + .95 * pow(mag, 8)) * (core + .12 * exp(-38 * dot(delta, delta)));
            }
            return glow * (1 - .83 * veil) * (1 + .7 * smoothstep(.90, 1, _Night.y));
        }

        float3 Moon(float2 p)
        {
            float2 d = p - float2(min(.34 * _View.x, 92), 84);
            float r2 = dot(d, d);
            if (r2 > 625) return 0;
            float3 light = float3(.019, .024, .033) * exp(-.012 * r2);
            if (r2 < 32)
            {
                float aa = 65 * _View.w;
                float rim = 1 - smoothstep(2.34 - aa, 2.34 + aa, length(d));
                float cut = smoothstep(2.42 - aa, 2.42 + aa, length(d - float2(-.78, .55)));
                light += float3(1.82, 1.72, 1.31) * rim * cut;
                light += float3(.06, .058, .042) * exp(-.26 * r2);
            }
            return light;
        }

        float CloudNoise(float2 q)
        {
            int2 cell = (int2)floor(q);
            float2 f = frac(q);
            f = f * f * (3 - 2 * f);
            precise float2 a = float2(cell);
            precise float2 b = float2(cell + int2(1, 0));
            precise float2 c = float2(cell + int2(0, 1));
            precise float2 d = float2(cell + int2(1, 1));
            precise float value = lerp(lerp(Hash(a), Hash(b), f.x), lerp(Hash(c), Hash(d), f.x), f.y);
            return value;
        }

        float3 Sky(float2 p, float3 lightColor, float broad)
        {
            float air = saturate((100 - p.y) / 72);
            air *= air;
            float3 night = lerp(float3(.0012, .0031, .0087), float3(.022, .058, .101), air);
            night += float3(.011, .009, .002) * air * air;
            night *= 1 - .25 * smoothstep(.9, 1, _Night.y);
            float3 morning = lerp(float3(.097, .19, .31), float3(1.48, .44, .2), air);
            morning += float3(.35, .14, .16) * exp(-64 * (air - .65) * (air - .65));

            float2 q = (p - float2(_Night.x * .7 * _Night.z, 0)) * float2(.036, .19) + 17;
            float cloud = CloudNoise(q) * .57 + CloudNoise(q * 2.11) * .28 + CloudNoise(q * 4.3) * .15;
            float veil = smoothstep(.51, .83, cloud);
            float3 c = lerp(night, morning, _Night.w);
            c += lerp(float3(.0017, .0037, .006), float3(.36, .15, .09), _Night.w) * veil;
            // Keep broad, overlapping shell lights out of the neutral sky gradient.
            float3 airLight = lightColor * float3(.001, .00055, .00024);
            float3 backlight = airLight + lightColor * float3(.026, .014, .006) * veil;
            c += lerp(lightColor * (.006 + .105 * veil), backlight, broad);

            c += (Starlight(p, veil, cloud) + Moon(p) * (1 - .58 * veil) + PassingLights(p)) * (1 - _Night.w);
            if (p.y < 58)
            {
                float4 hills = READ(_Hills, float2(p.x / 240 + .5, (p.y - WATER_LINE) / 30));
                hills.rgb = lerp(1.46 * hills.rgb, hills.rgb * float3(1.8, 1.35, 1.1) + float3(.11, .054, .058), _Night.w);
                hills.rgb += .018 * lightColor;
                c = Over(c, hills);
            }
            return c;
        }

        float3 Train(float3 c, float2 p)
        {
            if (_Event.x != 1 || p.y < 36.68 || p.y > 38.6 || p.x < 0 || p.x > 42) return c;
            // Four cars travel behind the truss. Fade at the two abutments.
            float route = _Event.z < .5 ? p.x : 42 - p.x;
            float back = _Event.y * (62.0 / 18) - route;
            if (back < 0 || back >= 20) return c;
            float u = frac(back * .2) * 5;
            float y = p.y - 36.69;
            float edge = smoothstep(0, 1.3, min(route, 42 - route));
            float body = smoothstep(.04, .15, min(u, 5 - u)) * (1 - smoothstep(1.32, 1.46, y));
            float window = 1 - smoothstep(.12, .22, abs(frac(u * 1.6) - .5) * .625);
            window *= 1 - smoothstep(.19, .29, abs(y - .83));
            float3 warm = float3(.95, .52, .16) * (.55 + .45 * Hash(float2(floor(back * 1.6), 27)));
            return lerp(c, float3(.012, .018, .026) + warm * window * (1 - smoothstep(.45, .7, _Stillness.x)), edge * body);
        }

        float3 Shore(float3 c, float2 p, float3 lightColor)
        {
            float2 uv = float2(.5 + p.x / 240, (p.y - WATER_LINE) / 15);
            float4 town = READ(_Shore, uv);
            town.rgb = town.rgb * (1.4 + _Night.w * .4) + .009 * lightColor;
            c = Over(Train(c, p), town);
            if (p.y > 37.6) return c;

            // Separate the row of paper lanterns, house windows, street lights and bridge beacons.
            float4 lamps = READ(_ShoreLights, uv);
            float2 d = float2(.12 / 240, .12 / 15);
            float4 halo = READ(_ShoreLights, uv + d) + READ(_ShoreLights, uv - d)
                        + READ(_ShoreLights, uv + float2(-d.x, d.y)) + READ(_ShoreLights, uv + float2(d.x, -d.y));
            if (_Event.x == 4)
            {
                // Window of the dark house just left of the launch point.
                float2 delta = abs(p - float2(-11.6, 30.52));
                float bulb = 1 - smoothstep(-.05, .05, max(delta.x - .21, delta.y - .16));
                float on = smoothstep(0, 1, _Event.y) * (1 - smoothstep(23, 24, _Event.y));
                lamps += float4(1, .57, .23, 1) * bulb * on;
            }
            if (lamps.a + halo.a < .001) return c;
            float group = floor(p.x + .5);
            if (p.x > -10.41 && p.x < -.59 && p.y > 31.55)
                group = round((p.x + 10) * (11.0 / 9)) + 200;
            float seed = Hash(float2(group, p.y < 31.55 ? 17 : 31));
            float fade = lerp(.036, .068, _Reduce);
            float start = .49 + (.21 - fade) * seed;
            float lit = 1 - smoothstep(start, start + fade, _Stillness.x);
            if (p.y > 36.48 && (abs(p.x - 13) < .6 || abs(p.x - 28) < .6)) lit = 1;
            float power = lit * (1 - _Night.w) * (.96 + .04 * sin(_Night.x * .82 + seed * 92));
            return c + power * (lamps.rgb * lamps.a * 1.7 + .064 * halo.rgb * halo.a);
        }

        float3 Jump(float2 p)
        {
            float t = _Event.y;
            float2 q = p - float2((.12 + .17 * _Event.z) * _View.x, 23.2);
            if (abs(q.x) > 8 || abs(q.y) > 3) return 0;
            float u = saturate(t / .62);
            float2 d = q - float2(2.5 * (u - 1), 7 * u * (1 - u));
            float2 axis = normalize(float2(2.5, 7 * (1 - 2 * u)));
            float2 fish = float2(dot(d, axis), dot(d, float2(-axis.y, axis.x))) / float2(.57, .18);
            float body = (1 - smoothstep(.65, 1, length(fish))) * (1 - smoothstep(.51, .62, t));
            float age = max(0, t - .62);
            float radius = length(q * float2(1, 4));
            float ring = abs(radius - 3.1 * age);
            float rim = (1 - smoothstep(.05, .24, ring)) * smoothstep(0, .23, age) * (1 - smoothstep(.3, 2.38, age));
            return float3(.085, .17, .23) * (body + rim);
        }

        float4 Upper(Screen i) : SV_Target
        {
            float2 p = (i.uv - float2(.5, 0)) * float2(_View.x, 100);
            if (p.y < WATER_LINE) return 0;
            float broad;
            float3 lightColor = Illumination(p, broad);
            float3 c = 0;
            if (_WaterOnly == 0) c = Sky(p, lightColor, broad);
            if (_HasFire > 0)
            {
                float2 uv = i.uv * float2(1, .8);
                float4 smoke = READ(_Smoke, uv);
                c = c * exp(-.65 * smoke.a) + smoke.rgb;
                c += READ(_Source, uv).rgb + .37 * READ(_Bloom, uv).rgb;
            }
            if (_WaterOnly == 0 && p.y < 43) c = Shore(c, p, lightColor);
            return float4(c, 1);
        }

        float3 River(float2 p)
        {
            float depth = saturate((WATER_LINE - p.y) / 17);
            float calm = smoothstep(.81, .92, _Night.y);
            float t = _Night.x;
            float2 wave = float2(p.x / (1.3 + 5 * depth), 23 * log(1 + WATER_LINE - p.y));
            float chop = Noise(wave + float2(-.67, 1.4) * t);
            float small = Noise(wave * 2.32 + float2(.2, -1.7) * t);
            float ripple = .71 * chop + .29 * small;
            float streak = smoothstep(.29, .73, ripple);
            float x = p.x + (ripple - .5) * (1.1 + 13 * depth);
            float y = WATER_LINE + depth * 77 + (small - .5) * (1.5 + 17 * depth);
            x = lerp(x, p.x, calm);
            y = lerp(y, WATER_LINE + depth * 77, calm);
            streak = lerp(streak, .79, calm);
            float2 uv = WorldUV(float2(x, clamp(y, WATER_LINE + .05, 99.9)));
            float3 sky = READ(_Source, uv).rgb;
            float3 reflectedFire = 0;
            if (_HasReflection > 0)
                reflectedFire = READ(_Reflection, uv).rgb * (.86 + 1.52 * streak) * (1 - .16 * depth);
            float3 ink = lerp(float3(.0018, .0051, .014), float3(.065, .10, .16), _Night.w);
            float3 splash = 0;
            [branch] if (_Event.x == 5) splash = Jump(p);
            return splash + reflectedFire + ink + sky * (.11 + .63 * streak) * (1 - depth * .29)
                 + float3(.001, .0035, .006) * streak;
        }

        float2 Rotate(float2 p, float angle)
        {
            float sn, cs;
            sincos(angle, sn, cs);
            return float2(cs * p.x - sn * p.y, sn * p.x + cs * p.y);
        }

        float2 CameraPoint(float2 uv)
        {
            float2 p = (uv - .5) * float2(_View.x, 100) / max(.01, _CameraMotion.x)
                     + float2(0, 50) + _CameraMotion.yz;
            if (_CameraMotion.w > 0)
            {
                float2 center = float2(0, 60);
                float2 q = p - center;
                float angle = atan2(q.y, q.x + .000001) - _Angle;
                float wedge = PI / 3;
                // Alternate six mirrored sectors. The source sector looks down
                // towards the seated figure on the left bank.
                float folded = -abs(frac(angle / (2 * wedge)) * 2 - 1) * wedge;
                float2 mapped = center + length(q) * float2(sin(folded), -cos(folded));
                p = lerp(p, mapped, _CameraMotion.w);
            }
            return p;
        }

        float3 Foreground(float3 c, Texture2D art, float2 uv, float2 p, float2 size, float angle)
        {
            if (any(uv < 0) || any(uv > 1)) return c;
            float4 paint = READ(art, uv);
            if (paint.a < .001) return c;
            float3 lit = paint.rgb * lerp(float3(.22, .32, .41), float3(.76, .57, .48), _Night.w);
            if (size.y >= 30)
                lit += float3(.0014, .0056, .0071) * (.38 + .62 * saturate(p.y / 16)) * (1 - _Night.w);
            float2 d = max(.14, 135 * _View.w) / size;
            [branch] if (_LightCount > 0 && all(uv > d) && all(uv < 1 - d))
            {
                float2 dx = float2(d.x, 0), dy = float2(0, d.y);
                float2 gradient = float2(READ(art, uv - dx).a - READ(art, uv + dx).a,
                                         READ(art, uv - dy).a - READ(art, uv + dy).a);
                // Average the diagonal taps as well so subpixel blades catch a continuous rim.
                if (size.y > 30)
                {
                    float a = READ(art, uv - dx - dy).a, b = READ(art, uv + dx - dy).a;
                    float c0 = READ(art, uv - dx + dy).a, e = READ(art, uv + dx + dy).a;
                    gradient = .5 * gradient + .25 * float2(a + c0 - b - e, a + b - c0 - e);
                }
                float2 normal = Rotate(gradient, angle);
                [loop] for (int j = 0; j < _LightCount; j++)
                {
                    float2 delta = _Lights[j].xy - p;
                    float d2 = max(.01, dot(delta, delta));
                    float facing = saturate(dot(normal, delta) * rsqrt(d2));
                    float3 incoming = _Tints[j].rgb * LightFalloff(delta, j);
                    lit += incoming * (.105 * paint.rgb + .46 * facing);
                }
            }
            return lerp(c, lit, paint.a);
        }

        float3 Sprite(float3 c, Texture2D art, float2 p, float2 bottomCenter, float2 size)
        {
            float2 uv = (p - bottomCenter) / size + float2(.5, 0);
            return Foreground(c, art, uv, p, size, 0);
        }

        float3 Hinged(float3 c, Texture2D art, float2 p, float2 pivot, float2 anchor, float size, float radians)
        {
            float2 uv = (Rotate(p - pivot, -radians) + anchor) / size;
            return Foreground(c, art, uv, p, size.xx, radians);
        }

        float3 Coil(float3 c, float2 q)
        {
            if (q.y < -1 || q.y > 10 || abs(q.x) > 5) return c;
            float t = _Night.x;
            float ember = .88 + .12 * sin(1.18 * t) * _Night.z;
            float d2 = dot(q, q);
            c += float3(1, .082, .009) * ember * (1.95 * exp(-86 * d2) + .11 * exp(-3.6 * d2));
            if (q.y < 0) return c;
            float curl = sin(q.y * 1.32 - t) * .21 + sin(.58 * q.y - .66 * t) * .34;
            float x = q.x - _Night.z * (curl + .18 * q.y) * saturate(q.y);
            float width = max(58 * _View.w, .052 + q.y * .021);
            float fog = exp(-x * x / (width * width)) * (1 - q.y * .1);
            return c + float3(.047, .059, .073) * fog;
        }

        float3 Fireflies(float3 c, float2 p)
        {
            if (p.y < 12 || p.y > 26) return c;
            int index = clamp((int)floor((.5 + p.x / _View.x) * 8), 0, 7);
            float3 fly = _Fireflies[index].xyz;
            float2 d = p - fly.xy;
            float d2 = dot(d, d);
            if (d2 > 5 || fly.z <= 0) return c;
            float core = 1 - smoothstep(.048, .18, sqrt(d2));
            return c + fly.z * (float3(1.16, 1.48, .26) * core + float3(.092, .14, .018) * exp(-1.84 * d2));
        }

        float3 NearBank(float3 c, float2 p)
        {
            bool portrait = _View.x < 100;
            float edge = _View.x * .5;
            if (p.y < 30)
                c = Sprite(c, _Bank, p, float2(0, 0), float2(240, 30));

            float x = portrait ? -9 : -18;
            float seat = 17 - 6 * smoothstep(-52, 60, x) + .19 * sin(x * .095) + .09 * cos(x * .17) - 1.15;
            float2 person = float2(x, seat);
            float2 props = person + float2(-14, .45);
            // Ground the silhouettes at the first painted pixels above the bottom padding.
            float2 bodyContact = (p - person - float2(0, 1)) / float2(6.5, .46);
            float2 propContact = (p - props - float2(0, .52)) / float2(8, .32);
            c *= 1 - .52 * exp(-2 * dot(bodyContact, bodyContact))
                   - .43 * exp(-2 * dot(propContact, propContact));
            float2 lean = float2(.82, -.13) * _Stillness.y;
            // Mask the detached alpha strip before both the fill and rim lighting.
            float3 withProps = Sprite(c, _Props, p, props, float2(16, 8));
            c = lerp(c, withProps, smoothstep(.32, .5, p.y - props.y));
            float3 withBody = Sprite(c, _Body, p - lean * saturate((p.y - seat) / 13.5), person, float2(16, 16));
            c = lerp(c, withBody, smoothstep(.4, .82, p.y - seat));

            float2 neck = person + lean + float2(-.25, 13.5);
            c = Hinged(c, _Head, p, neck, float2(4, 0), 8, -.25 * _Figure.x + .14 * _Figure.y);
            float2 shoulder = person + .8 * lean + float2(2.1, 11.25);
            // Let the perched spark shine in front of the opaque fan.
            float3 behindArm = c;
            c = Hinged(c, _Arm, p, shoulder, float2(100, 124) * (14.0 / 1024), 14, _Figure.z);
            float2 fan = float2(x + 9, 34);
            float glint = (1 - smoothstep(.36, .8, distance(p, fan))) * smoothstep(.35, 1, behindArm.r);
            c = lerp(c, max(c, behindArm), glint);
            c = Coil(c, p - (props + float2(-6.28, 2.36)));
            c = Fireflies(c, p);

            float scale = portrait ? .6 : 1;
            float2 size = float2(30, 60) * scale;
            if (p.y < size.y && abs(p.x) > edge - size.x - 2)
            {
                float sway = _Night.z * scale * (.93 * sin(_Night.x * 1.41 + p.x * .072)
                           + .41 * sin(_Night.x * 2.31 + p.x * .11));
                float shift = sway * (p.y / size.y) * (p.y / size.y);
                float2 uv = float2((edge + p.x - shift) / size.x, p.y / size.y);
                c = Foreground(c, _ReedsLeft, uv, p, size, 0);
                uv.x = 1 + (p.x - edge - shift) / size.x;
                c = Foreground(c, _ReedsRight, uv, p, size, 0);
            }
            return c;
        }

        // The fire layer sits behind the far shore, so the ground spinner is painted on the river itself.
        // _Runner is 0..1 over one lap that leaves at the right edge and returns from the left.
        float3 Runner(float3 c, float2 p)
        {
            if (_Runner < 0 || _Runner > 1 || p.y < 18 || p.y > 31) return c;
            float behind = frac(_Runner - p.x / _View.x);
            float d = (behind > .5 ? behind - 1 : behind) * _View.x;
            float hop = smoothstep(.93, 1, _Runner);
            float dy = p.y - lerp(23.4, 28.4, hop) - .16 * sin(_Runner * 170);
            float r2 = d * d + dy * dy;
            float r = sqrt(r2);
            float spin = pow(abs(cos(2.5 * atan2(dy, d) + _Runner * 150)), 14) * exp(-1.15 * r);
            float3 light = float3(2.6, 2.1, 1.2) * exp(-7 * r2) + float3(.34, .17, .05) * exp(-.3 * r2)
                         + float3(1.7, .92, .28) * spin;
            if (d > 0 && behind < _Runner)
            {
                float spread = .1 + .075 * d;
                light += float3(1.15, .5, .12) * exp(-.3 * d - dy * dy / (spread * spread));
                float2 cell = p * 3.2;
                float2 id = floor(cell);
                float2 q = frac(cell) - .5;
                float spark = step(.8, Hash(id + 17)) * exp(-26 * dot(q, q));
                float high = saturate(1 - abs(dy - .3) / (.6 + .22 * d));
                light += float3(1.5, .82, .26) * spark * high * exp(-.17 * d);
            }
            // A broken streak below the wheel ties it to the water.
            if (dy < 0)
                light += float3(.5, .27, .09) * exp(-.55 * d * d + .7 * dy) * (.55 + .45 * sin(p.y * 9 + p.x));
            return c + light;
        }

        float4 Final(Screen i) : SV_Target
        {
            float2 p = CameraPoint(i.uv);
            float3 c;
            [branch] if (p.y >= WATER_LINE)
                c = READ(_Source, WorldUV(p)).rgb;
            else
            {
                c = River(p);
                if (abs(p.x - _Figure.w) < 3.5)
                {
                    float bob = .12 * sin(_Night.x * 2.6);
                    c = Sprite(c, _Duck, p, float2(_Figure.w, 23 + bob), float2(6, 6));
                }
            }
            c = Runner(c, p);
            if (p.y < 60) c = NearBank(c, p);

            float peak = max(c.r, max(c.g, c.b));
            c *= (1 + .017 * peak) / (1 + peak);
            float2 v = i.uv * 2 - 1;
            c *= 1 - .075 * dot(v, v);
            float grain = frac(52.982 * frac(dot(i.positionCS.xy, float2(.06711056, .00583715)))) - .5;
            return float4(saturate(c + grain / 255), 1);
        }
        ENDHLSL
        Pass
        {
            Name "Down"
            HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Down
            ENDHLSL
        }
        Pass
        {
            Name "Up"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Up
            ENDHLSL
        }
        Pass
        {
            Name "Upper"
            HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Upper
            ENDHLSL
        }
        Pass
        {
            Name "Final"
            HLSLPROGRAM
            #pragma vertex CameraVertex
            #pragma fragment Final
            ENDHLSL
        }
    }
}
