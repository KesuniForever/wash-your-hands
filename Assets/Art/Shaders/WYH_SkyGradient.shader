// Painted gradient skybox for Wash Your Hands (art bible: painted, never a photo HDRI).
// Zenith -> horizon -> ground gradient, a horizon glow band (sodium light pollution at night),
// optional low-frequency cloud banding. Unlit, no textures, one pass: cheap on WebGL/Mobile.
// The horizon can follow the runtime fog colour (_FogMatch = 1) so distant fog melts into the sky.
// Technical-artist polish pass, 26 Nov 2026. Assign through RenderSettings.skybox (WorldGrade swaps it).
// 27 Nov 2026 (Khelda's playtest #2, "skybox ini ga realistis"): a moon with a misty halo, sparse
// stars that fade toward the lit horizon, and a fogged treeline (rain trees and a few coconut palms)
// standing on the horizon, all procedural. Each is off at strength 0, so day skies stay as they were.
Shader "WYH/Sky Gradient"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithColor ("Zenith Colour", Color) = (0.04, 0.07, 0.13, 1)
        _HorizonColor ("Horizon Colour", Color) = (0.24, 0.34, 0.45, 1)
        _GroundColor ("Ground Colour (below horizon)", Color) = (0.05, 0.06, 0.08, 1)
        _FogMatch ("Horizon Follows Fog Colour (0..1)", Range(0, 1)) = 0
        _HorizonHeight ("Horizon Height", Range(-0.3, 0.3)) = 0
        _SkyCurve ("Sky Curve (low = zenith colour sooner)", Range(0.1, 4)) = 0.6
        _GroundBlend ("Horizon Sharpness Below", Range(1, 60)) = 12

        [Header(Horizon Glow)]
        [HDR] _GlowColor ("Glow Colour", Color) = (0.93, 0.69, 0.36, 1)
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0
        _GlowHeight ("Glow Height (above horizon)", Range(-0.1, 0.4)) = 0.02
        _GlowWidth ("Glow Width", Range(0.01, 0.4)) = 0.07
        _GlowAzimuth ("Glow Direction (deg, 0 = +Z)", Range(0, 360)) = 0
        _GlowSpread ("Glow Spread (1 = all round)", Range(0, 1)) = 0.6

        [Header(Cloud Banding)]
        _CloudColor ("Cloud Colour", Color) = (0.2, 0.26, 0.34, 1)
        _CloudStrength ("Cloud Strength", Range(0, 1)) = 0
        _CloudScale ("Cloud Scale", Range(0.25, 4)) = 1.5
        _CloudStretch ("Band Stretch (flatter bands)", Range(1, 8)) = 4
        _CloudSpeed ("Drift Speed (turns per second)", Range(0, 0.01)) = 0.0005

        [Header(Moon)]
        _MoonStrength ("Moon Strength (0 = no moon)", Range(0, 3)) = 0
        _MoonColor ("Moon Colour", Color) = (0.84, 0.85, 0.80, 1)
        _MoonAzimuth ("Moon Direction (deg, 0 = +Z)", Range(0, 360)) = 160
        _MoonElevation ("Moon Elevation (deg)", Range(0, 89)) = 24
        _MoonSize ("Moon Radius (deg)", Range(0.3, 6)) = 1.6
        _MoonPhase ("Moon Phase (0 = full, 1 = new)", Range(0, 1)) = 0.2
        _MoonLitSide ("Lit Side (deg round the disc)", Range(0, 360)) = 60
        _MoonMaria ("Surface Patches", Range(0, 1)) = 0.35
        [HDR] _MoonHaloColor ("Halo Colour", Color) = (0.55, 0.57, 0.52, 1)
        _MoonHalo ("Halo Strength", Range(0, 2)) = 0.35
        _MoonHaloSize ("Halo Size (deg)", Range(0.5, 30)) = 7

        [Header(Stars)]
        _StarStrength ("Star Strength (0 = no stars)", Range(0, 3)) = 0
        _StarColor ("Star Colour", Color) = (0.85, 0.88, 0.9, 1)
        _StarDensity ("Star Density (share of 1 deg cells)", Range(0, 0.3)) = 0.05
        _StarSize ("Star Size (deg)", Range(0.02, 0.3)) = 0.09
        _StarFadeLow ("Stars Start Above (sine of elevation)", Range(0, 0.6)) = 0.08
        _StarFadeHigh ("Stars Full Above (sine of elevation)", Range(0.05, 1)) = 0.45
        _StarTwinkle ("Twinkle", Range(0, 1)) = 0.3

        [Header(Treeline)]
        _TreeStrength ("Treeline Strength (0 = no trees)", Range(0, 1)) = 0
        _TreeColor ("Tree Colour", Color) = (0.045, 0.05, 0.045, 1)
        _TreeFogFar ("Far Trees Fog", Range(0, 1)) = 0.65
        _TreeFogNear ("Near Trees Fog", Range(0, 1)) = 0.4
        _TreeHeight ("Tree Height (deg)", Range(0.5, 15)) = 5
        _TreeSeed ("Seed", Range(0, 100)) = 7
        _PalmChance ("Palm Chance", Range(0, 1)) = 0.18

        [Header(Output)]
        _Exposure ("Exposure (linear multiplier)", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "SkyGradient"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _GlowColor;
                half4 _CloudColor;
                half4 _MoonColor;
                half4 _MoonHaloColor;
                half4 _StarColor;
                half4 _TreeColor;
                float _FogMatch;
                float _HorizonHeight;
                float _SkyCurve;
                float _GroundBlend;
                float _GlowStrength;
                float _GlowHeight;
                float _GlowWidth;
                float _GlowAzimuth;
                float _GlowSpread;
                float _CloudStrength;
                float _CloudScale;
                float _CloudStretch;
                float _CloudSpeed;
                float _MoonStrength;
                float _MoonAzimuth;
                float _MoonElevation;
                float _MoonSize;
                float _MoonPhase;
                float _MoonLitSide;
                float _MoonMaria;
                float _MoonHalo;
                float _MoonHaloSize;
                float _StarStrength;
                float _StarDensity;
                float _StarSize;
                float _StarFadeLow;
                float _StarFadeHigh;
                float _StarTwinkle;
                float _TreeStrength;
                float _TreeFogFar;
                float _TreeFogNear;
                float _TreeHeight;
                float _TreeSeed;
                float _PalmChance;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;   // skybox mesh is centred on the camera
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Value noise that wraps every `period` cells along x, so it has no seam all round the sky.
            float WrappedNoise(float2 p, float period)
            {
                float2 i = floor(p);
            #if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU)
                // WebGL: the same value as frac(p). With frac(), the two scrub-band calls (seed and
                // seed + 3.0) fold into one two-component frac of the _TreeSeed uniform, which the GLSL
                // translator writes as "x.yw = fract(_TreeSeed);" and the browser rejects, so the whole
                // sky failed to compile (release 1.0.0 WebGL smoke test, 30 Nov 2026).
                float2 f = p - i;
            #else
                float2 f = frac(p);
            #endif
                float2 u = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (x0 + 1.0) - period * floor((x0 + 1.0) / period);
                float a = Hash21(float2(x0, i.y));
                float b = Hash21(float2(x1, i.y));
                float c = Hash21(float2(x0, i.y + 1.0));
                float d = Hash21(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Plain value noise (no wrap), for shapes that sit in one place of the sky.
            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float3 DirFromAngles(float azimuthDeg, float elevationDeg)
            {
                float sa, ca, se, ce;
                sincos(radians(azimuthDeg), sa, ca);
                sincos(radians(elevationDeg), se, ce);
                return float3(sa * ce, se, ca * ce);
            }

            // Signed distance in degrees (negative inside) to one row of tree silhouettes standing on the
            // horizon. azDeg runs 0..360 round the sky, ed is the elevation in degrees. `cells` trees fit
            // round the sky; each cell may hold a rain tree (three lumpy crowns on a trunk) or a coconut palm.
            // `scrub` > 0 adds a continuous low canopy band under them (far kampung trees).
            float TreeRow(float azDeg, float ed, float cells, float heightDeg, float seed, float keep, float palmChance, float scrub)
            {
                float cellDeg = 360.0 / cells;
                float x = azDeg / cellDeg;
                float i0 = floor(x);
                float sd = 1e3;
                if (scrub > 0.0)
                {
                    float a01 = azDeg / 360.0;
                    float band = heightDeg * scrub * (0.55 + 0.5 * WrappedNoise(float2(a01 * 48.0, seed), 48.0)
                                                     + 0.25 * WrappedNoise(float2(a01 * 170.0, seed + 3.0), 170.0));
                    sd = ed - band;
                }

                [unroll]
                for (int k = -2; k <= 2; k++)
                {
                    float ci = i0 + k;
                    float cw = ci - cells * floor(ci / cells);   // the same tree on both sides of the seam
                    float h1 = Hash21(float2(cw, seed));
                    if (h1 > keep) continue;                    // a gap in the row
                    float h2 = Hash21(float2(cw, seed + 1.3));
                    float h3 = Hash21(float2(cw, seed + 2.7));
                    float cx = (ci + 0.5 + (h2 - 0.5) * 0.8) * cellDeg;
                    float dx = azDeg - cx;
                    float top = heightDeg * lerp(0.55, 1.15, h3);
                    if (abs(dx) > top) continue;

                    if (Hash21(float2(cw, seed + 9.1)) < palmChance)
                    {
                        // Coconut palm: a thin leaning trunk and a crown of drooping fronds.
                        top *= 1.25;
                        float lean = (h2 - 0.5) * 0.3 * top;
                        float t = saturate(ed / top);
                        float tx = dx - lean * t * t;
                        float trunk = max(abs(tx) - top * (0.018 + 0.012 * (1.0 - t)), ed - top);
                        float2 q = float2(dx - lean, ed - top);
                        float th = atan2(q.y, q.x);
                        // Fronds arch out and hang: short ones upward, long ones sideways and down.
                        float spikes = pow(abs(cos(th * 3.5 + h3 * 6.0)), 10.0);
                        float hang = lerp(0.35, 1.0, saturate(1.0 - sin(th)));
                        float frond = top * 0.34 * (0.22 + 0.78 * spikes) * hang;
                        float crown = (length(q) - frond) * 0.6;
                        sd = min(sd, min(trunk, crown));
                    }
                    else
                    {
                        // Rain tree: a broad lumpy crown on a short trunk.
                        float r = top * lerp(0.32, 0.45, h2);
                        float cy = top - r;
                        float d1 = length(float2(dx, ed - cy)) - r;
                        float d2 = length(float2(dx + r * 0.6, ed - (cy - r * 0.25))) - r * 0.7;
                        float d3 = length(float2(dx - r * 0.65, ed - (cy - r * 0.2))) - r * 0.72;
                        float crown = min(d1, min(d2, d3));
                        crown += (Noise2(float2(dx, ed) * (3.0 / r) + cw * 7.3) - 0.5) * r * 0.3;
                        float trunk = max(abs(dx) - r * 0.12, ed - cy);
                        sd = min(sd, min(crown, trunk));
                    }
                }
                return sd;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float y = dir.y - _HorizonHeight;

                // Gradient: horizon (optionally the live fog colour) up to zenith, down to ground.
                float3 horizon = lerp(_HorizonColor.rgb, unity_FogColor.rgb, _FogMatch);
                float3 col = lerp(horizon, _ZenithColor.rgb, pow(saturate(y), _SkyCurve));
                col = lerp(col, _GroundColor.rgb, saturate(-y * _GroundBlend));

                // Low-frequency cloud banding: wide in azimuth, thin in elevation, strongest just above the horizon.
                float azimuth01 = atan2(dir.x, dir.z) * (0.5 / PI) + 0.5;
                float period = max(1.0, round(8.0 * _CloudScale));
                float2 cloudUV = float2((azimuth01 + _Time.y * _CloudSpeed) * period, y * _CloudScale * _CloudStretch * 2.0);
                float n = 0.65 * WrappedNoise(cloudUV, period) + 0.35 * WrappedNoise(cloudUV * float2(2.0, 2.1) + float2(0.0, 3.7), period * 2.0);
                float band = smoothstep(0.45, 0.8, n) * saturate(y * 6.0) * (1.0 - saturate(y * 1.6));
                float veil = band * _CloudStrength;
                col = lerp(col, _CloudColor.rgb, veil);

                // Horizon glow band (sodium light pollution), optionally weighted toward one direction.
                float g = (y - _GlowHeight) / _GlowWidth;
                float glow = exp(-g * g);
                float s, c;
                sincos(radians(_GlowAzimuth), s, c);
                float2 flatDir = normalize(dir.xz + 1e-5);
                float facing = dot(flatDir, float2(s, c)) * 0.5 + 0.5;
                col += _GlowColor.rgb * (glow * lerp(facing * facing, 1.0, _GlowSpread) * _GlowStrength);

                // Elevation in degrees, and one pixel's size in degrees (from elevation only: azimuth
                // jumps at the seam behind the player, so its derivative would draw a line there).
                float ed = degrees(asin(clamp(y, -1.0, 1.0)));
                float pixelDeg = max(fwidth(ed), 1e-4);

                // Moon: a lit sphere (phase), faint surface patches, limb darkening, and a misty halo.
                float halo = 0.0;
                if (_MoonStrength > 0.0)
                {
                    float3 md = DirFromAngles(_MoonAzimuth, _MoonElevation);
                    float3 mr = normalize(cross(float3(0.0, 1.0, 0.0), md));
                    float3 mu = cross(md, mr);
                    float angDeg = degrees(2.0 * asin(saturate(0.5 * length(dir - md))));
                    float2 muv = float2(dot(dir, mr), dot(dir, mu)) / sin(radians(_MoonSize));
                    float disc = saturate((_MoonSize - angDeg) / pixelDeg + 0.5);
                    float3 nrm = float3(muv, sqrt(saturate(1.0 - dot(muv, muv))));
                    float ls, lc;
                    sincos(radians(_MoonLitSide), ls, lc);
                    float phase = _MoonPhase * PI;
                    float3 sun = float3(ls * sin(phase), lc * sin(phase), cos(phase));
                    float lit = smoothstep(-0.06, 0.1, dot(nrm, sun));
                    float m = 0.6 * Noise2(muv * 2.2 + 3.1) + 0.4 * Noise2(muv * 5.0 + 11.7);
                    float3 face = _MoonColor.rgb * (1.0 - _MoonMaria * smoothstep(0.45, 0.75, m)) * lerp(0.72, 1.0, nrm.z) * _MoonStrength;
                    face = lerp(face, _CloudColor.rgb, saturate(veil * 1.5));
                    float3 moon = lerp(col * 0.92, face, lit);
                    halo = (exp(-angDeg / _MoonHaloSize) * 0.7 + exp(-angDeg / (_MoonHaloSize * 4.0)) * 0.3)
                           * _MoonHalo * lerp(1.0, 0.3, _MoonPhase) * saturate(_MoonStrength);
                    col += _MoonHaloColor.rgb * halo * (1.0 - disc);
                    col = lerp(col, moon, disc * saturate(_MoonStrength * 4.0));
                }

                // Stars on rings one degree tall, each ring cut into cells about one degree wide, so they
                // spread evenly up to the zenith. Few, mostly faint (city light), none near the horizon.
                if (_StarStrength > 0.0 && y > _StarFadeLow)
                {
                    float ev = ed + 90.0;
                    float ring = floor(ev);
                    float cellsInRing = max(3.0, floor(360.0 * cos(radians(ring + 0.5 - 90.0))));
                    float a = azimuth01 * cellsInRing;
                    float2 id = float2(floor(a), ring);
                    float2 local = float2(frac(a), frac(ev));
                    float h1 = Hash21(id + 0.37);
                    float h2 = Hash21(id + 17.1);
                    float h3 = Hash21(id + 41.7);
                    float2 p = 0.2 + 0.6 * float2(h2, h3);
                    float size = max(_StarSize * lerp(0.6, 1.4, h3), pixelDeg * 0.9);
                    float star = saturate(1.0 - length(local - p) / size);
                    star *= star;
                    float bright = lerp(0.15, 1.0, pow(Hash21(id + 5.3), 3.0));
                    float twinkle = 1.0 - _StarTwinkle * 0.5 * (1.0 + sin(_Time.y * (1.5 + 3.0 * h2) + h1 * 40.0));
                    float fade = smoothstep(_StarFadeLow, _StarFadeHigh, y) * saturate(1.0 - veil * 2.0) * saturate(1.0 - halo * 2.0);
                    col += _StarColor.rgb * (star * bright * twinkle * fade * step(h1, _StarDensity) * _StarStrength);
                }

                // Treeline on the horizon: a far row (lower, foggier, with low scrub between) and a near
                // row (taller, sparser, darker). Both fade into the horizon colour like the scene fog.
                if (_TreeStrength > 0.0 && ed < _TreeHeight * 2.2 && ed > -3.0)
                {
                    float azDeg = azimuth01 * 360.0;
                    float aa = pixelDeg * 1.2;
                    float far = TreeRow(azDeg, ed, 260.0, _TreeHeight * 0.55, _TreeSeed, 0.75, _PalmChance * 0.5, 0.45);
                    float near = TreeRow(azDeg, ed, 150.0, _TreeHeight, _TreeSeed + 31.0, 0.4, _PalmChance, 0.0);
                    float mist = saturate(1.0 - ed / max(_TreeHeight * 0.5, 0.01)) * 0.25;
                    float3 farCol = lerp(lerp(_TreeColor.rgb, horizon, _TreeFogFar), horizon, mist);
                    float3 nearCol = lerp(lerp(_TreeColor.rgb, horizon, _TreeFogNear), horizon, mist);
                    col = lerp(col, farCol, saturate(0.5 - far / aa) * _TreeStrength);
                    col = lerp(col, nearCol, saturate(0.5 - near / aa) * _TreeStrength);
                }

                return half4(max(col * _Exposure, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
